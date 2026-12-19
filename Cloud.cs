using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Pulse {
// A parametrically deformed torus. Two sets of filaments share the same centreline.
sealed partial class Cloud {
    const int Width=614, Height=322, Rings=294, Strands=76;
    const double Tau=2*Math.PI;
    readonly WriteableBitmap frame=new WriteableBitmap(Width,Height,96,96,PixelFormats.Bgr32,null);
    readonly int[] pixels=new int[Width*Height], colors=new int[1024];
    readonly double[] vx=new double[Strands],vy=new double[Strands],vc=new double[Strands],vs=new double[Strands],radius=new double[Strands];
    readonly double[] x=new double[Rings],y=new double[Rings],a=new double[Rings];
    readonly double[] noise=new double[Rings*Strands];
    readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(75)};
    bool rendering;
    FrameTimer frames;
    // A one-shot timer belongs to this window. Do not change the system timer resolution.
    sealed class FrameTimer:WaitHandle {
        [DllImport("kernel32.dll",EntryPoint="CreateWaitableTimerExW")]
        static extern SafeWaitHandle Create(IntPtr attr,IntPtr name,uint flags,uint access);
        [DllImport("kernel32.dll",EntryPoint="SetWaitableTimer")]
        static extern bool Arm(SafeWaitHandle timer,ref long due,int period,IntPtr callback,IntPtr arg,bool resume);
        readonly Dispatcher dispatcher;
        readonly Action draw;
        RegisteredWaitHandle registration;
        public FrameTimer(Dispatcher ui,Action draw){
            dispatcher=ui;this.draw=draw;
            const uint highResolution=2,synchronize=0x100000,modifyState=2;
            SafeWaitHandle=Create(IntPtr.Zero,IntPtr.Zero,highResolution,synchronize|modifyState);
            if(!SafeWaitHandle.IsInvalid)
                registration=ThreadPool.RegisterWaitForSingleObject(this,Wake,null,Timeout.Infinite,false);
        }
        void Wake(object state,bool timeout){
            if(!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(DispatcherPriority.Render,draw);
        }
        public bool Schedule(long ticks){
            long due=-Math.Max(1L,ticks);
            return registration!=null&&Arm(SafeWaitHandle,ref due,0,IntPtr.Zero,IntPtr.Zero,false);
        }
        protected override void Dispose(bool disposing){
            if(disposing&&registration!=null){registration.Unregister(null);registration=null;}
            base.Dispose(disposing);
        }
    }
    long deadline;
    readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
    int shape;
    double phase,rate=1.35;
    double Time {get{return phase+elapsed.Elapsed.TotalSeconds*rate;}}
    static int Channel(byte bg,byte ink,double a){
        return (int)(bg+(ink-bg)*a);
    }
    public void Configure(Color bg,Color ink,int form,int speed){
        phase=Time;elapsed.Reset();deadline=0;if(rendering||timer.IsEnabled)elapsed.Start();
        rate=speed==0?.62:speed==1?1.35:2.45;
        shape=form;ResetInteraction();
        for(int i=0;i<colors.Length;i++){
            double alpha=Math.Min(1,i/222.0);
            int r=Channel(bg.R,ink.R,alpha),g=Channel(bg.G,ink.G,alpha),b=Channel(bg.B,ink.B,alpha);
            if(i>222&&bg.R<150){
                double glow=Math.Min(.68,(i-222)/1050.0);
                r=Channel((byte)r,230,glow);g=Channel((byte)g,246,glow);b=Channel((byte)b,255,glow);
            }
            colors[i]=r<<16|g<<8|b;
        }
        Draw(Time);
    }
    public Cloud(Image image){
        var rng=new Random(1159);
        for(int i=0;i<Rings;i++){
            a[i]=Tau*i/Rings;x[i]=Math.Cos(a[i]);y[i]=Math.Sin(a[i]);
        }
        for(int j=0;j<Strands;j++){
            double v=Tau*j/Strands;
            vx[j]=Math.Cos(v);vy[j]=Math.Sin(v);vc[j]=Math.Cos(3*v);vs[j]=Math.Sin(3*v);
            radius[j]=j%4==0?.58+rng.NextDouble()*.69:1;
        }
        for(int k=0;k<noise.Length;k++)noise[k]=rng.NextDouble()-.5;
        image.Source=frame;
        timer.Tick+=(s,e)=>Tick();
    }
    public void Play(bool active,bool focused){
        bool useFrames=active&&focused;
        if(rendering!=useFrames){
            rendering=useFrames;
            if(rendering){
                FrameTimer source=null;
                source=new FrameTimer(frame.Dispatcher,()=>{if(frames==source)NextFrame();});
                frames=source;deadline=0;
                if(!frames.Schedule(1))Fallback();
            }else if(frames!=null){frames.Dispose();frames=null;}
            else CompositionTarget.Rendering-=OnRendering;
        }
        timer.IsEnabled=active&&!focused;
        if(!active){elapsed.Stop();ResetInteraction();return;}
        if(!elapsed.IsRunning){clockAt=elapsed.Elapsed.TotalSeconds;elapsed.Start();}
    }
    void Fallback(){
        frames.Dispose();frames=null;
        CompositionTarget.Rendering+=OnRendering;
    }
    void OnRendering(object sender,EventArgs args){
        if(elapsed.Elapsed.TotalSeconds-clockAt>=.010)Tick();
    }
    void NextFrame(){
        // Use absolute deadlines, without queuing catch-up frames when the UI is busy.
        const long step=TimeSpan.TicksPerSecond/82;
        long now=elapsed.Elapsed.Ticks;
        if(deadline==0||now-deadline>=step)deadline=now;
        deadline+=step;
        Tick();
        if(frames!=null&&!frames.Schedule(deadline-elapsed.Elapsed.Ticks))Fallback();
    }
    readonly int[] energy=new int[Width*Height];
    void Dot(double sx,double sy,double light,double depth){
        if(transform)React(ref sx,ref sy,ref light,depth);
        int ix=(int)sx,iy=(int)sy;
        if(ix<1||iy<1||ix>=Width-1||iy>=Height-1)return;
        if(sx<=44)return;
        if(sy<32)light*=sy/32;
        else if(sy>Height-32)light*=(Height-sy)/32;
        if(sx<86)light*=(sx-44)/42;
        int p=iy*Width+ix;
        double fx=sx-ix,fy=sy-iy;
        double left=light*(1-fx),right=light*fx;
        energy[p]+=(int)(left*(1-fy));
        energy[p+1]+=(int)(right*(1-fy));
        energy[p+Width]+=(int)(left*fy);
        energy[p+Width+1]+=(int)(right*fy);
    }
    void Wave(double t){
        for(int i=0;i<Rings;i++){
            double u=(double)i/Rings,axis=49+u*578;
            double first=54*Math.Sin(7.5*u+t*.63),second=51*Math.Cos(u*8.3-t*.49);
            double sweep=32*Math.Sin(10*u-t*.53);
            double bend=31*Math.Cos(4*u-.42*t);
            double fade=Math.Min(1,u*7);
            for(int j=0;j<Strands;j++){
                double z=(double)j/(Strands-1);
                double n=noise[i*Strands+j];
                double px=axis+bend*vx[j]+n;
                double py=150+(z-.5)*122+first*vx[j]+second*vy[j]+sweep+n*2.7;
                Dot(px,py,(105+68*z+n*96)*fade,(z-.5)*140);
            }
        }
    }
    readonly double[] rotatedX=new double[Rings],rotatedZ=new double[Rings],bulge=new double[Rings];
    void Sphere(double t){
        double rot=t*.24,s=Math.Sin(rot),c=Math.Cos(rot);
        for(int i=0;i<Rings;i++){
            double xx=rotatedX[i]=x[i]*c-y[i]*s,zz=rotatedZ[i]=x[i]*s+y[i]*c;
            bulge[i]=8*(xx*xx-zz*zz);
        }
        for(int j=0;j<Strands;j++){
            double lat=Math.PI*((j+.5)/Strands-.5);
            double height=Math.Sin(lat),width=Math.Cos(lat);
            double twist=Math.Sin(4*lat+t*.45)*.34,ct=Math.Cos(twist),st=Math.Sin(twist);
            for(int i=0;i<Rings;i++){
                double n=noise[i*Strands+j];
                double xx=rotatedX[i],zz=rotatedZ[i];
                double r=139+bulge[i]*width+3*n;
                double px=width*(xx*ct-zz*st),depth=width*(xx*st+zz*ct);
                double py=height*.973+depth*.23;
                double scale=r*(1+depth*.09);
                Dot(333+scale*(px*.92+py*.39),161+scale*(py*.92-px*.39),
                    (120+70*depth+n*96)*(.36+.67*width),r*(depth*.973-height*.23));
            }
        }
    }
    void Draw(double t){
        Array.Clear(energy,0,energy.Length);
        if(shape==0)Ring(t);
        else if(shape==1)Wave(t);
        else if(shape==2)Sphere(t);
        for(int p=0;p<pixels.Length;p++)pixels[p]=colors[Math.Min(1023,energy[p])];
        frame.WritePixels(new Int32Rect(0,0,Width,Height),pixels,Width*4,0);
    }
    readonly double[] strandW=new double[Strands],strandH=new double[Strands];
    void Ring(double t){
        double turn=.29*t;
        double cos=Math.Cos(turn),sin=Math.Sin(turn);
        double tilt=.26+.05*Math.Sin(t*.31);
        for(int j=0;j<Strands;j++){
            strandW[j]=vx[j]*cos-vy[j]*sin;
            strandH[j]=vx[j]*sin+vy[j]*cos;
        }
        for(int i=0;i<Rings;i++){
            double u=a[i];
            double rad=183+16*Math.Sin(3*u+t*.36)+12*Math.Cos(u*2-t*.19);
            double bend=32*Math.Sin(2*u-.42+t*.36)+14*Math.Cos(3*u+t*.23);
            double twist=2*u+.73*Math.Sin(3*u+t*.31)+.87+t*.24;
            double sc=Math.Cos(twist),ss=Math.Sin(twist);
            double size=54+14*Math.Cos(3*u+t*.36);
            double dx=x[i],dy=y[i];
            for(int j=0;j<Strands;j++){
                double n=noise[i*Strands+j];
                double w=strandW[j],h=strandH[j];
                double offset=radius[j]*(1+.31*(vs[j]*sc+vc[j]*ss));
                double r=rad+size*w*offset;
                double z=bend+size*h*offset;
                double jitter=(j%4==0?13:1.55)*n;
                double depth=(dy*r*.89-z*.43);
                double scale=1+depth*.00039;
                double xx=dx*r*scale;
                double yy=(dy*r*.47+z*.87)*scale;
                double sx=338+xx*1.04+yy*tilt+jitter;
                double sy=157+(yy-xx*tilt)*.86+jitter*.7;
                double light=(147+.27*depth+98*n)*(j%4==0?.55:1);
                if(j%17==0)light*=1.75;
                Dot(sx,sy,light,depth*.7);
            }
        }
    }
#if TEST
    public void TestFrames(){
        var first=(int[])pixels.Clone();
        foreach(double t in new[]{.05,1.3,5.7,14,25}){
            Draw(t);int diff=0;
            for(int i=0;i<first.Length;i++)if(first[i]!=pixels[i])diff++;
            if(diff<5000)throw new Exception("Static cloud");
        }
        Draw(0);
        Console.WriteLine("OK animated particles, 5 frames");
    }
#endif
}
}
