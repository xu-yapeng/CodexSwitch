using static System.Math;
namespace CodexSwitch;

// 120 Hz pose solver. Distances are local scene units, rotations in radians.
sealed partial class Motion3D
{
    internal double Yaw,Gait,Wave,Stretch,Joy,Reach,Take,Smile,Doze,Concern,Hug,Fold,Check,Flight;
    internal double Sway,Lean,Nod,Glance,Blink,Bell,Tail,Height,Bend,Tuck,Kick,StepPhase;
    internal double Lift,Shadow=1;
    internal double Skip,Jog,Stroll;
    internal double Swim,Scoop,Pack,Stroke;
    internal bool Settling=>Abs(Yaw)>0.05 && Gait>.01 || Abs(Lean)>.03||Wave>.04||Joy>.04||Abs(Rock)>.35||Abs(Sit-.5)<.48;
    double lastBounce,bellRate,tailRate,headRate,previousLift;
    internal bool Pressed;
    static double S(double v){v=Clamp(v,0,1);return v*v*(3-2*v);}
    static double Ease(double x,double y,double speed,double dt)=>x+(y-x)*(1-Exp(-speed*dt));
    static double Lag(ref double v,double x,double target,double response,double dt)
    {
        v+=(response*response*(target-x)-1.51*response*v)*dt;
        return x+v*dt;
    }
    internal static (double Lift,double Bend,double Tuck) Jump(double age)
    {
        // Both soles stay grounded during wind-up and push-off. The centre of mass
        // follows a parabola in flight. Feet fold independently. Never scale the head.
        const double start=.21,duration=.52;
        double t=Clamp((age-start)/duration,0,1);
        double h=3.68*4*t*(1-t);
        double crouch=2.38*S(age/.145)*(1-S((age-.145)/.065));
        double after=age-start-duration;
        double cushion=after<=0?0:1.78*S(after/.085)*(1-S((after-.085)/.19));
        double tuck=S(t/.45)*(1-S((t-.52)/.455));
        return (h,crouch+cushion,tuck);
    }
    internal void Update(PlayState s,double dt)
    {
        double a=s.Age, t=s.Time;
        var m=s.Action;
        double weight=m==Move.Idle?1:0;
        Swim=Ease(Swim,weight*s.Weather.Swim,10,dt);
        Scoop=Ease(Scoop,weight*s.Weather.Shovel,14,dt);
        Pack=Ease(Pack,weight*s.Weather.Packing,14,dt);
        Stroke=t*6.8;
        bool move=s.Speed>.1;
        double pulse(double length,double enter=.22,double exit=.27)=>S(a/enter)*S((length-a)/exit);
        double dance=m==Move.Dance?pulse(4):0, bow=m==Move.Bow?pulse(2,.8,.8):0;
        double chase=m==Move.Butterfly?pulse(4):0, bubbles=m==Move.Bubble?pulse(4):0;
        var performance=Act(s,dt);
        var quiet=m==Move.Nap;
        Wave=Ease(Wave,m==Move.Wave?pulse(1.6):chase*.8+bubbles*.56,18,dt);
        Joy=Ease(Joy,m is Move.Jump or Move.Cheer?1:0,16,dt);
        Stretch=Ease(Stretch,m==Move.Stretch?pulse(2.15,.65,.65):dance*(.55+.4*Sin(a*6)),15,dt);
        Hug=Ease(Hug,m==Move.Pet?pulse(1.85):0,16,dt);
        Check=Ease(Check,m==Move.Inspect?pulse(1.9):0,19,dt);
        Doze=Ease(Doze,quiet?pulse(13,1,.9):0,10,dt);
        Concern=Ease(Concern,m==Move.Low?pulse(2.65):0,17,dt);
        Flight=Ease(Flight,m==Move.Return?pulse(2.45,.4,.52):0,15,dt);
        Reach=Ease(Reach,m==Move.Pocket?S(a/.45)*(1-S((a-.84)/.44)):0,19,dt);
        Take=Ease(Take,m==Move.Pocket?S((a-.8)/.52)*S((2.55-a)/.42):0,19,dt);
        Fold=Ease(Fold,Pressed?.66:0,15,dt);
        var hop=m==Move.Jump?Jump(a):m==Move.Cheer?Jump(a%1.08):performance;
        // Smooth an interrupted landing instead of snapping back to the floor.
        Height=m is Move.Jump or Move.Cheer || performance.Lift>0 ? hop.Lift : Max(0,Height-lastBounce-21*dt);
        Bend=bow*1.7+hop.Bend+low+Sit*2.15+Hug*.93+Fold;
        Tuck=Ease(Tuck,hop.Tuck,31,dt);
        Kick=Ease(Kick,s.LiftFoot,26,dt);
        Gait=Ease(Gait,move?1-Swim:0,move?14:19,dt);
        bool walking=m==Move.Walk && move;
        Skip=Ease(Skip,walking&&s.Stride==WalkStyle.Skip?1:0,12,dt);
        Jog=Ease(Jog,walking&&s.Stride==WalkStyle.Jog?1:0,12,dt);
        Stroll=Ease(Stroll,walking&&s.Stride==WalkStyle.Stroll?1:0,12,dt);
        StepPhase=s.WalkCycle;
        double cycle=StepPhase;
        double yawTarget=(move||m==Move.Kick||m==Move.Juggle)?s.Look*1.19:s.Look*.085;
        if(Swim>.1)yawTarget=s.Look*1.12;
        if(Scoop>.1||Pack>.1)yawTarget=-1.06;
        if(m==Move.Sprint)yawTarget=s.Look*1.23;
        if(m==Move.Return)yawTarget=-1.0*Flight;
        if(m is Move.Wave or Move.Pocket or Move.Inspect or Move.Pet or Move.Low)yawTarget=0;
        yawTarget+=faceTarget+dance*.45*Sin(6*a)+chase*.56*Cos(a*2)+bubbles*.4;
        if(s.Turning)yawTarget=1.19+(2*PI-2.38)*S(s.TurnProgress);
        Yaw+=IEEERemainder(yawTarget-Yaw,2*PI)*(1-Exp(-(s.Turning?30:11)*dt));
        Yaw=IEEERemainder(Yaw,2*PI);
        Glance=Ease(Glance,s.Pointer>=0?Clamp((s.Pointer-s.X)/26,-1,1):.48*Sin(t*1.3),11,dt);
        double breathing=Sin(t*(2.65-Doze*.85));
        double contact=Abs(Sin(cycle));
        Sway=Rock+Stroll*.5*Sin(cycle)+dance*1.85*Sin(a*6)+.57*Sin(cycle)*Gait+.18*Sin(t*2.1)*(1-Gait)+.5*Hug*Sin(a*6);
        Lean=Ease(Lean,tiltTarget+Jog*.15-Stroll*.054+Gait*(m==Move.Sprint?.22:.108)+.15*Reach-.16*Tuck+.08*Bend,14,dt);
        Lean+=dt*14*(.23*Scoop+(.16+.16*Sin(t*5))*Pack);
        double bounce=Skip*1.85*Pow(contact,3)+Jog*.54*contact;
        Height+=bounce;lastBounce=bounce;
        Lift=dance*1.1*Abs(Cos(6*a))+Height-Bend+(.72*contact-.14)*Gait+.17*breathing*(1-Gait);
        Shadow=Clamp(1-.115*Height-.5*Flight,.45,1);
        Lift+=Swim*(.75*Sin(t*4)-1.2)-Pack*(1.05+.98*Sin(t*5));
        double delta=Lift-previousLift;
        previousLift=Lift;
        Nod=Lag(ref headRate,Nod,pitchTarget+.1*Stroll*Sin(a*2.2)-Skip*.08+.39*bow-.17*chase+.09*Cos(cycle*2-.25)*Gait+.27*Reach+.18*Doze+.045*breathing-.11*Take-.17*Tuck,18,dt);
        Bell=Lag(ref bellRate,Bell,.36*Sin(cycle-.3)*Gait+.22*Sin(a*9)*Wave+delta*1.45,19,dt);
        Tail=Lag(ref tailRate,Tail,.62*Cos(cycle-.4)*Gait+.18*breathing+delta*1.8,13,dt);
        Blink=Max(Max(Doze+bow,Hug),Max(0,1-Abs((t+.91)%4.12-.13)/.105));
        Smile=Ease(Smile,Clamp(.03+expression+dance+bow+.9*Wave+Joy+.65*Flight+.3*Gait-.3*Reach,0,1),13,dt);
    }
}
