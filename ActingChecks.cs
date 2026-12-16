using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CodexSwitch;
static partial class StageChecks
{
    static void CheckActing(Action<bool,string> check,bool export)
    {
        var mesh=new Doraemon3D();
        foreach(var mode in Bar.StyleList.Where(x=>x.Mode>=Backdrop.Garden))
        foreach(int facing in new[]{1,-1})
        {
            var s=new PlayState(7);
            s.Configure(new(Style:mode.Mode,Activity:Activity.Quiet));
            s.X=facing>0?54:536;
            int launches=0;
            bool attached=true,clear=true;
            double low=0,high=0;
            for(int i=1;i<=139;i++){
                s.Advance(.1);
                if(i%4==0||mode.Mode==Backdrop.Fireworks){
                    mesh.Render(s);
                    clear&=mesh.Crown>=.7 && mesh.Sole<=36.4;
                    if(s.Pose.Grip>.999)attached&=Math.Abs(mesh.GripX-facing*s.Pose.HandX)<.02&&Math.Abs(mesh.GripY-s.Pose.HandY)<.02;
                }
                low=Math.Min(low,s.Pose.Lift);high=Math.Max(high,s.Pose.Lift);
                if(mode.Mode==Backdrop.Fireworks && i>=10 && i<=118 && (i-10)%18==0)
                {
                    check(s.Action==Move.Sparkler&&mesh.LeftGround>2&&mesh.RightGround>2&&s.Pose.Grip>.99,"volley in flight "+i+" facing "+facing);
                    launches++;
                }
            }
            check(clear&&attached,mode.Mode+" visible with attached prop facing "+facing);
            if(mode.Mode==Backdrop.Fireworks)check(launches==7&&low< -1.5&&high>2,"firework load and release");
            double before=s.SceneTime;
            s.Interact(Move.Pet);s.Advance(1);
            check(s.SceneTime==before,"effects wait during pet "+mode.Mode);
            s.Advance(1.4);
            check(s.Action==s.Weather.Cue,"resume after pet "+mode.Mode);
        }
        var idle=new PlayState(4);
        idle.Configure(new(Style:Backdrop.Mist,Activity:Activity.Quiet));
        idle.Advance(1);mesh.Render(idle);
        check(Math.Abs(mesh.LeftGround-mesh.RightGround)>1.4,"idle shifts onto one foot");
        idle.Advance(5);mesh.Render(idle);
        check(idle.Pose.Sit>.95&&idle.Pose.Lift< -2,"idle sits down");
        idle.Advance(7);
        check(idle.Pose.Sit<.01,"idle gets up");
        if(!export)return;
        using var output=new BinaryWriter(File.Create("obj/acting.gif"));
        bool first=true;
        foreach(var mode in new[]{Backdrop.Fireworks,Backdrop.Mist,Backdrop.Pond,Backdrop.Plane})
        {
            var actor=new Playfield(17);actor.Configure(new(Style:mode,Activity:Activity.Quiet));
            actor.Model.X=54;actor.SetScene(Sky.Day);
            for(int i=0;i<(mode==Backdrop.Mist?205:mode==Backdrop.Fireworks?120:75);i++)
            {
                actor.Step(.064);
                var view=new DrawingVisual();
                using(var dc=view.RenderOpen()){
                    dc.DrawImage(Render(actor,339,38,4),new Rect(-96,0,1356,152));
                }
                var bmp=new RenderTargetBitmap(460,152,96,96,PixelFormats.Pbgra32);
                bmp.Render(view);WriteFrame(output,bmp,first,8);first=false;
                if(mode==Backdrop.Fireworks && i is 7 or 15 or 22 || mode==Backdrop.Mist && i==105)
                    Png(bmp,$"obj/pose-{mode}-{i}.png");
            }
        }
        output.Write((byte)0x3B);
    }
}
