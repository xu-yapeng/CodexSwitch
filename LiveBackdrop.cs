using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CodexSwitch;

// Live pixels only cross the local interop boundary as a filtered BGRA surface.
// The original window never changes its opacity or visibility to take a sample.
internal sealed class LiveBackdrop
{
    const string Library="CodexSwitch.LiveGlass";
    [DllImport(Library)] static extern IntPtr CreateEngine();
    [DllImport(Library)] static extern void FreeEngine(IntPtr e);
    [DllImport(Library)] static extern IntPtr CreateRegion(IntPtr e,int w,int h);
    [DllImport(Library)] static extern void FreeRegion(IntPtr r);
    [DllImport(Library)] static extern int DrawRegion(IntPtr e,IntPtr r,IntPtr hwnd,int x,int y,[In]float[] config,[Out]byte[] pixels,int length);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint flag);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h,out uint flag);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    static readonly object gate=new();
    static IntPtr engine;
    static int regionCount;
    static IntPtr module;
    static LiveBackdrop()
    {
        NativeLibrary.SetDllImportResolver(typeof(LiveBackdrop).Assembly,(name,asm,search)=>{
            if(name!=Library)return IntPtr.Zero;
            if(module!=IntPtr.Zero)return module;
            using var source=asm.GetManifestResourceStream("LiveGlass.dll")??throw new DllNotFoundException();
            using var stream=new MemoryStream();source.CopyTo(stream);
            var data=stream.ToArray();var hash=SHA256.HashData(data);
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexSwitch","Renderer");
            Platform.PrivateDirectory(root);
            var file=Path.Combine(root,Convert.ToHexString(hash)+".dll");
            if(!File.Exists(file))Platform.Atomic(file,data);
            SecureFiles.RejectLinks(file);
            using var verified=File.OpenRead(file);
            if(!SHA256.HashData(verified).SequenceEqual(hash))throw new DllNotFoundException();
            return module=NativeLibrary.Load(file,asm,DllImportSearchPath.System32|DllImportSearchPath.UseDllDirectoryForDependencies);
        });
    }
    readonly FrameworkElement owner;
    readonly DispatcherTimer timer=new(DispatcherPriority.Background);
    readonly bool strip;
    readonly Func<bool> allow;
    readonly Func<GlassOptions> getOptions;
    readonly Action redraw;
    IntPtr hwnd,region;
    bool busy,marked;
    int generation,w,h;
    byte[]? buffer;
    WriteableBitmap? bitmap;
    long retry;
    internal bool Ready=>bitmap!=null;
    internal int LastResult {get;private set;}
    internal int Frames{get;private set;}
    internal BitmapSource? Image=>bitmap;
    internal LiveBackdrop(FrameworkElement owner,bool strip,Func<bool> allow,Func<GlassOptions> getOptions,Action redraw)
    {
        this.owner=owner;this.strip=strip;this.allow=allow;this.getOptions=getOptions;this.redraw=redraw;
        timer.Interval=TimeSpan.FromMilliseconds(strip?42:55);
        timer.Tick+=(_,_)=>Tick();
        owner.Unloaded+=(_,_)=>Stop();
        owner.Loaded+=(_,_)=>Refresh();
        owner.IsVisibleChanged+=(_,_)=>Refresh();
    }
    internal static bool Wanted(GlassOptions g)=>g.Live && g.BackdropTransparency>0 && (g.Bend>0||g.Blur>0);
    internal void Refresh()
    {
        if(!owner.IsLoaded||!owner.IsVisible||!allow()||!Wanted(getOptions())){Stop();return;}
        if(!timer.IsEnabled)timer.Start();
        retry=0;
    }
    internal void Stop()
    {
        timer.Stop();Release();
    }
    void Release()
    {
        generation++;
        if(marked && hwnd!=0)SetWindowDisplayAffinity(hwnd,0);
        marked=false;hwnd=0;
        if(bitmap!=null){bitmap=null;redraw();}
        if(!busy)Free();
    }
    void Free()
    {
        if(buffer!=null)Array.Clear(buffer);
        buffer=null;w=h=0;
        if(region==IntPtr.Zero)return;
        var old=region;region=IntPtr.Zero;
        lock(gate)
        {
            FreeRegion(old);
            if(--regionCount==0){FreeEngine(engine);engine=IntPtr.Zero;}
        }
    }
    int Render(int width,int height,IntPtr handle,int x,int y,float[] config)
    {
        lock(gate)
        {
            if(region==IntPtr.Zero)
            {
                if(engine==IntPtr.Zero)engine=CreateEngine();
                if(engine==IntPtr.Zero)return -5;
                region=CreateRegion(engine,width,height);
                if(region==IntPtr.Zero)
                {
                    if(regionCount==0){FreeEngine(engine);engine=0;}
                    return -6;
                }
                regionCount++;w=width;h=height;
                buffer=new byte[checked(w*h*4)];
            }
            return DrawRegion(engine,region,handle,x,y,config,buffer!,buffer!.Length);
        }
    }
    static bool Eligible(FrameworkElement element,IntPtr handle,bool isStrip)
    {
        if(!element.IsVisible||!IsWindowVisible(handle)||IsIconic(handle))return false;
        var fg=GetForegroundWindow();
        if(fg==0)return false;
        GetWindowThreadProcessId(fg,out var pid);
        if(pid==Environment.ProcessId)return true;
        // The overlay and its non-activating flyout can be visible over Codex only.
        if(Window.GetWindow(element) is Bar bar)return bar.IsCurrentHost(fg);
        return element is GlassSurface {FlyoutSurface:true} && Application.Current?.Windows.OfType<Bar>().Any(w=>w.IsCurrentHost(fg))==true;
    }
    async void Tick()
    {
        if(busy||Environment.TickCount64<retry)return;
        var g=getOptions();
        if(!Wanted(g)||!allow()||!owner.IsVisible){Stop();return;}
        var handle=(PresentationSource.FromVisual(owner) as HwndSource)?.Handle??IntPtr.Zero;
        if(handle==0||!Eligible(owner,handle,strip))
        {
            if(marked||bitmap!=null)Release();
            return;
        }
        if(hwnd!=handle){Release();hwnd=handle;}
        if(!marked)
        {
            if(!SetWindowDisplayAffinity(handle,0x11)||!GetWindowDisplayAffinity(handle,out var actual)||actual!=0x11)
            {
                SetWindowDisplayAffinity(handle,0);
                LastResult=-4;retry=Environment.TickCount64+3000;return;
            }
            marked=true;
            return; // wait for composition to honor capture exclusion
        }
        busy=true;
        int version=generation;
        try
        {
            var corner=owner.PointToScreen(default);var far=owner.PointToScreen(new Point(owner.ActualWidth,owner.ActualHeight));
            int x=(int)Math.Round(corner.X),y=(int)Math.Round(corner.Y);
            int width=(int)Math.Round(far.X)-x,height=(int)Math.Round(far.Y)-y;
            if(width<2||height<2||width>8192||height>8192||(long)width*height>12582912){Release();return;}
            if(w!=width||h!=height){Free();bitmap=null;}
            float scale=(float)(width/owner.ActualWidth);
            var parameters=new float[88];
            parameters[0]=width;parameters[1]=height;
            parameters[2]=strip?19*scale:22*scale;
            parameters[3]=g.Bend*.01f;
            parameters[4]=g.Blur*.01f;
            parameters[5]=scale;
            if(!strip)
            {
                parameters[7]=(float)GlassSurface.ReadingFloor;
                GlassSurface.CollectPanels(owner,parameters,scale);
            }
            var status=await Task.Run(()=>Render(width,height,handle,x,y,parameters));
            if(version!=generation || !Eligible(owner,handle,strip)){Release();return;}
            LastResult=status;
            if(status==-3){Release();return;}
            if(status<0){Release();retry=Environment.TickCount64+2500;return;}
            if(status==0)return;
            var current=owner.PointToScreen(default);
            if(Math.Abs(current.X-x)>1||Math.Abs(current.Y-y)>1)return;
            bool first=bitmap==null;
            bitmap??=new WriteableBitmap(width,height,96*scale,96*scale,PixelFormats.Bgra32,null);
            bitmap.WritePixels(new Int32Rect(0,0,width,height),buffer!,width*4,0);
            Frames++;
            if(first)redraw();
        }
        catch{LastResult=-7;Release();retry=Environment.TickCount64+5000;}
        finally{busy=false;if(version!=generation)Free();}
    }
    internal void Paint(DrawingContext d,Rect rect,double radius)
    {
        if(bitmap==null)return;
        d.PushClip(new RectangleGeometry(rect,radius,radius));
        d.DrawImage(bitmap,rect);d.Pop();
    }
}
