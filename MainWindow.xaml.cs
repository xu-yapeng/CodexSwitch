using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static CodexSwitch.Platform;
namespace CodexSwitch;
public partial class MainWindow : Window
{
    readonly Switcher service=new(Home,Vault,Store,()=>Expect(!Busy(),Ui.Pick("检测到 Codex 正在运行，已暂停切换。","Codex is still running. Switch paused.")));
    CancellationTokenSource? work;
    string? currentKey;
    Profile? savedCurrent;
    bool valid;
    Bar? bar;
    DesktopLifetime? lifetime;
    bool desktopAlive,exiting;
    internal bool Working=>work!=null;
    bool quickDialog;
    void ZoomIn(object s,RoutedEventArgs e)=>bar?.PanelZoom(1);
    void ZoomOut(object s,RoutedEventArgs e)=>bar?.PanelZoom(-1);
    void ResetBar(object s,RoutedEventArgs e)=>bar?.PanelZoom(0);
    internal void Begin(bool floating)
    {
        lifetime=new DesktopLifetime(floating,Environment.TickCount64);
        EnableBar.IsChecked=!BarPreferences.Read(Vault).Hidden;
        bar=new Bar(this);
        Closed+=async (_,_)=>await ExitAfterSync();
        bar.Initialize();
        if(EnableBar.IsChecked==true)bar.Start();
        CheckDesktop();
        timer.Start();
        if(!floating)OpenPanel();
    }
    void CheckDesktop()
    {
        if(exiting||lifetime==null)return;
        try{desktopAlive=DesktopLifetime.Inspect().Alive;}
        catch{desktopAlive=false;}
        if(lifetime.ShouldQuit(Environment.TickCount64,desktopAlive,Working||quickDialog||OwnedWindows.Count>0))
            _=ExitAfterSync();
    }
    internal void OpenPanel()
    {
        if(quickDialog)return;
        if(!IsVisible)Show();
        WindowState=WindowState.Normal;Activate();
        if(!Working)RefreshView();
        if(EnableBar.IsChecked!=true)bar?.ForceRefresh();

    }
    async Task ExitAfterSync()
    {
        if(exiting)return;
        exiting=true;timer.Stop();
        if(bar!=null){bar.Stop();await bar.Drain();}
        Application.Current.Shutdown();
    }
    internal async void TurnOff()
    {
        EnableBar.IsChecked=false;
        bar?.SetHidden(true);
        bar?.Stop();
        if(!IsVisible)await ExitAfterSync();
    }
    void ChangeBar(object s,RoutedEventArgs e)
    {
        if(EnableBar.IsChecked==true){bar?.SetHidden(false);bar?.Start();CheckDesktop();}
        else {TurnOff();bar?.ForceRefresh();}
    }
    internal void ClearMeter(){QuotaLine.Text=Ui.Pick("等待同步","Waiting for sync");QuotaLine.ToolTip=null;}
    internal void UpdateMeters(List<Profile> targets)
    {
        if(Working)return;
        Profiles.ItemsSource=targets;
        Empty.Visibility=targets.Count==0?Visibility.Visible:Visibility.Collapsed;
        QuotaLine.Text=targets.Count==0?"":(Ui.English?$"{targets.Count(p=>p.Reading!=null&&!p.Stale)} / {targets.Count} synced":$"{targets.Count(p=>p.Reading!=null&&!p.Stale)} / {targets.Count} 已同步");
    }
    internal void Pick(Profile target,IntPtr host)
    {
        if(Working||quickDialog)return;
        RefreshView();
        if(!valid){QuickNotice(Status.Text);return;}
        var latest=Profiles.Items.OfType<Profile>().FirstOrDefault(x=>x.Key==target.Key);
        if(latest==null||latest.Name!=target.Name){
            QuickNotice(Ui.Pick("账号列表已变化，请重新选择。","Account list changed. Choose again."));bar?.ForceRefresh();return;
        }
        SelectTarget(latest,host,true);
    }
    void ReloginClick(object s,RoutedEventArgs e)
    {
        if(!Working&&valid&&s is Button{DataContext:Profile p})
            SelectTarget(p with{RequiresLogin=true},IntPtr.Zero);
    }
    void QuickNotice(string message)
    {
        quickDialog=true;
        try{MessageBox.Show(message,Ui.Pick("Codex 切换提示","CodexSwitch"),MessageBoxButton.OK,MessageBoxImage.Information);}
        finally{quickDialog=false;}
    }
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    public MainWindow()
    {
        InitializeComponent();
        Localize();
        GlassWindow.Attach(this);
        Loaded+=(_,_)=>RefreshView();
        timer.Tick+=(_,_)=>{CheckDesktop();if(IsVisible)RuntimeStatus();};
        Closing+=(_,e)=>{
            if(exiting)return;
            if(work!=null){e.Cancel=true;work.Cancel();return;}
            if(EnableBar.IsChecked==true&&desktopAlive){e.Cancel=true;Hide();}
            else bar?.Stop();
        };
    }
    void Localize()
    {
        Ui.Apply(Resources);
        LanguageButton.Content=Ui.Pick("English","简体中文");
        MinWidth=Ui.English?660:570;
        if(Ui.English && Width<720)Width=720;
    }
    void ChangeLanguage(object s,RoutedEventArgs e)
    {
        if(Working||quickDialog)return;
        try{Ui.Toggle();}catch(Exception ex){Status.Text=Explain(ex);return;}
        Localize();
        bar?.Localize();
        RefreshView();
        Profiles.Items.Refresh();
    }
    void RuntimeStatus() => Running.Text=(currentKey==null?Ui.Pick("未登录","Signed out"):Ui.Pick("当前账号","Current account"))+(desktopAlive?Ui.Pick("  ·  Codex 正在运行","  ·  Codex is running"):Ui.Pick("  ·  Codex 已退出","  ·  Codex is closed"));
    void UpdateButtons()
    {
        LanguageButton.IsEnabled=work==null;
        Cancel.Visibility=work==null?Visibility.Collapsed:Visibility.Visible;
        Save.IsEnabled=work==null && currentKey!=null && valid;
        RemoveCurrent.IsEnabled=work==null && savedCurrent!=null && valid;
        RemoveCurrent.Visibility=savedCurrent==null?Visibility.Collapsed:Visibility.Visible;
        Add.IsEnabled=Profiles.IsEnabled=work==null && valid;
        ManualBackup.IsEnabled=Verify.IsEnabled=Export.IsEnabled=work==null;
    }
    void RefreshView(string? message=null)
    {
        valid=false;
        savedCurrent=null;
        currentKey=null;
        Profiles.ItemsSource=null;
        Current.Text=Ui.Pick("待检查","Checking");CurrentEmail.Text="";CurrentPhoto.Source=null;CurrentAvatar.IsEnabled=false;
        Total.Text=Ui.Pick("读取中","Loading");
        Archived.Text="";
        try
        {
            CheckHome();
            var rows=History.Threads(Home);
            Total.Text=rows.Count.ToString("N0")+Ui.Pick(" 条会话"," sessions");
            Archived.Text="  ·  "+rows.Count(r=>r.Archived)+Ui.Pick(" 条已归档"," archived");
            var accounts=service.Accounts.List(out int skipped);
            var current=service.Accounts.Current();
            currentKey=current==null?null:Accounts.Key(current);
            savedCurrent=accounts.FirstOrDefault(p=>p.Key==currentKey);
            Current.Text=Ui.Pick("未登录","Signed out");
            if(current!=null){
                var (id,email,realName)=Accounts.Describe(current);
                string title=Profile.Title(realName,email);
                Current.Text=title;
                CurrentEmail.Text=email;
                CurrentPhoto.Source=Avatars.Get(id,realName.Length>0?realName:title);
                CurrentAvatar.IsEnabled=true;
            }
            Current.ToolTip=Current.Text;
            CurrentEmail.ToolTip=CurrentEmail.Text;
            RuntimeStatus();
            Save.Visibility=savedCurrent==null?Visibility.Visible:Visibility.Collapsed;
            var candidates=accounts.Where(p=>p.Key!=currentKey).ToList();
            UpdateMeters(bar?.WithReadings(candidates)??candidates);
            Empty.Visibility=candidates.Count==0?Visibility.Visible:Visibility.Collapsed;
            Status.Text=(message??Ui.Pick("确认后会自动退出并重启 Codex。切换只核对会话，不创建备份。","Switching restarts Codex and checks local history. Backups are manual."))+
                (skipped>0?(Ui.English?$"\nSkipped {skipped} unreadable records.":$"\n有 {skipped} 份无法读取的记录，已跳过。"):"");
            valid=true;
        }
        catch(Exception ex) {Status.Text=(message==null?"":message+"\n")+Explain(ex);}
        UpdateButtons();
    }
    void RefreshClick(object s,RoutedEventArgs e){if(work==null){RefreshView();bar?.ForceRefresh();}}
    void CancelClick(object s,RoutedEventArgs e)=>work?.Cancel();
    void Report(string text)=>Dispatcher.Invoke(()=>Status.Text=text);
    async Task<string> Work(Func<CancellationToken,Task<string>> action)
    {
        if(work!=null) return Ui.Pick("正在处理其他操作。","Another task is running.");
        work=new();
        bar?.InvalidateLogin();
        UpdateButtons();
        string result;
        try{if(bar!=null)await bar.Drain();work.Token.ThrowIfCancellationRequested();result=await action(work.Token);}
        catch(Exception ex){result=Explain(ex);}
        finally {work.Dispose();work=null;}
        RefreshView(result);
        if(EnableBar.IsChecked!=true)bar?.ForceRefresh();
        return result;
    }
    bool Confirm(string text,string? action=null)=>Ask(action??Ui.Pick("确认","Confirm"),text,null)!=null;
    string? Ask(string title,string desc,string? initial,Func<string,string>? validate=null,bool quick=false)
    {
        var win=new Window{Title=title,Width=450,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,FontSize=14};
        if(quick){
            win.WindowStartupLocation=WindowStartupLocation.CenterScreen;
            win.ShowInTaskbar=false;
        }else win.Owner=this;
        GlassWindow.Attach(win);
        win.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/CodexSwitch;component/Glass.xaml",UriKind.Relative)});
        var surface=BuildPrompt(title,desc,initial,out var input,out var warning,out var button,out var cancel);
        win.Content=surface;
        button.Click+=(_,_)=>
        {
            try
            {
                if(initial!=null)
                {
                    Expect(!string.IsNullOrWhiteSpace(input.Text),Ui.Pick("名称不能为空。","A name is required."));
                    if(validate!=null)input.Text=validate(input.Text);
                }
                win.DialogResult=true;
            }
            catch(Exception ex){warning.Text=Explain(ex);warning.Visibility=Visibility.Visible;input.Focus();input.SelectAll();}
        };
        win.Loaded+=(_,_)=>{if(initial==null||title==Ui.Pick("确认切换","Confirm switch"))cancel.Focus();else{input.Focus();input.SelectAll();}};
        if(quick)quickDialog=true;
        try{return win.ShowDialog()==true?input.Text.Trim():null;}
        finally{if(quick)quickDialog=false;}
    }
    internal GlassSurface BuildPrompt(string title,string desc,string? initial,out TextBox input,out TextBlock warning,out Button button,out Button cancel)
    {
        var panel=new StackPanel{Margin=new Thickness(22)};
        var surface=GlassWindow.Wrap(new GlassSurface{Child=panel,ProtectText=true,CornerRadius=new CornerRadius(21),Margin=new Thickness(14)});
        var lines=desc.Split("\n\n",2);
        if(lines.Length>1&&lines[0].Length<=58)
        {
            panel.Children.Add(new TextBlock{Text=lines[0],TextWrapping=TextWrapping.Wrap,FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,10)});
            desc=lines[1];
        }
        panel.Children.Add(new TextBlock{Text=desc,TextWrapping=TextWrapping.Wrap,LineHeight=23,Foreground=Foreground});
        input=new TextBox{Background=Brushes.Transparent,Foreground=GlassSurface.Label,Text=initial??"",MaxLength=32,Padding=new Thickness(9,7,9,7),BorderThickness=new Thickness(0)};
        if(initial!=null)panel.Children.Add(new GlassSurface{CornerRadius=new CornerRadius(14),Background=GlassSurface.Mist,Padding=new Thickness(3),Margin=new Thickness(0,15,0,0),Child=input});
        warning=new TextBlock{Foreground=Brushes.Firebrick,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0),Visibility=Visibility.Collapsed};
        panel.Children.Add(warning);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
        cancel=new Button{Content=Ui.Pick("取消","Cancel"),IsCancel=true,Style=(Style)FindResource(typeof(Button)),Margin=new Thickness(0,0,8,0)};
        button=new Button{Content=title,IsDefault=initial!=null && title!=Ui.Pick("确认切换","Confirm switch"),Style=(Style)FindResource("Primary")};
        actions.Children.Add(cancel);actions.Children.Add(button);panel.Children.Add(actions);
        if(title==Ui.Pick("确认删除","Remove account"))button.Background=GlassSurface.Danger;
        return surface;
    }
    void DeleteClick(object s,RoutedEventArgs e)
    {
        var target=ReferenceEquals(s,RemoveCurrent)?savedCurrent:(s as Button)?.DataContext as Profile;
        if(target!=null)DeleteProfile(target);
    }
    async void DeleteProfile(Profile target)
    {
        if(Working||!valid)return;
        var id=target.Hint.TrimEnd(' ','·');
        var context=target.Legacy?Ui.Pick("该账号来自旧脚本，将从此列表隐藏，旧文件会保留。","This legacy account will be hidden. Its original files will stay in place."):
            Ui.Pick("将删除本机切换器保存的加密登录，并隐藏同一身份的旧脚本记录。再次添加需要重新登录。","This removes the saved login and hides matching legacy entries. You will need to sign in to add it again.");
        if(!Confirm((Ui.English?$"Remove {target.DisplayName}{(id.Length==0?"":" ("+id+")")}?\n\n{context}\n\nYour current login, conversations and backups will stay intact.":$"从切换器删除「{target.DisplayName}」{(id.Length==0?"":"（"+id+"）")}？\n\n{context}\n\n不会注销在线账号、退出当前登录或删除任何 Codex 会话和备份。"),Ui.Pick("确认删除","Remove account")))return;
        await Work(_=>{
            service.Accounts.Remove(target);
            bar?.Forget(target.Key);
            return Task.FromResult((Ui.English?$"Removed {target.DisplayName}. Login and history unchanged.":$"已从切换器删除「{target.DisplayName}」。当前登录和会话未变。"));
        });
    }
    async void SaveClick(object s,RoutedEventArgs e)
    {
        if(work!=null||!valid) return;
        if(currentKey==null){Status.Text=Ui.Pick("没有当前登录，请先添加账号。","Add an account first.");return;}
        if(savedCurrent!=null||!Confirm(Ui.Pick("将当前登录加密保存到本机，方便切回。","Save an encrypted copy of this login on this PC?"),Ui.Pick("保存账号","Save account")))return;
        await Work(_=>{
            var data=service.Accounts.Current();
            Expect(data!=null && Accounts.Key(data)==currentKey,Ui.Pick("登录已变化，请重新确认。","Your login changed. Confirm again."));
            var saved=service.Accounts.Save(data!,"");
            return Task.FromResult(Ui.Pick("已加密保存「","Saved ")+saved.DisplayName+Ui.Pick("」，当前登录未切换。",". Current login unchanged."));
        });
    }
    async void LoginClick(object s,RoutedEventArgs e)
    {
        if(work!=null||!valid) return;
        if(!Confirm(Ui.Pick("在浏览器里登录另一个账号。切换器将读取账号名称和邮箱，在本机加密保存登录凭据。","Sign in to another account in your browser. CodexSwitch reads the name and email and encrypts the login on this PC."),Ui.Pick("添加账号","Add account")))return;
        await Work(async ct=>{
            Status.Text=Ui.Pick("请在浏览器里完成登录。若登录页没有打开，请取消后重试。","Finish signing in in your browser. If it does not open, cancel and try again.");
            var prior=service.Accounts.List(out _);
            var item=await service.Accounts.Login("",ct);
            if(prior.Any(x=>x.Key==item.Key))return Ui.Pick("已更新「","Updated the login for ")+item.DisplayName+Ui.Pick("」的登录。",".");
            return Ui.Pick("已加密保存「","Saved ")+item.DisplayName+Ui.Pick("」。点击账号右侧的「切换」即可使用。",". Choose Switch to use it.");
        });
    }
    void SelectClick(object s,RoutedEventArgs e)
    {
        if(work!=null||!valid||s is not Button {DataContext:Profile target})return;
        SelectTarget(target,IntPtr.Zero);
    }
    async void SelectTarget(Profile target,IntPtr host,bool quick=false)
    {
        if(target.RequiresLogin)
        {
            if(Ask(Ui.Pick("重新登录","Sign in again"),(Ui.English?$"Sign in again to {target.DisplayName} through your browser. Windows will encrypt the new login. Your active account will stay the same.":$"请通过官方浏览器登录「{target.DisplayName}」。登录成功后会用当前 Windows 用户加密保存新凭据，当前账号不变。"),null,quick:quick)==null)return;
            var loginResult=await Work(async ct=>{
                Status.Text=Ui.Pick("请在浏览器中重新登录所选账号。","Sign in to the selected account in your browser.");
                await service.Accounts.Login(target.Name,ct,target.Key);
                return Ui.Pick("登录已更新，请重新选择账号切换。","Sign-in updated. Select the account again to switch.");
            });
            if(quick)QuickNotice(loginResult);
            return;
        }
        var key=currentKey;
        var details=(Ui.English?$"Switch to {target.DisplayName}?{(target.Hint.Length>0?"\n"+target.Email:"")}\n\nSave your work and wait for active tasks to finish. Codex will close and reopen with the selected account.\n\nLocal chats stay on this PC. Continuing a chat can send its context to the new account.":$"切换到「{target.DisplayName}」？{(target.Hint.Length>0?"\n"+target.Email:"")}\n\n确认后将自动退出 Codex，切换账号并重新打开。请先保存工作，等待正在执行的任务完成。\n\n保留本地会话。继续旧对话时，新账号可能收到原会话上下文。");
        if(key!=null&&savedCurrent==null)details+=Ui.Pick("\n\n当前登录将加密保存在本机，方便切回。","\n\nYour current login will be encrypted and saved so you can switch back.");
        if(Ask(Ui.Pick("确认切换","Confirm switch"),details,null,quick:quick)==null)return;
        bool verified=false;
        var outcome=await Work(async ct=>{
            Status.Text=Ui.Pick("正在检查目标账号和运行中的客户端…","Checking the selected account and running clients…");
            CheckHome();
            var latest=service.Accounts.List(out _).SingleOrDefault(p=>p.Key==target.Key);
            Expect(latest!=null && latest.Name==target.Name && !latest.RequiresLogin,Ui.Pick("目标登录已变化，请刷新后重新确认。","The selected login changed. Refresh and confirm again."));
            service.Accounts.Load(latest!);
            var original=service.Accounts.Current();
            Expect((original==null?null:Accounts.Key(original))==key && key!=target.Key,Ui.Pick("当前账号已经变化，请刷新后重新确认。","Current account changed. Refresh and confirm again."));
            DesktopQuit.CheckIndependentClients();
            ct.ThrowIfCancellationRequested();
            var wasOpen=DesktopLifetime.Inspect().Alive;
            int count;
            try
            {
                Status.Text=Ui.Pick("正在正常退出 Codex…","Closing Codex…");
                await DesktopQuit.Request(host,ct);
                Status.Text=Ui.Pick("正在等待 Codex 完成退出。如有未保存内容，请处理 Codex 的提示。","Waiting for Codex to close. Check for unsaved work.");
                await DesktopQuit.WaitUntilIdle(Busy,TimeSpan.FromSeconds(30),ct);
                CheckHome();
                count=await Task.Run(()=>service.Run(latest!,key,"",Report,ct),ct);
            }
            catch(Exception failure)
            {
                try
                {
                    if(wasOpen && !DesktopLifetime.Inspect().Alive && service.Accounts.Current() is byte[] data && Accounts.Key(data)==key)
                    {
                        Status.Text=Ui.Pick("切换未完成，正在重新打开原账号…","Switch incomplete. Reopening the previous account…");
                        await Launch();
                    }
                }
                catch{return Explain(failure)+Ui.Pick(" 未能确认原账号重启，请检查桌面端。"," Could not verify the restart. Check Codex.");}
                return Explain(failure);
            }
            string success=(Ui.English?$"Local login changed. Checked {count:N0} sessions. ":$"已切换本机登录文件，{count:N0} 条会话通过核对。");
            Cancel.IsEnabled=false;
            try
            {
                Status.Text=success+Ui.Pick("等待桌面端重启后复核…","Waiting for Codex to reopen…");
                try{await Launch();}catch{return success+Ui.Pick("未确认桌面端启动，请手动打开并点击「核对会话」。","Open Codex manually and choose Verify history.");}
                await Task.Delay(5000);
                try
                {
                    await Task.Run(service.VerifyHistory);
                    service.VerifyIdentity(target.Key);
                    verified=true;
                    bar?.Playfield.Alert(Move.Return);
                    return (Ui.English?$"Switched to {target.DisplayName}. All {count:N0} local sessions passed verification. Check the online login in Codex.":$"已切换到「{target.DisplayName}」，重启后复核通过。原有 {count:N0} 条本地会话均在，请在桌面端确认在线登录。");
                }
                catch(Exception ex){return Ui.Pick("桌面端已启动，复核提示如下。\n","Codex reopened. Verification notice:\n")+Explain(ex);}
            }
            finally{Cancel.IsEnabled=true;}
        });
        if(quick&&!verified)QuickNotice(outcome);
    }
    async void VerifyClick(object s,RoutedEventArgs e)
    {
        if(work!=null)return;
        await Work(async ct=>{
            Status.Text=Ui.Pick("正在按会话 ID 和历史条目数核对…","Checking thread IDs and history counts…");
            return await Task.Run(()=>{
                var count=service.VerifyHistory();
                return service.HasBaseline?(Ui.English?$"All {count:N0} original thread IDs and files are present. No record counts decreased.":$"核对通过。上次切换前的 {count:N0} 个会话 ID 和原始文件均在，历史条目数没有减少。"):(Ui.English?$"Found the files for {count:N0} sessions. No switch yet in this run.":$"当前索引中有 {count:N0} 条会话，对应的原始文件均在。本次运行尚未切换账号。");
            },ct);
        });
    }
    async void ManualBackupClick(object s,RoutedEventArgs e)
    {
        if(Working||!valid)return;
        if(!Confirm((Ui.English?$"Back up sessions and attachments to {Store}? Only the current Windows user has access. The copy is not encrypted.\n\nSave your work and exit Codex and its CLI first. This does not switch accounts.":$"将会话和附件备份至 {Store}。副本仅限本机 Windows 用户访问，未另加密。\n\n请保存工作并完全退出桌面端及 CLI。此操作独立于账号切换。"),Ui.Pick("手动备份","Back up")))return;
        await Work(async ct=>{
            Status.Text=Ui.Pick("等待 Codex 和 CLI 完全退出后开始手动备份。可随时取消。","Waiting for Codex and the CLI to close. You can cancel at any time.");
            while(Busy())await Task.Delay(1000,ct);
            CheckHome();
            var copy=await Task.Run(()=>service.Backup.Create(()=>Expect(!Busy(),Ui.Pick("Codex 已启动，已停止手动备份。","Codex started. Backup stopped.")),Report,ct),ct);
            return (Ui.English?$"Backed up and verified {copy.Data.Threads.Count:N0} sessions. Login unchanged.":$"已备份并核对 {copy.Data.Threads.Count:N0} 条会话，未切换账号。");
        });
    }
    async void ExportClick(object s,RoutedEventArgs e)
    {
        if(work!=null)return;
        try
        {
            var files=service.Backup.CatalogFiles();
            Expect(files.Length>0,Ui.Pick("还没有可恢复的快照。","No snapshots available."));
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Ui.Pick("选择会话备份","Select a backup"),InitialDirectory=service.Backup.Catalog,Filter=Ui.Pick("会话快照|*.json","Snapshots|*.json"),FileName=Path.GetFileName(files[0])};
            if(picker.ShowDialog(this)!=true||!files.Contains(picker.FileName,StringComparer.OrdinalIgnoreCase))return;
            if(!Confirm(Ui.Pick("将选中快照中的会话、附件和数据库恢复到独立目录，请确认磁盘空间充足。不会覆盖当前会话。确认继续？","Restore sessions, attachments and databases to a separate folder? Check available space first. Current sessions will stay intact.")))return;
            await Work(async ct=>{
                var path=await Task.Run(()=>service.Backup.Export(picker.FileName,Report,ct),ct);
                Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
                return Ui.Pick("已校验并恢复副本至 ","Verified and restored to ")+path;
            });
        }
        catch(Exception ex){Status.Text=Explain(ex);}
    }
}
