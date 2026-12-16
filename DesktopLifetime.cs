using static CodexSwitch.Platform;

namespace CodexSwitch;

// A minimized window, tray icon and foreground changes do not define application lifetime.
sealed class DesktopLifetime(bool automatic,long start)
{
    long? absent;
    bool seen;
    internal bool ShouldQuit(long now,bool alive,bool busy)
    {
        if(alive)seen=true;
        if(alive||busy){absent=null;return false;}
        absent??=now;
        return seen?now-absent>=3000:automatic && now-start>=45000;
    }
    internal static (bool Alive,IntPtr Window) Inspect()
    {
        using var self=Process.GetCurrentProcess();
        var app=Installation();
        var name=Path.GetFileNameWithoutExtension(app.Executable);
        var processes=Process.GetProcessesByName(name);
        bool alive=false;
        try
        {
            foreach(var p in processes)
            {
                try
                {
                    if(p.SessionId!=self.SessionId||p.HasExited || !DesktopController.MatchesInstallation(p,app))continue;
                    if(name.Equals("codex",StringComparison.OrdinalIgnoreCase) &&
                        p.MainModule?.FileName.Contains(@"\resources\",StringComparison.OrdinalIgnoreCase)==true)continue;
                    alive=true;
                    if(p.MainWindowHandle!=IntPtr.Zero)return (true,p.MainWindowHandle);
                }
                catch(InvalidOperationException){}
                catch(System.ComponentModel.Win32Exception){}
            }
            return (alive,IntPtr.Zero);
        }
        finally{foreach(var p in processes)p.Dispose();}
    }
}
