using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Interop;
using static System.Math;

namespace CodexSwitch;

// The root receives a locally filtered image. Foreground controls remain crisp.
public sealed class GlassSurface:Border
{
    static readonly List<WeakReference<GlassSurface>> viewers=[];
    static GlassOptions settings=new();
    public bool Root{get;set;}
    public bool FlyoutSurface{get;set;}
    internal LiveBackdrop? LiveLayer{get;private set;}
    public bool Lens{get;set;}=true;
    public GlassSurface()
    {
        Loaded+=(_,_)=>{
            viewers.Add(new(this));
            if(Root && (FlyoutSurface || Window.GetWindow(this) is Window))
            {
                LiveLayer??=new LiveBackdrop(this,false,()=>Root,()=>settings,InvalidateVisual);
                LiveLayer.Refresh();
            }
            InvalidateVisual();
        };
        Unloaded+=(_,_)=>viewers.RemoveAll(w=>!w.TryGetTarget(out var el)||el==this);
    }
    internal static void Theme(GlassOptions options)
    {
        if(settings==options)return;
        settings=options;
        viewers.RemoveAll(w=>!w.TryGetTarget(out _));
        foreach(var w in viewers.ToArray())if(w.TryGetTarget(out var el)){el.LiveLayer?.Refresh();el.InvalidateVisual();}
    }
    internal static void CollectPanels(FrameworkElement root,float[] data,float scale)
    {
        int i=0;
        foreach(var weak in viewers)
        {
            if(i>=20)break;
            if(!weak.TryGetTarget(out var item)||item.Root||!item.IsVisible||item.ActualHeight<27||
               item.ActualWidth<42||item.Background==Brushes.Transparent||!root.IsAncestorOf(item))continue;
            var pt=item.TranslatePoint(default,root);
            var w=item.ActualWidth;var h=item.ActualHeight;
            if(pt.Y<0||pt.Y+h>root.ActualHeight)continue;
            int j=8+i*4;
            data[j]=(float)(pt.X+w*.5)*scale;data[j+1]=(float)(pt.Y+h*.5)*scale;
            data[j+2]=(float)w*.5f*scale;data[j+3]=(float)h*.5f*scale;
            ++i;
        }
        data[6]=i;
    }
    static SolidColorBrush Fill(string hex,double opacity=1)
    {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)){Opacity=Clamp(opacity,0,1)};
        b.Freeze();return b;
    }
    static LinearGradientBrush Grad(string a,string b,double alpha,double angle=90)
    {
        var g=new LinearGradientBrush(Fill(a).Color,Fill(b).Color,angle){Opacity=Clamp(alpha,0,1)};
        g.Freeze();return g;
    }
    internal static Brush Accent=>Grad("#51555C","#22252B",.98,65);
    internal static Brush Danger=>Grad("#CE5159","#A22440",1,70);
    internal static Brush Track=>Grad("#23103464","#0DFFFFFF",1);
    internal static Brush Selection=>Grad("#555B62","#282B30",.97,83);
    internal static Brush Mist=>Fill("#51FFFFFF");
    internal static Brush Label=>Fill("#1B1D21");
    internal static Brush Secondary=>Fill("#35373A");
    internal static Brush LightText=>Fill("#FFFFFF");
    internal static Brush Red=>Fill("#9E2639");
    internal static double OpacityFor(int transparency)=>Max(1d/255,1-Clamp(transparency,0,100)*.01);
    internal const double ReadingFloor=.63;
    public bool ProtectText {get;set;}
    protected override void OnRender(DrawingContext d)
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<2||h<2)return;
        double r=Min(CornerRadius.TopLeft,Min(w,h)/2);
        var rect=new Rect(.55,.55,w-1.1,h-1.1);
        double amount=OpacityFor(settings.BackdropTransparency);
        double light=settings.Light;
        if(Root)
        {
            LiveLayer?.Paint(d,new Rect(0,0,w,h),r);
            // The live shader protects dark pixels. Without a live frame use a neutral veil.
            if(Child!=null && LiveLayer?.Ready!=true)amount=1-.30*(1-amount);
            d.DrawRoundedRectangle(Fill("#FCFCFC",amount),null,rect,r,r);
        }
        else
        {
            bool plain=Background==Brushes.Transparent;
            bool color=Background is LinearGradientBrush || Background is SolidColorBrush solid&&solid.Color.A>205;
            if(plain)
            {
                d.DrawRoundedRectangle(Brushes.Transparent,null,rect,r,r);
                if(!IsMouseOver)return;
            }
            else
            {
                double frost=ProtectText?Max(.66,amount):.055+.48*amount;
                if(!color)
                {
                    d.DrawRoundedRectangle(Fill("#FFFFFF",frost),null,rect,r,r);
                    if(Background!=null)
                    {
                        d.PushOpacity(.24+.5*amount);
                        d.DrawRoundedRectangle(Background,null,rect,r,r);
                        d.Pop();
                    }
                }
                else d.DrawRoundedRectangle(Background,null,rect,r,r);
            }
        }
        if(Lens&&settings.Offset>0&&w>10&&h>10)
        {
            // Alternating light and shadow around the curved perimeter. No texture or wallpaper.
            double radius=Min(Min(w,h)*.15,1.45+settings.Offset*1.55);
            for(int i=0;i<3;i++)
            {
                double inset=.55+(i+.5)*radius/3;
                var edgeRect=new Rect(inset,inset,w-2*inset,h-2*inset);
                var c=i==0?Grad("#DAFFFFFF","#45101010",.78,74):
                    i==1?Grad("#39101010","#BFFFFFFF",.48,118):Grad("#63FFFFFF","#1E131313",.37,81);
                d.DrawRoundedRectangle(null,new Pen(c,radius/3),edgeRect,Max(0,r-inset),Max(0,r-inset));
            }
        }
        if(light>0)
        {
            var edge=new LinearGradientBrush{StartPoint=new Point(.25,0),EndPoint=new Point(.7,1),Opacity=.39+.61*light};
            edge.GradientStops.Add(new(Colors.White,0));
            edge.GradientStops.Add(new(Color.FromArgb(155,255,255,255),.39));
            edge.GradientStops.Add(new(Color.FromArgb(74,40,40,40),.75));
            edge.GradientStops.Add(new(Color.FromArgb(215,255,255,255),1));
            d.DrawRoundedRectangle(null,new Pen(edge,1.04),rect,r,r);
            if(settings.Shine && !Root && h>28 && r>8)
            {
                var sheen=new LinearGradientBrush(Fill("#63FFFFFF").Color,Colors.Transparent,90){Opacity=light*.66};
                d.DrawRoundedRectangle(sheen,null,new Rect(2.6,2.6,w-5.2,Min(h*.38,15)),r,r);
            }
            var inside=new Rect(1.85,1.85,Max(.1,w-3.7),Max(.1,h-3.7));
            d.DrawRoundedRectangle(null,new Pen(Grad("#BBFFFFFF","#02FFFFFF",light),.72),inside,Max(0,r-1.1),Max(0,r-1.1));
        }

    }
}
static class GlassWindow
{
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    internal static void Attach(Window win)
    {
        win.WindowStyle=WindowStyle.None;
        win.AllowsTransparency=true;
        win.Background=Brushes.Transparent;
        win.Foreground=GlassSurface.Label;
        TextOptions.SetTextRenderingMode(win,TextRenderingMode.Grayscale);
        win.SourceInitialized+=(_,_)=>
        {
            if(win.Content is not GlassSurface surface||surface.Child is not UIElement body)return;
            surface.CornerRadius=new CornerRadius(22);
            surface.Child=null;
            var layout=new DockPanel();
            var header=new DockPanel{Height=36,Margin=new Thickness(13,7,11,0),Background=Brushes.Transparent};
            bool resizable=win.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;
            void Maximize()=>win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
            void WindowAction(string label,string glyph,Action action)
            {
                var button=new Button{Style=(Style)win.FindResource("TextAction"),Content=glyph,FontSize=11,
                    FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),Width=33,Height=30,Margin=new Thickness(1,0,1,0),
                    Background=GlassSurface.Mist,ToolTip=label};
                AutomationProperties.SetName(button,label);
                button.Click+=(_,_)=>action();
                DockPanel.SetDock(button,Dock.Right);header.Children.Add(button);
            }
            WindowAction(Ui.Pick("关闭","Close"),"\uE8BB",win.Close);
            if(resizable)
            {
                WindowAction(Ui.Pick("最大化或还原","Maximize or restore"),"\uE922",Maximize);
                WindowAction(Ui.Pick("最小化","Minimize"),"\uE921",()=>win.WindowState=WindowState.Minimized);
            }
            var title=new TextBlock{Text=win.Title,VerticalAlignment=VerticalAlignment.Center,FontSize=12.5,Foreground=GlassSurface.Label,
                Margin=new Thickness(8,0,0,0),FontWeight=FontWeights.SemiBold};
            title.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Title"){Source=win});
            header.Children.Add(title);
            header.MouseLeftButtonDown+=(_,e)=>{
                if(e.Handled)return;
                if(e.ClickCount==2&&resizable){Maximize();return;}
                if(e.LeftButton==MouseButtonState.Pressed&&win.WindowState==WindowState.Normal)win.DragMove();
            };
            DockPanel.SetDock(header,Dock.Top);
            layout.Children.Add(header);layout.Children.Add(body);
            var grid=new Grid();
            grid.Children.Add(layout);
            if(resizable)
            {
                var grip=new TextBlock{Text="◢",Foreground=GlassSurface.Secondary,Margin=new Thickness(0,0,9,8),Cursor=Cursors.SizeNWSE,
                    HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,FontSize=12};
                grip.MouseLeftButtonDown+=(_,e)=>{
                    e.Handled=true;
                    if(win.WindowState==WindowState.Normal)SendMessageW(new WindowInteropHelper(win).Handle,0x112,0xF008,0);
                };
                grid.Children.Add(grip);
                win.MaxHeight=SystemParameters.WorkArea.Height;
                win.MaxWidth=SystemParameters.WorkArea.Width;
            }
            surface.Child=grid;
        };
    }
    internal static GlassSurface Wrap(UIElement child)=>new(){Root=true,CornerRadius=new CornerRadius(22),Child=child};
}
