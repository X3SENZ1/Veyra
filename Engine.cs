using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace Pulse {
static class Engine {
    public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    public static readonly string Core=Path.Combine(Root,@"core\xray.exe");
#if TEST
    public static string Desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
#else
    public static readonly string Desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
#endif
    const string Current="2.0.0",Legacy="1.10.4";
    static readonly string Choice=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulsePanel","zapret.txt");
    public static string Version=Current;
    public static string Zap{get{return Path.Combine(Desktop,"zapret-discord-youtube-"+Version);}}
    public static string Winws{get{return Path.Combine(Zap,Version==Current?@"bin\winws2.exe":@"bin\winws.exe");}}
    public static void Choose(string version){
        if(version!=Current&&version!=Legacy)throw new Problem("Неизвестная версия Zapret.");
        Directory.CreateDirectory(Path.GetDirectoryName(Choice));
        File.WriteAllText(Choice,version);
        Version=version;
    }
    public static void LoadChoice(){
        try{if(File.Exists(Choice)&&File.ReadAllText(Choice)==Legacy)Version=Legacy;}catch{}
    }
    public static string Tg{get{return Path.Combine(Desktop,"TgWsProxy_windows.exe");}}
    public static readonly string TgSettings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"TgWsProxy\config.json");
    public static bool Up(string name){
        return NetworkInterface.GetAllNetworkInterfaces().Any(n=>n.OperationalStatus==OperationalStatus.Up && n.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
    }
    static readonly System.Text.RegularExpressions.Regex TunnelDriver=new System.Text.RegularExpressions.Regex(
        @"wintun|wireguard|tap-windows|tap-win32|openvpn|anyconnect|fortissl|globalprotect|nordlynx|lightway|softether|tailscale|cloudflare warp|(?:^|[^a-z])(?:tun|tap|vpn)(?:[^a-z]|$)|vpn (?:adapter|tunnel|client)|virtual private network",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    internal static bool IsVpn(string name,string driver,NetworkInterfaceType type,OperationalStatus status){
        if(status!=OperationalStatus.Up||type==NetworkInterfaceType.Loopback||name.Equals("PulseTun",StringComparison.OrdinalIgnoreCase))return false;
        string label=(name+" "+driver).ToLowerInvariant();
        if(type==NetworkInterfaceType.Tunnel)
            return !label.Contains("teredo")&&!label.Contains("isatap")&&!label.Contains("6to4");
        if(type==NetworkInterfaceType.Ppp)return !label.Contains("pppoe");
        return TunnelDriver.IsMatch(driver)||((int)type==53&&TunnelDriver.IsMatch(name));
    }
    public static bool ExternalVpn(IEnumerable<NetworkInterface> adapters){
        return adapters.Any(n=>IsVpn(n.Name,n.Description,n.NetworkInterfaceType,n.OperationalStatus));
    }
    static void CheckHash(string file,string expected){
        using(var sha=SHA256.Create())using(var stream=File.OpenRead(file))
        if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=expected)throw new Problem("Файлы Xray изменились. Проверь папку core.");
    }
    public static void CheckCore(){
        CheckHash(Core,"1CA7A2CF61BA2C5D20B21A80D405B57933939751081CB289F07BD8DDF7CC3185");
        CheckHash(Path.Combine(Root,@"core\wintun.dll"),"E5DA8447DC2C320EDC0FC52FA01885C103DE8C118481F683643CACC3220DAFCE");
    }
    public static Process Xray(string config,bool test){
        var info=new ProcessStartInfo(Core,"run "+(test?"-test ":"")+"-format json -c stdin:"){
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(Core),
            RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true
        };
        var p=Process.Start(info);
        p.BeginOutputReadLine();p.BeginErrorReadLine();
        try{
            byte[] data=Encoding.UTF8.GetBytes(config);
            p.StandardInput.BaseStream.Write(data,0,data.Length);p.StandardInput.BaseStream.Close();
        }catch{if(!p.HasExited)p.Kill();p.Dispose();throw;}
        return p;
    }
    public static bool Validate(string config){
        using(var p=Xray(config,true)){
            if(!p.WaitForExit(7000)){p.Kill();return false;}
            return p.ExitCode==0;
        }
    }
    [DllImport("kernel32.dll")]static extern bool AttachConsole(uint id);
    [DllImport("kernel32.dll")]static extern bool FreeConsole();
    [DllImport("kernel32.dll")]static extern bool GenerateConsoleCtrlEvent(uint type,uint group);
    [DllImport("kernel32.dll")]static extern bool SetConsoleCtrlHandler(IntPtr handler,bool ignore);
    static void Interrupt(Process p){
        if(p.HasExited)return;
        if(AttachConsole((uint)p.Id)){
            try{
                if(SetConsoleCtrlHandler(IntPtr.Zero,true)&&GenerateConsoleCtrlEvent(0,0))p.WaitForExit(4000);
            }finally{FreeConsole();}
        }
        if(!p.HasExited){p.Kill();p.WaitForExit(4000);}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder name,ref int length);
    [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(int access,bool inherit,int id);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
    public static bool Matches(Process p,string path){
        IntPtr h=OpenProcess(0x1000,false,p.Id);
        if(h==IntPtr.Zero)return false;
        try{
            int len=2048;var sb=new StringBuilder(len);
            return QueryFullProcessImageName(h,0,sb,ref len)&&String.Equals(path,sb.ToString(),StringComparison.OrdinalIgnoreCase);
        }finally{CloseHandle(h);}
    }
    public static bool Running(string path){
        bool running=false;
        foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))using(p)if(Matches(p,path))running=true;
        return running;
    }
    public static int TgPort(){
#if TEST
        if(MockPort!=0)return MockPort;
#endif
        try{
            var cfg=Profiles.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(TgSettings));
            return Convert.ToInt32(cfg["port"]);
        }catch{return 0;}
    }
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool order,int family,int tableClass,uint reserved);
    public static int Listener(int port){
        int size=0;GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,3,0);
        if(size<4)return 0;
        IntPtr tab=Marshal.AllocHGlobal(size);
        try{
            if(GetExtendedTcpTable(tab,ref size,false,2,3,0)!=0)return 0;
            int n=Marshal.ReadInt32(tab);
            for(int i=0;i<n;i++){
                int pos=4+i*24;
                if(Marshal.ReadByte(tab,pos+8)*256+Marshal.ReadByte(tab,pos+9)==port)return Marshal.ReadInt32(tab,pos+20);
            }
            return 0;
        }finally{Marshal.FreeHGlobal(tab);}
    }
    public static bool TgReady(int port){
        int pid=Listener(port);
        if(pid==0)return false;
        try{using(var p=Process.GetProcessById(pid))return Matches(p,Tg);}catch{return false;}
    }
    public static void ToggleTg(bool start){
        if(start){
            if(Running(Tg))return;
            if(!File.Exists(Tg))throw new Problem("Не найден TgWsProxy_windows.exe на рабочем столе.");
            if(Listener(TgPort())!=0)throw new Problem("Порт TGWSProxy уже занят другой программой.");
            using(Process.Start(new ProcessStartInfo(Tg){WorkingDirectory=Desktop,UseShellExecute=true})){}
            for(int i=0;i<60;i++){Thread.Sleep(200);if(TgReady(TgPort()))return;}
            if(!Running(Tg))throw new Problem("TGWSProxy не запустился. Проверь его настройки.");
        }else{
            int pid=Listener(TgPort());
            foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Tg)).OrderByDescending(x=>x.Id==pid)){
                using(p)try{
                    if(Matches(p,Tg)&&!p.HasExited){
                        if(!p.CloseMainWindow()||!p.WaitForExit(1200)){if(!p.HasExited)p.Kill();}
                        p.WaitForExit(2000);Thread.Sleep(350);
                    }
                }catch(InvalidOperationException){}
            }
            if(Running(Tg))throw new Problem("Закрой TGWSProxy через значок в трее.");
        }
    }
#if TEST
    public static int MockPort;
    public static int MockZap(bool start){
        if(Desktop!=Path.Combine(Root,"Fixtures"))throw new InvalidOperationException();
        return ZapWorker(start);
    }
#endif
    static int ZapWorker(bool start){
        if(!start){
            foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Winws)))using(p)
            if(Matches(p,Winws)&&!p.HasExited){
                // winws2 may share a console with a user shell. Do not send Ctrl+C to that group.
                p.Kill();p.WaitForExit(3000);
            }
            return Running(Winws)?3:0;
        }
        if(Running(Winws))return 0;
        if(!File.Exists(Path.Combine(Zap,"general.bat"))||!File.Exists(Winws))return 2;
        var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c general.bat"){
            WorkingDirectory=Zap,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
        info.EnvironmentVariables["NO_UPDATE_CHECK"]="1";
        using(var cmd=Process.Start(info)){
            for(int i=0;i<65;i++){Thread.Sleep(180);if(Running(Winws)){Thread.Sleep(850);if(Running(Winws))return 0;}}
            if(!cmd.HasExited)cmd.Kill();
        }
        return 3;
    }
    static Process Helper(string args){
        return Process.Start(new ProcessStartInfo(typeof(Entry).Assembly.Location,args){
            UseShellExecute=true,Verb="runas",WorkingDirectory=Root,WindowStyle=ProcessWindowStyle.Hidden});
    }
    public static void ToggleZap(bool start){
        if(start&&(!File.Exists(Path.Combine(Zap,"general.bat"))||!File.Exists(Winws)))
            throw new Problem("Не найден Zapret "+Version+" на рабочем столе.");
        using(var p=Helper((start?"--zap-on ":"--zap-off ")+Version)){
            if(!p.WaitForExit(20000)||p.ExitCode!=0)
                throw new Problem("Zapret не переключился. Проверь general.bat и права администратора.");
        }
    }
    static int VpnWorker(string[] args){
        string key=Guid.Parse(args[1]).ToString("N");
        using(var stopSignal=EventWaitHandle.OpenExisting(@"Local\PulseStop"+key))
        using(var owner=Process.GetProcessById(Int32.Parse(args[2]))){
            if(ExternalVpn(NetworkInterface.GetAllNetworkInterfaces())||Up("PulseTun"))return 5;
            CheckCore();
            var sub=Subscription.Load();
            var config=Profiles.Parse(sub.Body).Items[sub.Index].Config();
            if(!Validate(config))return 4;
            if(owner.HasExited||stopSignal.WaitOne(0))return 0;
            using(var p=Xray(config,false)){
                try{
                    while(!stopSignal.WaitOne(300)&&!owner.HasExited)if(p.HasExited)return 6;
                }finally{Interrupt(p);}
            }
        }
        return 0;
    }
    public static int Worker(string[] args){
        try{
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 7;
            if(args.Length==2&&(args[1]==Legacy||args[1]==Current)&&(args[0]=="--zap-on"||args[0]=="--zap-off")){
                Version=args[1];return ZapWorker(args[0]=="--zap-on");
            }
            if(args.Length==3&&args[0]=="--vpn")return VpnWorker(args);
        }catch{return 8;}
        return 1;
    }
    static EventWaitHandle stop;
    static Process vpn;
    public static bool Alive {get{return vpn!=null&&!vpn.HasExited;}}
    public static void StartVpn(){
        if(Alive)return;
        if(ExternalVpn(NetworkInterface.GetAllNetworkInterfaces()))throw new Problem("Сначала отключи другой VPN.");
        if(Up("PulseTun"))throw new Problem("Адаптер PulseTun уже занят. Проверь запущенные копии.");
        if(stop!=null)stop.Dispose();
        if(vpn!=null){vpn.Dispose();vpn=null;}
        string key=Guid.NewGuid().ToString("N");
        stop=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\PulseStop"+key);
        vpn=Helper("--vpn "+key+" "+Process.GetCurrentProcess().Id);
        for(int i=0;i<80;i++){
            if(vpn.WaitForExit(200)){
                if(vpn.ExitCode==4)throw new Problem("Xray не принял настройки. Выбери другой сервер.");
                if(vpn.ExitCode==5)throw new Problem("Отключи другой VPN перед запуском.");
                throw new Problem("VPN не запустился. Проверь доступ к сети и права Windows. Код "+vpn.ExitCode+".");
            }
            if(Up("PulseTun")&&!vpn.WaitForExit(850)&&Up("PulseTun"))return;
        }
        StopVpn();throw new Problem("Адаптер VPN не появился. Проверь права и драйвер Wintun.");
    }
    public static void StopVpn(){
        if(stop!=null)stop.Set();
        if(vpn!=null&&!vpn.WaitForExit(8500))throw new Problem("VPN ещё завершается. Проверь состояние через несколько секунд.");
    }
}
}
