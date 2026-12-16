using static System.Math;
namespace CodexSwitch;

sealed partial class Motion3D
{
    internal const int VolleyCount=7;
    internal const double VolleyInterval=1.8,FirstLaunch=1;
    internal static double Launch(int index)=>FirstLaunch+index*VolleyInterval;
    internal const double FireX=8.8,FireY=14,FireAngle=-19;
    internal static readonly double TipX=FireX+9*Cos(FireAngle*PI/180)+8*Sin(FireAngle*PI/180);
    internal static readonly double TipY=FireY+9*Sin(FireAngle*PI/180)-8*Cos(FireAngle*PI/180);
    internal double Sit,Rock,Foot,Grip,HandX,HandY,ToolAngle,ToolVisible,CounterArm;
    double pitchTarget,tiltTarget,faceTarget,low,expression;
    static double Window(double t,double a,double b,double fade=.5)=>S((t-a)/fade)*S((b-t)/fade);
    static double Beat(double dt,double span)=>S(1-Abs(dt)/span);

    // Local coordinates face the active hand. Scene effects and the skeleton share this clock.
    (double Lift,double Bend,double Tuck) Act(PlayState s,double dt)
    {
        var m=s.Action;
        bool scene=PlayState.IsSceneAction(m)&&s.Weather.Cue==m;
        double t=scene?s.SceneTime:s.Age;
        double side=s.Look<0?-1:1;
        double sit=0,rock=0,foot=0,lean=0,nod=0,face=0,crouch=0,arm=0,joy=0;
        double hx=10,hy=21,angle=0,show=0;
        var hop=(Lift:0d,Bend:0d,Tuck:0d);
        if(scene){
            double active=Window(t,0,14,.46);
            double finish=8;
            face=.56;
            switch(m){
                case Move.Sparkler:{
                    double phase=t%VolleyInterval;
                    double wind=Beat(phase-.52,.39),fire=Beat(phase-1,.43),land=Beat(phase-1.36,.28);
                    if(t<12.6){
                        hop=Jump(phase-.54);
                        hop.Lift*=.74;hop.Tuck*=.72;
                        rock=1.2*wind-1.65*fire+.56*land;
                        lean=.18*wind-.105*fire;
                        nod=.22*wind-.155*fire-.095*land;
                        arm=fire+.38*wind;joy=fire+land*.6;
                        hx=10+1.7*wind+(FireX-10)*fire;hy=20+4*wind+(FireY-20)*fire;
                        angle=34*wind+FireAngle*fire;
                        foot=-.72*wind;face=.38+.35*wind;
                    }else{sit=Window(t,12.6,14,.44);nod=-.24;}
                    finish=12.75;break;
                }
                case Move.WaterFlowers:{
                    double pour=Window(t,.15,6.1,.72);
                    lean=.23*pour;nod=.23*pour;rock=1.4*pour;
                    crouch=1.6*pour;foot=-.85*pour;
                    angle=27*pour+5*Sin(4*t);hy=22+1.25*Sin(t*3);hx=11+pour;
                    sit=Window(t,6,13.7,.82);joy=sit;finish=6.3;break;
                }
                case Move.Conduct:{
                    double beat=Sin(6*t),accent=Cos(6*t);
                    rock=1.65*beat;arm=.55+.43*accent;foot=-beat;
                    crouch=.85*(1+accent);nod=accent*.15;face=.3+.45*beat;
                    hy=18+3.4*accent;hx=10+1.5*beat;angle=beat*26;joy=.7;finish=14;break;
                }
                case Move.PaintSky:{
                    double sweep=Window(t,.1,4.5,.72);
                    double arc=Sin(PI*S((t-.55)/3.4));
                    rock=1.8*Sin(t*2)*sweep;foot=-rock*.56;nod=-.24*arc;
                    hx=11+1.6*Sin(t*2);hy=22-7*arc;angle=30*Cos(t*1.6);
                    arm=arc;finish=4.8;sit=Window(t,6,13.8,.9);joy=sit;break;
                }
                case Move.Stargaze:
                    sit=Window(t,.05,13.9,.85);nod=-.21+.05*Sin(t*2);
                    face=.82+.24*Sin(t*.77);hx=9;hy=14+sit*3;angle=6*Sin(t*1.6);
                    arm=.4;finish=13.8;break;
                case Move.Feed:{
                    double toss=Beat((t+.25)%1.05-.52,.38)*Window(t,0,4.6);
                    sit=Window(t,.1,13.8,.65);lean=.13-.1*toss;nod=.17-.2*toss;
                    rock=1.35*toss;hy=23-5*toss;hx=10+2*toss;angle=28*toss;
                    arm=toss;joy=.4;finish=5.2;break;
                }
                case Move.Toss:{
                    double k=t%2.6;
                    double cast=t<7?Beat(k-.8,.37):0;
                    double draw=t<7?Beat(k-.36,.32):0;
                    rock=1.9*cast-1.5*draw;lean=.18*cast-.18*draw;nod=-.23*cast;
                    foot=-cast;arm=.93*cast;hx=9+4*cast;hy=19-2*cast+3*draw;
                    sit=Window(t,7.3,13.8,.86);nod-=.14*sit;finish=6.35;break;
                }
                case Move.Rake:{
                    double sweep=Sin(t*4);
                    lean=.19+.09*sweep;rock=1.55*sweep;nod=.17;
                    foot=-sweep*.82;crouch=1+.82*Cos(t*4);
                    hy=21+1.5*sweep;hx=10+2*sweep;finish=13.8;break;
                }
                case Move.Fan:
                    rock=1.35*Sin(t*4);foot=-rock*.6;hy=20+2*Cos(t*6);
                    lean=.12*Sin(t*6);arm=.36;finish=12.2;joy=.6;break;
                case Move.DiveLight:
                    sit=Window(t,1.2,12.4,.9);angle=18*Sin(t*1.4);
                    hy=19+2*Sin(t*1.4)+sit*2;face=.75+.26*Cos(t);
                    nod=angle*.012;rock=Sin(t);finish=13.9;break;
                case Move.Signal:
                    rock=1.45*Sin(t*3.2);arm=.55+.38*Cos(t*4);
                    foot=-rock*.64;hy=20+2.6*Sin(t*4);nod=.13*Cos(t*4);
                    face=.85-.7*S((t-8)/3);joy=.68;finish=12.8;break;
                case Move.SwitchOn:{
                    double press=Beat(t-.8,.43);
                    crouch=1.65*press;rock=1.66*press;hx=10+2*press;hy=21+2*press;
                    sit=Window(t,3,13.8,.9);nod=-.18*sit;face=.84;joy=sit;finish=2.8;break;
                }
            }
            show=Window(t,0,finish,.4);
            rock*=active;foot*=active;lean*=active;nod*=active;face*=active;
            arm*=active;crouch*=active;
        }else if((m==Move.Idle&&!s.Weather.Performing&&s.Speed<.1)||m==Move.Nap){
            double k=t%16;
            sit=m==Move.Nap?Window(t,0,13,.78):Window(k,3.6,11.5,.94);
            rock=(1-sit)*1.58*Sin(t*1.83)+sit*.64*Sin(t*1.4);
            foot=-rock*.72;face=sit*.35*Sin(t*.83);
            lean=-sit*.1;nod=.09*Sin(t*1.6);joy=.34*sit;
        }
        Sit=Ease(Sit,sit,sit<Sit?13:9,dt);
        Rock=Ease(Rock,side*rock,14,dt);
        Foot=Ease(Foot,side*Clamp(foot,-1,1),14,dt);
        CounterArm=Ease(CounterArm,arm,16,dt);
        low=Ease(low,crouch,16,dt);
        tiltTarget=lean;pitchTarget=nod;faceTarget=face*side;
        expression=joy;
        Grip=show;HandX=hx;HandY=hy;ToolAngle=angle;ToolVisible=show;
        return hop;
    }
}
