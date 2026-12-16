using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Media;

namespace CodexSwitch;
internal sealed partial class Playfield:FrameworkElement
{
    readonly DispatcherTimer clock=new(DispatcherPriority.Background);
    readonly Stopwatch elapsed=new();
    readonly Stopwatch hold=new();
    internal readonly PlayState Model;
    internal readonly LiveBackdrop BackdropLayer;
    static readonly GlassOptions DefaultOptics=new();
    GlassOptions StripSettings=>Model.Options.Glass??DefaultOptics;
    GlassOptions StripOptics()=>StripSettings.StripFrost?StripSettings with{BackdropTransparency=StripSettings.StripAlpha}:StripSettings;
    bool pressed,holding,dragging;
    int greetings;
    double singleAt=-1,hoverAt=-5,fade=1,inputTime;
    Sky currentSky,previousSky;
    bool initialized;
    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
    internal Playfield(int? seed=null)
    {
        Model=new PlayState(seed);
        BackdropLayer=new LiveBackdrop(this,true,()=>Model.Options.Cartoon&&(StripSettings.StripFrost||Story.Style==Backdrop.Glass),
            StripOptics,InvalidateVisual);
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        Focusable=false;ClipToBounds=true;Cursor=Cursors.Hand;
        IsVisibleChanged+=(_,_)=>Run(IsVisible);
        Unloaded+=(_,_)=>Run(false);
        clock.Tick+=(_,_)=>Frame();
        MouseMove+=(_,e)=>Hover(e.GetPosition(this));
        MouseLeave+=(_,_)=>Model.Pointer=-1;
        MouseLeftButtonDown+=Down;
        MouseLeftButtonUp+=Up;
        LostMouseCapture+=(_,_)=>{pressed=Model.Pose.Pressed=false;hold.Reset();};
        System.Windows.Automation.AutomationProperties.SetName(this,Ui.Pick("哆啦 A 梦，单击跳跃、双击掏口袋、长按摸头，点足球踢球","Doraemon. Click to jump, double-click for a prop, hold to pet or click the ball to kick."));
    }
    internal bool Running=>clock.IsEnabled;
    internal event Action? InkChanged;
    internal bool NightInk=> (fade<.5?previousSky:currentSky) is Sky.Night or Sky.Midnight;
    protected override void OnRenderSizeChanged(SizeChangedInfo change)
    {
        base.OnRenderSizeChanged(change);
        Model.Resize(change.NewSize.Width);
    }
    internal void Configure(PlayOptions value)
    {
        var oldStyle=Story.Style;
        var priorLayer=IsVisible && Model.Options.Style!=value.Style?CaptureScenery():null;
        Model.Configure(value);
        if(oldStyle!=Story.Style)BeginBlend(priorLayer);
        BackdropLayer.Refresh();
        ChangeSky(Story.Scene(Model.Options,DateTime.Now.Hour));
        Run(IsVisible);
        InvalidateVisual();
    }
    internal void ChangeSky(Sky sky)
    {
        if(!initialized){currentSky=previousSky=sky;initialized=true;InkChanged?.Invoke();return;}
        if(currentSky==sky)return;
        previousSky=currentSky;currentSky=sky;fade=0;
    }
    internal void Run(bool on)
    {
        if(!on||!Model.Options.Cartoon||!IsVisible)
        {
            clock.Stop();elapsed.Reset();singleAt=-1;Model.Pointer=-1;
            if(IsMouseCaptured)ReleaseMouseCapture();
            if(dragging)Sprint(0);
            return;
        }
        if(!clock.IsEnabled){elapsed.Restart();clock.Start();}
        SetRate();
    }
    void SetRate()
    {
        var interval=TimeSpan.FromMilliseconds(1000d/Model.Options.Rate(Model.Busy||pressed||singleAt>=0||fade<1||outgoing!=null));
        if(clock.Interval!=interval)clock.Interval=interval;
    }
    void Frame()
    {
        if(!IsVisible){Run(false);return;}
        double dt=Math.Clamp(elapsed.Elapsed.TotalSeconds,0,.15);elapsed.Restart();
        ChangeSky(Story.Scene(Model.Options,DateTime.Now.Hour));
        Step(dt,true);
        if(pressed && !holding && hold.ElapsedMilliseconds>=460)
        {
            holding=true;singleAt=-1;Act(Move.Pet);
        }
        SetRate();
    }
    internal void Step(double dt,bool realtime=false)
    {
        var old=NightInk;
        fade=Math.Min(1,fade+dt/1.8);
        if(old!=NightInk)InkChanged?.Invoke();
        inputTime+=dt;
        var prior=Story.Style;
        AdvanceBlend(dt);
        var priorLayer=Story.NearChange(dt*(realtime?Model.Options.MotionRate:1)) &&
            (Story.Cue==null||Model.Free||Story.Cue==Model.Action)?CaptureScenery():null;
        Model.Advance(dt,realtime);
        if(prior!=Story.Style)
        {
            BeginBlend(priorLayer);
            BackdropLayer.Refresh();
            InkChanged?.Invoke();
        }
        if(singleAt>=0 && inputTime>=singleAt){singleAt=-1;Act(Move.Jump);}
        InvalidateVisual();
    }
    internal void SetScene(Sky sky)
    {
        previousSky=currentSky=sky;initialized=true;fade=1;
        InkChanged?.Invoke();InvalidateVisual();
    }
    internal void Alert(Move cue)
    {
        if(!Model.Options.Cartoon)return;
        Model.Notify(cue);
        SetRate();
    }
    internal void OnMeter(Meter? meter)
    {
        if(Model.Options.Cartoon)Model.Observe(meter);
    }
    internal void Sprint(int facing)
    {
        if(facing==0)
        {
            if(dragging){dragging=false;Model.Start(Move.Idle);}
            return;
        }
        if(!dragging){dragging=true;Model.Interact(Move.Sprint);}
        Model.Look=Math.Sign(facing);
        SetRate();
    }
    void Act(Move action)
    {
        Model.Interact(action);SetRate();
        if(Model.Options.Sound&&IsVisible)Chime.Play(action==Move.Pocket);
    }
    internal void Hover(Point point)
    {
        Model.Pointer=point.X;
        Model.Touch();
        if(Math.Abs(point.X-Model.X)<52&&!pressed&&!dragging&&Model.Free&&inputTime-hoverAt>4)
        {
            hoverAt=inputTime;Model.Start(++greetings%2==0?Move.Bow:Move.Wave);SetRate();
        }
    }
    internal bool IsBall(Point p)=>Model.BallShown && (p-new Point(Model.BallX,Model.BallY)).Length<=6.2;
    internal bool IsBot(Point p)=>Math.Abs(p.X-ActorX)<=13 && p.Y>=1&&p.Y<=36;
    void Down(object sender,MouseButtonEventArgs e)
    {
        e.Handled=true;
        var p=e.GetPosition(this);
        Press(p,e.ClickCount);
        if(pressed)CaptureMouse();
    }
    internal void Press(Point p,int count)
    {
        Model.Touch();
        if(IsBall(p))
        {
            singleAt=-1;Model.TapBall();SetRate();
            if(Model.Options.Sound&&IsVisible)Chime.Play(false);
            return;
        }
        if(!IsBot(p))return;
        if(count>1||singleAt>=0)
        {
            pressed=false;singleAt=-1;Act(Story.Cue??Move.Pocket);return;
        }
        pressed=Model.Pose.Pressed=true;holding=false;hold.Restart();SetRate();
    }
    internal void Release(Point p,bool longPress=false)
    {
        if(pressed&&!holding&&IsBot(p))
        {
            if(longPress||hold.ElapsedMilliseconds>=460)Act(Move.Pet);
            else singleAt=inputTime+Math.Min(.24,GetDoubleClickTime()/1000.0);
        }
        pressed=Model.Pose.Pressed=false;hold.Reset();
    }
    void Up(object sender,MouseButtonEventArgs e)
    {
        e.Handled=true;
        Release(e.GetPosition(this));
        if(IsMouseCaptured)ReleaseMouseCapture();
    }
    static class Chime
    {
        static readonly SoundPlayer tap=Tone(550),magic=Tone(850);
        static SoundPlayer Tone(int frequency)
        {
            const int rate=22050, n=3200;
            var memory=new MemoryStream();
            using(var w=new BinaryWriter(memory,Encoding.ASCII,true))
            {
                w.Write("RIFF"u8);w.Write(n*2+36);w.Write("WAVEfmt "u8);w.Write(16);w.Write((short)1);w.Write((short)1);
                w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);
                w.Write("data"u8);w.Write(n*2);
                for(int i=0;i<n;i++)
                {
                    var t=i/(double)rate;
                    w.Write((short)(4100*Math.Sin(2*Math.PI*frequency*t*(1+1.5*t))*Math.Exp(-27*t)*Math.Min(1,i/75d)));
                }
            }
            memory.Position=0;
            return new SoundPlayer(memory);
        }
        internal static void Play(bool high)
        {
            try{(high?magic:tap).Play();}catch{}
        }
    }
}
