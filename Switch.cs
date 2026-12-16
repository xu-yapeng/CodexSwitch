using static CodexSwitch.Platform;
namespace CodexSwitch;
// Windows adaptation of SwitcherCore/SwitchService.swift (see Upstream/LICENSE).
// The validated active file is the authority. Never commit a stale legacy active-account marker.
sealed class Switcher(string home,string vault,string store,Action idle)
{
    public readonly Accounts Accounts=new(home,vault);
    public readonly Backup Backup=new(home,store);
    Inventory? lastSwitch;
    public bool HasBaseline=>lastSwitch!=null;
    public int Run(Profile target,string? currentKey,string currentName,Action<string> progress,CancellationToken token, Action? afterWrite=null)
    {
        var dest=Accounts.Load(target);
        idle();
        var original=Accounts.Current();
        Expect((original==null?null:Accounts.Key(original))==currentKey,Ui.Pick("本机登录已经变化，请先刷新。","Local login changed. Refresh first."));
        Expect(currentKey!=target.Key,Ui.Pick("这个账号已经在使用中。","This account is already active."));
        if(original!=null) Accounts.Save(original,currentName);
        if(target.Legacy) Accounts.Save(dest,target.Name);
        // Only IDs and per-thread counts live in memory. A normal switch never accesses the backup store.
        token.ThrowIfCancellationRequested();
        progress(Ui.Pick("正在核对会话索引…","Checking the session index…"));
        var before=Inventory.Read(home);
        Expect(before.Threads.Count>0,Ui.Pick("会话索引为空，请检查本机数据目录。","Session index is empty. Check the local data folder."));
        progress(Ui.Pick("正在切换并复核会话…","Switching and verifying history…"));
        void GuardCurrent(byte[]? expected)
        {
            idle();
            var active=Accounts.Current();
            Expect(expected==null?active==null:active!=null && active.SequenceEqual(expected),Ui.Pick("登录文件已被其他程序更改，未覆盖新登录。","Another program changed the login file. It was left intact."));
        }
        void Replace(byte[] data,byte[]? expected)
        {
            SecureFiles.AtomicWrite(Accounts.Active,data,()=>GuardCurrent(expected),overwrite:expected!=null);
        }
        Expect(dest.SequenceEqual(Accounts.Load(target)),Ui.Pick("目标账号已改变，请刷新。","Target account changed. Refresh first."));
        token.ThrowIfCancellationRequested();
        Replace(dest,original);
        try
        {
            afterWrite?.Invoke();
            VerifyIdentity(target.Key);
            GuardCurrent(dest);
            before.Compare(Inventory.Read(home));
            GuardCurrent(dest);
            lastSwitch=before;
            return before.Threads.Count;
        }
        catch
        {
            try
            {
                if(original!=null) Replace(original,dest);
                else { GuardCurrent(dest); File.Delete(Accounts.Active); }
                GuardCurrent(original);
            }
            catch { throw new Guard(Ui.Pick("切换后校验异常，因程序已启动或文件有变化，未继续覆盖。请刷新查看当前账号。","Verification failed and the app started or files changed. Refresh to check the current account.")); }
            throw new Guard(Ui.Pick("切换后校验异常，已回退登录。请核对本地历史。","Verification failed. Restored the previous login. Check your history."));
        }
    }
    public void VerifyIdentity(string targetKey)
    {
        var current=Accounts.Current();
        Expect(current!=null && Accounts.Key(current)==targetKey,Ui.Pick("当前登录与目标身份不一致，请在桌面端检查登录。","Unexpected account after switching. Check the login in Codex."));
    }
    public int VerifyHistory()
    {
        var now=Inventory.Read(home);
        lastSwitch?.Compare(now);
        return lastSwitch?.Threads.Count??now.Threads.Count;
    }
}
