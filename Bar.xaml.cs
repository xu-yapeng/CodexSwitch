using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using static CodexSwitch.Platform;
namespace CodexSwitch;

record BarPreferences(double Offset=0,string? Selected=null,string? Background=null,bool Hidden=false,PlayOptions? Animation=null,double Down=0,int Zoom=100,bool Folded=false)
{
    internal static BarPreferences Read(string directory)
    {
        try
        {
            var path=Path.Combine(directory,"bar.json");
            if(File.Exists(path))
            {
                SecureFiles.RejectLinks(path);
                var value=JsonSerializer.Deserialize<BarPreferences>(File.ReadAllBytes(path));
                if(value!=null && double.IsFinite(value.Offset) && Math.Abs(value.Offset)<=16384 &&
                    (value.Selected==null || Regex.IsMatch(value.Selected,@"\A[A-F0-9]{64}\z")))
                    return value with{Background=value.Background==null||Bar.ValidColor(value.Background)?value.Background:null,
                        Down=double.IsFinite(value.Down)?Math.Clamp(value.Down,0,16384):0,Zoom=Math.Clamp(value.Zoom,70,180)};
            }
        }
        catch{}
        return new();
    }
    internal void Write(string directory)
    {
        PrivateDirectory(directory);
        Atomic(Path.Combine(directory,"bar.json"),JsonSerializer.SerializeToUtf8Bytes(this));
    }
}

partial class Bar:Window
{
    readonly MainWindow owner;
    internal readonly Playfield Playfield=new();
    internal bool IsCurrentHost(IntPtr foreground)=>host!=IntPtr.Zero&&host==foreground&&IsVisible;

    PlayOptions options=new();
    readonly DispatcherTimer watch=new(){Interval=TimeSpan.FromMilliseconds(180)};
    IntPtr handle,host,lastFront,frontHook;
    readonly WinEvent onFront;
    bool following;
    double offset,down;
    int lastX=int.MinValue,lastY;
    bool compact,fetching,stale;
    bool hidden;
    Meter? reading;
    DateTimeOffset next,stamp,lastTry;
    long authStamp;
    CancellationTokenSource? pending;
    [StructLayout(LayoutKind.Sequential)] internal struct Box {public int L,T,R,B;}
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    delegate void WinEvent(IntPtr hook,uint evt,IntPtr hwnd,int objectId,int childId,uint thread,uint ms);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEvent callback,uint pid,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int size);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Box rect);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PointI point);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PointI pt);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr z,int x,int y,int w,int h,uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out Box box,int size);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Cloaked(IntPtr hwnd,int attr,out int state,int size);
    [StructLayout(LayoutKind.Sequential)] struct PointI {public int X,Y;}
    internal static bool IsDesktop(IntPtr hwnd)
    {
        if(hwnd==IntPtr.Zero||!IsWindowVisible(hwnd)||IsIconic(hwnd))return false;
        try
        {
            GetWindowThreadProcessId(hwnd,out var id);
            using var p=Process.GetProcessById(id);
            if(p.ProcessName is not ("ChatGPT" or "Codex"))return false;
            var cls=new StringBuilder(96);
            GetClassName(hwnd,cls,cls.Capacity);
            return cls.ToString()=="Chrome_WidgetWin_1" && DesktopController.MatchesInstallation(p,Installation());
        }
        catch{return false;}
    }
    internal Bar(MainWindow manager)
    {
        InitializeComponent();
        Ui.Apply(Resources);Ui.Apply(FlyoutPlate.Resources);
        owner=manager;
        StageHost.Child=Playfield;
        WireMini();
        AttachColumn(FiveButton,FiveColumn);
        AttachColumn(WeekButton,WeekColumn);

        Playfield.InkChanged+=ApplyInk;
        CanvasRoot.MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenMenu(CanvasRoot,e);};
        CanvasRoot.LostMouseCapture+=(_,_)=>{if(dragHeld&&!CanvasRoot.IsMouseCaptured)EndGesture();};
        Flyout.Opened+=(_,_)=>{Playfield.Run(false);};
        Flyout.Closed+=(_,_)=>{if(IsVisible&&watch.IsEnabled){Playfield.Run(true);}};
        onFront=(_,_,_,_,_,_,_)=>{
            if(watch.IsEnabled && !Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(Follow));
        };
        SourceInitialized+=(_,_)=>{
            handle=new WindowInteropHelper(this).Handle;
            SetWindowLongPtrW(handle,-20,GetWindowLongPtrW(handle,-20)|0x08000000); // WS_EX_NOACTIVATE
            HwndSource.FromHwnd(handle)?.AddHook(NoActivate);
        };
        watch.Tick+=(_,_)=>Follow();
        Flyout.Closed+=(_,_)=>{if(watch.IsEnabled)Dispatcher.BeginInvoke(new Action(Follow));};
    }
    static IntPtr NoActivate(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled)
    {
        if(msg==0x21){handled=true;return new IntPtr(3);}
        return IntPtr.Zero;
    }
    internal void Initialize()
    {
        var settings=BarPreferences.Read(Vault);
        offset=settings.Offset;
        down=settings.Down;zoom=settings.Zoom;
        pinned=settings.Selected;
        hidden=settings.Hidden;
        folded=settings.Folded;
        ApplyOptions(settings.Animation??PlayOptions.Defaults,false);
        ApplyTone(settings.Background??"#FFFFFF",false);
    }
    internal void Start()
    {
        if(frontHook==IntPtr.Zero)frontHook=SetWinEventHook(3,3,IntPtr.Zero,onFront,0,0,0); // EVENT_SYSTEM_FOREGROUND, out-of-context
        lastFront=IntPtr.Zero;watch.Start();Follow();
    }
    internal void SetHidden(bool value){hidden=value;Remember();}
    void Remember()
    {
        try{new BarPreferences(offset,pinned,tone,hidden,options,down,zoom,folded).Write(Vault);}
        catch{owner.Status.Text=Ui.Pick("未能保存悬浮栏偏好，本次调整仅在运行期间有效。","Could not save preferences. Changes apply to this session only.");}
    }
    internal void Stop()
    {
        watch.Stop();
        if(frontHook!=IntPtr.Zero){UnhookWinEvent(frontHook);frontHook=IntPtr.Zero;}
        pending?.Cancel();Dismiss();
    }
    internal void Forget(string key)
    {
        Playfield.Model.Forget(key);
        if(pinned==key)pinned=null;
        if(BarPreferences.Read(Vault).Selected==key)Remember();
    }
    internal void InvalidateLogin(){pending?.Cancel();alternatives=[];Choices.Children.Clear();reading=null;next=default;authStamp=0;stale=false;RenderMeter();owner.ClearMeter();}
    internal void ForceRefresh()
    {
        if(owner.Working)return;
        if(!watch.IsEnabled)authStamp=File.GetLastWriteTimeUtc(Path.Combine(Home,"auth.json")).Ticks;
        _=SyncNow();
    }
    void Dismiss()
    {
        if(Flyout.IsOpen)Flyout.IsOpen=false;
        EndGesture();
        if(IsVisible)Hide();
        Playfield.Run(false);

        host=IntPtr.Zero;
        if(watch.Interval.TotalMilliseconds!=180)watch.Interval=TimeSpan.FromMilliseconds(180);
    }
    internal static bool CanDisplay(IntPtr foreground,IntPtr desktop,IntPtr bar,IntPtr popup,bool visible,bool minimized,bool cloaked)
        => desktop!=IntPtr.Zero && foreground!=IntPtr.Zero && visible && !minimized && !cloaked &&
            (foreground==desktop || foreground==bar || foreground==popup);
    void Follow()
    {
        if(!watch.IsEnabled||hidden||following)return;
        following=true;
        try{TrackWindow();}finally{following=false;}
    }
    void TrackWindow()
    {
        var front=GetForegroundWindow();
        var popup=Flyout.IsOpen && Flyout.Child!=null && PresentationSource.FromVisual(Flyout.Child) is HwndSource src?src.Handle:IntPtr.Zero;
        if(front==IntPtr.Zero && host!=IntPtr.Zero && IsWindowVisible(host) && !IsIconic(host))
        {
            if(nullSince==0)nullSince=Environment.TickCount64;
            if(Environment.TickCount64-nullSince<320)return;
        }
        else nullSince=0;
        bool changed=lastFront!=front;
        lastFront=front;
        if(owner.Working){Dismiss();return;}
        if(front!=IntPtr.Zero && front!=handle && front!=popup && (changed||host==IntPtr.Zero))
        {
            if(IsDesktop(front))
            {
                if(host!=front && Flyout.IsOpen)Flyout.IsOpen=false;
                host=front;
            }
            else host=IntPtr.Zero;
        }
        if(host==IntPtr.Zero || !CanDisplay(front,host,handle,popup,IsWindowVisible(host),IsIconic(host),
            Cloaked(host,14,out var state,4)==0 && state!=0) ||
            (DwmGetWindowAttribute(host,9,out var box,16)!=0&&!GetWindowRect(host,out box)))
        {
            Dismiss();
            if(owner.IsActive)Poll();
            return;
        }
        double dpi=Math.Max(96u,GetDpiForWindow(host))/96d;
        var width=(box.R-box.L)/dpi;
        if(width<413 || box.B-box.T<220*dpi){Dismiss();return;}
        CheckPopup(popup);
        if(dragHeld)UpdateGesture();
        var tick=dragHeld||Flyout.IsOpen?16:40;
        if(watch.Interval.TotalMilliseconds!=tick)watch.Interval=TimeSpan.FromMilliseconds(tick);
        bool resized=SizeFor(width);
        var placement=Constrain(width,(box.B-box.T)/dpi,Width,Height,offset,down);
        if(dragHeld){offset=placement.X-(width-Width)/2;down=placement.Y-3;}
        int x=box.L+(int)Math.Round(placement.X*dpi),y=box.T+(int)Math.Round(placement.Y*dpi);
        if(!IsVisible||resized||changed||lastX!=x||lastY!=y)
        {
            if(GetForegroundWindow()!=front)return;
            if(Flyout.IsOpen && !adjusting && (resized || lastX!=x || lastY!=y))Flyout.IsOpen=false;
            if(!IsVisible){Left=x/dpi;Top=y/dpi;Show();}
            SetWindowPos(handle,IntPtr.Zero,x,y,(int)Math.Round(Width*dpi),(int)Math.Round(Height*dpi),0x14);
            if(Flyout.IsOpen)PlaceFlyout();
            lastX=x;lastY=y;
        }
        if(front==host && !Flyout.IsOpen)
        {
            // Windows can put a non-activating window behind the foreground app. Only repair
            // the ordering when the actual Codex host covers us, never when another app does.
            var hit=WindowFromPoint(new PointI{X=x+(int)(Math.Min(28,Width*.5)*dpi),Y=y+(int)(Height*.5*dpi)});
            if(hit!=handle && (hit==host||GetAncestor(hit,2)==host) && GetForegroundWindow()==host)
            {
                // Insert at the top of the *normal* band without transferring focus. Keep
                // these calls adjacent: no await, drawing, or message pump between them.
                const uint noMoveSizeOrActivation=0x13;
                try { SetWindowPos(handle,new IntPtr(-1),0,0,0,0,noMoveSizeOrActivation); }
                finally { if(!SetWindowPos(handle,new IntPtr(-2),0,0,0,0,noMoveSizeOrActivation))Dismiss(); }
            }
        }
        Poll();
    }
    void Poll()
    {
        var now=DateTimeOffset.Now;
        if(now.ToUnixTimeSeconds()!=stamp.ToUnixTimeSeconds())
        {
            if(Flyout.IsOpen){PreviewClock(now);}
            stamp=now;
            long value=File.GetLastWriteTimeUtc(Path.Combine(Home,"auth.json")).Ticks;
            if(value!=authStamp){InvalidateLogin();authStamp=value;}
            if(!fetching && now>=next)_=SyncNow();
            if(reading!=null && !stale && now-reading.Time>TimeSpan.FromSeconds(65)){stale=true;Present(alternatives.Select(x=>x.Reading!=null&&now-x.Reading.Time>TimeSpan.FromSeconds(65)?x with{Stale=true}:x).ToList());}
        }
    }
    void Refresh(object s,RoutedEventArgs e){Playfield.Alert(Move.Inspect);_=SyncNow();}
    List<Profile> alternatives=[];
    string? pinned;
    TaskCompletionSource? finished;
    internal Task Drain()=>finished?.Task??Task.CompletedTask;
    internal List<Profile> WithReadings(IEnumerable<Profile> candidates)=>candidates.Select(p=>{
        var cached=alternatives.Find(x=>x.Key==p.Key);
        return cached==null?p:p with {Reading=cached.Reading,Stale=cached.Stale,RequiresLogin=p.RequiresLogin||cached.RequiresLogin};
    }).ToList();
    void Present(List<Profile> rows)
    {
        alternatives=rows;
        var picked=rows.Find(x=>x.Key==pinned&&!x.RequiresLogin)??rows.Find(x=>x.Reading!=null&&!x.Stale)??rows.Find(x=>!x.RequiresLogin);
        pinned=picked?.Key;
        reading=picked?.Reading;
        stale=picked?.Stale??false;
        if(!stale)Playfield.OnMeter(reading);
        owner.UpdateMeters(rows);
        RenderMeter();
        DrawChoices();
    }
    async Task SyncNow()
    {
        if(fetching||owner.Working||DateTimeOffset.Now-lastTry<TimeSpan.FromSeconds(3))return;
        fetching=true;lastTry=DateTimeOffset.Now;
        finished=new(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancel=pending=new();
        Last.Text=Ui.Pick("正在同步备用账号…","Checking other accounts…");
        try
        {
            var rows=WithReadings(Quota.Others(new Accounts(Home,Vault)));
            Present(rows);
            for(int i=0;i<rows.Count;i++)
            {
                var target=rows[i];
                if(target.RequiresLogin)continue;
                cancel.Token.ThrowIfCancellationRequested();
                try
                {
                    var result=await Task.Run(()=>Quota.Read(target,cancel.Token),cancel.Token);
                    rows[i]=target with{Reading=result,Stale=false};
                }
                catch(Exception ex)
                {
                    var expired=ex is Guard && ex.Message==Ui.Pick("请重新登录。","Sign in again.");
                    rows[i]=target with{Stale=true,RequiresLogin=expired,Reading=expired?null:target.Reading};
                }
                if(cancel.IsCancellationRequested)return;
                if(File.GetLastWriteTimeUtc(Path.Combine(Home,"auth.json")).Ticks!=authStamp){InvalidateLogin();return;}
                Present(rows);
            }
        }
        catch{if(!cancel.IsCancellationRequested){alternatives=[];reading=null;stale=true;owner.ClearMeter();Choices.Children.Clear();}}
        finally
        {
            pending=null;fetching=false;
            next=cancel.IsCancellationRequested?default:DateTimeOffset.Now.AddSeconds(30);
            finished.TrySetResult();
            RenderMeter();
        }
    }
    static SolidColorBrush Ink(string color)=>(SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
    static TextBlock Text(string value,double size=12,string color="#222222")=>new(){Text=value,FontSize=size,Foreground=Ink(color),VerticalAlignment=VerticalAlignment.Center};
    internal void PaintSample(List<Profile> sample)=>Present(sample);
    void OpenMenu(object sender,RoutedEventArgs e)
    {
        if(Flyout.IsOpen){Flyout.IsOpen=false;return;}
        if(reading==null && stale)_=SyncNow();
        DrawChoices();
        PlaceFlyout();
        Flyout.IsOpen=true;
    }
    void DrawChoices()
    {
        Choices.Children.Clear();clocks.Clear();
        foreach(var target in alternatives)
        {
            var block=new StackPanel();
            var header=new DockPanel();
            Button ActionButton(string caption)=>new Button{Content=caption,Padding=new Thickness(9,5,9,5),FontSize=12,Style=(Style)FindResource(typeof(Button))};
            var action=ActionButton(target.RequiresLogin?Ui.Pick("重新登录","Sign in again"):Ui.Pick("一键切换","Switch"));
            action.DataContext=target;
            action.ToolTip=target.RequiresLogin?(Ui.English?$"Sign in again to {target.DisplayName}":$"重新登录「{target.DisplayName}」"):(Ui.English?$"Confirm to switch to {target.DisplayName} and restart Codex":$"确认后切换到「{target.DisplayName}」并自动重启 Codex");
            if(!target.RequiresLogin)
            {
                action.Style=(Style)owner.FindResource("Primary");
                action.ClearValue(BackgroundProperty);
                action.MinHeight=28;
                action.Padding=new Thickness(13,4,13,4);
            }
            action.Click+=(_,_)=>{
                var window=host;
                Flyout.IsOpen=false;
                owner.Pick(target,window);
            };
            DockPanel.SetDock(action,Dock.Right);header.Children.Add(action);
            if(target.Key!=pinned&&!target.RequiresLogin)
            {
                var show=ActionButton(Ui.Pick("看额度","Track"));
                show.ToolTip=Ui.Pick("仅在悬浮栏显示，不切换登录","Show quota on the bar without switching accounts");
                show.Margin=new Thickness(0,0,6,0);
                show.Click+=(_,_)=>{pinned=target.Key;Remember();Present(alternatives);Flyout.IsOpen=false;};
                DockPanel.SetDock(show,Dock.Right);header.Children.Add(show);
            }
            var avatar=new Image{Source=target.Portrait,Width=34,Height=34,Margin=new Thickness(0,0,9,0),ToolTip=target.Info};
            RenderOptions.SetBitmapScalingMode(avatar,BitmapScalingMode.HighQuality);
            header.Children.Add(avatar);
            var identity=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0)};
            var label=Text(target.DisplayName,14);label.FontWeight=FontWeights.SemiBold;label.TextTrimming=TextTrimming.CharacterEllipsis;
            label.ToolTip=target.Info;identity.Children.Add(label);
            var address=Text(target.Email,11.5,"#34465B");
            address.TextTrimming=TextTrimming.CharacterEllipsis;address.ToolTip=target.Email;
            identity.Children.Add(address);header.Children.Add(identity);block.Children.Add(header);
            if(target.Reading is Meter val)
            {
                foreach(var w in val.Windows)
                {
                    var row=new DockPanel{Margin=new Thickness(0,7,0,4)};
                    var reset=Text(w.Reset==null?"":w.Countdown(DateTimeOffset.Now)+Ui.Pick(" 后重置"," until reset"),12,"#425872");
                    if(w.Reset!=null){clocks.Add((reset,w));reset.ToolTip=w.Deadline;}
                    DockPanel.SetDock(reset,Dock.Right);row.Children.Add(reset);
                    row.Children.Add(Text(Ui.English?$"{w.Label}   {w.Left}% left":$"{w.Label}剩余 {w.Left}%",13));block.Children.Add(row);
                    var track=new Grid{Height=5};
                    track.Children.Add(new Border{Background=GlassSurface.Track,CornerRadius=new CornerRadius(2)});
                    var fill=new Border{Background=target.Stale?Ink("#8096AB"):w.Minutes==300?Ink("#009EAD"):w.Minutes is >=8640 and <=11520?Ink("#E84876"):GlassSurface.Accent,CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left};
                    track.SizeChanged+=(_,_)=>fill.Width=track.ActualWidth*w.Left/100d;
                    track.Children.Add(fill);block.Children.Add(track);
                }
            }
            var status=Text(target.Reading==null?target.QuotaSummary:(target.Stale?Ui.Pick("上次数据  ","Last known  "):Ui.Pick("同步于 ","Updated "))+target.Reading.Time.ToString("HH:mm:ss"),11.5,target.Stale?"#803704":"#334A5F");
            status.TextTrimming=TextTrimming.CharacterEllipsis;
            status.Margin=new Thickness(0,6,0,2);block.Children.Add(status);
            Choices.Children.Add(new GlassSurface{Child=block,Margin=new Thickness(2,3,2,3),Padding=new Thickness(12,9,12,6),CornerRadius=new CornerRadius(17)});
        }
        if(alternatives.Count==0)Choices.Children.Add(Text(fetching?Ui.Pick("正在查询…","Checking…"):Ui.Pick("请在「账号管理与设置」中添加备用账号","Add another account in Accounts and settings"),13,"#414750"));
    }
    internal void Localize()
    {
        Ui.Apply(Resources);Ui.Apply(FlyoutPlate.Resources);
        ApplyTone(tone,false);ShowLayers();DrawChoices();
    }
    void Manage(object s,RoutedEventArgs e){Flyout.IsOpen=false;owner.OpenPanel();}
}
