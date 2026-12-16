using System.Windows;
using System.Windows.Media;
using static System.Math;
namespace CodexSwitch;

internal sealed partial class Playfield
{
    static readonly Brush blossom=Blend("#FFBFCF","#FFF5DA"),ocean=Blend("#73D4F9","#FFFCDB"),
        polar=Blend("#17193E","#376097"),festivalSky=Blend("#332250","#E16A65"),
        curtain=Blend("#0079FFE6","#AC63FDD3");
    void Festival(DrawingContext d)
    {
        var mode=Story.Style;
        double t=Story.Elapsed;
        SkyFill(d,mode switch{Backdrop.Blossom=>blossom,Backdrop.Ocean=>ocean,Backdrop.Aurora=>polar,_=>festivalSky});
        if(mode==Backdrop.Blossom)
        {
            Oval(d,"#FFFFED",W*.72,14,8,8);
            for(int i=0;i<W/62;i++)
            {
                double x=i*62+15;
                Stroke(d,"#AA845679",2,x,35,x-4,23);
                for(int j=-2;j<=2;j++)Oval(d,j%2==0?"#EBA0B9":"#F7B0C5",x-4+j*5,19+j*j*1.2,7,6);
                Oval(d,"#FFD3DA",x-7,17,8,3);
            }
            RectFill(d,"#FFDEE1",0,32,W,6);
            for(int i=0;i<W/11;i++)
            {
                double x=Wrap(Noise(i)*W+t*9+4*Sin(i+t),W),y=Wrap(Noise(i+92)*42+t*(4+i%4),42)-2;
                Oval(d,i%3==0?"#FF799D":White,x,y,.45+Abs(Sin(i+2*t)),.76);
            }
            return;
        }
        if(mode==Backdrop.Ocean)
        {
            Oval(d,"#FFF2AA",W*.24,12,7,7);
            for(int i=0;i<5;i++)Cloud(d,"#D9FFFFFF",Wrap(i*W*.21+t*3,W+30)-15,7+i%3*4,1.25);
            RectFill(d,"#26B4CE",0,20,W,18);
            RectFill(d,"#76E5DE",0,26,W,12);
            RectFill(d,"#FFDCA7",0,32,W,6);
            for(int i=0;i<W/10;i++){
                double x=Noise(i)*W+Sin(t+i)*3,y=21+i%8;
                Stroke(d,"#A0FFFFFF",.85,x,y,x+3+2*Cos(t+i),y);
            }
            for(double x=0;x<W+6;x+=6)Oval(d,"#D7FFFF",x,31+Sin(.055*x+2*t),4.6,1.35);
            d.PushTransform(new TranslateTransform(W*.67+8*Sin(t*.32),22+Sin(2*t)*.6));
            Shape(d,White,"M-1,-14 L-1,-3 L-9,-3 Z");Shape(d,"#FF7758","M1,-12 L8,-3 L1,-3 Z M-11,-2 L11,-2 L7,1 L-7,1 Z");d.Pop();
            return;
        }
        if(mode==Backdrop.Aurora)
        {
            for(int i=0;i<2;i++){
                var band=new StreamGeometry();
                using(var c=band.Open()){
                    c.BeginFigure(new Point(0,-14),true,true);
                    c.LineTo(new Point(W,-14),true,true);
                    for(double x=W;x>=-6;x-=6)c.LineTo(new Point(x,13+6*Sin(x*.028+t*.57+i)+4*Cos(x*.06+t*.65+i)+i*5),true,true);
                }
                d.DrawGeometry(curtain,null,band);
            }
            for(int i=0;i<W/10;i++)Spark(d,Noise(i)*W,Noise(i+91)*26,1+.84*Sin(t*2+i),White);
            for(int i=0;i<W/24+1;i++)Oval(d,"#182949",24*i,38,22,6+Noise(i)*7);
            return;
        }
        Oval(d,"#FFE6A5",W*.42,13,8,8);
        for(int i=0;i<W/15;i++)RectFill(d,"#442642",15*i,24+Noise(i)*9,16,15);
        for(int i=0;i<W/34;i++){
            double x=Wrap(i*39+Sin(t+i)*3,W),y=Wrap(Noise(i)*56+t*(2+i%3),56);
            y=44-y;
            Oval(d,"#30FFBB55",x,y,7,8);
            RectFill(d,"#FF9161",x-3.6,y-4.4,7.2,8.8,2.4);
            Oval(d,"#FFE693",x,y+1,2.3,3);
            Stroke(d,"#80353C",1,x-2,y+4,x+2,y+4);
        }
    }
    void Pastime(DrawingContext d,double x)
    {
        if(M is not (Move.Dance or Move.Butterfly or Move.Bubble or Move.Bow))return;
        double side=x>W/2?-1:1;
        d.PushOpacity(Smooth(A/.3)*Smooth(((M==Move.Bow?2:4)-A)/.38));
        if(M==Move.Butterfly){
            double u=x+side*(19+9*Cos(A*2)),v=10+5*Sin(A*3);
            foreach(int k in new[]{-1,1})Oval(d,k==1?"#FFB13B":"#FF809A",u+k*2,v-1,1.45+Abs(Sin(A*11)),2.8,P("#8C444C",.6));
            Stroke(d,Ink,1,u,v-1,u,v+2);
        }
        if(M==Move.Bow)Spark(d,x+side*15,9,3*Sin(A*PI/2),"#FFB92D");
        for(int i=0;i<4;i++){
            double p=Wrap(A*.54+i*.25,1),u=x+side*(10+p*34),v=20-16*p+2*Sin(i+A*3);
            if(M==Move.Bubble){
                Oval(d,"#507DD3FF",u,v,1+3*p,1+3*p,P("#FBFFFF",.8));
                Oval(d,White,u-p,v-p,.75,.65);
            }
            if(M==Move.Dance){
                Oval(d,i%2==0?"#D63369":"#604BCD",u,v,2,1.45);
                Stroke(d,Ink,1,u+1.5,v,u+1.5,v-4);
                Stroke(d,Ink,1,u+1.5,v-4,u+4,v-3);
            }
        }
        d.Pop();
    }
}
