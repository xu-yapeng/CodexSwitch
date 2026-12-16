using System.Windows;
using System.Windows.Media;
using static System.Math;
namespace CodexSwitch;

internal sealed partial class Playfield
{
    internal readonly Doraemon3D Character=new();
    static Brush ShadowBrush()
    {
        var brush=new RadialGradientBrush();
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(142,18,34,57),0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,18,34,57),1));
        brush.Freeze();return brush;
    }
    static readonly Brush ContactShadow=ShadowBrush();
    internal void DrawPortrait(DrawingContext d,double x)
    {
        d.PushTransform(new TranslateTransform(0,4));
        Doraemon(d,x);d.Pop();
    }
    void Doraemon(DrawingContext d,double x)
    {
        var pose=Model.Pose;
        var frame=Character.Render(Model);
        var lift=pose.Flight;
        double shadow=pose.Shadow*(1-pose.Swim);
        d.PushOpacity(shadow);
        d.DrawEllipse(ContactShadow,null,new Point(x,34.28),11*shadow,2.05*shadow);
        d.Pop();
        double scale=1-.30*lift;
        double top=34.35*(1-scale)-8.3*lift;
        if(lift>.01)
        {
            Icon(d,"1F680",x,30.5,24*lift,-132);
            Spark(d,x+11,31,3*lift,"#FFDA37");
        }
        d.DrawImage(frame,new Rect(x-18*scale,top,36*scale,38*scale));
        double sign=x>W-23?-1:1;
        d.PushTransform(new TranslateTransform(x,34.35));
        d.PushTransform(new ScaleTransform(sign,1));
        if(pose.Concern>.01)
        {
            d.PushOpacity(pose.Concern);
            Stroke(d,Ink,1.5,9,-7,14,-17);
            RectFill(d,"#FFD34C",9.8,-21.6,9.2,9.4,2,P(Ink,.86));
            Stroke(d,Ink,1.6,14.4,-19.7,14.4,-16.9);Oval(d,Ink,14.4,-14.6,.87,.87);
            Oval(d,"#8AD9FE",7.9,-19.2+Sin(A*4),.8,1.3,P(White,.43));
            d.Pop();
        }
        if(pose.Check>.01)
        {
            d.PushOpacity(pose.Check);
            double cx=11.2+1.1*Sin(A*7);
            Stroke(d,Ink,2.7,9,-12,cx,-15);
            Oval(d,"#AAC3F4FF",cx,-17,4.5,4.5,P(Ink,1.5));
            Stroke(d,White,1.4,cx-2,-17.6,cx,-19.6);
            d.Pop();
        }
        if(M==Move.Pocket&&A>.68)
        {
            double k=Smooth((A-.68)/.68),size=14.5*k*(1-Smooth((A-2.15)/.4));
            if(size>.1)
            {
                var px=1+k*15;var py=-8-k*10-(Model.Toy==1?Smooth((A-1.5)/.9)*6:Sin(A*8));
                if(Model.Toy==1)Stroke(d,Ink,.65,9,-13,px,py+3);
                Icon(d,Model.Toy switch{0=>"2B50",1=>"1F388",_=>"1F680"},px,py,size,Sin(A*10)*9);
            }
        }
        d.Pop();d.Pop();
    }
    static readonly string[] fiesta=["#FF7165","#FFE05B","#5AFFF6","#FFFFFF","#9576FF"];
    void Effects(DrawingContext d,double x)
    {
        var dust=T-Model.DustAt;
        if(dust<.32)
            for(int i=0;i<5;i++)Oval(d,"#CEFFF3DC",Model.DustX+(i-2)*dust*12,F-dust*(9+i),1.35*(1-dust/.32),.85);
        if(M is Move.Wave or Move.Pocket or Move.Jump)
        {
            for(int i=0;i<7;i++)
            {
                double t=(A*1.35+i*.23)%1;
                var px=x+(i%2==0?1:-1)*(12+t*9);
                var py=21-12*t+Sin(i*4)*6;
                Spark(d,px,py,Sin(PI*t)*3.15,fiesta[i%5]);
            }
        }
        if(M==Move.Cheer)
        {
            for(int i=0;i<25;i++)
            {
                double k=(A*.68+i*.11)%1,px=(x+W+i*17+Sin(A*6+i)*3)%W;
                Stroke(d,fiesta[i%5],1.45,px,k*34,px+1.4*Sin(A*11+i),k*34+2);
            }
        }
        if(M==Move.Pet)
        for(int i=0;i<3;i++)
        {
            double k=(A+i*.42)%1;
            double scale=.4+Sin(k*PI)*.5;
            d.PushTransform(new TranslateTransform(x+(i-1)*14,15-12*k));
            d.PushTransform(new ScaleTransform(scale,scale));
            Shape(d,"#FF586C","M 0,3 C -8,-1 -3,-6 0,-2 C 3,-6 8,-1 0,3 Z",P(White,.75));d.Pop();d.Pop();
        }
        if(M==Move.Nap)
        for(int i=0;i<3;i++)
        {
            double k=(A*.55+i*.33)%1;
            var bx=x+(x>W/2?-1:1)*(12+8*k);var by=18-13*k;
            Oval(d,"#7DDCF6FF",bx,by,1.35+k*2,1.35+k*2,P(White,.75));
            if(i==0)
            {
                Stroke(d,Ink,.75,bx-1,by-1,bx+1,by-1);Stroke(d,Ink,.75,bx+1,by-1,bx-1,by+1);Stroke(d,Ink,.75,bx-1,by+1,bx+1,by+1);
            }
        }
        if(M==Move.Inspect)
        {
            var sx=W*((A*1.25)%1);
            RectFill(d,"#45D5FFFF",sx-5,0,6,38);
            Stroke(d,"#DAF0FFFF",1,sx,0,sx,38);
        }
        if(M==Move.Sprint)
        for(int i=0;i<4;i++)
        {
            var px=x-Model.Look*(14+(T*54+i*7)%24);
            Stroke(d,"#D4FFFFFF",1,px,10+i*5,px-Model.Look*6,10+i*5);
        }
    }
}
