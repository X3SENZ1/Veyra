using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Rgb=System.Windows.Media.Color;

namespace Pulse {
struct Look {
    public int Theme,Shape,Rate;
    public bool Passive;
    public string Hex;
    public static Look Default {get{return new Look{Rate=1};}}
    public string Token {get{return "look="+Theme+"."+(Hex??"auto")+"."+Shape+"."+Rate+(Passive?" passive":"");}}
    public static bool Valid(string s){
        return s!=null&&s.Length==6&&s.All(Uri.IsHexDigit);
    }
    public static Look Read(string[] values){
        string item=values.FirstOrDefault(x=>x.StartsWith("look=",StringComparison.Ordinal));
        if(item==null)return Default;
        string[] fields=item.Substring(5).Split('.');
        int theme,shape,rate;
        if(fields.Length!=4||!int.TryParse(fields[0],out theme)||!int.TryParse(fields[2],out shape)||
           !int.TryParse(fields[3],out rate)||theme<0||theme>3||shape<0||shape>3||rate<0||rate>2)return Default;
        return new Look{Theme=theme,Shape=shape,Rate=rate,Passive=values.Contains("passive"),Hex=Valid(fields[1])?fields[1].ToUpperInvariant():null};
    }
}
partial class Panel {
    Look savedLook=Look.Default,look=Look.Default;
    bool fillingHex,invalidHex,feedbackError;
    static readonly string[] colors={"Base","Panel","Side","Hover","Selected","Ink","Muted","Line","Edge","Accent","Art","Warning"};
    static readonly string[][] palettes={
        "0D0D0F 121315 191B1E 232529 2B2F33 D8EAFF ABB7C5 41464C 68737D FF6331 356DFF FFB8AA".Split(' '),
        "F5F7FB FFFFFF EBEFF7 E3EAF6 D9E5FA 172232 485A74 CAD3E1 798AA5 174DA1 285EE2 AA3327".Split(' '),
        "08141F 0D2334 0A1D2D 133349 164058 E1F7FF A2C0D4 28485E 587B95 53E7C8 37BCD8 FFB9A8".Split(' '),
        "171222 231C33 1F182E 342646 403058 F6EDFF C0ADDB 4B3A66 806D9F D5AAFF AF72FF FFB4B5".Split(' ')
    };
    static readonly string[] tints={null,"568BFF","29D5AA","A67AFF","FF639F","FF783E","F3BE4B"};
    TextBox Hex{get{return Find<TextBox>("HexInput");}}
    Brush Paint(string name){return (Brush)W.Resources[name];}
    static Rgb ParseHex(string s){
        int n=int.Parse(s,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
        return Rgb.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n);
    }
    static double Linear(double n){
        n/=255;return n<.04045?n/12.92:Math.Pow((n+.055)/1.055,2.4);
    }
    static double Luma(Rgb c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    static Rgb Contrast(Rgb c,Rgb background,double minimum){
        double bg=Luma(background)+.05;
        for(int i=0;i<32;i++){
            double fg=Luma(c)+.05;
            if(Math.Max(fg/bg,bg/fg)>=minimum)return c;
            int towards=bg>.3?0:255;
            c=Rgb.FromRgb((byte)((9*c.R+towards)/10),(byte)((9*c.G+towards)/10),(byte)((9*c.B+towards)/10));
        }
        return c;
    }
    void Put(string name,Rgb color){
        var b=new SolidColorBrush(color);b.Freeze();W.Resources[name]=b;
    }
    void SetupLook(){
        for(int i=0;i<4;i++){
            int index=i;
            Btn("Theme"+i).Click+=(s,e)=>{look.Theme=index;ApplyLook(true);};
            Btn("Shape"+i).Click+=(s,e)=>{look.Shape=index;ApplyLook(false);};
        }
        for(int i=0;i<tints.Length;i++){
            int index=i;
            Btn("Tint"+i).Click+=(s,e)=>{look.Hex=tints[index];ApplyLook(true);};
        }
        for(int i=0;i<3;i++){
            int index=i;
            Btn("Rate"+i).Click+=(s,e)=>{look.Rate=index;ApplyLook(false);};
        }
        Btn("ResetLook").Click+=(s,e)=>{look=Look.Default;ApplyLook(true);};
        Hex.GotKeyboardFocus+=(s,e)=>Hex.SelectAll();
        Hex.TextChanged+=(s,e)=>{
            if(fillingHex||!editing)return;
            string value=Hex.Text.Trim();
            if(value.StartsWith("#"))value=value.Substring(1);
            invalidHex=!Look.Valid(value);
            Find<Border>("HexFrame").BorderBrush=Paint(invalidHex?"Warning":"Line");
            Text("SaveError").Text=invalidHex?"Нужно 6 символов HEX, например #32CBAC.":"";
            if(invalidHex)return;
            look.Hex=value.ToUpperInvariant();
            ApplyLook(false);
        };
        ApplyLook(true);
    }
    void Highlight(string key,bool selected){
        var b=Btn(key);
        b.BorderBrush=Paint(selected?"Accent":"Line");
        b.Background=selected?Paint("Selected"):Brushes.Transparent;
        b.Foreground=Paint(selected?"Accent":"Ink");
    }
    void ApplyLook(bool syncHex){
        string[] p=palettes[look.Theme];
        bool light=look.Theme==1;
        Rgb bg=ParseHex(p[0]),pick=ParseHex(look.Hex??p[9]);
        Rgb accent=Contrast(pick,ParseHex(p[4]),4.5);
        Rgb art=Contrast(ParseHex(look.Hex??p[10]),bg,3.0);
        for(int i=0;i<colors.Length;i++)Put(colors[i],ParseHex(p[i]));
        Put("Accent",accent);Put("Art",art);
        Put("Veil",light?Rgb.FromArgb(106,14,26,44):Rgb.FromArgb(182,0,0,0));
        if(syncHex){
            fillingHex=true;Hex.Text="#"+(look.Hex??p[9]);fillingHex=false;
            if(invalidHex)Text("SaveError").Text="";
            invalidHex=false;
        }
        Find<Border>("HexFrame").BorderBrush=Paint(invalidHex?"Warning":"Line");
        Find<Ellipse>("HexDot").Fill=new SolidColorBrush(pick);
        Find<System.Windows.Shapes.Path>("DefaultArt").Fill=new SolidColorBrush(ParseHex(p[10]));
        Find<System.Windows.Shapes.Path>("DefaultTint").Fill=new SolidColorBrush(ParseHex(p[9]));
        for(int i=0;i<4;i++){
            Highlight("Theme"+i,i==look.Theme);
            Highlight("Shape"+i,i==look.Shape);
        }
        for(int i=0;i<tints.Length;i++)Highlight("Tint"+i,tints[i]==look.Hex);
        for(int i=0;i<3;i++)Highlight("Rate"+i,i==look.Rate);
        Text("Feedback").Foreground=Paint(feedbackError?"Warning":"Muted");
        Find<Image>("Cloud").Visibility=ShowIf(look.Shape!=3);
        Find<Image>("SampleCloud").Visibility=ShowIf(look.Shape!=3);
        Find<TextBlock>("PlainSample").Visibility=ShowIf(look.Shape==3);
        cloud.Configure(bg,art,look.Shape,look.Rate);
        UpdateLookMotion();
        if(editing)DrawSettings();
    }
    void UpdateLookMotion(){
        bool enabled=editing?editMotion:motion;
        for(int i=0;i<3;i++)Btn("Rate"+i).IsEnabled=enabled&&look.Shape!=3;
        Text("SampleLabel").Text=look.Shape!=3&&!enabled?"Анимации выключены":"ПРЕДПРОСМОТР";
        Animate();
    }
}
}
