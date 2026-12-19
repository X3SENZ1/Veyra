using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.IO;

namespace Pulse {
// Separate, temporary Xray instance. No TUN, DNS changes or general-purpose proxy.
static class RouteCheck {
    static readonly byte[] request=Encoding.ASCII.GetBytes("GET /generate_204 HTTP/1.1\r\nHost: www.gstatic.com\r\nConnection: close\r\n\r\n");
    static async Task<long?> Measure(int port,CancellationToken cancel){
        try{
            using(var client=new TcpClient())
            using(cancel.Register(client.Close)){
                await client.ConnectAsync(IPAddress.Loopback,port).ConfigureAwait(false);
                var stream=client.GetStream();
                var watch=Stopwatch.StartNew();
                await stream.WriteAsync(request,0,request.Length).ConfigureAwait(false);
                using(var reader=new StreamReader(stream,Encoding.ASCII)){
                    var response=reader.ReadLineAsync();
                    if(await Task.WhenAny(response,Task.Delay(5500,cancel)).ConfigureAwait(false)!=response){
                        client.Close();
                        try{await response.ConfigureAwait(false);}catch{}
                        return null;
                    }
                    var line=await response.ConfigureAwait(false);
                    var ms=watch.ElapsedMilliseconds;
                    if(ms>0&&line!=null&&(line.StartsWith("HTTP/1.1 204 ")||line.StartsWith("HTTP/1.0 204 ")))return ms;
                }
            }
        }catch(Exception){}
        return null;
    }
    static string Config(Profile[] batch,int[] ports){
        var inputs=new List<object>();var outputs=new List<object>();var rules=new List<object>();
        var reservations=new List<TcpListener>();
        try{
            for(int i=0;i<batch.Length;i++){
                var listener=new TcpListener(IPAddress.Loopback,0);
                reservations.Add(listener);listener.Start();
                ports[i]=((IPEndPoint)listener.LocalEndpoint).Port;
                string src="in"+i,dst="out"+i;
                inputs.Add(new{tag=src,listen="127.0.0.1",port=ports[i],protocol="dokodemo-door",
                    settings=new{address="www.gstatic.com",port=80,network="tcp"}});
                var outbound=new Dictionary<string,object>(batch[i].Outbound);
                outbound["tag"]=dst;outputs.Add(outbound);
                rules.Add(new{type="field",inboundTag=new[]{src},outboundTag=dst});
            }
            return Profiles.Json().Serialize(new{log=new{loglevel="none"},inbounds=inputs,outbounds=outputs,routing=new{rules=rules}});
        }finally{foreach(var l in reservations)l.Stop();}
    }
    static void Stop(Process p){
        try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
    static async Task Batch(Profile[] batch,CancellationToken cancel,Action<Profile,long?> report){
        int[] ports=new int[batch.Length];
        var config=Config(batch,ports);
        cancel.ThrowIfCancellationRequested();
        using(var p=Engine.Xray(config,false))
        using(cancel.Register(()=>Stop(p))){
            try{
                var wait=Stopwatch.StartNew();
                while(Engine.Listener(ports[ports.Length-1])!=p.Id){
                    if(p.HasExited||wait.ElapsedMilliseconds>3500)throw new IOException();
                    await Task.Delay(35,cancel).ConfigureAwait(false);
                }
                using(var slots=new SemaphoreSlim(8)){
                    await Task.WhenAll(batch.Select(async (item,index)=>{
                        await slots.WaitAsync(cancel).ConfigureAwait(false);
                        try{
                            var result=Engine.Listener(ports[index])==p.Id?await Measure(ports[index],cancel).ConfigureAwait(false):null;
                            if(!cancel.IsCancellationRequested)report(item,result);
                        }finally{slots.Release();}
                    })).ConfigureAwait(false);
                }
            }finally{Stop(p);p.WaitForExit(1500);}
        }
    }
    public static async Task Run(Profile[] entries,CancellationToken cancel,Action<Profile,long?> report){
        Engine.CheckCore();
        for(int i=0;i<entries.Length;i+=64){
            var batch=entries.Skip(i).Take(64).ToArray();
            cancel.ThrowIfCancellationRequested();
            await Batch(batch,cancel,report).ConfigureAwait(false);
        }
    }
}
}
