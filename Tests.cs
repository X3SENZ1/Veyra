using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Linq;
namespace Pulse {
class Tests {
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("OK "+label);
    }
    static string B64(string s){return Convert.ToBase64String(Encoding.UTF8.GetBytes(s));}
    [STAThread]public static int Main(string[] args){
        try{
            if(args.Contains("--performance")){
                var perfApp=new System.Windows.Application();
                var testCloud=new Cloud(new System.Windows.Controls.Image());
                testCloud.MeasureCost();
                if(!args.Contains("--cadence"))return 0;
                var panel=new Panel(true);
                panel.W.WindowStartupLocation=System.Windows.WindowStartupLocation.Manual;
                panel.W.Left=System.Windows.SystemParameters.VirtualScreenLeft-1600;
                panel.W.Top=0;panel.W.ShowActivated=false;panel.W.ShowInTaskbar=false;
                panel.W.ContentRendered+=async delegate {
                    if(panel.W.Tag!=null)return;
                    panel.W.Tag="started";
                    try{await panel.MeasureCadence();perfApp.Shutdown(0);}
                    catch(Exception ex){Console.WriteLine(ex);perfApp.Shutdown(1);}
                };
                return perfApp.Run(panel.W);
            }
            if(args.Contains("--latency-check")){
                try{
                    var entries=Profiles.Parse(Subscription.Load().Body).Items;
                    Console.WriteLine("Profiles={0} hosts={1} endpoints={2}",entries.Count,entries.Select(p=>p.Host).Distinct().Count(),entries.Select(p=>p.Endpoint).Distinct().Count());
                    foreach(var g in entries.GroupBy(p=>p.Protection))Console.WriteLine("Mode={0} count={1}",g.Key,g.Count());
                    return Panel.CheckLatency(entries);
                }catch{Console.WriteLine("Cannot load or measure subscription");return 1;}
            }
            Check(Engine.IsVpn("demo","Wintun Tunnel",(NetworkInterfaceType)53,OperationalStatus.Up)
                &&Engine.IsVpn("demo","WireGuard Tunnel",NetworkInterfaceType.Ethernet,OperationalStatus.Up)
                &&Engine.IsVpn("demo","TAP-Windows Adapter V9",NetworkInterfaceType.Ethernet,OperationalStatus.Up)
                &&Engine.IsVpn("work","WAN Miniport",NetworkInterfaceType.Ppp,OperationalStatus.Up)
                &&!Engine.IsVpn("PulseTun","Wintun Tunnel",(NetworkInterfaceType)53,OperationalStatus.Up)
                &&!Engine.IsVpn("wifi","Intel Wi-Fi",NetworkInterfaceType.Wireless80211,OperationalStatus.Up)
                &&!Engine.IsVpn("demo","Wintun Tunnel",(NetworkInterfaceType)53,OperationalStatus.Down),"VPN detection");
            var measured=new RouteCheck.Result(1300,91,840,80);
            Check(measured.Median==91&&new RouteCheck.Result(1400,12,17).Median==15&&
                !new RouteCheck.Result(200,20).Median.HasValue&&!new RouteCheck.Result(200).Median.HasValue,
                "Warm median, slow startup, outlier and missing samples");
            Func<string,bool> valid204=header=>RouteCheck.Read204(new MemoryStream(Encoding.ASCII.GetBytes(header)),new byte[128]).GetAwaiter().GetResult();
            Check(valid204("HTTP/1.1 204 No Content\r\nDate: x\r\n\r\n")&&!valid204("HTTP/1.1 204 No Content\r\n")
                &&!valid204("HTTP/1.1 302 Found\r\n\r\n")&&!valid204("HTTP/1.1 200 OK\r\n\r\n"),
                "Valid, incomplete, redirected and unexpected responses");
            Engine.CheckCore();
            const string id="12da2a35-27b4-40b7-8044-f444001d9570";
            string links=String.Join("\n", new[]{
                "vless://"+id+"@example.org:443?security=reality&pbk=oE9cgu7xlK3d5EXKLMmToH5zIr5-eUbQppd0I7gxxTk&sid=12345678&sni=example.org&flow=xtls-rprx-vision&type=tcp#Paris%201",
                "vless://"+id+"@example.org:443?security=tls&type=xhttp&path=%2Fa#Example",
                "trojan://test@example.org:443?type=ws&path=%2F&security=tls#Test",
                "ss://"+B64("aes-256-gcm:example")+"@example.org:8833#SS",
                "vmess://"+B64(Profiles.Json().Serialize(new{ps="VMess",add="example.org",port="443",id=id,net="ws",path="/",tls="tls"})),
                "vless://"+id+"@[2001:db8::1]:443?security=tls&sni=example.org&type=grpc&serviceName=test#IPv6",
                "unsupported://invalid"
            });
            var items=Profiles.Parse(B64(links));
            Check(items.Items.Count==6&&items.Skipped==1&&items.Items[0].Name=="Paris 1","Base64 subscription, names, unsupported entries");
            Check(Profiles.Parse(links).Items.Count==6,"plain text");
            Check(Profiles.Parse("not a valid subscription").Items.Count==0,"invalid response");
            foreach(var p in items.Items){
                var config=p.Config();
                Check(Engine.Validate(config),"Xray -test "+p.Name);
                Check(Profiles.Parse("["+config+"]").Items.Count==1,"JSON "+p.Name);
            }
            Check(Profiles.Parse(@"{""outbounds"":[{""protocol"":""freedom""}]}").Items.Count==0,"reject direct-only JSON");
            Check(Profiles.Parse("vless://"+id+"@example.org:443?security=reality").Items.Count==0,"no incomplete Reality");
            var sub=new Subscription{Body=links,Link="https://example.org/subscription",Index=1};
            var enc=sub.Encode();
            Check(!Encoding.UTF8.GetString(enc).Contains(id)&&Subscription.Decode(enc).Body==links,"Windows DPAPI");
            Check(File.Exists(Engine.Winws)&&File.Exists(Path.Combine(Engine.Zap,"general.bat"))&&File.Exists(Engine.Tg),"paths");
            Check(Engine.Running(typeof(Tests).Assembly.Location),"process by exact path");
            var app=new System.Windows.Application();
            if(args.Contains("--live-ui")){
                var test=new Panel(true);
                app.ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown;
                test.W.WindowStartupLocation=System.Windows.WindowStartupLocation.Manual;
                test.W.Left=System.Windows.SystemParameters.VirtualScreenLeft-1600;
                test.W.Top=0;test.W.ShowActivated=false;test.W.ShowInTaskbar=false;
                test.W.ContentRendered+=async delegate {
                    if(test.W.Tag!=null)return;
                    test.W.Tag="started";
                    try{await test.CheckWindow();app.Shutdown(0);}
                    catch(Exception ex){Console.WriteLine(ex);app.Shutdown(1);}
                };
                return app.Run(test.W);
            }
            var pane=new Panel(true);pane.TestUI(items);
            Console.WriteLine("OK WPF");
            if(args.Contains("--offline"))return 0;
            var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            try{Check(Engine.Listener(((IPEndPoint)listener.LocalEndpoint).Port)==Process.GetCurrentProcess().Id,"listener PID");}
            finally{listener.Stop();}
            Console.WriteLine("External VPN={0} Zapret={1} TGWSProxy={2} port={3}",Engine.ExternalVpn(NetworkInterface.GetAllNetworkInterfaces()),Engine.Running(Engine.Winws),Engine.Running(Engine.Tg),Engine.TgPort());
            Engine.Desktop=Path.Combine(Engine.Root,"Fixtures");
            Directory.CreateDirectory(Path.GetDirectoryName(Engine.Winws));
            File.Copy(Path.Combine(Engine.Root,"Fixture.exe"),Engine.Winws,true);
            File.Copy(Path.Combine(Engine.Root,"Fixture.exe"),Engine.Tg,true);
            File.WriteAllText(Path.Combine(Engine.Zap,"general.bat"),"@echo off\r\nstart \"\" /min \"%~dp0bin\\winws2.exe\"\r\n");
            Check(Engine.MockZap(true)==0&&Engine.Running(Engine.Winws),"fixture Zapret on");
            Check(Engine.MockZap(false)==0&&!Engine.Running(Engine.Winws),"fixture Zapret off");
            listener.Start();Engine.MockPort=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
            Environment.SetEnvironmentVariable("PULSE_TEST_PORT",Engine.MockPort.ToString());
            Engine.ToggleTg(true);
            Check(Engine.TgReady(Engine.MockPort),"fixture TGWSProxy on");
            Engine.ToggleTg(false);
            Check(!Engine.Running(Engine.Tg)&&!Engine.TgReady(Engine.MockPort),"fixture TGWSProxy off");
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
}
namespace Pulse {
partial class Panel {
    public System.Threading.Tasks.Task MeasureCadence(){return cloud.MeasureCadence();}
    void CheckNetworkDisplay(){
        ApplyNetwork(new NetworkState{Alive=true,Up=true,Tg=true,Port=1234,TgReady=true,Stats=true,Received=399,Sent=44});
        if(!up||!clock.IsRunning||totalDown!=399||Text("Port").Text!="1234"||Text("TState").Text!="Прокси включён")
            throw new Exception("Network display");
        hadVpn=false;
        ApplyNetwork(new NetworkState{External=true,Port=1443,TgExists=true,TgReady=true});
        if(up||clock.IsRunning||totalDown!=0||!external||t)throw new Exception("Network display reset");
        Console.WriteLine("OK simulated network stats and proxy status");
    }
}
sealed partial class Cloud {
    public bool Paused{get{return !elapsed.IsRunning&&!rendering&&!timer.IsEnabled&&frames==null;}}
    public async System.Threading.Tasks.Task CheckTimers(){
        int count=0;
        EventHandler update=delegate{count++;};
        frame.Changed+=update;
        try{
            for(int i=0;i<30;i++){Play(true,true);Play(true,false);Play(false,false);}
            Play(true,true);
            await System.Threading.Tasks.Task.Delay(370);
            if(count<4)throw new Exception("Failed to resume active timer");
            Play(false,false);
            int halted=count;
            await System.Threading.Tasks.Task.Delay(180);
            if(count!=halted||!Paused)throw new Exception("Pending frames after pause");
            Play(true,false);
            await System.Threading.Tasks.Task.Delay(310);
            if(count==halted||frames!=null||rendering)throw new Exception("Background mode");
            Console.WriteLine("OK active, inactive, paused and 30 timer restarts");
        }finally{frame.Changed-=update;}
    }
    void BenchmarkShape(int mode){
        Configure(System.Windows.Media.Color.FromRgb(8,20,31),System.Windows.Media.Color.FromRgb(55,188,216),mode,1);
    }
    void Simulate(int kind,double t){
        if(kind>0)PointAt(374+60*Math.Sin(t*4),148+45*Math.Cos(t*6),kind==2);
        if(kind==2&&waveCount<3)Ripple(342,151,1);
    }
    public void MeasureCost(){
        for(int mode=0;mode<3;mode++)for(int kind=0;kind<3;kind++){
            BenchmarkShape(mode);
            var samples=new double[160];
            for(int i=-24;i<samples.Length;i++){
                double t=(i+24)/60.0;
                long start=Stopwatch.GetTimestamp();
                Simulate(kind,t);Advance(1.0/60,t);Draw(t*1.35);
                if(i>=0)samples[i]=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
            }
            Array.Sort(samples);
            Console.WriteLine("Draw ms shape={0} mode={1} median={2:F3} p95={3:F3}",mode,kind,samples[80],samples[151]);
        }
    }
    public async System.Threading.Tasks.Task MeasureCadence(){
        for(int mode=0;mode<3;mode++){
            BenchmarkShape(mode);Play(true,true);
            var watch=Stopwatch.StartNew();
            var times=new System.Collections.Generic.List<double>();
            EventHandler onFrame=delegate{
                double ms=watch.Elapsed.TotalMilliseconds;
                if(ms>=400)times.Add(ms);
                Simulate(2,ms/1000);
            };
            frame.Changed+=onFrame;
            await System.Threading.Tasks.Task.Delay(2700);
            frame.Changed-=onFrame;
            Play(false,false);
            if(times.Count<3)throw new Exception("Animation stalled");
            var gaps=times.Skip(1).Select((v,i)=>v-times[i]).OrderBy(v=>v).ToArray();
            Console.WriteLine("WPF updates shape={0} Hz={1:F1} median_ms={2:F2} p95_ms={3:F2} max_ms={4:F2}",mode,1000/gaps.Average(),gaps[gaps.Length/2],gaps[(int)(gaps.Length*.95)],gaps.Last());
        }
    }
}
}
