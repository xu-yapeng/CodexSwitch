using System.Windows;
using System.Windows.Media;
using static System.Math;
namespace CodexSwitch;

internal sealed partial class Playfield
{
    static readonly Brush lagoon=Blend("#98DFCE","#2F9599"),autumn=Blend("#FFE4AC","#FFAE78"),
        deepSea=Blend("#142752","#166681"),morning=Blend("#A8DBEF","#FFF5BF");
    bool ExtraScene(DrawingContext d,Backdrop scene,double t,double origin)
    {
        if(!Weather.Extras.Contains(scene))return false;
        SkyFill(d,scene switch{
            Backdrop.Stars or Backdrop.City=>sparkSky,Backdrop.Maple=>autumn,
            Backdrop.Pond=>lagoon,Backdrop.Reef=>deepSea,_=>morning});
        double sign=origin>W/2?-1:1;
        d.PushOpacity(Smooth((14-t)/1.1));
        if(sign<0)d.PushTransform(new ScaleTransform(-1,1,W/2,0));
        double start=sign<0?W-origin:origin;
        double age=Max(0,t-.8);
        double arrive(double x)=>age-Abs(start-x)/W*4;
        switch(scene)
        {
            case Backdrop.Stars:
                for(int i=0;i<W/9;i++)Spark(d,W*Noise(i),Noise(i+30)*32,1+.6*Sin(t+i),White);
                double lastX=start+18,lastY=10;
                int n=(int)(W/32);
                for(int i=1;i<=n;i++){
                    double k=Smooth((age-i*.32)/.32);
                    if(k==0)break;
                    double x=start+18+(W-start-48)*i/n,y=6+Noise(i+9)*22;
                    Stroke(d,"#B3CBEAFF",.9,lastX,lastY,lastX+k*(x-lastX),lastY+k*(y-lastY));
                    Spark(d,x,y,(3.8+.8*Sin(t*3+i))*k,"#FFF6B0");
                    lastX=x;lastY=y;
                }
                break;
            case Backdrop.Pond:
                for(int i=0;i<W/49;i++){
                    double x=i*51+14,y=i%2==0?4:34;
                    Oval(d,"#8CCB89",x,y,9,4);Oval(d,"#FFD0DC",x+4,y-2,3,2);
                }
                for(int i=0;i<12;i++){
                    double u=age-(i/3)*1.05-(i%3)*.055;
                    if(u<=0)break;
                    double x=start+19+(W-start-53)*((i*7)%12+.5)/12,y=10+(i%3)*7+Noise(44+i)*3;
                    double k=Smooth(u/.82);
                    if(u<2.3)Oval(d,"#FFDC72",start+14+k*(x-start-14),19+k*(y-19)-10*Sin(k*PI),1.35,1.35);
                    if(u>.8&&u<2.4)d.DrawEllipse(null,P("#AAFFFFFF",.65),new Point(x,y),(u-.8)*10,(u-.8)*3.5);
                    double swim=Smooth((u-.7)/2.2);
                    double fx=x+(1-swim)*(W-x+12)-Max(0,u-3)*14;
                    d.PushTransform(new TranslateTransform(fx,y+2*Sin(3*u)));
                    d.PushTransform(new RotateTransform(9*Sin(u*6)));
                    Shape(d,"#FFAD68","M4,0 L10,-3 Q8,0 10,3 Z");
                    Oval(d,"#FFF5E6",0,0,6,3);
                    Oval(d,"#FA623D",-2,-.5,2.5,2.3);Oval(d,"#FF8C4F",3,.7,1.6,1.45);
                    Oval(d,Ink,-4.5,-.5,.65,.65);d.Pop();d.Pop();
                }
                break;
            case Backdrop.Plane:
                for(int i=0;i<8;i++)Cloud(d,"#DBFFFFFF",Wrap(i*79-t*5,W),6+i*7%26,1.6);
                for(int j=0;j<3;j++){
                    double p=(age-j*2.6)/6;
                    if(p<=0||p>1)continue;
                    double x=start+14+p*(W-start+4);
                    double Y(double v)=>17-9*Sin(v*3*PI);
                    for(int k=1;k<=14;k++){
                        double q=p-.015*k;
                        if(q>0)Stroke(d,"#CFFFFFFF",1,start+14+q*(W-start+4),Y(q),start+14+(q+.007)*(W-start+4),Y(q+.007));
                    }
                    d.PushTransform(new TranslateTransform(x,Y(p)));
                    d.PushTransform(new RotateTransform(-18*Cos(p*3*PI)));
                    Shape(d,White,"M-10,-6 L12,0 L-7,6 L-4,1 Z",P("#566B99",.7));
                    Shape(d,"#769ADB","M-5,0 L12,0 L-4,3 Z");d.Pop();d.Pop();
                }
                break;
            case Backdrop.Maple:
                RectFill(d,"#DE8659",0,34,W,4);
                for(int i=0;i<W/13;i++){
                    double x=i*13+8,u=arrive(x),k=Smooth(u/3.6);
                    double y=(1-k)*(3+i%3*4)+k*(30+i%6);
                    d.PushTransform(new TranslateTransform(x+9*Sin(k*7+i),y));
                    d.PushTransform(new RotateTransform(i*31+280*k));
                    Shape(d,i%3==0?"#FFCB31":i%2==0?"#D94629":"#F7772B","M0,-5 L1,-2 L4,-3 L3,0 L5,1 L1,3 L0,5 L-.5,3 L-5,1 L-3,0 L-4,-3 L-1,-2 Z");
                    Stroke(d,"#AF552E",.5,0,-2,0,4);d.Pop();d.Pop();
                }
                break;
            case Backdrop.Mills:
                RectFill(d,"#A2CE81",0,30,W,8);
                for(int i=0;i<W/48;i++){
                    double x=i*49+30,y=14+4*(i%2),u=Max(0,arrive(x));
                    Stroke(d,White,3,x,y,x,33);
                    d.PushTransform(new TranslateTransform(x,y));
                    d.PushTransform(new RotateTransform(22+i*11+140*(u-1+Exp(-u))));
                    for(int j=0;j<4;j++){
                        Shape(d,spectrum[(i+j)%6],"M0,0 L-4,-10 L4,-10 Z",P("#AEFFFFFF",.5));
                        d.PushTransform(new RotateTransform(90));
                    }
                    for(int j=0;j<6;j++)d.Pop();
                    Oval(d,White,x,y,2,2);
                }
                break;
            case Backdrop.Reef:
                for(int i=0;i<W/9;i++){
                    double x=Noise(i)*W,y=Wrap(Noise(i+12)*40-t*4,40);
                    d.DrawEllipse(null,P("#80D5FFFF",.6),new Point(x,y),1.4,1.4);
                }
                for(int i=0;i<W/35;i++){
                    double x=i*36+19+5*Sin(t+i),u=arrive(x);
                    if(u<=0)continue;
                    double y=42-Smooth(u/2.3)*(20+Noise(i)*12)+3*Sin(u*3+i);
                    string color=i%2==0?"#ADFFF4":"#FFABDE";
                    Oval(d,i%2==0?"#322BE9FF":"#32FF80C8",x,y,13,12);
                    for(int j=-2;j<=2;j++)Stroke(d,color,.7,x+j*2,y,x+j*2+2*Sin(u*4+j),y+6+j%2);
                    Oval(d,color,x,y-2,7+Sin(u*3),4.8);Oval(d,White,x-2,y-4,1.8,.8);
                }
                break;
            case Backdrop.Train:
                for(int i=0;i<W/36;i++)Oval(d,"#89BD9D",i*38,35,26,13+Noise(i)*10);
                Stroke(d,"#425168",2,0,33,W,33);
                double front=W+5-(W+135)*Smooth(age/11);
                for(int i=0;i<4;i++){
                    double x=front+i*29;
                    RectFill(d,i==0?"#EF5642":"#FFBA4A",x,17,28,13,3,P(Ink,.7));
                    for(int j=0;j<3;j++)RectFill(d,"#D7FAFF",x+3+j*8,19,6,5,1);
                    foreach(int j in new[]{6,21})Oval(d,Ink,x+j,30,2.7,2.7);
                }
                if(age>0)for(int i=0;i<5;i++)Cloud(d,"#CBFFFFFF",front+8+i*14,12-i*2,.5+i*.14);
                break;
            case Backdrop.City:
                Oval(d,"#FFE9B5",W*.78,9,6,6);
                for(int i=0;i<W/17;i++){
                    double x=i*17,y=7+Noise(i)*17;
                    RectFill(d,i%2==0?"#24335B":"#3E4576",x,y,16,38-y,1);
                    for(int j=0;j<3;j++)for(int k=0;y+5*k<34;k++)
                        RectFill(d,arrive(x)>.16*(k+j)?(i%3==0?"#8BE4FB":"#FFDC80"):"#566284",x+2+j*5,y+2+k*5,2.9,2.4,.4);
                }
                break;
        }
        if(sign<0)d.Pop();
        d.Pop();return true;
    }
    bool ExtraProp(DrawingContext d,double t)
    {
        if(!Weather.Extras.Contains(Story.Style))return false;

        switch(M){
            case Move.Stargaze:
                Stroke(d,Ink,4,9,17,19,10);Stroke(d,"#FFE192",3,10,16,18,11);Spark(d,20,9,3,White);break;
            case Move.Feed:
                RectFill(d,"#FFAE39",9,17,8,9,1,P(Ink,.7));Oval(d,White,13,21,2,2);break;
            case Move.Toss:
                if(t%2.6<.8)Shape(d,White,"M1,13 L22,19 L4,25 L7,20 Z",P(Ink,.7));break;
            case Move.Rake:
                d.PushTransform(new RotateTransform(14*Sin(t*4),9,19));
                Stroke(d,"#86522C",1.8,9,17,19,29);
                for(int i=-3;i<=3;i++)Stroke(d,"#D05F34",1,19+i,29,19+i,32);
                d.Pop();break;
            case Move.Fan:
                d.PushTransform(new RotateTransform(18*Sin(t*6),9,19));
                Shape(d,"#FF725D","M9,19 L6,10 Q12,5 19,11 Z",P(White,.9));d.Pop();break;
            case Move.DiveLight:
                Stroke(d,Ink,4,8,20,16,17);Shape(d,"#67F3FFFF","M16,15 L39,4 L39,27 L16,19 Z");break;
            case Move.Signal:
                d.PushTransform(new RotateTransform(10*Sin(t*4),9,19));
                Stroke(d,Ink,1.3,7,23,15,6);Shape(d,"#E44642","M15,6 L25,10 L13,13 Z",P(White,.6));d.Pop();break;
            case Move.SwitchOn:
                RectFill(d,Ink,10,16,6,10,1.5);Oval(d,t>.8?"#A3FF7A":"#FF7754",13,19,1.5,1.5);break;
        }
        return true;
    }
}
