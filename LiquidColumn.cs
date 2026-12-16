using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Controls;
using System.Windows.Automation;
using static System.Math;
namespace CodexSwitch;

// A full clockwise turn represents the entire available quota.
public sealed class LiquidColumn:FrameworkElement
{
    public bool Weekly{get;set;}
    internal int? Left{get;private set;}
    internal bool Stale{get;private set;}
    string? identity;
    GlassOptions style=new();
    bool hover;
    static readonly DependencyProperty AmountProperty=DependencyProperty.Register("Amount",typeof(double),
        typeof(LiquidColumn),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    internal double Level=>(double)GetValue(AmountProperty);
    internal static QuotaWindow? Select(Meter? meter,bool weekly)=>meter?.Windows
        .Where(w=>weekly?w.Minutes is >=8640 and <=11520:w.Minutes==300)
        .OrderByDescending(w=>w.Minutes).FirstOrDefault();
    internal void Highlight(bool value){hover=value;InvalidateVisual();}
    internal void Set(Meter? meter,bool stale,GlassOptions settings)
    {
        var window=Select(meter,Weekly);
        int? remaining=window is null?null:Clamp(window.Left,0,100);
        if(identity==meter?.Key && Left==remaining && Stale==stale && settings==style)return;
        double to=(remaining??0)/100d;
        var from=Level;
        bool animate=IsVisible && Left!=null && remaining!=null && identity==meter?.Key && remaining!=Left && !stale;
        BeginAnimation(AmountProperty,null);
        SetValue(AmountProperty,to);
        if(animate)BeginAnimation(AmountProperty,new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(480)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop});
        identity=meter?.Key;Left=remaining;Stale=stale;style=settings;
        InvalidateVisual();
    }
    static SolidColorBrush B(string hex)
    {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;
    }
    static LinearGradientBrush G(string a,string b,string c,double angle)
    {
        var g=new LinearGradientBrush(B(a).Color,B(c).Color,angle);
        g.GradientStops.Add(new GradientStop(B(b).Color,.48));g.Freeze();return g;
    }
    internal static string ColorFor(bool weekly)=>weekly?"#FF9267":"#15E0C4";
    static readonly Point Center=new(12,12);
    const double Radius=9;
    static Point PointAt(double fraction)=>new(12+Radius*Sin(fraction*Tau),12-Radius*Cos(fraction*Tau));
    static void Arc(DrawingContext d,Pen pen,double value)
    {
        if(value<=0)return;
        if(value>=1){d.DrawEllipse(null,pen,Center,Radius,Radius);return;}
        var path=new StreamGeometry();
        using(var c=path.Open()){
            c.BeginFigure(PointAt(0),false,false);
            c.ArcTo(PointAt(value),new Size(Radius,Radius),0,value>.5,SweepDirection.Clockwise,true,false);
        }
        path.Freeze();d.DrawGeometry(null,pen,path);
    }
    protected override void OnRender(DrawingContext d)
    {
        bool focus=hover&&style.Focus;
        double width=focus?4:3.35;
        var rim=G("#EBFFFFFF","#48FFFFFF","#BBFFFFFF",65);
        d.PushOpacity(focus?1:1-.78*style.Transparency/100);
        d.DrawEllipse(G("#78FFFFFF","#16FFFFFF","#49213A52",75),null,Center,Radius,Radius);
        d.Pop();
        var rail=new Pen(B("#A91A2A40"),width+1.1);
        if(Left==null){
            rail.DashStyle=new DashStyle([.69,.58],0);
            d.DrawEllipse(null,rail,Center,Radius,Radius);
            return;
        }
        d.DrawEllipse(null,new Pen(rim,width+2.15),Center,Radius,Radius);
        d.DrawEllipse(null,rail,Center,Radius,Radius);
        if(Level<=0)return;
        var tone=Stale?G("#E7EDF3","#ABB6C4","#8392A3",55):
            Weekly?G("#FFCE78",ColorFor(true),"#FF5278",62):G("#ABFFE4",ColorFor(false),"#039DBD",62);
        // Leave a visible gap for near-full readings and a rounded tip at small values.
        double cap=Min(width*.5,Radius*PI*(1-Level)*.78);
        var pen=new Pen(tone,width);
        if(Level<.94)pen.StartLineCap=pen.EndLineCap=PenLineCap.Round;
        Arc(d,pen,Level);
        if(Level>=.94 && Level<1){
            d.DrawEllipse(tone,null,PointAt(0),cap,cap);
            d.DrawEllipse(tone,null,PointAt(Level),cap,cap);
        }
        if(style.Light>0 && style.Offset>0){
            d.PushOpacity(style.Light*.72);
            Arc(d,new Pen(rim,.35+.32*style.Offset),Level);
            d.Pop();
        }
        if(!Stale && Level<.94){
            double tip=Level<.1?1.4:1.05;
            d.DrawEllipse(Brushes.White,null,PointAt(Level),tip,tip);
        }
    }
}
partial class Bar
{
    void AttachColumn(Button button,LiquidColumn column)
    {
        button.MouseEnter+=(_,_)=>column.Highlight(true);
        button.MouseLeave+=(_,_)=>column.Highlight(false);
    }
    void RenderMeter()
    {
        var glass=options.Glass??new GlassOptions();
        FiveColumn.Set(reading,stale,glass);
        WeekColumn.Set(reading,stale,glass);
        var name=alternatives.FirstOrDefault(x=>x.Key==pinned)?.DisplayName;
        var hint=name==null?Ui.Pick("暂无备用账号","No other accounts"):(Ui.Pick("正在显示「","Tracking ")+name+Ui.Pick("」","")+(stale?Ui.Pick(" · 上次数据"," · Last known"):""));
        Last.Text=fetching?Ui.Pick("正在同步备用账号…","Checking other accounts…"):hint+Ui.Pick("   ·   左 5 小时，右周额度","   ·   Left: 5h   Right: week");
        void Describe(Button button,bool weekly)
        {
            var window=LiquidColumn.Select(reading,weekly);
            var info=window==null?Ui.Pick("暂无数据","No data"):(Ui.English?$"{window.Left}% left   {window.Deadline}":$"剩余 {window.Left}%   {window.Deadline}");
            AutomationProperties.SetHelpText(button,hint+"   "+info+Ui.Pick("，点击打开账号列表",". Click for accounts"));
        }
        Describe(FiveButton,false);Describe(WeekButton,true);
    }
    readonly List<(TextBlock Text,QuotaWindow Window)> clocks=[];
    internal void PreviewClock(DateTimeOffset now)
    {
        foreach(var item in clocks)item.Text.Text=item.Window.Countdown(now)+Ui.Pick(" 后重置"," until reset");
    }
}
