using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;

namespace Pulse {
partial class Panel {
    bool draggingParticles;
    bool CanPoint {
        get {return Moving&&!editing&&page=="Home"&&!look.Passive&&look.Shape!=3;}
    }
    void WireParticles(){
        var view=Find<Image>("Cloud");
        view.MouseMove+=(s,e)=>{
            if(!CanPoint)return;
            if(e.LeftButton!=MouseButtonState.Pressed)draggingParticles=false;
            Point p=e.GetPosition(view);
            cloud.PointAt(p.X,p.Y,draggingParticles);
        };
        view.MouseLeftButtonDown+=(s,e)=>{
            if(!CanPoint)return;
            var p=e.GetPosition(view);
            draggingParticles=cloud.PressAt(p.X,p.Y);
        };
        W.PreviewMouseLeftButtonUp+=(s,e)=>{
            if(!draggingParticles)return;
            draggingParticles=false;
            if(!CanPoint)return;
            var p=e.GetPosition(view);
            cloud.PointAt(p.X,p.Y,false);
        };
        view.MouseEnter+=(s,e)=>{if(CanPoint&&!W.IsActive)Animate();};
        view.MouseLeave+=(s,e)=>{ReleaseParticles();if(!W.IsActive)Animate();};
        W.Deactivated+=(s,e)=>ReleaseParticles();
    }
    void ReleaseParticles(){
        draggingParticles=false;cloud.Leave();
    }
}

sealed partial class Cloud {
    // All coordinates are local to the same 614 x 322 surface as the renderer.
    const double CX=333,CY=161;
    double mouseX=CX,mouseY=CY,targetX=CX,targetY=CY;
    bool over,pressed,connecting;
    double yaw,pitch,field,pull,charge,clockAt;
    double sinY,sinP,cosY=1,cosP=1,scaleFactor=1,brightness=1;
    struct PulseWave{
        public double X,Y,Progress,Radius,Min2,Max2,Strength,Sign;
    }
    readonly PulseWave[] waves=new PulseWave[3];
    int waveCount;
    bool transform;
    double inverseRadius2,forceFactor,spinFactor,dragX,dragY;
    // Sample the rendered frame so the hit area follows each moving silhouette.
    double Proximity(double px,double py){
        const int reach=42,inner=12;
        if(!(px>=0&&px<Width&&py>=0&&py<Height))return 0;
        int left=Math.Max(0,(int)px-reach),right=Math.Min(Width-1,(int)px+reach);
        int top=Math.Max(0,(int)py-reach),bottom=Math.Min(Height-1,(int)py+reach);
        double nearest=reach*reach;
        for(int iy=top;iy<=bottom;iy++){
            double dy=iy-py;
            if(dy*dy>=nearest)continue;
            int row=iy*Width;
            for(int ix=left;ix<=right;ix++){
                if(energy[row+ix]<24)continue;
                double dx=ix-px,d2=dx*dx+dy*dy;
                if(d2<=inner*inner)return 1;
                if(d2<nearest)nearest=d2;
            }
        }
        double t=(reach-Math.Sqrt(nearest))/(reach-inner);
        return t*t*(3-2*t);
    }
    public bool PressAt(double x,double y){
        double strength=Proximity(x,y);
        if(strength<=0)return false;
        PointAt(x,y,true);
        Ripple(x,y,strength);
        return true;
    }
    public void PointAt(double x,double y,bool drag){
        if(field<.01){mouseX=x;mouseY=y;}
        targetX=x;targetY=y;over=true;pressed=drag;
    }
    public void Leave(){over=pressed=false;}
    public void Connecting(bool active){connecting=active;}
    public void Ripple(double px,double py,double sign){
        if(waveCount==waves.Length){
            Array.Copy(waves,1,waves,0,waves.Length-1);
            waveCount--;
        }
        waves[waveCount++]=new PulseWave{X=px,Y=py,Sign=sign};
    }
    void ResetInteraction(){
        Leave();waveCount=0;charge=field=pull=yaw=pitch=0;
        connecting=transform=false;sinY=sinP=0;scaleFactor=brightness=cosY=cosP=1;
        clockAt=elapsed.Elapsed.TotalSeconds;
    }
    static double Clamp(double x){return x<-1?-1:x>1?1:x;}
    static double Approach(double a,double b,double mix){
        double next=a+(b-a)*mix;
        return Math.Abs(next-b)<.0005?b:next;
    }
    void Tick(){
        double now=elapsed.Elapsed.TotalSeconds;
        Advance(Math.Min(.09,Math.Max(0,now-clockAt)),now);
        clockAt=now;Draw(Time);
    }
    void Advance(double dt,double now){
        double quick=1-Math.Exp(-dt*20),smooth=1-Math.Exp(-dt*8);
        double near=over?Proximity(targetX,targetY):0;
        if(near>0){
            if(field==0){mouseX=targetX;mouseY=targetY;}
            mouseX=Approach(mouseX,targetX,quick);mouseY=Approach(mouseY,targetY,quick);
        }
        double mix=near<field?quick:smooth;
        field=Approach(field,near,mix);
        pull=Approach(pull,pressed?near:0,quick);
        charge=Approach(charge,connecting?1:0,smooth);
        yaw=Approach(yaw,near*Clamp((targetX-CX)/282)*(.34+.36*pull),mix);
        pitch=Approach(pitch,near*Clamp((targetY-CY)/164)*(.22+.28*pull),mix);
        sinY=Math.Sin(yaw);cosY=Math.Cos(yaw);sinP=Math.Sin(pitch);cosP=Math.Cos(pitch);
        if(field>0){
            double radius=102+88*pull;
            inverseRadius2=1/(radius*radius);
            forceFactor=.57-1.28*pull;spinFactor=.23+.6*pull;
            dragX=Clamp((targetX-mouseX)/50)*33*pull;
            dragY=Clamp((targetY-mouseY)/50)*33*pull;
        }
        double beat=charge*(.58+.42*Math.Sin(6*now));
        scaleFactor=1-.13*beat;
        brightness=1+beat*.8;
        int n=0;
        for(int i=0;i<waveCount;i++){
            PulseWave w=waves[i];
            w.Progress+=dt*(.8+.13*rate);
            if(w.Progress>=1)continue;
            w.Radius=550*w.Progress*(1.34-.34*w.Progress);
            double min=Math.Max(0,w.Radius-56),max=w.Radius+56;
            w.Min2=min*min;w.Max2=max*max;w.Strength=1-w.Progress*w.Progress;
            waves[n++]=w;
        }
        waveCount=n;
        transform=field>0||pull>0||yaw!=0||pitch!=0||charge!=0||waveCount!=0;
    }
    void React(ref double sx,ref double sy,ref double light,double depth){
        double xx=sx-CX,yy=sy-CY;
        double z=depth*cosY-xx*sinY;
        sx=CX+scaleFactor*(xx*cosY+depth*sinY);
        sy=CY+scaleFactor*(yy*cosP+z*sinP);
        light*=brightness;
        if(field>0){
            double dx=sx-mouseX,dy=sy-mouseY;
            double f=1-(dx*dx+dy*dy)*inverseRadius2;
            if(f>0){
                f*=f*field;
                sx+=(dx*forceFactor-dy*spinFactor+dragX)*f;
                sy+=(dy*forceFactor+dx*spinFactor+dragY)*f;
                light*=1+f*(2.5+pull);
            }
        }
        for(int i=0;i<waveCount;i++){
            double dx=sx-waves[i].X,dy=sy-waves[i].Y,d2=dx*dx+dy*dy;
            if(d2<waves[i].Min2||d2>waves[i].Max2)continue;
            var w=waves[i];
            double d=Math.Sqrt(d2),p=(d-w.Radius)/56;
            double edge=1-p*p;
            double k=w.Strength*edge*edge;
            double shift=k*(18+22*p)*w.Sign/(d+2);
            sx+=dx*shift;sy+=dy*shift;light*=1+2.7*k;
        }
    }
#if TEST
    public bool Clicked{get{return waveCount>0;}}
    public Point VisiblePoint(){
        for(int p=150*Width+360;p<energy.Length;p++)
            if(energy[p]>=80)return new Point(p%Width,p/Width);
        throw new Exception("No visible particles");
    }
    int Delta(int[] original){
        int n=0;
        for(int i=0;i<pixels.Length;i++)if(pixels[i]!=original[i])n++;
        return n;
    }
    public void TestReactions(){
        var ocean=System.Windows.Media.Color.FromRgb(8,20,31);
        var cyan=System.Windows.Media.Color.FromRgb(55,188,216);
        for(int mode=0;mode<3;mode++)for(int speed=0;speed<3;speed++){
            Configure(ocean,cyan,mode,speed);Draw(0);
            int[] reference=(int[])pixels.Clone();
            foreach(var far in new[]{new Point(-200,140),new Point(9,8),new Point(15,295)}){
                PointAt(far.X,far.Y,false);Advance(.2,.2);Draw(0);
                if(Delta(reference)!=0||PressAt(far.X,far.Y))throw new Exception("Distant response "+mode);
            }
            var pt=VisiblePoint();
            PointAt(pt.X,pt.Y,false);Advance(.12,.12);Draw(0);
            int hover=Delta(reference);var prior=(int[])pixels.Clone();
            PointAt(pt.X+5,pt.Y+3,true);Advance(.16,.28);Draw(0);
            int drag=Delta(prior);
            PointAt(8,8,true);
            for(int j=0;j<16;j++){Advance(.032,.28+.032*j);Draw(0);}
            if(Delta(reference)!=0)throw new Exception("Far drag did not fade");
            Leave();Advance(2,2.28);Draw(0);
            if(Delta(reference)!=0)throw new Exception("Mouse return");
            if(!PressAt(pt.X,pt.Y))throw new Exception("Near click ignored");
            Leave();Advance(.16,2.44);Draw(0);
            int click=Delta(reference);
            if(hover<2500||drag<2500||click<1000)throw new Exception("No interaction "+mode+"/"+speed+" "+hover+" "+drag+" "+click);
            for(int i=0;i<30;i++)Ripple(320+i,125,-1);
            Advance(.18,2.62);Draw(0);
            if(waveCount!=3||Delta(reference)<1000)throw new Exception("Pulse limit");
            Advance(2,4.62);Draw(0);if(Delta(reference)!=0)throw new Exception("Pulse return");
            Connecting(true);Advance(.3,4.92);Draw(0);
            if(Delta(reference)<2000)throw new Exception("Connection response");
        }
        Console.WriteLine("OK proximity, hover, drag, click, return, simultaneous waves, VPN feedback: all 9 shape/speed pairs");
    }
#endif
}
}
