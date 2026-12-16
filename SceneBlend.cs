using System.Windows;
using System.Windows.Media;

namespace CodexSwitch;
internal sealed partial class Playfield
{
    // Retain only generated scenery. No desktop pixels or character frames are cached.
    DrawingGroup? outgoing;
    double blend=1,oldWidth;
    internal double BlendProgress=>blend;
    DrawingGroup? CaptureScenery()
    {
        if(W<4||ActualHeight<4||!Model.Options.Cartoon)return null;
        var picture=new DrawingGroup();
        var g=StripSettings;
        using(var d=picture.Open())
            SceneryLayer(d,new Rect(0,0,W,38),g.StripFrost||Story.Style==Backdrop.Glass,g);
        return picture;
    }
    void BeginBlend(DrawingGroup? layer)
    {
        outgoing=layer;
        blend=layer==null?1:0;
        oldWidth=W;
        // The outgoing scene already carries the old sky.
        SetScene(Story.Scene(Model.Options,DateTime.Now.Hour));
    }
    void AdvanceBlend(double dt)
    {
        if(outgoing==null)return;
        blend=Math.Min(1,blend+dt/1.35);
        if(blend>=1)outgoing=null;
    }
    void BlendScenery(DrawingContext d,Rect bounds,bool frosted,GlassOptions optics)
    {
        if(outgoing==null){SceneryLayer(d,bounds,frosted,optics);return;}
        double k=Smooth(blend);
        bool translucent=frosted||Story.Style==Backdrop.Clear;
        if(translucent)d.PushOpacity(k);
        SceneryLayer(d,bounds,frosted,optics);
        if(translucent)d.Pop();
        d.PushOpacity(1-k);
        d.PushTransform(new ScaleTransform(W/oldWidth,1));
        d.DrawDrawing(outgoing);
        d.Pop();d.Pop();
    }
}
