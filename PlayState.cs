namespace CodexSwitch;

enum WalkStyle { Varied, Stroll, Regular, Skip, Jog }
enum Pace { Slow, Relaxed, Original }
enum Activity { Quiet, Natural, Lively }
enum Scenery { Auto, Day, Sunset, Night, Dawn, Midnight }
enum Quality { Saver, Standard, Smooth }
enum Sky { Dawn, Day, Sunset, Night, Midnight }
enum Backdrop { Seasons, Snow, Rain, Mist, Solid, Glass, Clear, Classic, Blossom, Ocean, Aurora, Lanterns, Garden, Orchestra, Fireworks, Rainbow, Stars, Pond, Plane, Maple, Mills, Reef, Train, City }
enum Move { Idle, Walk, Stretch, Kick, Juggle, Wave, Jump, Pocket, Pet, Sprint, Inspect, Low, Cheer, Return, Nap, Dance, Bubble, Butterfly, Bow, WaterFlowers, Conduct, Sparkler, PaintSky, Stargaze, Feed, Toss, Rake, Fan, DiveLight, Signal, SwitchOn }
record PlayOptions(bool Cartoon=true, Activity Activity=Activity.Natural, Scenery Scenery=Scenery.Auto,
    Quality Quality=Quality.Standard,bool Sound=false,GlassOptions? Glass=null,Backdrop Style=Backdrop.Seasons,Pace Pace=Pace.Relaxed,WalkStyle Walking=WalkStyle.Varied)
{
    internal static PlayOptions Defaults=>new(Activity:Activity.Lively,Quality:Quality.Smooth,Pace:Pace.Slow,
        Glass:new(100,LensPower.Strong,RimLight.Bright,true,true,100,100,100,true,true,52));
    internal PlayOptions Validated()=>new(Cartoon,Enum.IsDefined(Activity)?Activity:Activity.Natural,
        Enum.IsDefined(Scenery)?Scenery:Scenery.Auto,Enum.IsDefined(Quality)?Quality:Quality.Standard,Sound,Glass?.Normalize(),
        Enum.IsDefined(Style)?Style:Backdrop.Seasons,Enum.IsDefined(Pace)?Pace:Pace.Relaxed,
        Enum.IsDefined(Walking)?Walking:WalkStyle.Varied);
    internal double MotionRate=>Pace switch{Pace.Slow=>.4,Pace.Original=>1,_=>.60};
    internal int Rate(bool active)=>Quality switch
    {
        Quality.Saver=>active?18:6,Quality.Smooth=>active?60:18,_=>active?30:12
    };
    internal Sky At(int hour)=>Scenery switch
    {
        Scenery.Day=>Sky.Day,Scenery.Sunset=>Sky.Sunset,Scenery.Night=>Sky.Night,Scenery.Dawn=>Sky.Dawn,Scenery.Midnight=>Sky.Midnight,
        _=>hour switch{>=6 and <9=>Sky.Dawn,>=9 and <17=>Sky.Day,>=17 and <19=>Sky.Sunset,>=19 and <23=>Sky.Night,_=>Sky.Midnight}
    };
}

// Physics, drawing and hit tests use the same device-independent window coordinates.
sealed partial class PlayState
{
    internal const double Floor=32.5,Radius=4.45;
    readonly Random rng;
    internal PlayOptions Options {get;private set;}=new();
    internal Move Action {get;private set;}
    internal double Time,Age,X=53,Look=1,WalkCycle,Ground;
    internal double BallX=78,BallY=Floor-Radius,DX,DY,Angle;
    internal double Width {get;private set;}=590;
    internal const double Edge=44,BallEdge=35;
    double End=>Width-Edge;
    double Home=>Width<400?49:54;
    WalkStyle stride=WalkStyle.Regular;
    internal WalkStyle Stride=>Options.Walking==WalkStyle.Varied?stride:Options.Walking;
    double WalkPace=>Math.Clamp(Width/10.4,38,58)*(Stride switch{
        WalkStyle.Stroll=>.65,WalkStyle.Skip=>1.12,WalkStyle.Jog=>1.54,_=>1
    });
    void VaryStride()
    {
        if(Options.Walking!=WalkStyle.Varied)return;
        stride=(WalkStyle)(1+((int)stride-1+rng.Next(1,4))%4);
    }
    internal readonly Motion3D Pose=new();
    internal readonly Weather Weather;
    bool returning;
    double turnStart=-10;
    internal double TurnProgress=>Math.Clamp((Age-turnStart)/.56,0,1);
    internal bool Turning=>Action==Move.Walk&&TurnProgress<1;
    internal void Resize(double width)
    {
        if(width<100||Math.Abs(Width-width)<.01)return;
        double old=Width;
        var home=Home;
        Width=width;
        double Map(double n)=>n<=home+28?n-home+Home:Home+28+(n-home-28)*(Width-Home-28)/(old-home-28);
        X=Math.Clamp(Map(X),Edge,End);BallX=Math.Clamp(Map(BallX),BallEdge,Width-BallEdge);
        goal=Math.Clamp(Map(goal),Edge,End);
        DustX=Math.Clamp(Map(DustX),BallEdge,Width-BallEdge);
    }
    internal double DustAt=-10,DustX,Speed;
    internal double Pointer=-1;
    internal int Toy;
    internal bool Busy=>Weather.Performing || Action is not (Move.Idle or Move.Nap) || DX!=0 || DY!=0||Pose.Settling;
    internal bool Free=>Action is Move.Idle or Move.Nap or Move.Walk or Move.Stretch;
    internal bool BallShown=>Weather.Cue==null && !Weather.BuryBall && Action is not (Move.Sprint or Move.Return);
    double nextIdle,lastTouch,until,goal,napAt,step;
    bool shot,firstWalk=true;
    readonly Queue<Move> cues=new();
    readonly Dictionary<string,bool> lowByKey=new();
    public PlayState(int? seed=null)
    {
        Weather=new Weather(seed);
        rng=seed.HasValue?new Random(seed.Value):new Random();
        Schedule();
        napAt=112;
    }
    internal void Configure(PlayOptions settings)
    {
        Options=settings.Validated();
        Weather.Configure(Options.Style);
        if(Options.Activity==Activity.Quiet && Free)Start(Move.Idle);
        Schedule();
    }
    void Schedule()=>nextIdle=Time+(Options.Activity switch{Activity.Quiet=>double.PositiveInfinity,Activity.Lively=>rng.Next(5,12),_=>rng.Next(15,31)});
    internal void Touch(){lastTouch=Time;napAt=Time+112;Schedule();}
    internal void Notify(Move cue)
    {
        if(cue==Move.Return){cues.Clear();Start(cue);return;}
        if(cue==Move.Inspect && Action is Move.Kick or Move.Juggle){Start(cue);return;}
        if(Free||IsSceneAction(Action)){Start(cue);return;}
        if(!cues.Contains(cue)&&cues.Count<3)cues.Enqueue(cue);
    }
    internal void Observe(Meter? meter)
    {
        if(meter==null || meter.Windows.Length==0)return;
        var low=meter.Windows.Any(w=>w.Left<10);
        var known=lowByKey.TryGetValue(meter.Key,out var previous);
        lowByKey[meter.Key]=low;
        if(low && !previous)Notify(Move.Low);
        if(known && !low && previous)Notify(Move.Cheer);
    }
    internal void Forget(string key)=>lowByKey.Remove(key);
    internal void Interact(Move action)
    {
        Touch();
        if(action==Move.Jump && Action is Move.Jump or Move.Cheer && Pose.Height>.05)
        {
            if(!cues.Contains(Move.Jump))cues.Enqueue(Move.Jump);
            return;
        }
        Start(action);
    }
    internal void Start(Move action)
    {
        if(IsSceneAction(action)){
            sceneClock=0;castX=X/Width;Look=X>Width*.5?-1:1;
        }
        Action=action;Age=0;shot=false;step=0;turnStart=-10;
        until=action switch{
            Move.Idle or Move.Sprint=>double.PositiveInfinity,
            _ when IsSceneAction(action)=>14,
            Move.Walk=>3.6,Move.Kick=>3.15,Move.Juggle=>3.25,Move.Stretch=>2.15,Move.Wave=>1.6,
            Move.Pocket=>2.55,Move.Jump=>1.08,Move.Pet=>1.85,Move.Nap=>13,Move.Dance or Move.Butterfly or Move.Bubble=>4,Move.Bow=>2,
            Move.Inspect=>1.9,Move.Low=>2.65,Move.Cheer=>2.16,Move.Return=>2.45,_=>1.5};
        if(action==Move.Idle){Schedule();if(cues.Count>0)Start(cues.Dequeue());return;}
        if(action==Move.Walk)
        {
            returning=X>Width*.72;
            goal=returning?Home:End;
            until=double.PositiveInfinity;
            if(!firstWalk)VaryStride();
            firstWalk=false;
        }
        if(action==Move.Pocket)Toy=rng.Next(3);
        if(action==Move.Nap)napAt=Time+100;
        if(action is Move.Kick or Move.Juggle)
        {
            Look=BallX<X?-1:1;
            if(action==Move.Juggle)Look=X<Width*.5?1:-1;
            goal=Math.Clamp(BallX-14*Look,Edge,End);
            until=10;
        }
        if(action==Move.Return){X=Home;Look=1;}
    }
    internal void TapBall()
    {
        Interact(Move.Kick);
        Look=BallX>=X?1:-1;Launch(BallX>Width*.5?-1:1);
    }
    void Launch(double sign)
    {
        shot=true;step=Age;
        DX=sign*Math.Clamp(Width*.71,175,405);DY=-58;
        until=Age+6.4;
        DustX=BallX;DustAt=Time;
    }
    void Travel(double to,double limit,double dt)
    {
        var fraction=Math.Clamp(Age/.24,0,1);
        var rate=limit*(.12+.88*fraction*fraction*(3-2*fraction));
        if(Action==Move.Walk)
        {
            rate*=Stride switch{
                WalkStyle.Stroll=>.94+.10*Math.Cos(Age*1.9),
                WalkStyle.Skip=>1+.19*Math.Sin(WalkCycle*2),
                _=>1+.04*Math.Sin(Age*2.9)
            };
            rate*=.29+.71*Math.Min(1,Math.Abs(to-X)/17);
            if(returning&&turnStart>=0)rate*=.22+.78*Math.Clamp((Age-turnStart-.56)/.17,0,1);
        }
        var distance=Math.Clamp(to-X,-rate*dt,rate*dt);
        X=Math.Clamp(X+distance,Edge,End);
        if(Math.Abs(distance)>.001)
        {
            Look=Math.Sign(distance);double frequency=Action!=Move.Walk?.211:Stride switch{
                WalkStyle.Stroll=>.36,WalkStyle.Skip=>.275,WalkStyle.Jog=>.24,_=>.318
            };
            WalkCycle+=Math.Abs(distance)*frequency;
            Speed=Math.Abs(distance)/dt;
        }
    }
    internal void Advance(double seconds,bool realtime=false)
    {
        while(seconds>1e-8)
        {
            var dt=Math.Min(1d/120,seconds);
            double pace=realtime?Options.MotionRate:1;
            bool story=Weather.Step(this,dt*pace);
            UpdateScene(dt*pace);
            bool paced=story||IsSceneAction(Action)||Action is Move.Bow or Move.Dance or Move.Bubble or Move.Butterfly or Move.Walk or Move.Kick or Move.Juggle || Action==Move.Idle&&(DX!=0||DY!=0);
            var motion=paced?dt*pace:dt;
            if(!story)Tick(motion);
            Pose.Update(this,motion);
            seconds-=dt;
        }
    }
    void Tick(double dt)
    {
        Time+=dt;Age+=dt;Speed=0;
        if(Age>=until)
        {
            if(Action==Move.Juggle){DX=0;DY=0;BallY=Floor-Radius;}
            Start(cues.Count>0?cues.Dequeue():Move.Idle);
        }
        if(Action==Move.Idle)
        {
            if(Weather.Cue!=null)return;
            if(X>Home+34 && Age>.7 && Pointer<0)
            {
                Start(Move.Walk);goal=Home;returning=true;
            }
            if(Time>=napAt && Time-lastTouch>=100)Start(Move.Nap);
            else if(Time>=nextIdle && Pointer<0)
                Start(firstWalk?Move.Walk:rng.Next(11) switch{6=>Move.Dance,7=>Move.Bubble,8=>Move.Butterfly,9=>Move.Bow,0=>Move.Stretch,1 or 2=>Move.Kick,3=>Move.Juggle,_=>Move.Walk});
        }
        if(Action==Move.Walk && !Turning)
        {
            Travel(goal,WalkPace,dt);
            // Nudge the ball with the leading foot.
            if((BallX-X)*Look is >0 and <14 && BallY>24 && Math.Abs(DX)<WalkPace){DX=Look*WalkPace*1.35;DY=-14;}
            if(Math.Abs(X-goal)<.1)
            {
                if(!returning){returning=true;goal=Home;turnStart=Age;VaryStride();}
                else until=Age+.001;
            }
        }
        if(Action==Move.Sprint){WalkCycle+=dt*17;Ground+=Look*dt*75;Speed=48;}
        if(Action==Move.Kick)
        {
            if(!shot)
            {
                Travel(goal,146,dt);
                if(Math.Abs(X-goal)<.3&&Age>.24)
                {
                    Look=BallX<X?-1:1;
                    BallX=Math.Clamp(X+Look*13,BallEdge,Width-BallEdge);BallY=Floor-Radius;
                    Launch(Look);
                }
            }
            else if(Age-step>.18)
            {
                var side=BallX>X?1:-1;
                if(Math.Abs(BallX-X)>16)Travel(BallX-14*side,130,dt);
                else if(Age-step>1.7 && Math.Abs(DX)<26 && BallY>24)Start(Move.Juggle);
            }
        }
        if(Action==Move.Juggle)
        {
            if(!shot)
            {
                Look=BallX>=X?1:-1;
                Travel(Math.Clamp(BallX-13*Look,Edge,End),140,dt);
                if(Math.Abs(BallX-X)<15)
                {
                    Look=BallX>=X?1:-1;
                    if(X+Look*13<BallEdge||X+Look*13>Width-BallEdge)Look=-Look;
                    shot=true;step=Age;until=Age+3.25;DY=-55;BallY=Floor-Radius;
                }
            }
            if(shot){BallX=X+Look*13;DX=0;Angle+=dt*206;}
        }
        if(DX!=0||DY!=0)
        {
            BallX+=DX*dt;Angle+=DX*dt/Radius*180/Math.PI;
            DY+=89*dt;BallY+=DY*dt;
            if(BallX<BallEdge||BallX>Width-BallEdge){BallX=Math.Clamp(BallX,BallEdge,Width-BallEdge);DX*=-.76;}
            if(BallY<Radius+1){BallY=Radius+1;DY=Math.Abs(DY)*.7;}
            if(BallY>=Floor-Radius)
            {
                BallY=Floor-Radius;
                if(Action==Move.Juggle && shot && Age<until-.25){DY=-55;step=Age;}
                else
                {
                    if(DY>9){DustX=BallX;DustAt=Time;}
                    DY=DY>7?-DY*.53:0;
                    DX*=DY==0?Math.Exp(-dt*5):.78;
                    if(Math.Abs(DX)<1)DX=0;
                }
            }
        }
        if(Free && Action!=Move.Walk && DX==0&&DY==0&&Math.Abs(BallX-X)<14)
            DX=X<Width*.5?40:-40;
    }
    internal double LiftFoot=>Action is Move.Kick or Move.Juggle && shot?Math.Max(0,1-(Age-step)*4.5):0;
}
