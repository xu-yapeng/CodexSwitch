namespace CodexSwitch;

enum LensPower { Off, Subtle, Standard, Strong }
enum RimLight { Off, Soft, Bright }
record GlassOptions(int Transparency=65,LensPower Power=LensPower.Standard,RimLight Rim=RimLight.Soft,
                    bool Focus=true,bool Shine=true,int BackdropTransparency=52,int Bend=65,int Blur=32,bool Live=true,bool StripFrost=false,int StripAlpha=65)
{
    internal GlassOptions Normalize()=>this with{
        StripAlpha=Math.Clamp(StripAlpha,0,100),Transparency=Math.Clamp(Transparency,0,100),
        BackdropTransparency=Math.Clamp(BackdropTransparency,0,100),
        Bend=Math.Clamp(Bend,0,100),Blur=Math.Clamp(Blur,0,100),
        Power=Enum.IsDefined(Power)?Power:LensPower.Standard,
        Rim=Enum.IsDefined(Rim)?Rim:RimLight.Soft
    };
    internal double Offset=>Power switch{LensPower.Subtle=>.65,LensPower.Standard=>1.35,LensPower.Strong=>2.25,_=>0};
    internal double Light=>Rim switch{RimLight.Off=>0,RimLight.Bright=>1,_=>.64};
}
