using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using static CodexSwitch.Platform;
namespace CodexSwitch;

// The Windows desktop app handles Ctrl+Q via its application menu. Closing its
// main window merely hides it when "keep running in the background" is on.
static class DesktopQuit
{
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Entry
    {
        public uint Size, Usage;
        public int Id;
        public UIntPtr Heap;
        public uint Module, Threads;
        public int Parent, Priority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Name;
    }
    [DllImport("kernel32.dll")] static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags,uint processId);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32FirstW(SafeFileHandle h,ref Entry entry);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32NextW(SafeFileHandle h,ref Entry entry);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle,int cmd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr handle);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(uint n,[In] Input[] input,int size);
    // x64 INPUT structure with the KEYBDINPUT member of its native union.
    [StructLayout(LayoutKind.Explicit, Size=40)]
    struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint Flags;
    }
    internal static bool BelongsToDesktop(int id,Dictionary<int,int> parent,HashSet<int> desktop)
    {
        var visited=new HashSet<int>();
        while(id>0&&visited.Add(id))
        {
            if(desktop.Contains(id))return true;
            if(!parent.TryGetValue(id,out id))break;
        }
        return false;
    }
    internal static void CheckIndependentClients()
    {
        var app=Installation();
        var desktop=new HashSet<int>();
        var cli=new List<int>();
        var parent=new Dictionary<int,int>();
        using var self=Process.GetCurrentProcess();
        using var snapshot=CreateToolhelp32Snapshot(2,0);
        var entry=new Entry{Size=(uint)Marshal.SizeOf<Entry>()};
        Expect(!snapshot.IsInvalid&&Process32FirstW(snapshot,ref entry),Ui.Pick("无法检查正在运行的 Codex 客户端，已取消。","Cannot check running Codex clients."));
        do
        {
            parent[entry.Id]=entry.Parent;
            var isCli=string.Equals(entry.Name,"codex.exe",StringComparison.OrdinalIgnoreCase);
            if(!isCli && !string.Equals(entry.Name,Path.GetFileName(app.Executable),StringComparison.OrdinalIgnoreCase))continue;
            try
            {
                using var proc=Process.GetProcessById(entry.Id);
                if(proc.HasExited||proc.SessionId!=self.SessionId)continue;
                if(isCli)cli.Add(entry.Id);
                else if(DesktopController.MatchesInstallation(proc,app))desktop.Add(entry.Id);
            }
            catch(ArgumentException){}
            catch(InvalidOperationException){}
        }while(Process32NextW(snapshot,ref entry));
        Expect(cli.All(id=>BelongsToDesktop(id,parent,desktop)),Ui.Pick("检测到独立运行的 Codex CLI 或编辑器会话。为保护其他任务，本次未关闭桌面端，也未切换登录。","A separate CLI or editor session is active. Codex was left running and your login did not change."));
    }
    static bool KeysReleased()=>new[]{0x10,0x11,0x12,0x5B,0x5C,0x51}.All(key=>(GetAsyncKeyState(key)&0x8000)==0);
    internal static bool CanSend(IntPtr target,IntPtr foreground,bool enabled,bool identityVerified,bool released)
        =>target!=IntPtr.Zero&&target==foreground&&enabled&&identityVerified&&released;
    internal static void SendQuit(IntPtr h,Func<IntPtr,bool> verify)
    {
        Input Key(ushort code,bool up=false)=>new(){Type=1,Key=code,Flags=up?2u:0u};
        Input[] sequence=[Key(0x11),Key(0x51),Key(0x51,true),Key(0x11,true)];
        bool ok=verify(h);
        var enabled=IsWindowEnabled(h)&&!IsIconic(h);
        var released=KeysReleased();
        Expect(CanSend(h,Bar.GetForegroundWindow(),enabled,ok,released),Ui.Pick("前台窗口或键盘状态已变化，未发送退出快捷键，请重试。","Focus or keyboard state changed. Retry the switch."));
        var sent=SendInput(4,sequence,Marshal.SizeOf<Input>());
        if(sent is >0 and <4)SendInput(2,[Key(0x51,true),Key(0x11,true)],Marshal.SizeOf<Input>());
        Expect(sent==4,Ui.Pick("Windows 未接受退出请求，登录未变。","Windows did not accept the quit request. Login unchanged."));
    }
    internal static async Task Request(IntPtr preferred,CancellationToken ct)
    {
        var state=DesktopLifetime.Inspect();
        if(!state.Alive)return;
        var h=Bar.IsDesktop(preferred)?preferred:state.Window;
        if(h==IntPtr.Zero)
        {
            // Reactivate the registered Store application if only its tray icon is visible.
            await Launch();
            for(int i=0;i<50 && h==IntPtr.Zero;i++)
            {
                await Task.Delay(120,ct);
                h=DesktopLifetime.Inspect().Window;
            }
        }
        if(h!=IntPtr.Zero&&IsIconic(h))ShowWindowAsync(h,9);
        for(int i=0;i<20 && IsIconic(h);i++)await Task.Delay(80,ct);
        Expect(Bar.IsDesktop(h) && IsWindowEnabled(h),Ui.Pick("Codex 窗口暂不可用，可能存在待处理的对话框。登录未变。","Check Codex for an open dialog. Login unchanged."));
        GetWindowThreadProcessId(h,out var pid);
        using var process=Process.GetProcessById(pid);
        bool Verify(IntPtr window)
        {
            GetWindowThreadProcessId(window,out var live);
            return live==pid&&!process.HasExited&&Bar.IsDesktop(window);
        }
        if(Bar.GetForegroundWindow()!=h)SetForegroundWindow(h);
        for(int i=0;i<20 && (Bar.GetForegroundWindow()!=h||!KeysReleased());i++)await Task.Delay(60,ct);
        ct.ThrowIfCancellationRequested();
        SendQuit(h,Verify);
    }
    internal static async Task WaitUntilIdle(Func<bool> busy,TimeSpan timeout,CancellationToken ct)
    {
        var clock=Stopwatch.StartNew();
        int quiet=0;
        do
        {
            ct.ThrowIfCancellationRequested();
            if(busy())quiet=0;
            else if(++quiet>=3)return;
            await Task.Delay(250,ct).ConfigureAwait(false);
        }while(clock.Elapsed<timeout);
        throw new Guard(Ui.Pick("Codex 尚未完成退出，可能有未保存内容或其他任务。本次没有更换登录，请处理提示后重试。","Codex has not exited. Check for unsaved work and retry. Login unchanged."));
    }
}
