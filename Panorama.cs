using System.Windows;
using System.Windows.Media;
using static System.Math;
namespace CodexSwitch;

internal sealed partial class Playfield
{
    SolidColorBrush? tint;
    internal void SetTint(SolidColorBrush value){tint=value;InvalidateVisual();}
    void Veil(DrawingContext d)
    {
        if(tint!=null){d.PushOpacity(.10);d.DrawRectangle(tint,null,new Rect(0,0,W,38));d.Pop();}
    }
    static double Wrap(double v,double n)=>(v%n+n)%n;
    void BackgroundScene(DrawingContext d,Sky sky)
    {
        var s=skies[(int)sky];
        bool night=sky is Sky.Night or Sky.Midnight;
        bool warm=sky is Sky.Dawn or Sky.Sunset;
        double horizon=29,scroll=Model.Ground;
        SkyFill(d,s.Sky);
        var sunX=sky switch{Sky.Dawn=>.17*W,Sky.Sunset=>.78*W,_=>W*.16};
        var sunY=warm?19:9;
        if(night)
        {
            for(int i=0;i<W/6;i++)
                Spark(d,Wrap(i*71.51+19,W),2+i*13%11,.40+(.5+.5*Sin(T*2+i*4))*.84,i%4==0?"#FFEFAC":White);
            d.PushTransform(new TranslateTransform(sunX,10));
            Oval(d,"#21FFFFFF",0,0,10,10);
            Shape(d,s.Sun,"M 4,4 A 6.3,6.3 0 1 1 -1,-6 A 5.5,5.5 0 0 0 4,4 Z");d.Pop();
            if(sky==Sky.Midnight)
            {
                double k=T%8;
                if(k<1.35)
                {
                    double x=W*.84-k*92,y=1+k*17;
                    Stroke(d,"#66DDF7FF",.85,x,y,x+29,y-5.4);
                    Stroke(d,"#DDF7FF",1.2,x,y,x+10,y-1.9);
                    Spark(d,x,y,2.1,White);
                }
            }
        }
        else
        {
            double r=warm?9:5.7;
            Oval(d,"#27FFF6A6",sunX,sunY,r+8,r+8);
            Oval(d,"#4AFFE7AC",sunX,sunY,r+3,r+3);
            Oval(d,s.Sun,sunX,sunY,r,r);
            if(!warm)for(int i=0;i<9;i++)
            {
                var a=i*PI*2/9+T*.10;
                Stroke(d,"#FFF4AB",1.25,sunX+7.4*Cos(a),sunY+7.4*Sin(a),sunX+9.1*Cos(a),sunY+9.1*Sin(a));
            }
        }
        if(sky!=Sky.Midnight)
        {
            d.PushOpacity(night?.14:.80);
            for(int i=0;i<=(int)(W/55);i++)
            {
                double x=Wrap(i*59.4+T*(1.7+i%3*.35)+33-scroll*.12,W+58)-29;
                var y=6+i*7%8;
                Cloud(d,s.Cloud,x,y,1+i%4*.32);
                if(i%3==0)Cloud(d,s.Cloud,x+14,y+1.3,.56);
            }
            d.Pop();
        }
        if(warm || sky==Sky.Day)
        {
            for(int i=0;i<(warm?5:2);i++)
            {
                var x=W+8-Wrap(W*.75+T*10+i*7+scroll*.19,W+20);
                double y=5+i*2.1+Sin(T*2+i*.6);
                Stroke(d,s.Detail,.95,x-2,y-Sin(T*6+i),x,y+.8);
                Stroke(d,s.Detail,.95,x,y+.8,x+2,y-Sin(T*6+i));
            }
        }
        // Distant overlapping silhouettes, drifting more slowly than the foreground.
        for(int i=-1;i<=W/66+1;i++){
            var x=i*66+28-Wrap(scroll*.18,66);
            Oval(d,s.Hill,x,35,54,8+2.4*Sin(i*3.8+2.1));
        }
        if(sky==Sky.Night)
            for(int i=-1;i<W/7+1;i++){
                var x=i*7-Wrap(scroll*.25,7);
                int h=4+Abs((i*13)%7);
                RectFill(d,"#374376",x,31-h,6.5,h);
                for(int j=0;j<(h-1)/3;j++){
                    RectFill(d,(i+j)%3==0?"#FFE49C":"#7889C0",x+1.1,32.1-h+j*3,1.5,1.25);
                    RectFill(d,(i+j)%4==0?"#FFE49C":"#55669F",x+3.9,32.1-h+j*3,1.5,1.25);
                }
            }
        for(int i=-1;i<=W/128+1;i++)
        {
            var x=i*128+103-Wrap(scroll*.39,128);
            double scale=x<W*.2?.96:.5;
            House(d,x,30,scale,night,warm);
            House(d,x+13,30,scale*.79,night,!warm);
            if(i%2==0)House(d,x+30,30,scale*.75,night,warm);
        }
        if(sky==Sky.Dawn)RectFill(d,"#4DFFFFFF",0,23,W,5,2);
        for(int i=-1;i<W/38+2;i++)
        {
            var x=i*38+20-Wrap(scroll*.67,38);
            Oval(d,s.Lawn,x,34,28,6+1.35*Sin(3*i));
            if((i%3)!=1){
                double h=(x<W*.21?6.8:3.25)+1.2*Sin(i*7);
                Stroke(d,s.Detail,1.9,x,31,x,27-h);
                Oval(d,s.Detail,x,26-h*.48,4.6,h*.78);
                Oval(d,s.Lawn,x-.9,25-h*.55,3.4,h*.60);
                Oval(d,s.Edge,x-2,23-h*.58,1.1,1.3);
                Oval(d,s.Detail,x+8,30,5,3.8);
            }
        }
        RectFill(d,s.Lawn,0,horizon+2,W,8);
        RectFill(d,s.Edge,0,horizon+1,W,2.1);
        for(int i=-1;i<=W/12+1;i++)
        {
            double x=i*12+5-Wrap(scroll,12);
            Stroke(d,s.Detail,.88,x,35,x+1.65,35);
            if(i%2==0)
            {
                Stroke(d,s.Lawn,1.1,x,31,x+1.25*Sin(T*2+i),28.6);
                Stroke(d,s.Lawn,1,x,31,x+1.7,29.6);
                Oval(d,i%4==0?"#FFCF55":White,x,31,.87,.87);
            }
        }
    }
    static void House(DrawingContext d,double x,double y,double scale,bool night,bool warm)
    {
        d.PushTransform(new TranslateTransform(x,y));
        d.PushTransform(new ScaleTransform(scale,scale));
        RectFill(d,night?"#25345F":warm?"#FFE1B7":"#FFF2DB",-6,-9,12,9);
        RectFill(d,night?"#304071":"#B87154",3,-13,2,5);
        Shape(d,night?"#19234A":warm?"#B25955":"#DA6448","M-8,-8.5 L-2,-14 H3 L8,-8.5 Z");
        RectFill(d,night?"#FDCD73":"#6F9CBC",-4.5,-6.5,3.8,3.1);
        RectFill(d,night?"#764C5F":"#854D4B",1.1,-6.5,3.3,6.5);
        d.Pop();d.Pop();
    }
}
