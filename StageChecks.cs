using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace CodexSwitch;

static partial class StageChecks
{
    internal static void Run(Bar bar,MainWindow manager,string vault,Action<bool,string> check)
    {
        bool export=Environment.GetEnvironmentVariable("CODEX_SWITCH_PREVIEW")=="1";
        check(Playfield.ArtReady(),"four embedded offline sprites");
        var prefs=new BarPreferences(-34,new string('C',64),"#FFF3EA",true,new(false,Activity.Lively,Scenery.Night,Quality.Smooth,true));
        prefs.Write(vault);
        check(BarPreferences.Read(vault)==prefs,"appearance, sound, original color and position saved together");
        File.WriteAllText(Path.Combine(vault,"bar.json"),"""{"Offset":19,"Hidden":false,"Background":"#404040"}""");
        check(BarPreferences.Read(vault).Animation==null && BarPreferences.Read(vault).Offset==19,"v1.7.1 preferences remain readable");
        var opt=new PlayOptions(Style:Backdrop.Mist);
        var glassDefaults=new GlassOptions();
        check(BarPreferences.Read(vault).Animation==null&&glassDefaults.Transparency==65&&glassDefaults.Rim==RimLight.Soft&&glassDefaults.Power==LensPower.Standard,"glass defaults with older preferences");
        var custom=prefs with {Animation=opt with {Glass=new(77,LensPower.Strong,RimLight.Bright,false,false)}};
        custom.Write(vault);
        check(BarPreferences.Read(vault)==custom,"per-user glass preference roundtrip");
        check(new GlassOptions(-10).Normalize().Transparency==0&&new GlassOptions(170).Normalize().Transparency==100,"transparency range constrained");
        check(opt.Cartoon&&!opt.Sound&&opt.Rate(false)==12&&opt.Rate(true)==30,"natural, muted and standard defaults");
        check(new[]{5,6,8,9,16,17,18,19,22,23,0}.Select(opt.At).SequenceEqual(new[]{Sky.Midnight,Sky.Dawn,Sky.Dawn,Sky.Day,Sky.Day,Sky.Sunset,Sky.Sunset,Sky.Night,Sky.Night,Sky.Midnight,Sky.Midnight}),"local time scene boundaries");
        check((opt with{Scenery=Scenery.Day}).At(22)==Sky.Day && (opt with{Quality=Quality.Smooth}).Rate(true)==60 &&
            (opt with{Quality=Quality.Saver}).Rate(false)==6,"manual scene and animation quality");
        var field=new Playfield(77);
        field.Configure(opt);field.Measure(new Size(590,38));field.Arrange(new Rect(0,0,590,38));
        var state=field.Model;
        var bot=new Point(53,19);
        field.Hover(bot);
        check(state.Action==Move.Wave,"approach triggers a wave");
        field.Press(bot,1);field.Release(bot);field.Step(1.1);
        check(state.Action==Move.Jump,"single tap triggers jump after double-click interval");
        field.Press(bot,1);field.Release(bot);field.Step(.05);
        field.Press(bot,2);field.Release(bot);field.Step(.95);
        check(state.Action==Move.Pocket,"double-click suppresses single-click");
        field.Press(bot,1);field.Release(bot,true);
        check(state.Action==Move.Pet,"press and hold");
        field.Press(bot,1);field.Release(bot);field.Run(false);field.Step(1.1);
        check(state.Action!=Move.Jump && !field.Running,"hide cancels pending tap and timer");
        field.Press(new Point(78,28),1);field.Step(.23);
        check(state.Action==Move.Kick&&state.DY<0&&state.Angle!=0,"football launches and spins");
        bool bounced=false,wall=false;
        for(int i=0;i<560;i++)
        {
            double dy=state.DY,dx=state.DX;
            field.Step(1d/120);
            if(dy>0&&state.DY<0)bounced=true;
            if(dx*state.DX<0)wall=true;
            if(state.BallX<6||state.BallX>584||state.BallY<PlayState.Radius||state.BallY>PlayState.Floor-PlayState.Radius+.01)
                throw new Guard("ball escaped stage");
        }
        check(bounced&&wall && (state.Action==Move.Juggle||state.DY==0),"gravity, boundary collision and follow-up juggling");
        for(int i=0;i<50;i++){field.Sprint(i%2==0?1:-1);field.Step(.01);}
        check(state.Action==Move.Sprint,"rapid drag reversals");
        field.Sprint(0);check(state.Action==Move.Idle,"release stops running");
        var quiet=new PlayState(2);quiet.Configure(new(Activity:Activity.Quiet,Style:Backdrop.Mist));quiet.Advance(78);
        check(quiet.Action==Move.Idle,"quiet mode suppresses automatic play");
        quiet.Advance(36);check(quiet.Action==Move.Nap,"idle nap");
        var viewer=new PlayState(8);
        viewer.Advance(14);check(viewer.Action==Move.Idle,"natural mode first 14 seconds idle");
        double t=14;
        while(viewer.Action==Move.Idle&&t<31){viewer.Advance(.05);t+=.05;}
        check(t>=15 && t<=30.1,"natural spontaneous play in requested interval");
        foreach(int span in new[]{339,590})
        foreach(var gait in Enum.GetValues<WalkStyle>())
        {
            var walk=new PlayState(4);
            walk.Configure(new(Style:Backdrop.Mist,Walking:gait));
            walk.Resize(span);walk.Start(Move.Walk);
            var max=walk.X;
            for(int n=0;n<(gait==WalkStyle.Regular?1840:2880)&&walk.Action==Move.Walk;n++)
            {
                walk.Advance(1d/80);
                max=Math.Max(max,walk.X);
                if(walk.X<44||walk.X>span-44||walk.BallX<35||walk.BallX>span-35)throw new Guard("outside bar");
            }
            check(max>=span-45&&walk.X<70&&walk.Action==Move.Idle,$"{gait} walks to right edge and returns left at {span}");
            if(gait!=WalkStyle.Varied)continue;
            check(walk.Stride!=WalkStyle.Regular,"return trip changes gait");
            var rear=new PlayState(17);rear.Resize(span);rear.Start(Move.Walk);
            for(int n=0;n<1250&&!rear.Turning;n++)rear.Advance(.01);
            check(rear.Turning&&rear.X>span-46,"rear view during turn at "+span);
            walk.Start(Move.Walk);walk.Advance(2);walk.Resize(span==590?339:590);
            check(walk.X<=walk.Width-15 && walk.BallX<=walk.Width-6,"resize during movement");
        }
        Meter Reading(string key,int left)=>new(key,DateTimeOffset.Now,[new QuotaWindow(300,left,null)]);
        var q=new PlayState(51);
        q.Observe(Reading("A",10));check(q.Action==Move.Idle,"10 percent is not below threshold");
        q.Observe(Reading("A",9));check(q.Action==Move.Low,"low quota warning");
        q.Advance(3);q.Observe(Reading("A",8));q.Observe(Reading("B",88));check(q.Action==Move.Idle,"no repeated or cross-profile warning");
        q.Observe(Reading("A",84));check(q.Action==Move.Cheer,"quota recovered");
        q.Notify(Move.Return);check(q.Action==Move.Return,"switch success takes priority");
        var props=new HashSet<int>();
        for(int i=0;i<40;i++){state.Interact(Move.Pocket);props.Add(state.Toy);}
        check(props.Count==3,"all pocket toys reachable");
        var root=(FrameworkElement)bar.Content;
        bar.ApplyOptions(opt with{Cartoon=false},false);
        check(!bar.Playfield.Running&&bar.Width==590&&bar.StageHost.Visibility==Visibility.Collapsed,"original theme no stage or animation");
        bar.ApplyOptions(opt,false);
        foreach(var (host,width) in new[]{(1250,590),(975,590),(850,339),(423,339)})
        {
            bar.SizeFor(host);
            Render(root,width,38,1);
            check(bar.Width==width&&Math.Abs(bar.Playfield.ActualWidth-width)<=.5&&bar.Height==38&&bar.Playfield.Model.Width==bar.Playfield.ActualWidth,$"panorama spans {width} without added width at {host}");
            check(bar.FiveButton.TranslatePoint(default,root).X<=1&&bar.WeekButton.TranslatePoint(default,root).X>=width-30,"liquid columns at opposite ends");
            check(!bar.FiveColumn.IsHitTestVisible&&!bar.WeekColumn.IsHitTestVisible,"gauges preserve button hit targets");
            foreach(double scale in new[]{1,1.25,1.5,2})
            {
                var frame=Render(root,width,38,scale);
                foreach(var button in new[]{bar.FiveButton,bar.WeekButton})
                {
                    var point=button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),root);
                    bar.Playfield.Model.X=point.X;
                    bar.Playfield.Step(.02);
                    Render(root,width,38,scale);
                    var hit=VisualTreeHelper.HitTest(root,point)?.VisualHit;
                    while(hit!=null && hit!=button)hit=VisualTreeHelper.GetParent(hit);
                    if(hit!=button||point.X<0 || point.X>=width)throw new Guard($"button {button.Name} at {point} not reachable, width {width} scale {scale}");
                }
                if(VisualTreeHelper.HitTest(root,new Point(42,19))?.VisualHit!=bar.Playfield)throw new Guard("stage click target missing");
                bar.Playfield.Model.X=width*.5;
                bar.Playfield.Step(.02);
                if(export && (host==1250||host==850))Png(Render(root,width,38,scale),"obj/scale-"+width+"-"+(int)(scale*100)+".png");
            }
        }
        check(true,"100/125/150/200% control priority with actor behind every button");
        var savedBar=BarPreferences.Read(vault);
        foreach(var pct in new[]{70,100,130,180})
        {
            bar.SetTestScale(pct);
            bar.SizeFor(1600);
            var image=Render(root,(int)Math.Ceiling(bar.Width),(int)Math.Ceiling(bar.Height),1.5);
            check(Math.Abs(bar.Width-590*pct/100d)<.01 && Math.Abs(bar.Height-38*pct/100d)<.01 && Math.Abs(bar.Playfield.ActualWidth-590)<1,"scaled canvas maintains scene coordinates "+pct);
            foreach(var control in new FrameworkElement[]{bar.FiveButton,bar.WeekButton})
            {
                var location=control.TranslatePoint(new Point(control.ActualWidth*.5,control.ActualHeight*.5),root);
                var hit=VisualTreeHelper.HitTest(root,location)?.VisualHit;
                while(hit!=null && hit!=control)hit=VisualTreeHelper.GetParent(hit);
                if(hit!=control)throw new Guard($"scaled target failed {control.Name} {pct}");
            }
        }
        check(BarPreferences.Read(vault)==savedBar,"layout tests isolated from saved placement");
        bar.SetTestScale(100);
        foreach(int span in new[]{850,1250})
        {
            bar.SetFolded(true,false);
            bar.SizeFor(span);bar.MiniFrame();
            var image=Render(root,38,38,3);
            check(bar.Width==38&&bar.Height==38&&bar.FiveButton.Visibility==Visibility.Collapsed&&
                bar.WeekButton.Visibility==Visibility.Collapsed&&bar.StageHost.Visibility==Visibility.Collapsed&&
                bar.MiniActor.Source!=null,"fold to pet only "+span);
            if(export)Png(image,"obj/folded.png");
            bar.SetFolded(false,false);bar.SizeFor(span);
            check(bar.Width==(span==850?339:590)&&bar.MiniButton.Visibility==Visibility.Collapsed,"restore bar "+span);
        }
        var foldedPrefs=savedBar with{Folded=true};
        check(JsonSerializer.Deserialize<BarPreferences>(JsonSerializer.Serialize(foldedPrefs))==foldedPrefs,"fold preference");
        TestBlends(check,export);
        bar.SizeFor(1250);
        Render(root,590,38,1.5);
        var probeColumn=new LiquidColumn();
        foreach(var p in new[]{0,1,20,50,75,99,100})
        {
            var levels=new Meter("test",DateTimeOffset.Now,[new(10080,100-p,null),new(300,p,null)]);
            probeColumn.Set(levels,false,new());
            check(Math.Abs(probeColumn.Level-p/100d)<.0001&&LiquidColumn.Select(levels,true)?.Left==100-p,"independent levels "+p);
        }
        probeColumn.Set(new Meter("week",DateTimeOffset.Now,[new(10080,85,null)]),false,new());
        check(probeColumn.Left==null,"missing five-hour window not confused with weekly");
        probeColumn.Set(Reading("stale",45),true,new());
        check(probeColumn.Stale&&probeColumn.Left==45,"stale level distinguished");
        check(LiquidColumn.ColorFor(true)!=LiquidColumn.ColorFor(false),"distinct gauge colors");
        foreach(double scale in new[]{.7,1,1.5,2}){
            var images=new HashSet<string>();
            foreach(int percent in new[]{-1,0,1,10,50,99,100}){
                probeColumn.Set(percent<0?null:Reading("ring",percent),false,new());
                var ring=Render(probeColumn,24,24,scale);
                byte[] data=new byte[ring.PixelWidth*ring.PixelHeight*4];
                ring.CopyPixels(data,ring.PixelWidth*4,0);
                images.Add(Convert.ToBase64String(data));
            }
            check(images.Count==7,"distinct unknown, empty, partial and full rings at "+scale);
        }
        check(JsonSerializer.Deserialize<PlayOptions>("{}")!.MotionRate==.60,"old preferences default to relaxed rate");
        foreach(var pace in Enum.GetValues<Pace>())
        {
            var actual=new PlayState(4);
            actual.Configure(new(Style:Backdrop.Mist,Pace:pace));actual.Start(Move.Walk);
            actual.Advance(2,true);double rate=actual.Options.MotionRate;
            check(Math.Abs(actual.Age-2*rate)<.001,"walk motion rate "+pace);
            actual.TapBall();actual.Advance(.2,true);
            check(Math.Abs(actual.Age-.2*rate)<.001,"ball motion rate "+pace);
            actual.Start(Move.Jump);actual.Advance(.3,true);
            check(Math.Abs(actual.Age-.3)<.001,"jump input unaffected "+pace);
            foreach(var background in new[]{Backdrop.Snow,Backdrop.Rain})
            {
                actual=new PlayState(4);actual.Configure(new(Style:background,Pace:pace));
                actual.Advance(21/rate,true);
                check(Math.Abs(actual.Weather.Clock-21)<.001&&actual.Weather.Performing,"paced "+background+" "+pace);
            }
        }
        bar.ApplyOptions(opt,false);
        check(!bar.Playfield.Running,"unshown window has no animation timer");
        foreach(var move in Enum.GetValues<Move>()){state.Start(move);field.Step(.41);Render(field,590,38,1.5);}
        check(true,"all action poses rendered");
        foreach(var sky in Enum.GetValues<Sky>())
        {
            bar.Playfield.SetScene(sky);
            bar.Playfield.Model.X=290;bar.Playfield.Step(.02);
            var scene=Render(root,590,38,1.5);
            if(export)Png(scene,"obj/sky-"+sky+".png");
            check(bar.Playfield.NightInk==(sky is Sky.Night or Sky.Midnight)&&bar.FiveButton.IsEnabled&&bar.WeekButton.IsEnabled,"overlay and contrast theme "+sky);
        }
        CheckMovement(check,export);
        CheckActing(check,export);
        CheckWeather(bar,check,export);
        if(export&&Environment.GetEnvironmentVariable("COLUMN_DEMO")=="1")ColumnMovie(bar);
        if(export){Turnaround();if(Environment.GetEnvironmentVariable("STILL_ONLY")!="1")Showcase(bar);}
    }
    static void ColumnMovie(Bar bar)
    {
        var f=bar.Playfield;
        using var output=new BinaryWriter(File.Create("obj/slow-demo.gif"));
        bool first=true;
        var synthetic=File.Exists("obj/optics.bgra")?BitmapSource.Create(590,38,96,96,PixelFormats.Bgra32,null,File.ReadAllBytes("obj/optics.bgra"),590*4):null;
        void Clip(Backdrop style,double start,int frames,Move move=Move.Idle,WalkStyle gait=WalkStyle.Varied)
        {
            bar.ApplyOptions(new(Style:style,Activity:Activity.Quiet,Walking:gait,Glass:new(StripFrost:true,StripAlpha:100,Rim:RimLight.Bright)),false);
            var m=f.Model;
            m.Weather.Seek(0);m.Start(Move.Idle);m.X=54;m.BallX=79;
            m.BallY=PlayState.Floor-PlayState.Radius;m.DX=m.DY=0;m.Look=1;
            f.SetScene(Sky.Day);
            if(start>0)f.Step(start);
            if(move==Move.Walk)m.Start(move);
            if(move==Move.Kick)m.TapBall();
            for(int i=0;i<frames;i++)
            {
                f.Step(.08,true);
                var frame=Render((FrameworkElement)bar.Content,590,38,1);
                if(synthetic!=null)
                {
                    var view=new DrawingVisual();
                    using(var d=view.RenderOpen())
                    {
                        var area=new Rect(0,0,590,38);
                        d.PushClip(new RectangleGeometry(area,19,19));
                        d.DrawRectangle(Brushes.WhiteSmoke,null,area);
                        for(int k=0;k<7;k++)
                            d.DrawRectangle(k%2==0?Brushes.LightSteelBlue:Brushes.SlateGray,null,new Rect(94*k,0,94,38));
                        d.PushOpacity(Playfield.FilterOpacity(1));
                        d.DrawImage(synthetic,area);d.Pop();
                        d.DrawImage(frame,area);d.Pop();
                    }
                    frame=new RenderTargetBitmap(590,38,96,96,PixelFormats.Pbgra32);frame.Render(view);
                    if(i==14 && move==Move.Walk)Png(frame,$"obj/lens-{style}.png");
                }
                WriteFrame(output,frame,first,8);
                first=false;
            }
        }
        if(Environment.GetEnvironmentVariable("ACTING_ONLY")=="1")
        {
            Clip(Backdrop.Fireworks,0,294);
            Clip(Backdrop.Mist,0,166);
            foreach(var mode in new[]{Backdrop.Garden,Backdrop.Orchestra,Backdrop.Rainbow}.Concat(Weather.Extras))
                Clip(mode,0,mode==Backdrop.Train?230:125);
            output.Write((byte)0x3B);
            bar.ApplyOptions(new(Style:Backdrop.Mist),false);
            return;
        }
        foreach(var mode in Weather.Extras)Clip(mode,0,mode==Backdrop.Train?238:128);
        if(Environment.GetEnvironmentVariable("EXTRAS_ONLY")=="1")
        {
            output.Write((byte)0x3B);
            bar.ApplyOptions(new(Style:Backdrop.Mist),false);
            return;
        }
        Clip(Backdrop.Snow,24,65);
        Clip(Backdrop.Garden,0,140);
        Clip(Backdrop.Orchestra,0,112);
        Clip(Backdrop.Fireworks,0,108);
        Clip(Backdrop.Rainbow,0,100);
        if(Environment.GetEnvironmentVariable("STORIES_ONLY")=="1")
        {
            output.Write((byte)0x3B);
            bar.ApplyOptions(new(Style:Backdrop.Mist),false);
            return;
        }
        Clip(Backdrop.Ocean,0,42,Move.Walk,WalkStyle.Stroll);
        Clip(Backdrop.Blossom,0,42,Move.Walk,WalkStyle.Regular);
        Clip(Backdrop.Aurora,0,42,Move.Walk,WalkStyle.Skip);
        Clip(Backdrop.Lanterns,0,42,Move.Walk,WalkStyle.Jog);
        Clip(Backdrop.Blossom,0,82,Move.Butterfly);
        Clip(Backdrop.Ocean,0,82,Move.Bubble);
        Clip(Backdrop.Aurora,0,82,Move.Dance);
        Clip(Backdrop.Lanterns,0,42,Move.Bow);
        Clip(Backdrop.Mist,0,40,Move.Walk);
        Clip(Backdrop.Mist,0,55,Move.Kick);
        Clip(Backdrop.Snow,6,45);
        Clip(Backdrop.Snow,20,50);
        Clip(Backdrop.Snow,28,85);
        Clip(Backdrop.Rain,9,50);
        Clip(Backdrop.Rain,16,50);
        output.Write((byte)0x3B);
        bar.ApplyOptions(new(Style:Backdrop.Mist),false);
    }

    static void WeatherMovie(Bar bar)
    {
        var f=bar.Playfield;
        var root=(FrameworkElement)bar.Content;
        using var output=new BinaryWriter(File.Create("obj/weather.gif"));
        bool first=true;
        var now=DateTimeOffset.Now;
        foreach(var style in new[]{Backdrop.Snow,Backdrop.Rain})
        {
            bar.ApplyOptions(new(Style:style,Activity:Activity.Quiet),false);
            f.Model.Start(Move.Idle);f.Model.X=53;f.Model.BallX=78;f.SetScene(Sky.Day);
            for(int i=0;i<330;i++)
            {
                f.Step(2d/15);
                if(i%8==0)bar.PreviewClock(now.AddSeconds(f.Model.Time));
                var frame=Render(root,590,38,1);
                WriteFrame(output,frame,first,i%3==0?6:7);first=false;
            }
        }
        output.Write((byte)0x3B);
        bar.ApplyOptions(new(Style:Backdrop.Mist),false);
    }
    internal static RenderTargetBitmap Render(FrameworkElement element,int w,int h,double scale)
    {
        element.Measure(new Size(w,h));element.Arrange(new Rect(0,0,w,h));element.UpdateLayout();
        var image=new RenderTargetBitmap((int)Math.Ceiling(w*scale),(int)Math.Ceiling(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        image.Render(element);return image;
    }
    static void Png(BitmapSource frame,string path)
    {
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(frame));using var f=File.Create(path);enc.Save(f);
    }
    static void CheckWeather(Bar bar,Action<bool,string> check,bool export)
    {
        var model=new PlayState(4);
        var actor=new Doraemon3D();
        foreach(double sign in new double[]{-1,1})
        {
            int least=int.MaxValue;
            foreach(double angle in new[]{.0,.36,.85,1.12,1.19,1.23,1.28})
            foreach(double gaze in new[]{-.95,0,.95})
            foreach(double tilt in new[]{-.12,0,.19})
            {
                model.Pose.Yaw=angle*sign;model.Pose.Glance=gaze;model.Pose.Nod=tilt;
                model.Pose.Gait=angle>1?1:0;
                actor.Render(model);
                least=Math.Min(least,Math.Min(actor.LeftPixels,actor.RightPixels));
            }
            check(least>12,$"both pupils visible during travel direction {sign}, minimum {least} samples");
        }
        var f=bar.Playfield;
        bar.ApplyOptions(new(Style:Backdrop.Glass,Glass:new(StripFrost:true,StripAlpha:100,Shine:true)),false);
        f.Model.Start(Move.Idle);f.Model.X=54;f.Model.BallX=79;
        byte[] RimSample(){
            var data=new byte[400*38*4];
            Render(f,590,38,1).CopyPixels(new Int32Rect(120,0,400,38),data,400*4,0);
            return data;
        }
        check(Playfield.FilterOpacity(1)<.3 && Playfield.FilterOpacity(0)==1 && Playfield.FilterOpacity(.5)>.6,"real window shows through maximum blur");
        var still=RimSample();
        f.Model.Pointer=280;f.Step(5);
        check(still.SequenceEqual(RimSample()),"glass stays stationary across time and pointer movement");
        f.Model.Pointer=-1;
        foreach(var mode in new[]{Backdrop.Mist,Backdrop.Ocean,Backdrop.Blossom,Backdrop.Aurora,Backdrop.Classic,Backdrop.Lanterns})
        {
            bar.ApplyOptions(new(Style:mode,Glass:new(StripFrost:true,StripAlpha:100,Rim:RimLight.Off)),false);
            f.SetScene(Sky.Day);f.Model.Start(Move.Idle);f.Model.X=54;f.Model.BallX=79;f.Step(.1);
            var pixels=new byte[590*38*4];
            Render(f,590,38,1).CopyPixels(pixels,590*4,0);
            int details=0,glass=0,peak=0;
            for(int j=4;j<35;j++)for(int i=100;i<550;i++)
            {
                var alpha=pixels[(j*590+i)*4+3];
                peak=Math.Max(peak,(int)alpha);if(alpha>=110)details++;if(alpha<105)glass++;
            }
            check(peak<=215,"no opaque scenery at full transmission "+mode);
            check(details>80 && glass>1000,$"visible details and transmissive sky at 100% {mode} {details} {glass}");
        }
        foreach(var mode in new[]{Backdrop.Snow,Backdrop.Rain})
        {
            bar.ApplyOptions(new(Style:mode,Glass:new(StripFrost:true,StripAlpha:100,Rim:RimLight.Off)),false);
            f.Model.Start(Move.Idle);f.Model.Weather.Seek(0);f.Step(16);
            var fill=RimSample();
            int exposed=0;
            for(int i=3;i<fill.Length;i+=4)if(fill[i]<200)exposed++;
            check(exposed>400*30,"transparent full weather "+mode);
        }
        foreach(var mode in Enum.GetValues<Backdrop>())
        {
            var selected=new PlayOptions(Style:mode,Activity:Activity.Quiet);
            bar.ApplyOptions(selected,false);
            f.SetScene(Sky.Day);
            f.Model.Start(Move.Idle);f.Model.X=53;f.Model.BallX=78;
            f.Model.Weather.Seek(0);
            f.Step(1);
            var shot=Render((FrameworkElement)bar.Content,590,38,1.5);
            if(export)Png(shot,$"obj/style-{mode}.png");
            if(mode==Backdrop.Clear)
            {
                byte[] pixel=new byte[4];
                shot.CopyPixels(new Int32Rect(165,23,1,1),pixel,4,0);
                check(pixel[3]<=2,"clear background alpha with input coverage");
            }
            check(!bar.Playfield.Running && (mode==Backdrop.Seasons?f.Model.Weather.Style!=mode:f.Model.Weather.Style==mode),"background "+mode);
            if(mode==Backdrop.Seasons)continue;
            if(f.Model.Weather.Cue is Move cue)
            {
                check(f.Model.Action==cue,"scene starts from gesture "+mode);
                f.Step(mode==Backdrop.Garden?5:mode==Backdrop.Fireworks?2.1:3);
                if(export)Png(Render((FrameworkElement)bar.Content,590,38,1.5),$"obj/story-{mode}.png");
                f.Press(new Point(f.Model.X,17),2);
                check(f.Model.SceneTime==0 && f.Model.Action==cue,"replay from character "+mode);
                f.Step(14.3);
                check(f.Model.SceneTime<.5 && f.Model.Action==cue,"scene loops "+mode);
                if(Weather.Extras.Contains(mode)){
                    f.Model.Resize(339);f.Model.X=289;
                    f.Model.Interact(cue);f.Step(2);
                    Render(f,339,38,1.25);
                    check(f.Model.Origin>260 && f.Model.Look<0 && f.Model.Action==cue,"narrow right-side cast "+mode);
                    Render(f,590,38,1);
                    check(f.ActualWidth==590 && f.Model.Width==590,"restore full width after narrow scene "+mode);
                }
            }
            if(mode is not (Backdrop.Snow or Backdrop.Rain))continue;
            for(int i=2;i<=44;i++)
            {
                f.Step(1);
                var w=f.Model.Weather;
                if(i==14&&mode==Backdrop.Snow)check(w.Snow>.99&&f.Drift(184)<3,"snow reaches upper rim");
                if(i==21&&mode==Backdrop.Snow)check(f.Drift(70)<4&&f.Drift(452)>30&&f.Model.Pose.Scoop>.8,"blade clears only travelled path");
                if(i==32&&mode==Backdrop.Snow)check(w.Build>.99&&Math.Abs(f.Model.X-w.End(f.Model.Width))<.01&&w.Snow<.000001,"snowman finishes on clear ground");
                if(i==22&&mode==Backdrop.Rain)check(w.Water>.99&&f.Model.Pose.Swim>.99&&f.Model.X>300,"filled rain pool and swim stroke");
                if(i==39&&mode==Backdrop.Rain)check(w.Water==0&&!w.Performing,"water drains and walker returns");
                if(export && i is 7 or 13 or 16 or 21 or 26 or 29 or 32 or 35 or 40)
                    Png(Render((FrameworkElement)bar.Content,590,38,1.5),$"obj/{mode}-{i}.png");
            }
        }
        foreach(var style in new[]{Backdrop.Snow,Backdrop.Seasons})
        {
            bar.ApplyOptions(new(Style:style,Glass:new(StripFrost:true,StripAlpha:100)),false);
            for(int i=0;i<27&&!f.Model.Weather.Winter;i++)f.Step(f.Model.Weather.Duration-f.Model.Weather.Clock+.01);
            check(f.Model.Weather.Winter,"snow available "+style);
            f.Model.Weather.Seek(0);f.Model.Start(Move.Idle);
            f.SetTint(new SolidColorBrush(Color.FromRgb(46,88,131)));
            f.Step(32);
            var flat=RimSample();
            bool exact=true;
            for(int i=0;i<flat.Length;i+=4)
                if(i/1600 is >3 and <34 && (flat[i]!=131||flat[i+1]!=88||flat[i+2]!=46||flat[i+3]!=255))exact=false;
            check(exact,"solid custom surface after clearing "+style);
        }
        f.SetTint(Brushes.White);
        bar.ApplyOptions(new(Style:Backdrop.Mist),false);
        var story=new PlayState(2);story.Configure(new(Style:Backdrop.Seasons,Activity:Activity.Quiet));
        Backdrop last=Backdrop.Seasons;
        for(int round=0;round<3;round++){
            var skies=new HashSet<Sky>();
            var seen=new HashSet<Backdrop>();
            int total=0;
            for(int n=0;n<27;n++){
                var w=story.Weather;
                var current=w.Style;
                check(current!=last,"no adjacent repeat "+round+" / "+n);
                last=current;
                if(current==Backdrop.Classic){
                    skies.Add(w.Scene(story.Options,11));
                    check(w.Scene(story.Options with{Scenery=Scenery.Night},11)==Sky.Night,"fixed nighttime");
                }
                seen.Add(current);
                total+=(int)w.Duration;
                story.Advance(w.Duration-w.Clock+.03);
            }
            check(seen.Count==Enum.GetValues<Backdrop>().Length-1 && skies.Count==5 && total==Weather.Period,"complete shuffle cycle "+round);
        }
        foreach(var mode in Bar.StyleList)
        {
            var saved=new BarPreferences(30,Animation:new(Style:mode.Mode),Down:3,Zoom:135);
            check(JsonSerializer.Deserialize<BarPreferences>(JsonSerializer.Serialize(saved))==saved,"persist style "+mode.Mode);
        }
        if(export && Environment.GetEnvironmentVariable("STILL_ONLY")!="1")WeatherMovie(bar);
    }
    static void CheckMovement(Action<bool,string> check,bool export)
    {
        var actor=new Playfield(9);actor.SetScene(Sky.Day);actor.Model.Start(Move.Jump);
        var view=new DrawingVisual();
        double height=0,top=38,baseY=0,previous=0;bool planted=true;
        using(var d=view.RenderOpen())
        {
            d.DrawRectangle(Brushes.AliceBlue,null,new Rect(0,0,420,146));
            for(int i=0;i<120;i++)
            {
                actor.Step(1d/120);
                var p=actor.Model.Pose;
                var mesh=actor.Character;
                mesh.Render(actor.Model);
                if(mesh.Covered<3200 || !double.IsFinite(p.Lift))throw new Guard("3D coverage");
                top=Math.Min(top,mesh.Crown);baseY=Math.Max(baseY,mesh.Sole);
                if(p.Height<.001 && (mesh.LeftGround>.2||mesh.RightGround>.2))planted=false;
                if(Math.Abs(p.Lift-previous)>.65)throw new Guard("jump discontinuity");
                previous=p.Lift;height=Math.Max(height,p.Height);
                if(i%10==0)DrawCell(d,actor,17+35*(i/10),4);
            }
            check(planted && height>3.65 && actor.Model.Pose.Height<.001,"jump contact, parabolic apex, landing");
            check(top>=1 && baseY<=34.6,"3D crown and soles inside stage throughout jump");
            actor.Model.Start(Move.Walk);
            actor.Step(.6);
            for(int i=0;i<12;i++){actor.Step(.03);DrawCell(d,actor,17+35*i,52);}
            for(int i=0;i<1250 && !actor.Model.Turning;i++)actor.Step(.01);
            for(int i=0;i<12;i++){actor.Step(.05);DrawCell(d,actor,17+35*i,100);}
            check(actor.Model.Pose.Yaw<-.6,"turn crosses rear view and changes direction");
        }
        if(export){var pic=new RenderTargetBitmap(1680,584,384,384,PixelFormats.Pbgra32);
            pic.Render(view);Png(pic,"obj/movement.png");}
        if(export && Environment.GetEnvironmentVariable("STILL_ONLY")!="1")CloseUp();
    }
    static void CloseUp()
    {
        using var output=new BinaryWriter(File.Create("obj/close-up.gif"));
        var actor=new Playfield(2);
        actor.Configure(new(Style:Backdrop.Mist));actor.SetScene(Sky.Day);
        bool first=true;
        foreach(var (action,count) in new[]{(Move.Wave,40),(Move.Jump,31),(Move.Idle,12),(Move.Jump,28),
            (Move.Walk,270),(Move.Pocket,66),(Move.Pet,44),(Move.Cheer,55)})
        {
            actor.Model.Start(action);
            for(int i=0;i<count;i++)
            {
                actor.Step(.04);
                var frame=new DrawingVisual();
                using(var d=frame.RenderOpen())
                {
                    d.DrawRectangle(Brushes.AliceBlue,null,new Rect(0,0,84,46));
                    d.DrawRectangle(Brushes.PaleTurquoise,null,new Rect(0,36.9,84,10));
                    double offset=actor.Model.Ground+actor.Model.X;
                    for(int x=0;x<=84;x+=12)d.DrawEllipse(Brushes.MediumTurquoise,null,new Point(x-offset%12,42),1.55,.5);
                    actor.DrawPortrait(d,42);
                }
                var bmp=new RenderTargetBitmap(336,184,384,384,PixelFormats.Pbgra32);
                bmp.Render(frame);
                WriteFrame(output,bmp,first,4);first=false;
            }
        }
        output.Write((byte)0x3B);
    }
    static void DrawCell(DrawingContext d,Playfield actor,double x,double y)
    {
        var pixels=actor.Character.Render(actor.Model).Clone();pixels.Freeze();
        d.DrawEllipse(new SolidColorBrush(Color.FromArgb(80,33,58,82)),null,new Point(x,y+34.4),actor.Model.Pose.Shadow*10,1.25);
        d.DrawImage(pixels,new Rect(x-18,y,36,38));
    }
    static void Turnaround()
    {
        var strip=new DrawingVisual();
        using(var d=strip.RenderOpen())
        {
            d.DrawRoundedRectangle(Brushes.AliceBlue,null,new Rect(0,0,322,46),5,5);
            int n=0;
            foreach(var pose in new[]{Move.Wave,Move.Walk,Move.Walk,Move.Walk,Move.Jump,Move.Pocket,Move.Low,Move.Nap})
            {
                var actor=new Playfield(0);
                actor.Configure(new(Style:Backdrop.Mist));actor.SetScene(Sky.Day);
                actor.Model.Start(pose);
                if(n==2)
                {
                    for(int k=0;k<1250&&!actor.Model.Turning;k++)actor.Model.Advance(.01);
                    actor.Model.Advance(.31);
                }
                else actor.Step(pose==Move.Pocket?1.5:.48);
                if(n==3)actor.Model.Pose.Yaw=-1.28;
                if(pose==Move.Pocket){actor.Model.Toy=0;actor.Step(.2);}
                if(pose==Move.Nap)actor.Step(2);
                actor.DrawPortrait(d,n*40+20);
                n++;
            }
        }
        var sprite=new RenderTargetBitmap(1288,184,384,384,PixelFormats.Pbgra32);sprite.Render(strip);
        Png(sprite,"obj/turnaround.png");
    }
    static void Showcase(Bar bar)
    {
        var f=bar.Playfield;
        Render((FrameworkElement)bar.Content,590,38,1);
        f.Model.X=53;f.Model.BallX=78;
        f.Configure(new(Style:Backdrop.Mist));
        f.SetScene(Sky.Dawn);
        var script=new (Move move,Sky sky,int frames)[]{
            (Move.Wave,Sky.Dawn,26),(Move.Walk,Sky.Day,169),(Move.Kick,Sky.Day,78),(Move.Juggle,Sky.Day,51),
            (Move.Pocket,Sky.Day,40),(Move.Jump,Sky.Sunset,16),(Move.Pet,Sky.Sunset,29),(Move.Inspect,Sky.Sunset,26),
            (Move.Low,Sky.Night,42),(Move.Cheer,Sky.Night,37),(Move.Nap,Sky.Midnight,46),(Move.Return,Sky.Midnight,39)
        };
        using var output=new BinaryWriter(File.Create("obj/panorama.gif"));
        using var compact=new BinaryWriter(File.Create("obj/panorama-small.gif"));
        bool first=true;var start=DateTimeOffset.Now;var seconds=0d;
        foreach(var part in script)
        {
            f.ChangeSky(part.sky);f.Model.Start(part.move);
            if(part.move==Move.Pocket)f.Model.Toy=1;
            for(int j=0;j<part.frames;j++)
            {
                f.Step(.0625);
                seconds+=.0625;
                if(j%16==0)bar.PreviewClock(start.AddSeconds(seconds));
                var frame=Render((FrameworkElement)bar.Content,590,38,1.5);

                if(j==(int)(part.frames*.60))Png(frame,$"obj/pose-{part.move}.png");
                WriteFrame(output,frame,first,j%4==0?7:6);
                if(j%2==0)WriteFrame(compact,Render((FrameworkElement)bar.Content,590,38,1),first,j%4==0?13:12);
                first=false;
            }
        }
        output.Write((byte)0x3B);
        compact.Write((byte)0x3B);
    }
    // WIC quantizes each frame. Keep its palette local, with a single looping GIF timeline.
    static void WriteFrame(BinaryWriter output,BitmapSource frame,bool first,int delay)
    {
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,frame.PixelWidth,frame.PixelHeight));
            dc.DrawImage(frame,new Rect(0,0,frame.PixelWidth,frame.PixelHeight));
        }
        var rgb=new RenderTargetBitmap(frame.PixelWidth,frame.PixelHeight,96,96,PixelFormats.Pbgra32);rgb.Render(v);
        var gif=new GifBitmapEncoder();
        gif.Frames.Add(BitmapFrame.Create(rgb));using var tmp=new MemoryStream();gif.Save(tmp);
        var bytes=tmp.ToArray();int p=13;
        int flags=bytes[10],size=(flags&128)!=0?3<<(1+(flags&7)):0;
        int table=p;p+=size;
        if(first)
        {
            output.Write("GIF89a"u8);output.Write(bytes,6,4);output.Write(new byte[]{0x70,0,0,0x21,0xff,11});
            output.Write("NETSCAPE2.0"u8);output.Write(new byte[]{3,1,0,0,0});
        }
        while(bytes[p]==0x21)
        {
            p+=2;while(bytes[p]!=0)p+=bytes[p]+1;p++;
        }
        if(bytes[p]!=0x2c)throw new Guard("Unexpected GIF structure");
        output.Write(new byte[]{0x21,0xf9,4,4,(byte)delay,0,0,0});
        output.Write(bytes,p,9);p+=9;
        int local=bytes[p++];
        if((local&128)!=0){flags=local;table=p;size=3<<(1+(local&7));p+=size;}
        output.Write((byte)(0x80|(local&64)|(flags&7)));output.Write(bytes,table,size);
        int begin=p++;while(bytes[p]!=0)p+=bytes[p]+1;p++;
        output.Write(bytes,begin,p-begin);
    }
}
