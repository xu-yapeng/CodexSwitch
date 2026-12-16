using System.Windows;
using System.Windows.Media;
using static System.Math;

namespace CodexSwitch;

sealed partial class PlayState
{
    Move? currentCue;
    double sceneClock,castX;
    internal double SceneTime=>sceneClock;
    internal double Origin=>Clamp(castX*Width,Edge,End);
    internal static bool IsSceneAction(Move m)=>m is Move.WaterFlowers or Move.Conduct or Move.Sparkler or Move.PaintSky or
        Move.Stargaze or Move.Feed or Move.Toss or Move.Rake or Move.Fan or Move.DiveLight or Move.Signal or Move.SwitchOn;

    void UpdateScene(double dt)
    {
        var cue=Weather.Cue;
        if(currentCue!=cue)
        {
            if(IsSceneAction(Action)&&Action!=cue)Start(Move.Idle);
            currentCue=cue;
            sceneClock=Action==cue?0:14;
        }
        if(cue==null)return;
        if(sceneClock>=14 && (Free||Action==cue))Start(cue.Value);
        else if(Action!=cue && Action==Move.Idle && sceneClock<14){
            double resume=sceneClock;Start(cue.Value);Age=sceneClock=resume;
        }
        // Keep the release and its gesture together across petting and status alerts.
        if(Action!=cue)return;
        sceneClock=Min(14,sceneClock+dt);
    }
}

internal sealed partial class Playfield
{
    static readonly Brush gardenSky=Blend("#B3E7EA","#FFF5D7"), concertSky=Blend("#272354","#61487A"),
        sparkSky=Blend("#101938","#44355A"),rainbowSky=Blend("#97D9FC","#FDEFE4");
    static readonly string[] spectrum=["#FF657A","#FFA552","#FFE375","#67D6A4","#53B9F5","#AA88EA"];
    void ActScene(DrawingContext d)
    {
        double age=Model.SceneTime,origin=Model.Origin;
        var scene=Story.Style;
        if(ExtraScene(d,scene,age,origin))return;
        SkyFill(d,scene switch{Backdrop.Garden=>gardenSky,Backdrop.Orchestra=>concertSky,Backdrop.Fireworks=>sparkSky,_=>rainbowSky});
        if(scene==Backdrop.Garden){
            RectFill(d,"#98CFA1",0,33,W,6);
            for(int i=0;i<W/13;i++){
                double x=11+i*13,v=Noise(i);
                double progress=Smooth((age-.85-Abs(x-origin)/W*4)/1.3)*Smooth((14-age)/1.6);
                if(progress==0)continue;
                double y=34-(10+13*v)*progress,u=x+2*Sin(age*2+i);
                Stroke(d,"#33886E",1.2,x,35,u,y);
                Oval(d,"#54A578",u+2,(y+35)*.5,2.65*progress,1.28*progress);
                double r=Smooth((progress-.4)/.6)*(1.6+v);
                if(r<=0)continue;
                for(int j=0;j<5;j++)Oval(d,spectrum[(i%3)*2],u+r*Cos(j*PI*.4),y+r*Sin(j*PI*.4),r*.88,r*.88);
                Oval(d,"#FFF3BC",u,y,r*.78,r*.78);
            }
            return;
        }
        if(scene==Backdrop.Orchestra){
            for(int i=0;i<W/9;i++){
                double x=i*9,beat=age-.75-Abs(x-origin)/W*2;
                double k=Smooth(beat*3)*Smooth((14-age)/2);
                double h=3+k*(7+12*Pow(.5+.5*Sin(beat*6+i*.39),2));
                RectFill(d,k==0?"#60D1D9EE":spectrum[(i/4)%6],x+1,37-h,7,h,2);
                if(k>.2 && i%5==0){
                    double y=24-17*Wrap(beat*.36,1);
                    Oval(d,White,x,y,2,1.3);
                    Stroke(d,White,1,x+1.6,y,x+1.6,y-5);
                    Stroke(d,White,1,x+1.6,y-5,x+4,y-4);
                }
            }
            return;
        }
        if(scene==Backdrop.Fireworks){
            for(int i=0;i<Motion3D.VolleyCount*3;i++){
                double p=age-Motion3D.Launch(i/3);
                if(p<=0||p>=2.42)continue;
                double x=70+(W-116)*Wrap(.4+i*.618,1),y=10+Noise(i)*10;
                var color=fiesta[i%5];
                if(p<.7){
                    double k=p/.7;
                    double start=origin+(origin>W/2?-1:1)*Motion3D.TipX;
                    double u=start+(x-start)*k, v=Motion3D.TipY+(y-Motion3D.TipY)*k+1.6*Sin(k*PI);
                    Stroke(d,color,1,u-(x-start)*.025,v+.65,u,v);
                    Spark(d,u,v,3,color);
                    continue;
                }
                double t=(p-.7)/1.72,f=1-Pow(1-t,3);
                d.PushOpacity(1-Smooth((t-.54)/.46));
                for(int j=0;j<20;j++){
                    double angle=j*PI/10,dx=Cos(angle)*f*22,dy=Sin(angle)*f*12;
                    Stroke(d,j%3==0?White:color,1,x+dx*.76,y+dy*.76+t*t*10,x+dx,y+dy+t*t*10);
                    Spark(d,x+dx,y+dy+t*t*10,1.6*(1-t),color);
                }
                d.Pop();
            }
            return;
        }
        double spread=Smooth((age-.75)/3.3);
        if(spread>0){
            d.PushOpacity(Smooth((14-age)/2));
            d.PushClip(new RectangleGeometry(new Rect(origin*(1-spread),0,W*spread,38)));
            for(int i=0;i<6;i++){
                var arc=new StreamGeometry();
                using(var c=arc.Open()){
                    c.BeginFigure(new Point(0,26+i*2),false,false);
                    c.QuadraticBezierTo(new Point(W/2,-17+i*2),new Point(W,26+i*2),true,true);
                }
                d.DrawGeometry(null,P(spectrum[i],2.25),arc);
            }
            d.Pop();d.Pop();
        }
        for(int i=0;i<6;i++)Cloud(d,"#ECFFFFFF",Wrap(W*(.12+i*.16)+age*2,W),27+3*Sin(i+age),1.65);
    }
    void StageProp(DrawingContext d,double x)
    {
        if(!PlayState.IsSceneAction(M)||M!=Story.Cue)return;
        double t=Model.SceneTime,side=Model.Look<0?-1:1;
        var pose=Model.Pose;
        if(pose.ToolVisible<.001)return;
        d.PushTransform(new TranslateTransform(x+Character.GripX,Character.GripY));
        d.PushTransform(new ScaleTransform(side,1));
        d.PushTransform(new RotateTransform(pose.ToolAngle));
        d.PushTransform(new TranslateTransform(-9,-19));
        d.PushOpacity(pose.ToolVisible);
        if(ExtraProp(d,t)){d.Pop();d.Pop();d.Pop();d.Pop();d.Pop();return;}
        if(M==Move.WaterFlowers){
            Oval(d,"#55FFFFFF",10,21,3,3,P("#32657C",1));
            RectFill(d,"#5CCAE8",10,17,8,8,2,P("#32657C",.8));
            Stroke(d,"#32657C",1.9,17,21,23,18);
            if(t>.75)for(int i=0;i<6;i++){
                double k=Wrap(t*1.3+i/6d,1);
                double a=pose.ToolAngle*PI/180;
                double drop=Max(1,33-Character.GripY-14*Sin(a)+Cos(a))*k*k;
                Oval(d,"#258DCF",23+4*k*Cos(a)+drop*Sin(a),18-4*k*Sin(a)+drop*Cos(a),.75,1.2);
            }
        }else{
            double tip=M==Move.Conduct?11-5*Sin(t*6):M==Move.PaintSky?12+6*Cos(t*2):11;
            Stroke(d,Ink,2,9,19,18,tip);
            Stroke(d,White,.9,9,19,18,tip);
            if(M==Move.Sparkler)Spark(d,18,tip,3.6+Sin(15*t),"#FFDA63");
            if(M==Move.PaintSky)Oval(d,spectrum[(int)(t*3)%6],18,tip,2.4,1.8,P(White,.65));
        }
        d.Pop();d.Pop();d.Pop();d.Pop();d.Pop();
    }
}
