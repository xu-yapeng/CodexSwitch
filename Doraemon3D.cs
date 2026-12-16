using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.MathF;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
namespace CodexSwitch;

// Orthographic ray/ellipsoid intersections, with per-pixel surface normals,
// lighting and a depth buffer. Built for the small transparent WPF overlay.
sealed class Doraemon3D
{
    internal const int Width=36,Height=38,SS=5;
    const int W=Width*SS,H=Height*SS;
    const int Blue=0x00AEE1, Red=0xF63519,White=0xFFFDF9,Black=0x141F2D;
    readonly float[] depth=new float[W*H];
    readonly int[] pixel=new int[W*H],result=new int[W*H];
    readonly WriteableBitmap frame=new(W,H,96,96,PixelFormats.Pbgra32,null);
    static readonly V lamp=V.Normalize(new(-.42f,.74f,.73f)),half=V.Normalize(lamp+V.UnitZ);
    enum Skin {Solid,Head,Eye,Belly,Bell,Mitts}
    Motion3D pose=null!;
    float smile,gaze,blink,brow,pet,down,pupil,turn;
    internal double Crown{get;private set;}
    internal double Sole{get;private set;}
    internal int Covered{get;private set;}
    readonly sbyte[] iris=new sbyte[W*H];
    internal int LeftPixels,RightPixels;
    internal float GripX,GripY;
    internal float LeftGround,RightGround;
    static Q Rot(float yaw,float pitch=0,float roll=0)=>Q.CreateFromYawPitchRoll(yaw,pitch,roll);
    static V At(V origin,Q q,float x,float y,float z)=>origin+V.Transform(new V(x,y,z),q);
    static int Light(int col,float value,float spec)
    {
        int Chan(int v)=>Math.Clamp((int)((v&255)*value+spec),0,255);
        return unchecked((int)0xff000000)|(Chan(col>>16)<<16)|(Chan(col>>8)<<8)|Chan(col);
    }
    int Material(Skin skin,V p,int paint,int side)
    {
        float x=p.X,y=p.Y,z=p.Z,u=Abs(x);
        if(skin==Skin.Head)
        {
            if(z<.02f || x*x*1.11f+(y+.27f)*(y+.27f)*1.32f>1)return Blue;
            float smileBottom=-.61f+.48f*x*x;
            float mouthTop=smileBottom+smile*Max(0,.45f-.82f*x*x);
            if(u<.75f)
            {
                if(brow>.5f)
                {
                    if(u<.34f&&Abs(y+.46f+x*x*1.65f)<.04f)return Black;
                }
                else if(down>.62f)
                {
                    if(x*x+(y+.45f)*(y+.45f)<.013f)return 0x6E1A20;
                }
                else if(y>=smileBottom-.038f&&y<=mouthTop+.033f)
                {
                    if(y<smileBottom+.014f||y>mouthTop-.012f)return Black;
                    return y<-.34f-.9f*x*x?0xFC7768:0x87242B;
                }
            }
            if(u<.030f&&y>.0f+Max(-.62f,brow>.5f?-.46f:mouthTop)&&y<.23f)return Black;
            if(u>.34f&&u<.903f)
            {
                float spread=.106f+.18f*u;
                if(Abs(y+.046f)<.029f||Abs(Abs(y+.046f)-spread)<.029f)return Black;
            }
            if(pet>.4f && (u-.6f)*(u-.6f)+4*(y+.27f)*(y+.27f)<.016f)return 0xFF9887;
            return White;
        }
        if(skin==Skin.Eye)
        {
            if(z<.31f)return 0x718595;
            if(blink>.53f)
                return Abs(y-((pet>.4f?.15f:-.24f)+(pet>.4f?-.6f:.35f)*x*x))<.123f && u<.72f?Black:White;
            if(brow>.42f&&y>.36f-.42f*x*side)return y>.5f-.42f*x*side?White:Black;
            float dx=x-Math.Clamp(gaze*.76f+.12f*turn-side*.18f,-.39f,.39f);
            float dy=y+.08f+pupil;
            if(dx*dx*4.88f+dy*dy*3.68f<1){
                if((dx-.12f)*(dx-.12f)+(dy-.17f)*(dy-.17f)<.012f)return White;
                return 0x080D16;
            }
            if(z<.48f)return 0xBED0D5;
        }
        if(skin==Skin.Belly)
        {
            if(z<0||x*x*1.34f+(y-.12f)*(y-.12f)*1.76f>1)return Blue;
            if(u<.587f)
            {
                if(Abs(y-.015f)<.053f)return 0x414F61;
                if(y<0&&Abs(y+Sqrt(Max(0,.344f-x*x))*.78f)<.05f)return 0x738694;
                if(y>.018f&&y<.11f&&down>.1f)return 0x513231;
            }
            return White;
        }
        if(skin==Skin.Bell)
        {
            if(Abs(y-.21f)<.13f)return 0x97600E;
            if(z>.38f&&(x*x+(y+.26f)*(y+.26f)<.077f||u<.091f&&y<-.2f))return Black;
        }
        return paint;
    }
    void Orb(V center,V radii,Q rotation,int paint,Skin skin=Skin.Solid,int side=0)
    {
        V ax=V.Transform(V.UnitX,rotation),ay=V.Transform(V.UnitY,rotation),az=V.Transform(V.UnitZ,rotation);
        V inv=V.One/radii;
        V dx=new V(ax.X,ay.X,az.X)*inv,dy=new V(ax.Y,ay.Y,az.Y)*inv,dz=new V(ax.Z,ay.Z,az.Z)*inv;
        float a=dz.LengthSquared(), ia=1/a;
        float rx=(new V(ax.X,ay.X,az.X)*radii).Length();
        float ry=(new V(ax.Y,ay.Y,az.Y)*radii).Length();
        float cx=Width*.5f+center.X,cy=34.35f-center.Y;
        int x0=Math.Max(0,(int)Floor((cx-rx)*SS)),x1=Math.Min(W-1,(int)Ceiling((cx+rx)*SS));
        int y0=Math.Max(0,(int)Floor((cy-ry)*SS)),y1=Math.Min(H-1,(int)Ceiling((cy+ry)*SS));
        float gloss=skin is Skin.Eye or Skin.Bell || paint==Red?.31f:paint==Blue?.095f:.052f;
        for(int iy=y0;iy<=y1;iy++)
        {
            V row=dy*(cy-(iy+.5f)/SS);
            for(int ix=x0;ix<=x1;ix++)
            {
                V off=row+dx*((ix+.5f)/SS-cx);
                float b=V.Dot(off,dz);
                float disc=b*b-a*(off.LengthSquared()-1);
                if(disc<=0)continue;
                float t=(Sqrt(disc)-b)*ia;
                int idx=iy*W+ix;
                if(center.Z+t<=depth[idx])continue;
                depth[idx]=center.Z+t;
                V local=off+t*dz;
                V n=V.Normalize(new(V.Dot(local,dx),V.Dot(local,dy),V.Dot(local,dz)));
                int color=skin==Skin.Solid?paint:Material(skin,local,paint,side);
                iris[idx]=(sbyte)(skin==Skin.Eye&&color==0x080D16?side:0);
                float ambient=.69f+.07f*n.Y+.31f*Max(0,V.Dot(n,lamp));
                if(skin==Skin.Belly)ambient*=.96f-.17f*Max(0,local.Y);
                if(skin==Skin.Head&&color!=Blue)ambient+=.06f;
                float h=Max(0,V.Dot(n,half));
                h*=h;h*=h;h*=h;h*=h;
                float spec=255*gloss*h*h+12*Max(0,1-n.Z);
                if(n.Z<.19f)ambient*=.84f;
                pixel[idx]=Light(color,ambient,spec);
            }
        }
    }
    void Link(V a,V b,float radius,int color)
    {
        V v=V.Normalize(b-a);
        var q=Q.Normalize(new Q(V.Cross(V.UnitY,v),1+v.Y));
        if(v.Y<-.9999f)q=Q.CreateFromAxisAngle(V.UnitZ,PI);
        Orb((a+b)*.5f,new(radius,(b-a).Length()*.5f+.72f,radius),q,color);
    }
    internal BitmapSource Render(PlayState m)
    {
        Array.Fill(depth,float.NegativeInfinity);
        Array.Clear(pixel);
        Array.Clear(iris);LeftPixels=RightPixels=0;
        pose=m.Pose;
        float yaw=(float)pose.Yaw;
        float cycle=(float)pose.StepPhase;
        float t=(float)m.Time;
        float seated=(float)pose.Sit;
        float gait=(float)pose.Gait;
        float ride=(float)pose.Flight;
        float lift=(float)pose.Lift;
        float tuck=(float)pose.Tuck;
        float lean=(float)pose.Lean;
        float sway=(float)pose.Sway;
        float kick=(float)pose.Kick;
        smile=(float)pose.Smile;gaze=(float)pose.Glance*.26f;
        blink=(float)pose.Blink;brow=(float)pose.Concern;pet=(float)pose.Hug;
        down=(float)(pose.Doze+pose.Reach);
        pupil=(float)(pose.Reach*.35+pose.Check*.12);
        turn=Sin(yaw);
        float roll=-sway*.068f+(float)pose.Wave*.09f+(float)pose.Doze*.17f+pet*.09f*Sin(t*6);
        float swim=(float)pose.Swim,stroke=(float)pose.Stroke;
        var root=new V(sway-3.5f*swim*turn,7.85f+lift+3.3f*swim-1.4f*seated,0);
        var body=Rot(yaw,lean+1.1f*swim,roll);
        var neck=At(root,body,0,5.4f,0);
        // Three-quarter head while walking, blending back to the full yaw on a real turn.
        float profile=Math.Clamp((Abs(yaw)-1.24f)/.75f,0,1);
        profile=profile*profile*(3-2*profile);
        float headYaw=yaw*(.565f+.435f*profile)+(float)pose.Glance*.105f*(1-gait)*(1-profile);
        var head=Rot(headYaw,(float)pose.Nod+lean*.47f,roll*.83f);
        V skull=At(neck,head,0,7.08f-.56f*tuck+.45f*swim,0);
        // Back tail and body. Depth testing handles all four views continuously.
        var tail=At(root,body,0,-.91f+(float)pose.Tail,-7.2f);
        Link(At(root,body,0,-1,-4.5f),tail,.32f,Black);
        Orb(tail,new(1.28f),body,Red);
        float bend=(float)pose.Bend;
        var pelvis=root+new V(0,bend*.31f,0);
        Orb(pelvis,new(6.6f+.24f*bend,6.95f-.66f*bend-.38f*tuck,6.08f+.17f*bend),body,Blue,Skin.Belly);
        for(int side=-1;side<=1;side+=2)
        {
            float ph=cycle+(side==1?0:PI);
            float swing=Max(0,Sin(ph)),stride=-Cos(ph)*gait;
            float k=side==1?kick:0;
            float toe=.32f*swing*gait+.48f*k+.12f*tuck*(side==1?1:-1);
            float z=stride*(4.25f+(float)(pose.Jog*.73-pose.Stroll*.68))+1.06f+k*6.3f+tuck*(side==1?2.8f:-.9f);
            float fy=1.37f+(float)pose.Height+(2.2f+(float)(pose.Skip*1.4+pose.Jog*.85-pose.Stroll*.45))*swing*gait+3.45f*k+tuck*(side==1?2.5f:1.55f);
            float fx=side*(3.36f+.87f*tuck+.47f*(float)pose.Doze);
            float lifted=Max(0,side*(float)pose.Foot)*(1-seated);
            fy+=lifted*2.2f+seated*(.95f+.62f*Sin(t*3.6f+side*PI/2));
            z+=7.1f*seated+lifted*2.65f;
            toe+=.5f*lifted+seated*.92f;
            fx+=side*seated*.75f;
            var foot=V.Transform(new(fx,fy,z),Rot(yaw));
            foot=V.Lerp(foot,At(root,Rot(yaw),side*2.6f,-1.2f+side*2.1f*Sin(stroke*1.8f),-9.1f),swim);
            var hip=At(pelvis,body,side*2.74f,-2.52f+.56f*bend,.04f);
            var knee=V.Lerp(hip,foot,.59f)+V.Transform(new V(0,.16f,1.02f*tuck+.54f*(float)pose.Bend),Rot(yaw));
            Link(hip,knee,2.69f,Blue);
            Link(knee,foot+V.UnitY*.61f,2.24f,Blue);
            if(ride<.75f)Orb(foot,new(3.44f,1.38f,4.12f),Rot(yaw,-toe),White,Skin.Mitts);
            if(side==1)RightGround=fy-1.37f;else LeftGround=fy-1.37f;
            // Shoulders swing in opposition to the legs; hands lead the reach into the pocket.
            float armPhase=Cos(ph-.31f)*gait*(float)(1+.20*pose.Jog-.46*pose.Stroll);
            float wave=side==1?(float)pose.Wave:0;
            float up=(float)(pose.Stretch+pose.Joy*.13+pose.Tuck*(side==1?1.12:.81));
            float angle=.61f+.12f*Sin(t*2.8f+side)+wave*(1.47f+.32f*Sin(t*14))+up*1.42f;
            angle+=(float)(pose.Skip*.76+pose.Jog*.24);angle-=.37f*gait+.52f*(float)pose.Doze;
            float forward=armPhase*5.5f+1.6f+2.1f*(float)pose.Doze-bend*(float)pose.Joy*2.0f;
            var shoulder=At(root,body,side*4.96f,3.34f,0);
            var hand=At(root,body,side*(5.4f+5.58f*Sin(angle)),3.1f-5.7f*Cos(angle)+1.4f*Abs(armPhase),forward);
            hand=V.Lerp(hand,At(root,Rot(yaw),side*5.8f,3.7f+side*5.4f*Sin(stroke),3+side*7.6f*Cos(stroke)),swim);
            hand=V.Lerp(hand,At(root,Rot(yaw),side*2.8f,2.6f-side*2.2f+.7f*Sin(t*7),11+side*1.7f),(float)pose.Scoop);
            hand=V.Lerp(hand,At(root,Rot(yaw),side*3.3f,4.6f+3*Sin(t*5+side*.3f),10.8f+2*Cos(t*5)),(float)pose.Pack);
            if(side>0)
            {
                hand=V.Lerp(hand,At(root,body,.68f,-.14f,6.44f),(float)pose.Reach);
                hand=V.Lerp(hand,At(root,body,9.35f,5.8f,4.4f),(float)Math.Max(pose.Take,pose.Check));
                hand=V.Lerp(hand,At(root,body,9.2f,.6f,2.5f),brow);
                hand=V.Lerp(hand,At(root,body,6.2f,6.5f+Sin(t*6),6),pet);
            }
            hand=V.Lerp(hand,At(root,body,side*5.9f,.38f+.48f*Sin(t*3+side),7.6f),seated);
            if(side==(m.Look<0?-1:1)){
                hand=V.Lerp(hand,new V(side*(float)pose.HandX,34.35f-(float)pose.HandY,7.3f),(float)pose.Grip);
                GripX=hand.X;GripY=34.35f-hand.Y;
            }else{
                hand=V.Lerp(hand,At(root,body,side*10.5f,3.7f,1.7f),(float)pose.CounterArm);
            }
            var elbow=V.Lerp(shoulder,hand,.49f)+V.Transform(new V(side*(.53f+(float)pose.Reach*2.2f),-.55f,0),body);
            Link(shoulder,elbow,1.98f,Blue);Link(elbow,hand,1.79f,Blue);
            Orb(hand,new(1.95f),body,White,Skin.Mitts);
        }
        Orb(skull,new(10.36f,9.56f,9.95f),head,Blue,Skin.Head);
        foreach(int i in new[]{-1,1})
        {
            float k=Abs(Sin(headYaw))*(1-profile);
            var eye=At(skull,head,i*(2.01f+.33f*k),4.94f,8.16f+.49f*k);
            var eyeRotation=Rot(headYaw*(1-.76f*k),(float)pose.Nod*.52f,roll*.83f);
            Orb(eye,new(2.04f-.32f*k,2.64f,1.64f),eyeRotation,White,Skin.Eye,i);
        }
        Orb(At(skull,head,0,2.08f,9.85f),new(1.42f),head,Red);
        Orb(neck,new(7.24f,1.07f,7.25f),body,0xE73221);
        var bell=At(neck,body,(float)pose.Bell,-1.72f,7.21f);
        Orb(bell,new(1.87f),body,0xFFD033,Skin.Bell);
        Finish();
        return frame;
    }
    void Finish()
    {
        int top=H,bottom=0;
        Covered=0;
        Array.Clear(result);
        for(int y=1;y<H-1;y++)
        for(int x=1;x<W-1;x++)
        {
            int idx=y*W+x;
            int c=pixel[idx];
            if(c==0)
            {
                if(pixel[idx-1]!=0||pixel[idx+1]!=0||pixel[idx-W]!=0||pixel[idx+W]!=0)
                    result[idx]=unchecked((int)0xDC0A2334);
                continue;
            }
            if(iris[idx]<0)LeftPixels++;else if(iris[idx]>0)RightPixels++;
            Covered++;top=Math.Min(top,y);bottom=Math.Max(bottom,y);
            float f=depth[idx];
            float gap=Max(Max(depth[idx-1]-f,depth[idx+1]-f),Max(depth[idx-W]-f,depth[idx+W]-f));
            float ao=gap>.45f?Max(.71f,1-gap*.065f):1;
            if(pixel[idx-1]==0||pixel[idx+1]==0||pixel[idx-W]==0||pixel[idx+W]==0)ao*=.69f;
            result[idx]=ao==1?c:Light(c,ao,0);
        }
        Crown=top/(double)SS;Sole=bottom/(double)SS;
        frame.WritePixels(new System.Windows.Int32Rect(0,0,W,H),result,W*4,0);
    }
}
