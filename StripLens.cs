using System.Windows;
using System.Windows.Media;
using static System.Math;

namespace CodexSwitch;

internal sealed partial class Playfield
{
    // Leave the actual window visible beneath the filtered copy, even with maximum blur.
    internal static double FilterOpacity(double transmission)=>1-.72*transmission;
    double Transmission=>.01*(StripSettings.StripFrost?StripSettings.StripAlpha:StripSettings.BackdropTransparency);
    void SkyFill(DrawingContext d,Brush brush)
    {
        var g=StripSettings;
        bool lens=g.StripFrost||Story.Style==Backdrop.Glass;
        double transmission=Transmission;
        double tintWeight=Story.Style switch {
            Backdrop.Clear or Backdrop.Glass=>0,Backdrop.Solid=>.05,
            Backdrop.Aurora or Backdrop.Lanterns=>.17,_=>.09
        };
        if(lens)d.PushOpacity(1-transmission*(1-tintWeight));
        d.DrawRectangle(brush,null,new Rect(0,0,W,38));
        if(lens)d.Pop();
    }

    static LinearGradientBrush LightBand(params (string color,double stop)[] points)
    {
        var g=new LinearGradientBrush{StartPoint=new Point(.5,0),EndPoint=new Point(.5,1)};
        foreach(var p in points)g.GradientStops.Add(new GradientStop(B(p.color).Color,p.stop));
        g.Freeze();return g;
    }
    static readonly Brush Meniscus=LightBand(("#9CFFFFFF",0),("#21FFFFFF",.095),
        ("#00FFFFFF",.31),("#00121C2B",.72),("#24121C2B",.946),("#61FFFFFF",1));
    static readonly Pen Bevel=MakeBevel();
    static Pen MakeBevel()
    {
        var b=new LinearGradientBrush{StartPoint=new Point(.08,0),EndPoint=new Point(.92,1)};
        b.GradientStops.Add(new(Colors.White,0));
        b.GradientStops.Add(new(Color.FromArgb(65,255,255,255),.38));
        b.GradientStops.Add(new(Color.FromArgb(36,255,255,255),.63));
        b.GradientStops.Add(new(Color.FromArgb(210,255,255,255),1));
        var p=new Pen(b,1.1);p.Freeze();return p;
    }
    void GlassHighlights(DrawingContext d,GlassOptions g)
    {
        if(g.Light<=0)return;
        d.PushOpacity(g.Light);
        if(g.Shine)d.DrawRectangle(Meniscus,null,new Rect(0,0,W,38));
        d.DrawRoundedRectangle(null,Bevel,new Rect(1.35,1.35,W-2.7,35.3),17.65,17.65);
        d.Pop();
    }
}
