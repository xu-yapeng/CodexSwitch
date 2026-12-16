using System.Windows;
using System.Windows.Media;
using static System.Math;
namespace CodexSwitch;

internal sealed partial class Playfield
{
    Weather Story=>Model.Weather;
    static LinearGradientBrush Blend(string a,string b,double angle=90)
    {
        var gradient=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),angle);gradient.Freeze();return gradient;
    }
    static readonly Brush Frost=Blend("#C6DFEF","#F1F8FD",12),Snowpack=Blend("#FFFDFD","#CFE6F7"),
        ShowerSky=Blend("#CADBDC","#E8F2EB",20),Lake=Blend("#8ADBD9","#2B96B4"),
        Silk=Blend("#D5EAE6","#F5E7D9",9),Twilight=Blend("#1C3044","#455678",8),
        MoonSnow=Blend("#254064","#49658A"),NightRain=Blend("#142F48","#436A7B"),
        DeepWater=Blend("#3D8BA8","#13476D"),NightPack=Blend("#93AEC6","#4D698B"),
        DuskMist=Blend("#FFD5BD","#E4D9F0",14);
    bool DarkSky(Sky sky)=>sky is Sky.Night or Sky.Midnight;
    void SceneBase(DrawingContext d,Sky sky)
    {
        if(Story.Cue!=null){ActScene(d);return;}
        if(Story.Style is Backdrop.Blossom or Backdrop.Ocean or Backdrop.Aurora or Backdrop.Lanterns){Festival(d);return;}
        if(Story.Style==Backdrop.Classic){BackgroundScene(d,sky);return;}
        var night=DarkSky(sky);
        Rect area=new(0,0,W,38);
        if(Story.Style is Backdrop.Clear or Backdrop.Solid)
        {
            d.DrawRectangle(Story.Style==Backdrop.Clear?B("#01000000"):tint??B(White),null,area);
            return;
        }
        double a=Story.Age;
        double opacity=Story.Winter||Story.Shower?Smooth(a/2)*Smooth((44-a)/3):0;
        SkyFill(d,night?Twilight:sky==Sky.Sunset?DuskMist:Silk);
        if(opacity>0)
        {
            d.PushOpacity(opacity);
            SkyFill(d,Story.Winter?(night?MoonSnow:Frost):(night?NightRain:ShowerSky));
            d.Pop();
        }
        // Sparse layered horizon, uninterrupted negative space above the waterline.
        var sx=W*.165+3.3*Sin(T*.056);
        Oval(d,night?"#28FEF3D7":"#4FFFFFFF",sx,10.6,10.2,10.2);
        Oval(d,night?"#FFF3CA":Story.Winter?"#FEFCF6":"#FFF0CE",sx,10.6,5.7,5.7);
        if(night)Oval(d,"#374E6B",sx+2.1,9,4.9,4.9);
        for(int k=0;k<2;k++)
        {
            var g=new StreamGeometry();
            using(var c=g.Open())
            {
                c.BeginFigure(new Point(-1,40),true,true);
                for(double x=-1;x<W+9;x+=6)
                    c.LineTo(new Point(x,29+k*4+2.8*Sin(x*.025+.15*T+2*k)+1.2*Sin(x*.056-.07*T)),true,true);
                c.LineTo(new Point(W+5,40),true,true);
            }
            d.DrawGeometry(B(night?k==1?"#62213852":"#4526375B":k==1?"#6096B5BE":"#61FFFFFF"),null,g);
        }
        if(!Story.Shower)
        {
            for(int i=0;i<7;i++)
            {
                double x=Wrap(W*(i*.173+.08)+T*.81,W);
                Spark(d,x,5+i*7%10,1.15+.7*Sin(i*31+T*1.4),night?"#BEFFF5DB":"#BBFFFFFF");
            }
        }
        else
        {
            for(int i=0;i<3;i++)Cloud(d,night?"#245D8FA9":"#88FFFFFF",Wrap(T*3.1+W*(.17+i*.37),W+36)-18,6,.92);
        }
    }
    static double Noise(int n)
    {
        uint h=unchecked((uint)(n*747796405+2891336453L));
        h=unchecked((h^(h>>16))*2246822519u);
        return (h^(h>>13))/4294967296d;
    }
    static void FillBelow(DrawingContext d,double width,Brush brush,Pen line,Func<double,double> edge)
    {
        var g=new StreamGeometry();
        using(var c=g.Open())
        {
            c.BeginFigure(new Point(-2,41),true,true);
            for(double x=-2;x<width+5;x+=3)c.LineTo(new Point(x,edge(x)),true,true);
            c.LineTo(new Point(width+4,41),true,true);
        }
        d.DrawGeometry(brush,line,g);
    }
    double Level(double x)=>38.8-38.9*Story.Water+1.05*Sin(x*.096+Story.Elapsed*2.85)+.42*Cos(x*.184-Story.Elapsed*3.5);
    double Blade=>W-58+(Story.End(W)-W+44)*Story.Sweep;
    internal double Drift(double x)
    {
        double clear=1-Story.Sweep;
        double leading=Story.Sweep>0?Smooth((Blade-x+6)/12):Smooth((15.9-Story.Age)/.5)+Smooth((W-49-x)/12);
        double h=(38.8+1.4*Sin(x*.05)+1.28*Sin(x*.107+1.74)+.6*Cos(x*.35))*Story.Snow;
        double left=Min(1,leading)*Smooth(clear*14);
        return 38-h*left-Story.Snow*(1-left)*4.5;
    }
    void WeatherBase(DrawingContext d)
    {
        if(Story.Winter)
        {
            if(Story.Snow>0)FillBelow(d,W,NightInk?NightPack:Snowpack,P("#DBFFFFFF",1.1),Drift);
            int count=(int)(W*.2);
            for(int i=0;i<count;i++)
            {
                var v=Noise(i);var u=Noise(i+330);
                double x=Wrap(u*W+Story.Elapsed*3+Sin(i+Story.Elapsed*1.35)*(1.3+v*3),W);
                double y=Wrap(v*43+Story.Elapsed*(6+u*11),43)-2;
                if(y>Drift(x)||v>Story.Fall)continue;
                double r=.39+.87*u*u;
                if(i%13==0)Spark(d,x,y,r*2.4,White);
                else Oval(d,i%3==0?"#A4FFFFFF":White,x,y,r,r);
            }
            if(Story.Build>0||Story.Packing>0)Snowman(d);
        }
        if(!Story.Shower)return;
        double strength=Story.Pour;
        if(Story.Water>0)
        {
            FillBelow(d,W,NightInk?DeepWater:Lake,P("#CEFFFFFF",1.15),Level);
            for(int i=0;i<17;i++)
            {
                double x=Wrap(W*Noise(i)-Story.Elapsed*(2+i%4),W),y=9+i*11%28+Sin(Story.Elapsed+i);
                if(y>Level(x)+3)Stroke(d,"#70E6FFFF",.76,x,y,x+3+8*Noise(i+188),y);
            }
        }
        for(int i=0;i<(int)(W*.16);i++)
        {
            if(Noise(i+721)>strength)continue;
            double period=42,sy=Wrap(Noise(i)*period+Story.Elapsed*(64+Noise(i+91)*51),period);
            double x=Wrap(Noise(i+96)*W-sy*.23,W);
            if(sy<Level(x))Stroke(d,NightInk?"#B7D7F5FF":"#966392A4",.72,x,sy,x+1.24,sy-5.5);
            if(i%4==0 && Story.Water>.06)
            {
                double k=Wrap(Story.Elapsed*1.5+i*.12,1);
                d.PushOpacity(1-k);d.DrawEllipse(null,P(White,.62),new Point(x,Level(x)+1),1+4.7*k,.45+k);d.Pop();
            }
        }
    }
    void Snowman(DrawingContext d)
    {
        double a=Story.Age;
        double b=Smooth((a-25.8)/2.1),h=Smooth((a-27.5)/1.6),detail=Smooth((a-29)/1.6);
        d.PushOpacity(Smooth((41-a)/3));
        d.PushTransform(new TranslateTransform(Story.Site(W),33.5));
        var line=P("#719AB7",.65);
        Oval(d,"#426385A3",0,0,10*b,1.5);
        if(b>0)d.DrawEllipse(Snowpack,line,new Point(-3*(1-b),-6.4*b),7.45*b,6.7*b);
        if(h>0)
        {
            double x=11*(1-h),y=-7-h*9.4-3*Sin(h*PI);
            d.DrawEllipse(Snowpack,line,new Point(x,y),5.82*h,5.43*h);
        }
        if(detail>0)
        {
            d.PushOpacity(detail);
            foreach(int i in new[]{-1,1})
            {
                Stroke(d,"#735450",1,i*5,-9,i*11,-14);Stroke(d,"#735450",.75,i*9,-12,i*8.8,-14.5);
                Oval(d,"#19374D",i*2,-17.4,.78,.87);
                Oval(d,"#F9BBA6",i*3.54,-15.72,1.06,.62);
                Oval(d,"#36607A",0,-7+i*1.9,.79,.79);
            }
            Shape(d,"#EF893A","M0,-16 L-4,-15.3 L0,-14.6 Z");
            RectFill(d,"#CF4856",-6.2,-13.2,12.4,2.7,1.2);
            Stroke(d,"#CF4856",2.5,3.5,-11,5.6,-7);
            Shape(d,"#305C82","M-5.6,-20 Q-3.5,-29 5.4,-21 L5.7,-19 Z");
            RectFill(d,"#417FA9",-6.3,-21.2,12.3,2.1,1);
            Oval(d,White,1.4,-24.7,1.65,1.65);
            d.Pop();
        }
        d.Pop();d.Pop();
    }
    void WeatherFront(DrawingContext d,double x)
    {
        var p=Model.Pose;
        if(p.Scoop>.025)
        {
            d.PushTransform(new ScaleTransform(-1,1,x,0));
            d.PushOpacity(p.Scoop);
            double dx=x+14,dy=32+Sin(T*7)*.87;
            Stroke(d,"#855537",1.54,x+4,20,dx,dy);
            RectFill(d,"#4178A4",dx-1.8,dy-6,3.6,7,1,P("#28567E",.6));
            ShapeAt(d,dx,dy);
            for(int i=0;i<10;i++)
            {
                var t=Wrap(Story.Elapsed*1.7+i*.19,1);
                Oval(d,White,dx+2+t*(3+i),dy-2-9*Sin(t*PI),1.02*(1-t)+.3,.8);
            }
            d.Pop();d.Pop();
        }
        if(p.Pack>.02)
        {
            var f=Wrap(T*1.52,1);
            Oval(d,White,x-11-f*10,24-8*Sin(f*PI),2.38,2.38,P("#ABC8DC",.45));
        }
        if(p.Swim<.01)return;
        double line=Max(18,Level(x));
        d.PushOpacity(.45*p.Swim);
        FillBelow(d,W,B(NightInk?"#396785":"#45B7C5"),P("#ACF8FFFF",.78),px=>Max(18,Level(px))+.95*Sin(px*.27-Story.Elapsed*6));
        d.Pop();
        d.PushOpacity(p.Swim);
        for(int i=0;i<15;i++)
        {
            double k=Wrap(Story.Elapsed*1.18+i*.16,1);
            var bx=x-Model.Look*(8+24*k)+i%4;
            double by=line+5+6*Noise(i)-k*8;
            if(by>Level(bx)+2)d.DrawEllipse(null,P("#B9F5FFFF",.62),new Point(bx,by),1.8-k,1.8-k);
            if(i<8)Oval(d,"#E2FFFFFF",x+(i%2==0?1:-1)*(8+12*k),line+2-6*Sin(k*PI)*Noise(i+31),1.2-k,.9-k*.6);
        }
        Stroke(d,"#CCFFFFFF",1.3,x-13,line+2,x-7,line+1);
        Stroke(d,"#CCFFFFFF",1.3,x+7,line+1,x+14,line+2);
        d.Pop();
    }
    static void ShapeAt(DrawingContext d,double x,double y)
    {
        d.PushTransform(new TranslateTransform(x+2,y+1));
        Shape(d,White,"M0,0 L0,-4 Q6,-14 12,-5 Q14,-1 19,0Z",P("#C5DCEB",.5));d.Pop();
    }
}
