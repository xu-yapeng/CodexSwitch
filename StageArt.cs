using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;
namespace CodexSwitch;

internal sealed partial class Playfield
{
    sealed record Landscape(Brush Sky,string Hill,string Lawn,string Edge,string Detail,string Cloud,string Sun);
    static readonly Dictionary<string,SolidColorBrush> brushes=[];
    static readonly Dictionary<(string,double),Pen> pens=[];
    static readonly Dictionary<string,Geometry> shapes=[];
    static readonly Dictionary<string,BitmapSource> props=[];
    const string Ink="#102A47", White="#FFFFFF";
    const double F=PlayState.Floor;
    static SolidColorBrush B(string color)
    {
        if(!brushes.TryGetValue(color,out var b))
        {
            b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));b.Freeze();brushes.Add(color,b);
        }
        return b;
    }
    static Pen P(string color,double size)
    {
        if(!pens.TryGetValue((color,size),out var pen))
        {
            pen=new Pen(B(color),size){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            pen.Freeze();pens.Add((color,size),pen);
        }
        return pen;
    }
    static Landscape Scene(string a,string b,string hill,string lawn,string edge,string detail,string cloud,string sun)
    {
        var g=new LinearGradientBrush(B(a).Color,B(b).Color,90);g.Freeze();
        return new(g,hill,lawn,edge,detail,cloud,sun);
    }
    static readonly Landscape[] skies=[
        Scene("#8CD6FA","#FFD69E","#88B7BC","#73B58C","#C8EC9C","#467B70","#FFF7DC","#FFAD53"),
        Scene("#52B7FB","#C6F3FF","#64BAB9","#58B96C","#C0F17D","#318359","#F7FDFF","#FFE370"),
        Scene("#AA8CDD","#FFB177","#B97582","#995574","#F9ADA1","#693D66","#FFD5B2","#FFE5A0"),
        Scene("#293C83","#9989DE","#524D93","#393978","#8882D9","#26245D","#A7A6E0","#FFF2BF"),
        Scene("#10183C","#485391","#292F69","#24265A","#5D70AD","#161A44","#6373B3","#DBF2FF")];
    static BitmapSource Prop(string id)
    {
        if(props.TryGetValue(id,out var img))return img;
        using var stream=typeof(Playfield).Assembly.GetManifestResourceStream("Art."+id+".png")!;
        img=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);img.Freeze();
        return props[id]=img;
    }
    internal static bool ArtReady()=>new[]{"26BD","1F680","2B50","1F388"}.All(k=>Prop(k).PixelWidth==72);
    static void Icon(DrawingContext d,string name,double x,double y,double size,double angle=0)
    {
        if(angle!=0)d.PushTransform(new RotateTransform(angle,x,y));
        d.DrawImage(Prop(name),new Rect(x-size/2,y-size/2,size,size));
        if(angle!=0)d.Pop();
    }
    static void Oval(DrawingContext d,string fill,double x,double y,double rx,double ry,Pen? line=null)
        =>d.DrawEllipse(B(fill),line,new Point(x,y),rx,ry);
    static void RectFill(DrawingContext d,string fill,double x,double y,double w,double h,double round=0,Pen? line=null)
        =>d.DrawRoundedRectangle(B(fill),line,new Rect(x,y,w,h),round,round);
    static void Stroke(DrawingContext d,string col,double width,double x,double y,double u,double v)
        =>d.DrawLine(P(col,width),new Point(x,y),new Point(u,v));
    static void Shape(DrawingContext d,string? fill,string data,Pen? pen=null)
    {
        if(!shapes.TryGetValue(data,out var geom)){geom=Geometry.Parse(data);geom.Freeze();shapes[data]=geom;}
        d.DrawGeometry(fill==null?null:B(fill),pen,geom);
    }
    static void Spark(DrawingContext d,double x,double y,double r,string color)
    {
        if(r<=.01)return;
        d.PushTransform(new TranslateTransform(x,y));
        d.PushTransform(new ScaleTransform(r,r));
        Shape(d,color,"M 0,-1 Q .1,-.08 .85,0 Q .1,.08 0,1 Q -.1,.08 -.85,0 Q -.1,-.08 0,-1 Z");
        d.Pop();d.Pop();
    }
    static void Cloud(DrawingContext d,string color,double x,double y,double scale)
    {
        d.PushTransform(new TranslateTransform(x,y));
        d.PushTransform(new ScaleTransform(scale,scale));
        Shape(d,color,"M-9,1 Q-10,-2 -6,-2 C-5,-7 1,-7 2,-3 Q6,-4 6,-1 Q10,-1 10,1 Q10,2 8,2 L-8,2 Z");
        d.Pop();d.Pop();
    }
    double ActorX=>M==Move.Return?W-44+(Model.X-W+44)*Smooth(A/2.1):Model.X;
    double W=>ActualWidth;
    double T=>Model.Time;
    double A=>Model.Age;
    Move M=>Model.Action;
    static double Unit(double v)=>Clamp(v,0,1);
    static double Smooth(double v){var x=Unit(v);return x*x*(3-2*x);}
    protected override void OnRender(DrawingContext d)
    {
        if(W<4||ActualHeight<4)return;
        var optics=StripSettings;
        bool frosted=optics.StripFrost||Story.Style==Backdrop.Glass;
        double corner=frosted?18.3:10;
        d.PushClip(new RectangleGeometry(new Rect(.6,.7,W-1.2,36.6),corner,corner));
        var area=new Rect(0,0,W,38);
        if(frosted){
            d.DrawRectangle(B("#01000000"),null,area);
            d.PushOpacity(FilterOpacity(Transmission));
            BackdropLayer.Paint(d,area,19);
            d.Pop();
        }
        BlendScenery(d,area,frosted,optics);
        var x=ActorX;
        Behind(d,x);
        if(Model.BallShown)
        {
            double bx=Model.BallX;
            Oval(d,"#40204346",bx,F+.55,4.7,.88);
            Icon(d,"26BD",bx,Model.BallY,11.7,Model.Angle);
        }
        Doraemon(d,x);
        WeatherFront(d,x);
        Effects(d,x);
        Pastime(d,x);
        StageProp(d,x);
        if(!Story.Clean&&!frosted&&Story.Style is not (Backdrop.Glass or Backdrop.Solid or Backdrop.Clear))Veil(d);
        d.Pop();
        if(frosted||Story.Style!=Backdrop.Clear)d.DrawRoundedRectangle(null,P(frosted?"#38232B38":"#290F2339",.8),new Rect(.7,.7,W-1.4,36.6),corner,corner);
    }
    void SceneryLayer(DrawingContext d,Rect area,bool frosted,GlassOptions optics)
    {
        if(Story.Clean)d.DrawRectangle(tint??B(White),null,area);
        else
        {
            if(frosted)
            {
                // Fade scenery and filled weather together, leaving the actor and meters crisp.
                d.PushOpacity(1-Transmission*(Story.Style==Backdrop.Mist?.17:.46));
            }
            if(frosted && Story.Style is (Backdrop.Glass or Backdrop.Clear or Backdrop.Solid))
                SkyFill(d,tint??B(White));
            else
            {
                if(fade<1){SceneBase(d,previousSky);d.PushOpacity(Smooth(fade));}
                SceneBase(d,currentSky);
                if(fade<1)d.Pop();
            }
            WeatherBase(d);
            if(frosted){d.Pop();GlassHighlights(d,optics);}
            if(Story.Winter && Story.Sweep>0){
                double edge=Blade*(1-Smooth((Story.Age-25.55)/.45));
                d.DrawRectangle(tint??B(White),null,new Rect(edge,0,W-edge,38));
            }
        }
        if(Story.Clean)Snowman(d);
    }
    void Behind(DrawingContext d,double x)
    {
        if(M==Move.Low)
        {
            Cloud(d,"#687690",x,7,1.35);
            for(int i=0;i<5;i++)
            {
                var y=9+(A*22+i*5)%14;
                Stroke(d,"#39619C",.8,x-11+i*5,y,x-12+i*5,y+2);
            }
        }
        if(M==Move.Return)
            for(int i=0;i<7;i++)
            {
                double y=5+(i*7)%24;double sx=(i*97+A*142)%W;
                Stroke(d,"#BCFFFFFF",1,sx,y,sx+7,y);
            }
        if(M==Move.Kick && Abs(Model.DX)>28)
            for(int i=1;i<=4;i++)
                Oval(d,"#A3FFFFFF",Model.BallX-Sign(Model.DX)*(4+i*2),Model.BallY-Model.DY*i*.017,1.1-i*.19,1.1-i*.19);
    }
}
