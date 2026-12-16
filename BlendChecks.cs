using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace CodexSwitch;

static partial class StageChecks
{
    static void TestBlends(Action<bool,string> check,bool export)
    {
        var f=new Playfield(822);
        f.Configure(new(Style:Backdrop.Seasons,Activity:Activity.Quiet,Glass:new(StripFrost:true,StripAlpha:66)));
        Render(f,590,38,1);
        using BinaryWriter? output=export?new(File.Create("obj/rotation.gif")):null;
        bool first=true;
        for(int n=0;n<6;n++){
            var w=f.Model.Weather;
            f.Step(w.Duration-w.Clock-.4);
            var previous=w.Style;
            for(int i=0;i<42;i++){
                f.Step(.06,true);
                if(i==14)check(w.Style!=previous && f.BlendProgress<.3,"scene fades in "+w.Style);
                if(i==25)check(f.BlendProgress is >.4 and <.8,"smooth midpoint "+w.Style);
                if(i==41)check(f.BlendProgress==1,"blend completed "+w.Style);
                if(output==null)continue;
                var frame=Render(f,590,38,1);
                var view=new DrawingVisual();
                using(var dc=view.RenderOpen()){
                    dc.DrawRoundedRectangle(Brushes.LightSlateGray,null,new Rect(0,0,590,38),19,19);
                    dc.DrawImage(frame,new Rect(0,0,590,38));
                }
                var image=new RenderTargetBitmap(590,38,96,96,PixelFormats.Pbgra32);
                image.Render(view);WriteFrame(output,image,first,6);first=false;
            }
        }
        output?.Write((byte)0x3B);
    }
}
