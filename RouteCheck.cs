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
    internal sealed class Result {
        public readonly long First;
        public readonly long[] Samples;
        public readonly long? Median;
        public Result(long first,params long[] samples){
            First=first;Samples=samples;
            // Do not mix the initial tunnel setup into the warm RTT.
            if(samples.Length==3)Median=samples.OrderBy(x=>x).ElementAt(1);
            else if(samples.Length==2)Median=(samples[0]+samples[1]+1)/2;
        }
    }
    const string Target="www.gstatic.com";
    static readonly byte[] request=Encoding.ASCII.GetBytes("GET /generate_204 HTTP/1.1\r\nHost: "+Target+"\r\nCache-Control: no-cache\r\nConnection: keep-alive\r\n\r\n");
    // A 204 has no body. Consume its entire header before sending the next request.
    internal static async Task<bool> Read204(Stream stream,byte[] buf){
        int n=0;
        while(n<buf.Length){
            int read=await stream.ReadAsync(buf,n,buf.Length-n).ConfigureAwait(false);
            if(read==0)return false;
            n+=read;
            if(n>=4&&buf[n-4]==13&&buf[n-3]==10&&buf[n-2]==13&&buf[n-1]==10){
                string head=Encoding.ASCII.GetString(buf,0,n);
                return head.StartsWith("HTTP/1.1 204 ",StringComparison.Ordinal)
                    &&head.IndexOf("\r\n\r\n",StringComparison.Ordinal)==n-4;
            }
        }
        return false;
    }
    static async Task<Result> Measure(int port,CancellationToken cancel){
        long first=0;
        var samples=new List<long>(3);
        using(var client=new TcpClient{NoDelay=true})
        using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel))
        using(deadline.Token.Register(client.Close)){
            try{
                deadline.CancelAfter(5500);
                await client.ConnectAsync(IPAddress.Loopback,port).ConfigureAwait(false);
                using(var stream=client.GetStream()){
                    var buf=new byte[16384];
                    var watch=Stopwatch.StartNew();
                    for(int i=0;i<4;i++){
                        if(i!=0){
                            await Task.Delay(60,deadline.Token).ConfigureAwait(false);
                            deadline.CancelAfter(2000);
                            watch.Restart();
                        }
                        await stream.WriteAsync(request,0,request.Length).ConfigureAwait(false);
                        if(!await Read204(stream,buf).ConfigureAwait(false))break;
                        double ms=watch.Elapsed.TotalMilliseconds;
                        if(deadline.IsCancellationRequested||ms<=0)break;
                        long rounded=(long)Math.Ceiling(ms);
                        if(i==0)first=rounded;
                        else samples.Add(rounded);
                    }
                }
            }catch(IOException){}catch(SocketException){}
            catch(OperationCanceledException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
        }
        cancel.ThrowIfCancellationRequested();
        return new Result(first,samples.ToArray());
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
                    settings=new{address=Target,port=80,network="tcp"}});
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
    static async Task Batch(Profile[] batch,CancellationToken cancel,Action<Profile,Result> report){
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
    public static async Task Run(Profile[] entries,CancellationToken cancel,Action<Profile,Result> report){
        Engine.CheckCore();
        for(int i=0;i<entries.Length;i+=64){
            var batch=entries.Skip(i).Take(64).ToArray();
            cancel.ThrowIfCancellationRequested();
            await Batch(batch,cancel,report).ConfigureAwait(false);
        }
    }
}
}
