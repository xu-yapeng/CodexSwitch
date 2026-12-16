using static System.Math;
namespace CodexSwitch;

// Local, deterministic stories. Paused automatically when the playfield is hidden.
sealed class Weather
{
    Backdrop selected=Backdrop.Classic;
    // Preserve both 44-second stories, then show landscapes and materials.
    internal const int Period=438;
    internal static readonly Backdrop[] Extras=[Backdrop.Stars,Backdrop.Pond,Backdrop.Plane,Backdrop.Maple,Backdrop.Mills,Backdrop.Reef,Backdrop.Train,Backdrop.City];
    readonly Random shuffle;
    readonly (Backdrop Mode,Sky Light)[] order;
    int index;
    internal Weather(int? seed=null)
    {
        shuffle=seed.HasValue?new Random(seed.Value):Random.Shared;
        order=Enum.GetValues<Backdrop>().Where(x=>x is not (Backdrop.Seasons or Backdrop.Classic))
            .Select(x=>(x,Sky.Day)).Concat(Enum.GetValues<Sky>().Select(s=>(Backdrop.Classic,s))).ToArray();
    }
    void Shuffle(Backdrop last)
    {
        do{shuffle.Shuffle(order);}
        while(order[0].Mode==last || Enumerable.Range(1,order.Length-1).Any(i=>order[i-1].Mode==order[i].Mode));
        index=0;
    }
    internal Backdrop Style=>selected==Backdrop.Seasons?order[index].Mode:selected;
    internal double Duration=>Winter||Shower?44:14;
    internal bool NearChange(double seconds)=>selected==Backdrop.Seasons && Clock+seconds>=Duration;
    internal Sky Scene(PlayOptions options,int hour)=>
        selected==Backdrop.Seasons && Style==Backdrop.Classic && options.Scenery==Scenery.Auto
        ? order[index].Light : options.At(hour);
    internal double Clock {get;private set;}
    internal double Elapsed {get;private set;}
    internal double Snow,Water,Sweep,Build,Swim,Fall,Pour;
    internal bool Clean=>Winter && Age>=26;
    internal Move? Cue=>Style switch{
        Backdrop.Garden=>Move.WaterFlowers,Backdrop.Orchestra=>Move.Conduct,
        Backdrop.Fireworks=>Move.Sparkler,Backdrop.Rainbow=>Move.PaintSky,
        Backdrop.Stars=>Move.Stargaze,
        Backdrop.Pond=>Move.Feed,
        Backdrop.Plane=>Move.Toss,
        Backdrop.Maple=>Move.Rake,
        Backdrop.Mills=>Move.Fan,
        Backdrop.Reef=>Move.DiveLight,
        Backdrop.Train=>Move.Signal,
        Backdrop.City=>Move.SwitchOn,_=>null
    };
    internal bool Performing=>clearing||diving;
    internal bool BuryBall=>Snow>.14||Water>.11||Performing;
    internal bool Winter=>Style==Backdrop.Snow;
    internal bool Shower=>Style==Backdrop.Rain;
    internal double Age=>Clock;
    bool clearing,diving;
    double beginX,oldWidth;
    internal double Site(double width)=>width<400?50:55;
    internal double End(double width)=>Site(width)+22;
    internal static double Ease(double x){x=Clamp(x,0,1);return x*x*(3-2*x);}
    internal void Configure(Backdrop style)
    {
        if(selected==style)return;
        if(style==Backdrop.Seasons)Shuffle(Style);
        selected=style;Clock=0;clearing=diving=false;
        Snow=Water=Sweep=Build=Swim=Fall=Pour=0;
    }
    internal void Seek(double seconds){Clock=seconds;diving=clearing=false;}
    internal bool Step(PlayState s,double dt)
    {
        if(Performing && s.Action!=Move.Idle)return false;
        // Defer a rotation boundary until a click or status interruption has finished.
        if(Cue is not Move cue || s.Free || s.Action==cue)Clock+=dt;
        Elapsed+=dt;
        if(selected is not (Backdrop.Seasons or Backdrop.Snow or Backdrop.Rain))return false;
        if(Clock>=Duration){
            Clock-=Duration;
            if(selected==Backdrop.Seasons){
                var last=Style;
                if(++index==order.Length)Shuffle(last);
            }
        }
        double a=Age,w=s.Width;
        bool previous=Performing;
        Fall=Winter?Ease(a/2)*Ease((15-a)/3):0;
        Snow=Winter?Ease((a-.4)/13)*Ease((32-a)/2):0;
        Sweep=Winter?Ease((a-16)/10):0;
        Build=Winter?Ease((a-26)/5.4)*Ease((41-a)/3):0;
        Pour=Shower?Ease(a/2)*Ease((17-a)/3):0;
        Water=Shower?Ease((a-1)/14)*Ease((37-a)/8):0;
        Swim=Shower?Ease((a-10)/4)*Ease((35-a)/4):0;
        clearing=Winter&&a>=12.5&&a<42;
        diving=Shower&&a>=10&&a<36;
        if(previous&&!Performing)
        {
            s.X=w<400?49:54;s.Look=1;s.BallX=s.X+25;s.BallY=PlayState.Floor-PlayState.Radius;
            s.DX=s.DY=0;s.Start(Move.Idle);
        }
        if(!Performing)return false;
        if(!previous)
        {
            beginX=s.X;oldWidth=w;s.Start(Move.Idle);
            s.DX=s.DY=0;
        }
        if(oldWidth!=w){beginX=Clamp(beginX*w/oldWidth,44,w-44);oldWidth=w;}
        // User feedback and switch notifications temporarily take priority.
        if(s.Action is not Move.Idle)return false;
        s.Time+=dt;s.Age+=dt;
        double home=w<400?49:54, x;
        if(clearing)
        {
            x=a<16?beginX+(w-44-beginX)*Ease((a-12.5)/3.5):
                a<39?w-44+(End(w)-w+44)*Sweep:End(w)+(home-End(w))*Ease((a-39)/3);
        }
        else
        {
            x=a<14?beginX+(home-beginX)*Ease((a-10)/4):
                home+(w-2*home)*(.5-.5*Cos(2*PI*Clamp((a-14)/20,0,1)));
        }
        double v=x-s.X;
        if(Abs(v)>.001)s.Look=Sign(v);
        if(clearing && a>=16 && a<=32)s.Look=-1;
        s.Speed=Min(124,Abs(v)/dt);
        s.WalkCycle+=Min(Abs(v),1)*.26;
        s.X=x;
        return true;
    }
    internal double Shovel=>Winter?Ease((Age-15.35)/.7)*Ease((26.85-Age)/.9):0;
    internal double Packing=>Winter?Ease((Age-26)/.45)*Ease((32-Age)/.55):0;
}
