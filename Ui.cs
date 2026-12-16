using System.Windows;
using System.Globalization;
namespace CodexSwitch;

static class Ui
{
    static readonly string Preference=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexSwitch","language.txt");
    internal static bool English {get; private set;}
    internal static string Pick(string zh,string en)=>English?en:zh;
    internal static void Initialize(string[] args)
    {
        if(args.Contains("--test")){English=args.Contains("--english");return;}
        English=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh";
        try{if(File.Exists(Preference))English=File.ReadAllText(Preference).Trim()=="en";}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static void Toggle()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Preference)!);
        Platform.Atomic(Preference,Encoding.UTF8.GetBytes(English?"zh":"en"));
        English=!English;
    }
    internal static void Apply(ResourceDictionary r)
    {
        r["Local310"]=Pick("Codex 额度与账号","Codex quota and accounts");
        r["Local311"]=Pick("5 小时剩余额度","5-hour quota remaining");
        r["Local177"]=Pick("每周剩余额度","Weekly quota remaining");
        r["Local312"]=Pick("展开悬浮栏","Expand overlay");
        r["Local313"]=Pick("单击展开 · 拖动移动","Click to expand or drag to move");
        r["Local314"]=Pick("全部刷新","Refresh");
        r["Local266"]=Pick("折叠","Fold");
        r["Local315"]=Pick("只显示哆啦 A 梦，单击角色展开","Show just Doraemon. Click to expand.");
        r["Local316"]=Pick("切换账号","Switch account");
        r["Local317"]=Pick("账号管理与设置","Accounts and settings");
        r["Local318"]=Pick("删除","Remove");
        r["Local319"]=Pick("从切换器删除，不影响当前登录或会话","Remove the saved account without changing history or the current login");
        r["Local283"]=Pick("Codex 账号切换器","CodexSwitch");
        r["Local320"]=Pick("点击选择本地头像，右键恢复姓名头像","Click to choose a photo. Right-click to restore initials.");
        r["Local229"]=Pick("添加账号","Add account");
        r["Local321"]=Pick("刷新","Refresh");
        r["Local322"]=Pick("账号","Accounts");
        r["Local224"]=Pick("保存账号","Save account");
        r["Local323"]=Pick("更换当前账号头像","Change current account photo");
        r["Local324"]=Pick("在 Codex 窗口显示悬浮栏","Show overlay in Codex");
        r["Local325"]=Pick("仅在 Codex 位于前台时显示，最小化或切到其他窗口时隐藏","Hide when Codex loses focus or is minimized");
        r["Local326"]=Pick("缩小悬浮栏","Shrink overlay");
        r["Local327"]=Pick("放大悬浮栏","Enlarge overlay");
        r["Local328"]=Pick("复位","Reset");
        r["Local329"]=Pick("位置和大小复位","Reset size and position");
        r["Local55"]=Pick("外观与互动","Appearance");
        r["Local330"]=Pick("悬浮栏背景","Bar color");
        r["Local331"]=Pick("输入十六进制颜色，如 #E9F5ED","Enter a hex color, e.g. #E9F5ED");
        r["Local332"]=Pick("应用","Apply");
        r["Local333"]=Pick("备用账号额度","Other accounts");
        r["Local11"]=Pick("重新登录","Sign in again");
        r["Local334"]=Pick("更换备用账号头像","Change account photo");
        r["Local335"]=Pick("添加另一个账号后，即可在这里切换。","Add another account to switch here.");
        r["Local336"]=Pick("恢复副本","Restore copy");
        r["Local256"]=Pick("手动备份","Back up");
        r["Local337"]=Pick("核对会话","Verify history");
        r["Local338"]=Pick("本地会话","Local history");
        r["Local216"]=Pick("取消","Cancel");
    }
}
