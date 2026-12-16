global using System.IO;
global using System.Diagnostics;
global using System.Text;
global using System.Text.Json;
global using System.Security.Cryptography;
global using System.Text.RegularExpressions;
global using CodexAccountSwitcher.Core;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.InteropServices;

namespace CodexSwitch;

static class Platform
{
    static string Location(string key,string fallback)
    {
        var value=Environment.GetEnvironmentVariable(key)??Environment.GetEnvironmentVariable(key,EnvironmentVariableTarget.User);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(string.IsNullOrWhiteSpace(value)?fallback:value));
    }
    public static readonly string Home=Location("CODEX_HOME",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"));
    public static readonly string Store=Location("CODEX_SWITCH_BACKUP_DIR",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexSwitch","Backups"));
    const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
    public static string Vault => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexSwitch", "Accounts");
    public static bool Busy()
    {
        try
        {
            if(DesktopController.CountRunningProcesses(Installation())>0) return true;
            var processes=Process.GetProcessesByName("codex");
            try {return processes.Any(p=>!p.HasExited);}
            finally {foreach(var proc in processes)proc.Dispose();}
        }
        catch { return true; }
    }

    public static void CheckHome()
    {
        Expect(Directory.Exists(Home) && File.Exists(Path.Combine(Home,"state_5.sqlite"))
            && File.Exists(Path.Combine(Home,"thread_history_1.sqlite")) && Directory.Exists(Path.Combine(Home,"sessions")),
            Ui.Pick("本机历史库路径发生变化，已暂停切换。","Cannot find the local history database. Switch paused."));
        foreach (var scope in new[]{EnvironmentVariableTarget.User,EnvironmentVariableTarget.Process,EnvironmentVariableTarget.Machine})
        {
            var h = Environment.GetEnvironmentVariable("CODEX_HOME",scope);
            if (!string.IsNullOrEmpty(h)) Expect(Path.TrimEndingDirectorySeparator(Path.GetFullPath(h)).Equals(Home,StringComparison.OrdinalIgnoreCase),Ui.Pick("CODEX_HOME 已更改，请检查数据位置。","CODEX_HOME changed. Check the data folder."));
            Expect(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CODEX_SQLITE_HOME",scope)),Ui.Pick("检测到独立数据库目录，已暂停切换。","Separate SQLite directories are unsupported."));
        }
        var cfg = Path.Combine(Home,"config.toml");
        if(File.Exists(cfg))
        foreach(var line in File.ReadLines(cfg))
        {
            Expect(!Regex.IsMatch(line,@"^\s*sqlite_home\s*="),Ui.Pick("检测到独立数据库目录，已暂停切换。","Separate SQLite directories are unsupported."));
            if (Regex.IsMatch(line,@"^\s*cli_auth_credentials_store\s*="))
                Expect(Regex.IsMatch(line,"^\\s*cli_auth_credentials_store\\s*=\\s*['\"]file['\"]\\s*(#.*)?$"),Ui.Pick("需要 Codex 的文件登录模式。","Use file-based Codex login."));
        }
    }

    public static void Expect(bool ok,string message) { if(!ok) throw new Guard(message); }
    public static void Plain(string path) => Expect((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,Ui.Pick("检测到重定向文件或目录，已停止操作。","Redirected path detected. Operation stopped."));

    public static void PrivateDirectory(string path)
    {
        var user = WindowsIdentity.GetCurrent().User!;
        var dir=new DirectoryInfo(path);
        if(!dir.Exists) SecureFiles.CreatePrivateDirectory(path);
        SecureFiles.RejectLinks(path);
        var actual = dir.GetAccessControl();
        Expect(user.Equals(actual.GetOwner(typeof(SecurityIdentifier))) && actual.AreAccessRulesProtected &&
            actual.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().All(a=>a.IdentityReference.Equals(user)||a.IdentityReference.Value=="S-1-5-18"),
            Ui.Pick("数据文件夹的访问权限不符合要求，已暂停。","Folder permissions failed validation."));
    }

    public static void Atomic(string file, byte[] data) => SecureFiles.AtomicWrite(file,data);

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern int GetPackagesByPackageFamily(string family, ref uint count, IntPtr names,ref uint length, IntPtr buffer);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern int GetPackagePathByFullName(string package,ref uint len,StringBuilder? path);
    public static string Cli()
    {
        uint n=0,len=0;
        GetPackagesByPackageFamily(Family,ref n,IntPtr.Zero,ref len,IntPtr.Zero);
        Expect(n is >0 and <100 && len<100000,Ui.Pick("未找到本机 Codex 安装包。","Codex package not found."));
        var names=Marshal.AllocHGlobal((int)n*IntPtr.Size);
        var buffer=Marshal.AllocHGlobal((int)len*2);
        try
        {
            if(GetPackagesByPackageFamily(Family,ref n,names,ref len,buffer)==0)
            for(int i=0;i<n;i++)
            {
                var name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,i*IntPtr.Size))!;
                uint size=0;
                GetPackagePathByFullName(name,ref size,null);
                if(size==0) continue;
                var path=new StringBuilder((int)size);
                if(GetPackagePathByFullName(name,ref size,path)!=0) continue;
                var exe=Path.Combine(path.ToString(),"app","resources","codex.exe");
                if(File.Exists(exe)) return exe;
            }
        }
        finally { Marshal.FreeHGlobal(names); Marshal.FreeHGlobal(buffer); }
        throw new Guard(Ui.Pick("未找到桌面端附带的 Codex CLI。","Bundled Codex CLI not found."));
    }
    public static DesktopInstallation Installation()
    {
        var package=Directory.GetParent(Cli())!.Parent!.Parent!.FullName;
        var manifest=System.Xml.Linq.XDocument.Load(Path.Combine(package,"AppxManifest.xml"));
        var app=manifest.Descendants().Single(x=>x.Name.LocalName=="Application" && (string?)x.Attribute("Id")=="App");
        var path=Path.GetFullPath(Path.Combine(package,(string)app.Attribute("Executable")!));
        Expect(path.StartsWith(package+"\\",StringComparison.OrdinalIgnoreCase) && File.Exists(path),Ui.Pick("找不到桌面应用程序。","Desktop app not found."));
        return new DesktopInstallation(path,Family+"!App");
    }
    public static Task Launch() => new DesktopController(_=>Task.FromResult(Installation())).OpenAsync(CancellationToken.None);

    public static string Explain(Exception ex) => ex switch {
        Guard => ex.Message,
        UnauthorizedAccessException => Ui.Pick("没有文件访问权限。请检查本机数据目录。","Access denied. Check the local data folder."),
        IOException => Ui.Pick("读写失败，请检查磁盘空间和文件占用。","Check free space and file permissions."),
        CryptographicException => Ui.Pick("当前 Windows 用户无法解密此账号，请重新登录。","Sign in again. Windows could not decrypt this account."),
        JsonException or FormatException => Ui.Pick("账号或备份格式不完整，已停止操作。","Incomplete login or backup format."),
        OperationCanceledException => Ui.Pick("已取消操作。","Cancelled."),
        _ => Ui.Pick("操作未完成，请刷新后重试。错误类型为 ","Refresh and retry. Error type: ")+ex.GetType().Name
    };
}
sealed class Guard(string message):Exception(message);
