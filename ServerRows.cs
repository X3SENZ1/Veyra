using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pulse {
partial class Profile:INotifyPropertyChanged {
    public string Transport {get;set;}
    public string Protection {get;set;}
    public string Format {get;set;}
    public string Details {get{return TypeName+" · "+Transport+(String.IsNullOrEmpty(Protection)?"":Protection)+(Format??"");}}
    public string Endpoint {get;set;}
    public string DisplayName {get{
        string clean=Flags.Emoji.Replace(Name,"").Trim();
        return clean.Length==0?Name:clean;
    }}
    public ImageSource Flag {get{return Flags.For(Name);}}
    public string Delay {get;private set;}
    public string Signal {get;private set;}
    public event PropertyChangedEventHandler PropertyChanged;
    public void Indicate(string text,string color){
        Delay=text;Signal=color;
        if(PropertyChanged!=null){
            PropertyChanged(this,new PropertyChangedEventArgs("Delay"));
            PropertyChanged(this,new PropertyChangedEventArgs("Signal"));
        }
    }
    public long? Milliseconds {get;private set;}
    public string LatencyHint {get;private set;}
    public bool Responded {get;private set;}
    public void RestoreLatency(){
        if(Milliseconds.HasValue)ShowLatency(Milliseconds.Value);
        else Indicate(LatencyHint==null?"Проверить":Responded?"Мало данных":"Нет ответа","#8593A6");
    }
    public void SetLatency(RouteCheck.Result result){
        var value=Milliseconds=result==null?null:result.Median;
        Responded=result!=null&&result.First>0;
        LatencyHint=(!Responded?"Нет первого ответа":
            "Первый ответ — "+result.First+" мс\n"+
            (result.Samples.Length==0?"Нет повторных ответов":"Замеры — "+String.Join(" · ",result.Samples)+" мс")+
            (value.HasValue?"\nМедиана — "+value.Value+" мс   ·   Разброс — "+(result.Samples.Max()-result.Samples.Min())+" мс":"\nНедостаточно замеров"))+
            "\nЧерез профиль до www.gstatic.com. Нажми для повтора.";
        if(PropertyChanged!=null)PropertyChanged(this,new PropertyChangedEventArgs("LatencyHint"));
        if(!value.HasValue){Indicate(Responded?"Мало данных":"Нет ответа","#AB8890");return;}
        ShowLatency(value.Value);
    }
    void ShowLatency(long ms){
        Indicate(ms+" мс",ms<100?"#40C97A":ms<200?"#EDB23B":"#ED7366");
    }
}
partial class Panel {
    int pingGeneration,checkedCount;
    bool checking;
    CancellationTokenSource checks;
    void ShowCount(){
        if(shown==null||shown.Items.Count==0){Text("Total").Text="";return;}
        Text("Total").Text="Показано "+List.Items.Count+" из "+shown.Items.Count+
            (checking?"    ·    Проверка маршрутов   "+checkedCount+" / "+shown.Items.Count:shown.Items.Any(p=>p.Milliseconds.HasValue)?"    ·    Задержка ↑":"");
    }
    void StopChecks(){
        pingGeneration++;checking=false;
        if(checks!=null){checks.Cancel();checks=null; if(shown!=null)foreach(var p in shown.Items)if(p.Delay=="…")p.RestoreLatency();}
    }
    void StartChecks(){
        if(loading||checking||shown==null||shown.Items.Count==0)return;
        RunChecks(shown.Items.ToArray(),true);
    }
    async void RunChecks(Profile[] items,bool all){
        checking=true;checkedCount=0;
        int generation=++pingGeneration;
        var source=checks=new CancellationTokenSource();
        foreach(var p in items)p.Indicate("…","#679DE4");
        EnableActions();if(all)ShowCount();
        Action<Profile,RouteCheck.Result> report=(p,ms)=>{
            W.Dispatcher.Invoke(()=>{
                if(generation!=pingGeneration)return;
                p.SetLatency(ms);checkedCount++;
                if(all)ShowCount();
            });
        };
        try{
#if TEST
            if(mockPing!=null){
                for(int i=0;i<items.Length;i+=8){
                    source.Token.ThrowIfCancellationRequested();
                    await Task.WhenAll(items.Skip(i).Take(8).Select(async p=>{var ms=await mockPing(p.Host);report(p,ms.HasValue?new RouteCheck.Result(250,ms.Value,ms.Value,ms.Value):null);}));
                }
            }else
#endif
            await Task.Run(()=>RouteCheck.Run(items,source.Token,report));
        }catch(OperationCanceledException){}
        catch(Exception){
            if(generation==pingGeneration)Feedback("Не удалось запустить проверку маршрутов Xray.",true);
        }finally{
            source.Dispose();
            if(generation==pingGeneration){
                checks=null;checking=false;
                foreach(var p in items)if(p.Delay=="…")p.SetLatency(null);
                Filter(List.SelectedItem as Profile,true);
            }
        }
    }
#if TEST
    internal static int CheckLatency(List<Profile> items){
        var values=new List<long>();
        RouteCheck.Run(items.ToArray(),System.Threading.CancellationToken.None,(p,ms)=>{
            p.SetLatency(ms);lock(values)if(p.Milliseconds.HasValue)values.Add(p.Milliseconds.Value);
        }).GetAwaiter().GetResult();
        foreach(var g in items.GroupBy(p=>p.Protection))Console.WriteLine("OK {0}={1}/{2}",g.Key,g.Count(p=>p.Milliseconds.HasValue),g.Count());
        var first=items.Count(p=>p.Responded);
        Console.WriteLine("Initial response={0}",first);
        values.Sort();
        Console.WriteLine("Replies={0} missing={1} unique={2}",values.Count,items.Count-values.Count,values.Distinct().Count());
        if(values.Count>0)Console.WriteLine("Min={0} median={1} max={2}",values.First(),values[values.Count/2],values.Last());
        return values.Count>0?0:1;
    }
    Func<string,Task<long?>> mockPing;
    async Task TestPingOrder(){
        ClickTest("Home");
        var original=profiles.Items.ToArray();
        for(int i=0;i<original.Length;i++)original[i].Host=(i%61).ToString();
        int calls=0,active=0,peak=0;
        mockPing=async host=>{
            calls++;active++;peak=Math.Max(peak,active);
            await Task.Delay(23);active--;
            int id=int.Parse(host);
            return id==1?(long?)null:100-id;
        };
        ClickTest("Locations");
        if(checking||calls!=0)throw new Exception("Unexpected automatic ping");
        ClickTest("CheckAll");
        if(!checking)throw new Exception("Manual ping not started");
        Search.Text="Сервер 2";
        List.SelectedItem=original[21];
        for(int i=0;i<100&&checking;i++)await Task.Delay(20);
        if(checking||calls!=62||peak>8||checkedCount!=62||List.SelectedItem!=original[21]||
            List.Items.Count!=11||List.Items[0]!=original[28]||List.Items[10]!=original[1])
            throw new Exception("Filtered ping ordering");
        Search.Text="";
        if(List.Items[0]!=original[60]||List.Items[61]!=original[1]||List.Items[59]!=original[0]||
            List.Items[60]!=original[61]||!profiles.Items.SequenceEqual(original)||List.SelectedItem!=original[21])
            throw new Exception("Stable ping order or selection");
        ClickTest("Home");ClickTest("Locations");
        if(checking||calls!=62||List.Items[0]!=original[60]||original[60].Milliseconds!=40)throw new Exception("Ping cache lost");
        ClickTest("CheckAll");
        int launched=calls;
        ClickTest("Home");await Task.Delay(120);
        if(checking||calls!=launched||active!=0)throw new Exception("Ping queue still active");
        mockPing=null;
        if(original[60].LatencyHint==null||!original[60].LatencyHint.Contains("Медиана — 40 мс"))throw new Exception("Latency tooltip");
        Console.WriteLine("OK manual ping, 62 profiles, duplicate hosts, ties, timeout last, search, selection, reopen and stop");
    }
#endif
    void Recheck(Profile item){
        if(!loading&&!checking)RunChecks(new[]{item},false);
    }
    void RowAction(object sender,RoutedEventArgs e){
        var b=e.OriginalSource as Button;
        var item=b==null?null:b.DataContext as Profile;
        if(item==null)return;
        if((string)b.Tag=="delay")Recheck(item);
        if((string)b.Tag=="details"){
            var popup=(System.Windows.Controls.Primitives.Popup)b.Template.FindName("details",b);
            popup.IsOpen=true;
        }
    }
}
static class Flags {
    internal static readonly Regex Emoji=new Regex(@"(?:\uD83C[\uDDE6-\uDDFF]){2}");
    static readonly Dictionary<string,ImageSource> cache=new Dictionary<string,ImageSource>();
    static readonly string[] codes={
        "FI финлянд finland helsinki хельсинки","BY беларус belarus минск minsk","FR франц france paris париж",
        "NL нидерланд голланд netherlands holland amsterdam амстердам","DE герман germany frankfurt berlin берлин франкфурт",
        "PL польша poland warsaw варшав","RU россия russia москва moscow","UA украин ukraine","EE эстони estonia",
        "LT литв lithuania","LV латви latvia","AT австри austria vienna вена","BE бельги belgium","IT итали italy milan милан",
        "ES испани spain madrid мадрид","SE швеци sweden stockholm стокгольм","DK дани denmark","NO норвеги norway",
        "CH швейцар switzerland zurich цюрих","CZ чехи czech prague прага","RO румыни romania","BG болгари bulgaria",
        "HU венгри hungary","IE ирланди ireland","AM армени armenia","LU люксембург luxembourg","JP япони japan tokyo токио",
        "US сша usa америка america states","GB великобрит британ англи london лондон kingdom uk","TR турци turkey türkiye",
        "AE оаэ дубай dubai emirates","ID индонези indonesia","GE грузи georgia","CA канад canada"
    };
    static string Country(string name){
        var m=Emoji.Match(name);
        if(m.Success)return ""+(char)('A'+m.Value[1]-0xDDE6)+(char)('A'+m.Value[3]-0xDDE6);
        var words=Regex.Split(name.ToLowerInvariant(),@"[^\p{L}]+");
        foreach(string word in words)if(word.Length>=2)
            foreach(string entry in codes){
                if(word.Equals(entry.Substring(0,2),StringComparison.OrdinalIgnoreCase))return entry.Substring(0,2);
                foreach(var k in entry.Substring(3).Split(' '))if(k.Length==2?word==k:word.StartsWith(k,StringComparison.Ordinal))return entry.Substring(0,2);
            }
        return "";
    }
    public static ImageSource For(string name){
        string code=Country(name);
        ImageSource result;
        if(cache.TryGetValue(code,out result))return result;
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            Func<string,Brush> ink=c=>(Brush)new BrushConverter().ConvertFromString("#"+c);
            Action<string,double,double,double,double> box=(c,x,y,w,h)=>dc.DrawRectangle(ink(c),null,new Rect(x,y,w,h));
            Action<string,string> path=(c,p)=>dc.DrawGeometry(ink(c),null,Geometry.Parse(p));
            const string white="FFFFFF",red="E12739",blue="17469E",gold="FFCA27",green="139559",black="10131B";
            Action<string,string,string> horizontal=(a,b,c)=>{box(a,0,0,24,16);box(b,0,5.33,24,5.34);box(c,0,10.67,24,5.33);};
            Action<string,string,string> vertical=(a,b,c)=>{box(a,0,0,24,16);box(b,8,0,8,16);box(c,16,0,8,16);};
            Action<string,string> cross=(a,b)=>{box(a,0,0,24,16);box(b,7,0,3.5,16);box(b,0,6.25,24,3.5);};
            Action<string,string> half=(a,b)=>{box(a,0,0,24,16);box(b,0,8,24,8);};
            switch(code){
                case "FI":cross(white,blue);break;
                case "DE":horizontal(black,red,gold);break;
                case "PL":half(white,"E41B48");break;
                case "FR":vertical("153C93",white,red);break;
                case "NL":horizontal("B82237",white,blue);break;
                case "BY":box("CF1736",0,0,24,16);box("008948",0,10.6,24,5.4);box(white,0,0,3,16);for(int i=0;i<8;i++)box(red,(i%2)*1.5,i*2,1.5,1.6);break;
                case "RU":horizontal(white,blue,red);break;
                case "UA":half("0275CB",gold);break;
                case "EE":horizontal("458CD9",black,white);break;
                case "LT":horizontal(gold,green,red);break;
                case "LV":box("9B2038",0,0,24,16);box(white,0,6.4,24,3.2);break;
                case "AT":horizontal(red,white,red);break;
                case "BE":vertical(black,gold,red);break;
                case "IT":vertical(green,white,red);break;
                case "ES":box(red,0,0,24,16);box(gold,0,4,24,8);box("AA4324",6,7,2,3);break;
                case "SE":cross("006AA7",gold);break;
                case "DK":cross(red,white);break;
                case "NO":cross(red,white);box(blue,8,0,1.5,16);box(blue,0,7.25,24,1.5);break;
                case "CH":box(red,0,0,24,16);box(white,10,2,4,12);box(white,6,6,12,4);break;
                case "CZ":half(white,red);path(blue,"M0,0 L12,8 0,16 Z");break;
                case "RO":vertical(blue,gold,red);break;
                case "BG":horizontal(white,green,red);break;
                case "HU":horizontal(red,white,green);break;
                case "IE":vertical(green,white,"FF8832");break;
                case "AM":horizontal(red,blue,"FFA82D");break;
                case "LU":horizontal(red,white,"39BAEE");break;
                case "JP":box(white,0,0,24,16);dc.DrawEllipse(ink(red),null,new Point(12,8),5,5);break;
                case "US":box(white,0,0,24,16);for(int i=0;i<13;i+=2)box(red,0,i*16.0/13,24,16.0/13);box("233C89",0,0,11,8.6);for(int i=0;i<15;i++)box(white,1+2*(i%5),1+2.6*(i/5),1,1);break;
                case "GB":box(blue,0,0,24,16);foreach(string col in new[]{white,red}){
                    var pen=new Pen(ink(col),col==white?3:1.2);
                    dc.PushClip(new RectangleGeometry(new Rect(0,0,24,16)));
                    dc.DrawLine(pen,new Point(0,0),new Point(24,16));dc.DrawLine(pen,new Point(0,16),new Point(24,0));dc.Pop();
                }box(white,9,0,6,16);box(white,0,5,24,6);box(red,10.4,0,3.2,16);box(red,0,6.4,24,3.2);break;
                case "TR":box(red,0,0,24,16);dc.DrawEllipse(Brushes.White,null,new Point(9,8),5,5);dc.DrawEllipse(ink(red),null,new Point(10.5,8),4,4);path(white,"M16,5 L17,7 19,7 17.5,8.5 18,11 16,9.5 14,11 15,8.5 13,7 15,7Z");break;
                case "AE":horizontal(green,white,black);box(red,0,0,6,16);break;
                case "ID":half(red,white);break;
                case "GE":cross(white,red);box(white,7,0,3.5,16);box(red,10,0,4,16);box(red,0,6,24,4);foreach(int i in new[]{5,19})foreach(int j in new[]{3,13}){box(red,i-1.5,j-.5,3,1);box(red,i-.5,j-1.5,1,3);}break;
                case "CA":box(white,0,0,24,16);box(red,0,0,5,16);box(red,19,0,5,16);path(red,"M12,2 L14,7 17,6 16,9 13,11 12,14 11,11 8,9 7,6 10,7Z");break;
                default:
                    var line=new Pen(ink("8FA3BD"),1.4);
                    dc.DrawEllipse(null,line,new Point(12,8),8,8);dc.DrawEllipse(null,line,new Point(12,8),3.5,8);
                    dc.DrawLine(line,new Point(4,8),new Point(20,8));break;
            }
        }
        result=new DrawingImage(group);result.Freeze();cache[code]=result;return result;
    }
}
}
