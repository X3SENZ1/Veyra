using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using Dict=System.Collections.Generic.Dictionary<string,object>;

namespace Pulse {
class Problem : Exception { public Problem(string s):base(s){} }
partial class Profile {
    public string Name, Protocol, Host;
    public string Label {get{return Name;}}
    public string TypeName {get{return Protocol.ToUpperInvariant();}}
    public Dict Outbound;
    public override string ToString(){return Name+"   ·   "+Protocol.ToUpperInvariant();}
    public string Config(){
        var tun = new {protocol="tun",port=0, settings=new {
            name="PulseTun",mtu=1500,gateway=new[]{"172.29.91.1/30","fdfe:dcba:9876::1/126"},
            dns=new[]{"1.1.1.1","1.0.0.1"},autoSystemRoutingTable=new[]{"0.0.0.0/1","128.0.0.0/1","::/1","8000::/1"},
            autoOutboundsInterface="auto",autoSystemWfpBlockLeak=new[]{"dns"}
        }};
        return Profiles.Json().Serialize(new {log=new {loglevel="warning"},inbounds=new[]{tun},outbounds=new[]{Outbound}});
    }
}
class Subscription {
    public string Link="", Body="";
    public int Index;
    public static string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulsePanel","subscription.dat");
    public byte[] Encode(){
        return ProtectedData.Protect(Encoding.UTF8.GetBytes(Profiles.Json().Serialize(this)),null,DataProtectionScope.CurrentUser);
    }
    public static Subscription Decode(byte[] data){
        return Profiles.Json().Deserialize<Subscription>(Encoding.UTF8.GetString(ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser)));
    }
    public void Save(){
        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
        var data=Encode();
        string tmp=FileName+".new";
        File.WriteAllBytes(tmp,data);
        if(File.Exists(FileName))File.Replace(tmp,FileName,null);
        else File.Move(tmp,FileName);
    }
    public static Subscription Load(){
        return File.Exists(FileName)?Decode(File.ReadAllBytes(FileName)):new Subscription();
    }
    public static string Fetch(string url){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        for(int i=0;i<5;i++){
            Uri uri;
            if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||uri.Scheme!="https"||uri.UserInfo!="")
                throw new Problem("Нужна ссылка на подписку, начинающаяся с https://");
            var req=(HttpWebRequest)WebRequest.Create(uri);
            req.Timeout=15000; req.ReadWriteTimeout=15000;req.AllowAutoRedirect=false;
            req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            req.UserAgent="PulsePanel/1.0 (Windows; Xray)";
            using(var res=(HttpWebResponse)req.GetResponse()){
                if((int)res.StatusCode>=300 && (int)res.StatusCode<400){
                    url=new Uri(uri,res.Headers["Location"]).AbsoluteUri;continue;
                }
                using(var stream=res.GetResponseStream())
                using(var ms=new MemoryStream()){
                    byte[] buf=new byte[16384];int count;
                    while((count=stream.Read(buf,0,buf.Length))>0){
                        ms.Write(buf,0,count);
                        if(ms.Length>2097152)throw new Problem("Список серверов больше 2 МБ.");
                    }
                    return Encoding.UTF8.GetString(ms.ToArray()).Trim('\uFEFF',' ','\r','\n','\t');
                }
            }
        }
        throw new Problem("Слишком много перенаправлений. Проверь ссылку.");
    }
}
class Profiles {
    public List<Profile> Items=new List<Profile>();
    public int Skipped;
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=16000000,RecursionLimit=48};}
    static string B64(string s){
        s=Regex.Replace(s,@"\s","").Replace('-','+').Replace('_','/');
        return Encoding.UTF8.GetString(Convert.FromBase64String(s.PadRight((s.Length+3)/4*4,'=')));
    }
    static string Get(Dict d,string k,string def=""){
        object v;
        if(d!=null&&d.TryGetValue(k,out v)&&v!=null&&!String.IsNullOrEmpty(v.ToString()))return v.ToString();
        return def;
    }
    static Dict Obj(Dict d,string k){
        object v;return (d!=null&&d.TryGetValue(k,out v)?v as Dict:null)??new Dict();
    }
    static Dict First(Dict d,string k){
        object v; if(!d.TryGetValue(k,out v))throw new FormatException();
        return (Dict)((object[])v)[0];
    }
    static string Clean(string s){
        s=Regex.Replace(s,@"[\p{Cc}\u202a-\u202e\u2066-\u2069]","").Trim();
        return s.Length>100?s.Substring(0,100):s;
    }
    static string Unescape(string s){return Uri.UnescapeDataString(s);}
    public static Profiles Parse(string source){
        var result=new Profiles();
        if(String.IsNullOrWhiteSpace(source))return result;
        string s=source.Trim().TrimStart('\uFEFF').Trim();
        if(!s.Contains("://")&&!s.StartsWith("[")&&!s.StartsWith("{")){
            try{s=B64(s).Trim().TrimStart('\uFEFF').Trim();}catch(FormatException){}
        }
        if(s.StartsWith("{")||s.StartsWith("[")){
            object json=Json().DeserializeObject(s);
            foreach(object item in json as object[]??new object[]{json}){
                try{
                    var doc=(Dict)item; object outs;
                    var entries=doc.TryGetValue("outbounds",out outs)?(object[])outs:new object[]{doc};
                    int before=result.Items.Count;
                    foreach(Dict ob in entries){
                        string proto=Get(ob,"protocol");
                        if(!new[]{"vless","vmess","shadowsocks","trojan"}.Contains(proto))continue;
                        try{result.Items.Add(FromJson(ob,Get(doc,"remarks",Get(ob,"tag"))));}
                        catch(Exception){result.Skipped++;}
                    }
                    if(before==result.Items.Count && entries.Length==0)result.Skipped++;
                } catch(Exception){ result.Skipped++; }
            }
        }else {
            foreach(string l in s.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
                string line=l.Trim();
                if(line==""||line.StartsWith("#"))continue;
                try{result.Items.Add(FromLink(line));}catch(Exception){result.Skipped++;}
            }
        }
        return result;
    }
    // Import only endpoint properties. A provider cannot supply local listeners, log files or commands.
    static Profile FromJson(Dict ob,string name){
        string proto=Get(ob,"protocol");
        var cfg=Obj(ob,"settings");var st=Obj(ob,"streamSettings");
        bool uuid=proto=="vless"||proto=="vmess";
        var ep=cfg.ContainsKey("address")?cfg:First(cfg,uuid?"vnext":"servers");
        var user=ep.ContainsKey("users")?First(ep,"users"):ep;
        string net=Get(st,"network","tcp"),sec=Get(st,"security","none");
        var tls=Obj(st,sec+"Settings");var tr=Obj(st,net+"Settings");
        var q=new Dict{{"security",sec},{"type",net},{"sni",Get(tls,"serverName")},{"fp",Get(tls,"fingerprint")},
            {"pbk",Get(tls,"password",Get(tls,"publicKey"))},{"sid",Get(tls,"shortId")},{"spx",Get(tls,"spiderX")},
            {"path",Get(tr,"path")},{"host",Get(tr,"host",Get(Obj(tr,"headers"),"Host"))},{"mode",Get(tr,"mode")},
            {"serviceName",Get(tr,"serviceName")},{"flow",Get(user,"flow")},{"encryption",Get(user,"encryption")},
            {"method",Get(user,"method")},{"scy",Get(user,"security")}};
        if(tls.ContainsKey("alpn")&&tls["alpn"] is object[])q["alpn"]=String.Join(",",(object[])tls["alpn"]);
        var item=Build(proto,Get(ep,"address"),Int32.Parse(Get(ep,"port")),Get(user,uuid?"id":"password"),q,name);
        item.Format=" · JSON";return item;
    }
    static Profile FromLink(string line){
        int sep=line.IndexOf("://",StringComparison.Ordinal);
        if(sep<=0||line.Length>65536)throw new FormatException();
        string proto=line.Substring(0,sep).ToLowerInvariant(),s=line.Substring(sep+3),name="";
        int hash=s.IndexOf('#');
        if(hash>=0){name=Unescape(s.Substring(hash+1));s=s.Substring(0,hash);}
        if(proto=="vmess"&&!s.Contains("@")){
            var v=(Dict)Json().DeserializeObject(B64(s));
            v["security"]=Get(v,"tls","none");v["type"]=Get(v,"net","tcp");
            v["serviceName"]=Get(v,"path");
            return Build(proto,Get(v,"add"),Int32.Parse(Get(v,"port")),Get(v,"id"),v,Get(v,"ps",name));
        }
        var q=new Dict(StringComparer.OrdinalIgnoreCase);
        int qm=s.IndexOf('?');
        if(qm>=0){
            foreach(var pair in s.Substring(qm+1).Split('&')){
                int p=pair.IndexOf('=');if(p>0)q[Unescape(pair.Substring(0,p))]=Unescape(pair.Substring(p+1));
            }
            s=s.Substring(0,qm);
        }
        if(proto=="ss"&&!s.Contains("@"))s=B64(s);
        int at=s.LastIndexOf('@');
        if(at<=0)throw new FormatException();
        string key=Unescape(s.Substring(0,at));
        var addr=new Uri("http://"+s.Substring(at+1));
        if(proto=="ss"){
            if(q.ContainsKey("plugin"))throw new FormatException();
            if(!key.Contains(":"))key=B64(key);
            int i=key.IndexOf(':');q["method"]=key.Substring(0,i);key=key.Substring(i+1);proto="shadowsocks";
        }
        return Build(proto,addr.IdnHost,addr.Port,key,q,name);
    }
    static Profile Build(string proto,string host,int port,string key,Dict q,string name){
        if(port<1||port>65535||key==""||Uri.CheckHostName(host)==UriHostNameType.Unknown)throw new FormatException();
        string net=Get(q,"type","tcp").ToLowerInvariant(),sec=Get(q,"security",proto=="trojan"?"tls":"none").ToLowerInvariant();
        if(net=="raw")net="tcp";
        if(net=="splithttp")net="xhttp";
        var stream=new Dict{{"network",net},{"security",sec}};
        string header=Get(q,"host"),path=Get(q,"path","/"),sni=Get(q,"sni",header==""?host:header);
        if(sec=="reality"){
            if(Get(q,"pbk")=="")throw new FormatException();
            stream["realitySettings"]=new {serverName=sni,fingerprint=Get(q,"fp","chrome"),publicKey=Get(q,"pbk"),shortId=Get(q,"sid"),spiderX=Get(q,"spx","/")};
        }else if(sec=="tls"){
            var tls=new Dict{{"serverName",sni},{"fingerprint",Get(q,"fp","chrome")}};
            if(Get(q,"alpn")!="")tls["alpn"]=Get(q,"alpn").Split(',');
            stream["tlsSettings"]=tls;
        }else if(sec!="none")throw new FormatException();
        switch(net){
            case "tcp": if(Get(q,"headerType","none")!="none")throw new FormatException();break;
            case "ws":stream["wsSettings"]=new {path=path,host=header};break;
            case "grpc":stream["grpcSettings"]=new {serviceName=Get(q,"serviceName"),authority=Get(q,"authority"),multiMode=Get(q,"mode")=="multi"};break;
            case "xhttp":stream["xhttpSettings"]=new {host=header,path=path,mode=Get(q,"mode","auto")};break;
            case "httpupgrade":stream["httpupgradeSettings"]=new {host=header,path=path};break;
            default:throw new FormatException();
        }
        var ep=new Dict{{"address",host},{"port",port}};object settings;
        if(proto=="vless"||proto=="vmess"){
            var user=new Dict{{"id",key}};
            if(proto=="vless"){user["encryption"]=Get(q,"encryption","none");user["flow"]=Get(q,"flow");}
            else user["security"]=Get(q,"scy","auto");
            ep["users"]=new[]{user};settings=new {vnext=new[]{ep}};
        }else if(proto=="trojan"||proto=="shadowsocks"){
            ep["password"]=key;if(proto=="shadowsocks")ep["method"]=Get(q,"method");
            settings=new {servers=new[]{ep}};
        }else throw new FormatException();
        name=Clean(name);
        return new Profile{Name=name==""?host:name,Host=host,Protocol=proto,Endpoint=host+" · "+port,Transport=net.ToUpperInvariant(),Protection=sec=="none"?"":" · "+sec.ToUpperInvariant(),Outbound=new Dict{{"protocol",proto},{"settings",settings},{"streamSettings",stream}}};
    }
}
}
