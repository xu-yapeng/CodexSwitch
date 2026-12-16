using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static CodexSwitch.Platform;
namespace CodexSwitch;
static class Checks
{
    static void Assert(bool ok,string what)
    {
        if(!ok) throw new Guard("FAIL "+what);
        Console.WriteLine("PASS "+what);
    }
    static void Fails(Action a,string what)
    {
        try {a();}
        catch {Assert(true,what);return;}
        Assert(false,what);
    }
    static int Run(Action check)
    {
        try{check();return 0;}
        catch(Exception ex)
        {
            Console.WriteLine(Explain(ex));
            Console.WriteLine(ex.StackTrace);
            return 1;
        }
    }
    public static int Probe()=>Run(()=>{
        CheckHome();
        DesktopQuit.CheckIndependentClients();
        Assert(true,"desktop and bundled CLI process attribution");
        Assert(File.Exists(Cli()),"official CLI via package identity");
        Console.WriteLine("Desktop processes: "+DesktopController.CountRunningProcesses(Installation())+", running: "+Busy());
        var accounts=new Accounts(Home,Vault);
        var list=accounts.List(out int bad);
        var current=accounts.Current();
        Console.WriteLine($"Profiles: {list.Count}, invalid records: {bad}, active recognized: {current!=null && Accounts.Key(current).Length==64}");
        var rows=History.Threads(Home);
        var counts=History.Counts(Home);
        var files=new Backup(Home,Store).Scan();
        Console.WriteLine($"Threads: {rows.Count}, archived: {rows.Count(t=>t.Archived)}, item groups: {counts.Count}, items: {counts.Values.Sum()}, files: {files.Count}, bytes: {files.Sum(f=>f.Size)}");
        Assert(rows.Count>0 && counts.Count>0,"read-only history queries");
        Rollouts.Check(Home,rows.Select(r=>r.Id));
        Assert(true,"all original session files present");
        Console.WriteLine("Legacy accounts requiring sign-in: "+list.Count(p=>p.RequiresLogin));
    });
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string name,out IntPtr db);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_exec(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,IntPtr cb,IntPtr args,IntPtr error);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    static void FixtureDb(string file,string sql)
    {
        Expect(sqlite3_open16(file,out var db)==0,"test setup");
        try {Expect(sqlite3_exec(db,sql,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0,"test db");}
        finally {sqlite3_close(db);}
    }
    static byte[] Fake(string sub,string revision="1")=>JsonSerializer.SerializeToUtf8Bytes(new{
        auth_mode="chatgpt",tokens=new{account_id="shared-workspace",access_token="fake-"+revision,refresh_token="fake-refresh-"+revision,
        id_token="fake."+Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new{sub,name=Ui.Pick("测试","Test")+sub,email=sub+"@example.com"}))+".signature"}});
    public static int Test()=>Run(()=>{
        var tmp=Path.Combine(Path.GetTempPath(),"CodexSwitchTest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            var home=Path.Combine(tmp,Ui.Pick("数据","Data"));
            var store=Path.Combine(tmp,"backup");
            var vault=Path.Combine(tmp,"private","vault");
            var legacy=Path.Combine(home,"accounts","profiles","b");
            Directory.CreateDirectory(Path.Combine(legacy,"state"));
            File.WriteAllText(Path.Combine(legacy,"state","session_index.jsonl"),"old-index");
            File.WriteAllText(Path.Combine(home,"accounts","active-account.txt"),"wrong");
            File.WriteAllBytes(Path.Combine(legacy,"auth.json"),Fake("B"));
            File.WriteAllBytes(Path.Combine(home,"accounts","copy.auth.json"),Fake("B"));
            Directory.CreateDirectory(Path.Combine(home,"sessions","day"));
            Directory.CreateDirectory(Path.Combine(home,"archived_sessions"));
            File.WriteAllText(Path.Combine(home,"session_index.jsonl"),"active-index");
            File.WriteAllText(Path.Combine(home,".codex-global-state.json"),"{}");
            File.WriteAllText(Path.Combine(home,"archived_sessions","old.jsonl"),"archived");
            File.WriteAllBytes(Path.Combine(home,"sessions","day","test.jsonl.zst"),RandomNumberGenerator.GetBytes(8389000));
            var state=Path.Combine(home,"state_5.sqlite");
            FixtureDb(state,"CREATE TABLE threads(id,name,title,archived,updated_at,cwd);INSERT INTO threads VALUES('one','first','a',0,1,'project'),('two','second','b',1,2,'project');");
            FixtureDb(Path.Combine(home,"thread_history_1.sqlite"),"CREATE TABLE thread_items(thread_id,item_json,item_type,rollout_ordinal); INSERT INTO thread_items VALUES('one','{\"text\":\"hello\"}','agentMessage',1),('two','{\"content\":[{\"text\":\"world\"}]}','userMessage',2);");
            bool blocked=true;
            var service=new Switcher(home,vault,store,()=>Expect(!blocked,"running"));
            var accounts=service.Accounts;
            var backup=service.Backup;
            File.WriteAllBytes(accounts.Active,Fake("A"));
            var a=Accounts.Key(Fake("A"));
            Fails(()=>Accounts.Key("{}"u8.ToArray()),"malformed login rejected");
            Fails(()=>Rollouts.Check(home,[Guid.NewGuid().ToString()]),"missing source file detected");
            var b=accounts.List(out int bad).Single();
            Assert(bad==0 && b.Key!=a && b.Legacy,"legacy de-duplication and shared workspace identities");
            int Switch(Profile p,string key,string name,Action? after=null)=>service.Run(p,key,name,_=>{},CancellationToken.None,after);
            Fails(()=>Switch(b,a,"A"),"active client blocks switching");
            blocked=false;
            Fails(()=>Switch(b,"wrong","A"),"stale active identity");
            Fails(()=>Switch(b with{Key="wrong"},a,"A"),"changed target");
            Assert(accounts.Current()!.SequenceEqual(Fake("A")) && !Directory.Exists(vault),"preflight leaves files alone");
            var oldPath=b.Source;
            var oldFile=File.ReadAllBytes(oldPath);
            Assert(b.Legacy && b.DisplayName==Ui.Pick("测试B","TestB") && File.ReadAllBytes(oldPath).SequenceEqual(oldFile),"legacy account uses login name");
            accounts.Remove(b);
            Assert(new Accounts(home,vault).List(out _).Count==0 && File.ReadAllBytes(oldPath).SequenceEqual(oldFile),"legacy duplicate removal without source deletion");
            b=accounts.SaveLogin(Fake("B"),"B",null);
            var baseline=backup.Scan();
            Assert(service.VerifyHistory()==2 && !service.HasBaseline,"verification works without any snapshot");
            using(var locked=File.Open(Path.Combine(home,"sessions","day","test.jsonl.zst"),FileMode.Open,FileAccess.Read,FileShare.None))
                Assert(Switch(b,a,"A")==2 && accounts.Current()!.SequenceEqual(Fake("B")),"A -> B without reading session bodies");
            Assert(service.VerifyHistory()==2,"post-restart inventory comparison");
            Assert(new FileInfo(accounts.Active).GetAccessControl().AreAccessRulesProtected,"upstream private file ACL");
            var back=accounts.List(out _).Single(x=>x.Key==a);
            Assert(!Encoding.UTF8.GetString(File.ReadAllBytes(back.Source)).Contains("fake-refresh"),"DPAPI storage");
            File.WriteAllBytes(accounts.Active,Fake("B","2"));
            Assert(Switch(back,b.Key,b.Name)==2 && accounts.Current()!.SequenceEqual(Fake("A")),"B -> A");
            b=accounts.List(out _).Single(p=>p.Key==b.Key);
            Assert(accounts.Load(b).SequenceEqual(Fake("B","2")),"refreshed credentials kept, legacy not reused");
            Fails(()=>Switch(b,a,"A",()=>throw new IOException()),"injected post-write failure");
            Assert(accounts.Current()!.SequenceEqual(Fake("A")),"rollback verified");
            Fails(()=>Switch(b,a,"A",()=>File.WriteAllBytes(accounts.Active,Fake("C"))),"concurrent login detected");
            Assert(accounts.Current()!.SequenceEqual(Fake("C")),"rollback cannot overwrite a concurrent login");
            File.WriteAllBytes(accounts.Active,Fake("A"));
            Assert(backup.Scan().SequenceEqual(baseline) && File.ReadAllText(Path.Combine(home,"session_index.jsonl"))=="active-index","session files and index untouched");
            Assert(!Directory.Exists(store),"normal switches and rollback never create a backup directory");
            backup.Create(()=>{},_=>{},CancellationToken.None);
            Assert(backup.CatalogFiles().Length==1,"manual backup remains available independently");
            var snap=backup.CatalogFiles().First();
            var dir=backup.Export(snap,_=>{},CancellationToken.None);
            Assert(baseline.All(s=>File.ReadAllBytes(Path.Combine(home,s.Path)).SequenceEqual(File.ReadAllBytes(Path.Combine(dir,s.Path)))) && !File.Exists(Path.Combine(dir,"auth.json")),"verified byte-identical restore without auth");
            var inventory=backup.Read(snap).Data;
            Fails(()=>inventory.Compare(new Inventory(["one"],inventory.Items)),"missing thread detected");
            Fails(()=>inventory.Compare(new Inventory(inventory.Threads,new())),"missing items detected");
            var block=Directory.GetFiles(Path.Combine(store,"chunks")).First();
            File.WriteAllText(block,"broken");
            Fails(()=>backup.Create(()=>{},_=>{},CancellationToken.None),"manual backup detects damaged chunks");
            Assert(Switch(b,a,"A")==2 && Switch(back,b.Key,b.Name)==2 && backup.CatalogFiles().Length==1 && File.ReadAllText(block)=="broken","unusable backup cannot block or trigger a switch backup");
            b=accounts.List(out _).Single(p=>p.Key==b.Key);
            Assert(accounts.Current()!.SequenceEqual(Fake("A")),"active auth retained");
            Assert(typeof(Checks).Assembly.GetManifestResourceStream("Upstream.LICENSE")!=null,"GitHub license embedded");
            var window=new MainWindow();
            Assert(back.Email=="A@example.com" && back.AccountName==Ui.Pick("测试A","TestA"),"full profile name and email");
            window.Profiles.ItemsSource=new[]{back with {Name=Ui.Pick("工作账号","Work"),AccountName=Ui.Pick("林夏","Lin Xia"),Hint="lin@example.com"},b with {Name=Ui.Pick("个人账号","Personal"),AccountName=Ui.Pick("陈言","Yan Chen"),Hint="chen@example.com",RequiresLogin=true}};
            window.Current.Text="Alex Chen";window.CurrentEmail.Text="alex@example.com";window.CurrentPhoto.Source=Avatars.Badge("demo","Alex");window.Running.Text=Ui.Pick("当前账号  ·  Codex 正在运行","Current account  ·  Codex is running");
            var demoFile=Path.Combine(tmp,"demo-avatar.png");
            using(var stream=typeof(Checks).Assembly.GetManifestResourceStream("Art.2B50.png")!)
            using(var output=File.Create(demoFile))stream.CopyTo(output);
            Avatars.Save(vault,back.Key,demoFile);
            var portrait=Avatars.ReadPhoto(vault,back.Key);
            Assert(portrait is {PixelWidth:192,PixelHeight:192}&&Avatars.ReadPhoto(vault,b.Key)==null,"photo roundtrip isolated by account");
            byte[] corner=new byte[4];
            portrait!.CopyPixels(new Int32Rect(0,0,1,1),corner,4,0);
            Assert(corner[3]==0,"circular avatar transparent corner");
            Avatars.Reset(vault,back.Key);
            Assert(Avatars.ReadPhoto(vault,back.Key)==null&&File.Exists(demoFile),"avatar reset keeps original picture");
            window.Total.Text=Ui.Pick("1,550 条会话","1,550 sessions");window.Archived.Text=Ui.Pick("  ·  44 条已归档","  ·  44 archived");
            window.Status.Text=Ui.Pick("确认后会自动退出并重启 Codex。切换只核对会话，不创建备份。","Switching restarts Codex and checks local history. Backups are manual.");
            Dictionary<int,int> parents=new(){{23,17},{17,10},{28,29},{29,28}};
            Assert(DesktopQuit.BelongsToDesktop(23,parents,[10])&&!DesktopQuit.BelongsToDesktop(50,parents,[10])&&!DesktopQuit.BelongsToDesktop(28,parents,[10]),"desktop CLI distinguished from independent and cyclic parent chains");
            Assert(DesktopQuit.CanSend(10,10,true,true,true)&&!DesktopQuit.CanSend(10,11,true,true,true)
                && !DesktopQuit.CanSend(10,10,false,true,true)&&!DesktopQuit.CanSend(10,10,true,false,true)&&!DesktopQuit.CanSend(10,10,true,true,false)
                && !DesktopQuit.CanSend(0,0,true,true,true),"quit requires validated focused enabled window and released modifiers");
            var samples=new Queue<bool>([true,false,true,false,false,false]);
            DesktopQuit.WaitUntilIdle(()=>samples.Dequeue(),TimeSpan.FromSeconds(5),default).GetAwaiter().GetResult();
            Assert(samples.Count==0,"exit waits for three consecutive idle samples");
            Fails(()=>DesktopQuit.WaitUntilIdle(()=>true,TimeSpan.Zero,default).GetAwaiter().GetResult(),"quit timeout stops switch");
            Fails(()=>DesktopQuit.WaitUntilIdle(()=>false,TimeSpan.FromSeconds(2),new CancellationToken(true)).GetAwaiter().GetResult(),"quit cancellation stops switch");
            using var mock=JsonDocument.Parse("""{"accountId":"x","rateLimitsByLimitId":{"codex":{"primary":{"usedPercent":97,"windowDurationMins":10080},"secondary":{"usedPercent":74,"windowDurationMins":300}}}}""");
            var meter=Meter.Parse(mock.RootElement,"a","x");
            Assert(meter.Windows[0].Left==26 && meter.Windows[1].Left==3,"rate limits remapped and sorted");
            Fails(()=>Meter.Parse(mock.RootElement,"a","other"),"wrong account usage blocked");
            var now=DateTimeOffset.Now;
            meter.Windows[0]=meter.Windows[0] with{Reset=now.AddHours(4.6)};
            meter.Windows[1]=meter.Windows[1] with{Reset=now.AddDays(4.9)};
            Assert(meter.Windows[0].Countdown(now.AddDays(1))==Ui.Pick("待更新","Pending"),"no simulated resets");
            var bar=new Bar(window);
            Assert(!bar.Topmost && Bar.CanDisplay(10,10,20,30,true,false,false),"normal z-order on active Codex");
            Assert(!Bar.CanDisplay(40,10,20,30,true,false,false) && !Bar.CanDisplay(0,10,20,0,true,false,false),"other windows and desktop suppress bar");
            Assert(!Bar.CanDisplay(10,10,20,30,true,true,false) && !Bar.CanDisplay(10,10,20,30,false,false,false) &&
                !Bar.CanDisplay(10,10,20,30,true,false,true),"minimized hidden and cloaked windows suppress bar");
            Assert(Bar.CanDisplay(30,10,20,30,true,false,false) && !Bar.CanDisplay(30,0,20,30,true,false,false),"popup needs live host");
            window.EnableBar.IsChecked=true;
            var inactive=Quota.Others(accounts);
            Assert(inactive.Count==1 && inactive[0].Key==b.Key,"active identity excluded from quota lookup");
            string? scratch=null;
            var response=Quota.Isolated(accounts,vault,b,(dir,data,token)=>{
                scratch=dir;
                Expect(dir!=home && File.ReadAllBytes(Path.Combine(dir,"auth.json")).SequenceEqual(accounts.Load(b)),"wrong login");
                return Task.FromResult(meter with{Key=b.Key});
            },default).GetAwaiter().GetResult();
            Assert(response.Key==b.Key && !Directory.Exists(scratch) && accounts.Current()!.SequenceEqual(Fake("A")),"isolated usage lookup and cleanup");
            Fails(()=>Quota.Isolated(accounts,vault,b,(dir,data,ct)=>Task.FromResult(meter with{Key=a}),default).GetAwaiter().GetResult(),"different profile cannot supply usage");
            Fails(()=>Quota.Isolated(accounts,vault,back,(dir,data,ct)=>throw new Exception(),default).GetAwaiter().GetResult(),"active lookup blocked");
            var before=accounts.Load(b);
            Assert((b with{Name="1"}).DisplayName==Ui.Pick("测试B","TestB") && Profile.Title("","demo@example.org")=="demo@example.org","ignore numeric aliases and use email fallback");
            Fails(()=>accounts.Remove(b with{Updated=b.Updated.AddSeconds(-1)}),"stale deletion request refused");
            Fails(()=>accounts.SaveLogin(Fake("C"),"C",b.Key),"re-login identity guard");
            var refreshed=accounts.SaveLogin(Fake("B","3"),"ignored",null);
            Fails(()=>accounts.UpdateExisting(b,before,Fake("B","4")),"stale quota update refused");
            Assert(refreshed.DisplayName==Ui.Pick("测试B","TestB") && accounts.List(out _).Count==2 && accounts.Load(refreshed).SequenceEqual(Fake("B","3")),"duplicate login retains identity");
            Fails(()=>accounts.Remove(refreshed with{Source=accounts.Active}),"forged deletion path rejected");
            accounts.Remove(refreshed);
            Assert(!File.Exists(refreshed.Source) && new Accounts(home,vault).List(out _).Single().Key==a && File.ReadAllBytes(oldPath).SequenceEqual(oldFile),"encrypted login removed without reviving legacy copies");
            Fails(()=>accounts.UpdateExisting(refreshed,Fake("B","3"),Fake("B","4")),"late query cannot resurrect removed login");
            var again=accounts.SaveLogin(Fake("B","5"),Ui.Pick("重新添加","Add again"),null);
            Assert(again.DisplayName==Ui.Pick("测试B","TestB") && accounts.List(out _).Count==2,"explicit re-add works");
            var currentRow=accounts.List(out _).Single(x=>x.Key==a);
            accounts.Remove(accounts.List(out _).Single(x=>x.Key==a));
            Assert(!File.Exists(currentRow.Source) && accounts.Current()!.SequenceEqual(Fake("A")) && baseline.SequenceEqual(backup.Scan()) && service.VerifyHistory()==2,"forget current saved copy leaves live login and sessions intact");
            var settings=new BarPreferences(72,again.Key);
            settings.Write(vault);
            Assert(BarPreferences.Read(vault)==settings,"bar position and selection restored");
            var placed=settings with{Down=126,Zoom=140};
            placed.Write(vault);
            Assert(BarPreferences.Read(vault)==placed,"two-axis position and scale saved together");
            (placed with {Down=-60,Zoom=880}).Write(vault);
            Assert(BarPreferences.Read(vault)==(settings with{Down=0,Zoom=180}),"position and zoom bounds on load");
            Assert(Bar.FitScale(1500,590,200)==1.8&&Bar.FitScale(1500,590,10)==.7,"zoom endpoints");
            Assert(Bar.FitScale(417,339,180)<1.03&&Bar.FitScale(975,590,180)<1.37,"fit oversized bar to host");
            Assert(Bar.Constrain(1200,700,590,38,0,0)==new Point(305,3),"reset top center");
            Assert(Bar.Constrain(1200,700,590,38,125,110)==new Point(430,113),"two-axis drag");
            Assert(Bar.Constrain(1200,700,590,38,1000,3000)==new Point(607,659),"right and bottom boundaries");
            Assert(Bar.Constrain(1200,700,590,38,1000,0).X==444,"avoid caption controls");
            var preferences=settings with{Background="#1F3549",Hidden=true};
            preferences.Write(vault);
            Assert(BarPreferences.Read(vault)==preferences,"custom color and manual hide survive restart");
            File.WriteAllText(Path.Combine(vault,"bar.json"),"""{"Offset":120,"Selected":null}""");
            Assert(BarPreferences.Read(vault)==new BarPreferences(120),"old settings retain position and default to visible");
            Assert(Bar.ValidColor("#123ABC")&&!Bar.ValidColor("#12")&&!Bar.ValidColor("#xyzxyz"),"hex color validation");
            var cycle=new DesktopLifetime(true,0);
            Assert(!cycle.ShouldQuit(0,false,false)&&!cycle.ShouldQuit(1500,true,false)&&!cycle.ShouldQuit(30000,true,false),"start before desktop and keep alive in background");
            Assert(!cycle.ShouldQuit(31000,false,false)&&!cycle.ShouldQuit(32500,false,false)&&cycle.ShouldQuit(34000,false,false),"exit after desktop termination");
            var switching=new DesktopLifetime(true,0);
            Assert(!switching.ShouldQuit(10,true,false)&&!switching.ShouldQuit(3000,false,true)&&!switching.ShouldQuit(55000,false,true)&&!switching.ShouldQuit(56000,true,false),"restart during switch does not terminate manager");
            Assert(new DesktopLifetime(true,0).ShouldQuit(46000,false,false)&&!new DesktopLifetime(false,0).ShouldQuit(46000,false,false),"orphan trigger exits, manually opened manager still usable");
            File.WriteAllText(Path.Combine(vault,"bar.json"),"broken");
            Assert(BarPreferences.Read(vault)==new BarPreferences(),"invalid preferences fall back safely");
            var first=b with{Name=Ui.Pick("个人账号","Personal"),AccountName=Ui.Pick("陈言","Yan Chen"),Hint="chen@example.com",Reading=response with{Windows=[new(300,86,now.AddHours(4.52)),new(10080,72,now.AddDays(3.41))]}};
            var second=back with{Name=Ui.Pick("工作账号","Work"),AccountName=Ui.Pick("林夏","Lin Xia"),Hint="lin@example.com",Reading=meter with{Key=back.Key,Windows=[new(300,83,now.AddHours(3)),new(10080,65,now.AddDays(3))]}};
            System.Windows.Controls.Button[] RowButtons()=>bar.Choices.Children.OfType<GlassSurface>().Select(tile=>tile.Child).OfType<System.Windows.Controls.StackPanel>()
                .SelectMany(row=>row.Children.OfType<System.Windows.Controls.DockPanel>().Take(1))
                .SelectMany(header=>header.Children.OfType<System.Windows.Controls.Button>())
                .Where(button=>button.DataContext is Profile).ToArray();
            bar.PaintSample([first,second with{RequiresLogin=true,Reading=null}]);
            Assert(System.Windows.Automation.AutomationProperties.GetName(bar.WeekButton)==Ui.Pick("每周剩余额度","Weekly quota remaining") && RowButtons().Select(btn=>btn.Content).SequenceEqual(new[]{Ui.Pick("一键切换","Switch"),Ui.Pick("重新登录","Sign in again")}),"collapsed bar is a list trigger and expired login stays separate");
            bar.PaintSample([first,second]);
            var actions=RowButtons();
            Assert(actions.Length==2 && actions.All(btn=>Equals(btn.Content,Ui.Pick("一键切换","Switch")) && System.Windows.Controls.DockPanel.GetDock(btn)==System.Windows.Controls.Dock.Right)
                && actions.Select(btn=>((Profile)btn.DataContext).Key).SequenceEqual(new[]{first.Key,second.Key}),"right-side switch buttons bound to the respective profiles");
            bar.ApplyTone("#1F3549",false);
            Assert(window.ColorsRow.Children.Count==8 && window.Hex.Text=="#1F3549","manager palette and custom background synchronized");
            window.Save.Visibility=Visibility.Collapsed;window.RemoveCurrent.Visibility=Visibility.Visible;
            static void Render(FrameworkElement content,int width,int height,string filename)
            {
            content.Measure(new Size(width,height));content.Arrange(new Rect(0,0,width,height));content.UpdateLayout();
            var img=new RenderTargetBitmap((int)Math.Ceiling(width*1.5),(int)Math.Ceiling(height*1.5),144,144,PixelFormats.Pbgra32);
            img.Render(content);
            if(Environment.GetEnvironmentVariable("CODEX_SWITCH_PREVIEW")=="1")
            {
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(img));
                using var f=new FileStream("obj/"+filename+".png",FileMode.Create);
                encoder.Save(f);
            }
            }
            var originalGlass=new GlassOptions();
            Assert(typeof(Checks).Assembly.GetManifestResourceStream("LiveGlass.dll") is {Length:>0} &&
                typeof(Checks).Assembly.GetManifestResourceStream("LiquidImgui.LICENSE") is {Length:>0},"GPU module and upstream MIT license embedded");
            Assert(!LiveBackdrop.Wanted(new(Live:false)) && !LiveBackdrop.Wanted(new(Bend:0,Blur:0)) &&
                !LiveBackdrop.Wanted(new(BackdropTransparency:0)),"disabled and opaque modes stop sampling");
            Assert(LiveBackdrop.Wanted(new(Bend:0,Blur:70)) && LiveBackdrop.Wanted(new(Bend:60,Blur:0)),"independent distortion and defocus");
            Assert(new GlassOptions(Bend:-3,Blur:109).Normalize() is {Bend:0,Blur:100},"GPU parameter bounds");
            var effects=new GlassOptions(Bend:81,Blur:14,BackdropTransparency:70);
            bar.ApplyOptions(new(Glass:effects),false);
            Assert(bar.Options.Glass==effects && bar.Playfield.Model.Options.Glass==effects,"manager optical settings synchronized");
            Assert(JsonSerializer.Deserialize<GlassOptions>(JsonSerializer.Serialize(effects))==effects,"GPU settings persisted");
            Assert(window.AllowsTransparency && window.WindowStyle==WindowStyle.None,"window supports per-pixel background alpha");
            Assert(JsonSerializer.Deserialize<GlassOptions>("{}")?.BackdropTransparency==52,"legacy settings use separate default backdrop");
            Assert(new GlassOptions(100,BackdropTransparency:18).Normalize().BackdropTransparency==18,"independent text and panel opacity");
            foreach(int pct in new[]{0,25,52,75,100})
            {
                var config=new GlassOptions(100,BackdropTransparency:pct);
                bar.ApplyOptions(new(Glass:config),false);
                var test=new GlassSurface{Root=true,Width=100,Height=100};
                var frame=StageChecks.Render(test,100,100,1);
                byte[] pixel=new byte[4];frame.CopyPixels(new Int32Rect(50,50,1,1),pixel,4,0);
                Assert(Math.Abs(pixel[3]-GlassSurface.OpacityFor(pct)*255)<2&&pixel[0]==pixel[1]&&pixel[1]==pixel[2],"neutral glass alpha at "+pct+"%");
                test=new GlassSurface{Root=true,Width=100,Height=100,Child=new System.Windows.Controls.TextBlock{Text="Aa"}};
                StageChecks.Render(test,100,100,1).CopyPixels(new Int32Rect(50,50,1,1),pixel,4,0);
                Assert(pixel[0]>=174 && pixel[1]>=174 && pixel[2]>=174,"readable on black at "+pct+"%");
                Assert(bar.Options.Glass?.BackdropTransparency==pct,"background transparency synchronized "+pct);
            }
            foreach(bool enabled in new[]{true,false}){
                var optics=new GlassOptions(StripFrost:enabled,StripAlpha:74,BackdropTransparency:93);
                bar.ApplyOptions(new(Style:Backdrop.Ocean,Glass:optics),false);
                Assert(bar.Options.Glass==optics && bar.Playfield.Model.Options.Glass==optics,"separate strip optics "+enabled);
                var sample=StageChecks.Render(bar.Playfield,590,38,1);
                var px=new byte[4]; sample.CopyPixels(new Int32Rect(340,18,1,1),px,4,0);
                Assert(enabled?px[3]<185:px[3]>250,"strip opacity on ocean "+enabled);
                Assert(JsonSerializer.Deserialize<GlassOptions>(JsonSerializer.Serialize(optics))==optics,"persist strip "+enabled);
            }
            bar.ApplyOptions(new(Glass:originalGlass),false);
            Render((FrameworkElement)window.Content,Ui.English?704:644,661,"native-preview");
            Assert(window.Content is GlassSurface {Root:true} && bar.Flyout.Child is GlassSurface {Root:true},"glass surfaces cover manager and flyout");
            var prompt=window.BuildPrompt(Ui.Pick("确认切换","Confirm switch"),Ui.Pick("切换到「工作账号」？\n\n确认后将自动退出 Codex，切换账号并重新打开。请先保存工作，等待正在执行的任务完成。\n\n保留本地会话。继续旧对话时，新账号可能收到原会话上下文。","Switch to Work?\n\nSave your work before restarting Codex. Continuing an existing conversation can share context with the new account."),null,out _,out _,out var go,out var no);
            prompt.Measure(new Size(434,double.PositiveInfinity));
            Render(prompt,434,(int)Math.Ceiling(prompt.DesiredSize.Height),"confirm-preview");
            Assert(prompt.Root&&!go.IsDefault&&no.IsCancel,"glass confirmation retains cancel-first behavior");
            Assert(PlayOptions.Defaults is {Activity:Activity.Lively,Quality:Quality.Smooth,Pace:Pace.Slow,Glass:{StripAlpha:52,StripFrost:true,Bend:100,Blur:100}},"portable appearance defaults");
            var danger=window.BuildPrompt(Ui.Pick("确认删除","Remove account"),Ui.Pick("从切换器删除「个人账号」？\n\n将删除保存在本机的登录副本。当前登录和会话不受影响。","Remove Personal?\n\nOnly the saved sign-in is removed. Current login and history stay intact."),null,out _,out _,out var remove,out var stop);
            danger.Measure(new Size(434,double.PositiveInfinity));
            Render(danger,434,(int)Math.Ceiling(danger.DesiredSize.Height),"delete-preview");
            Assert(!remove.IsDefault && stop.IsCancel&&remove.Background is LinearGradientBrush,"destructive actions require explicit confirmation");
            bar.ApplyOptions(new(Style:Backdrop.Mist),false);
            bar.Playfield.SetScene(Sky.Day);
            bar.Playfield.Model.Start(Move.Wave);bar.Playfield.Step(.38);
            Render((FrameworkElement)bar.Content,590,38,"bar-preview");
            var quickMenu=(FrameworkElement)bar.Flyout.Child;
            quickMenu.Measure(new Size(410,double.PositiveInfinity));
            Assert(quickMenu.DesiredSize.Height<500 && RowButtons().Length==2,"compact account switcher");
            Render(quickMenu,410,(int)Math.Ceiling(quickMenu.DesiredSize.Height),"menu-preview");
            Render(GlassWindow.Wrap(window.BuildAppearance(new(),_=>{})),Ui.English?614:506,1420,"appearance");
            Assert(window.Profiles.ActualHeight>110 && Math.Abs(bar.FiveButton.ActualWidth-29)<=.5 && Math.Abs(bar.WeekButton.ActualWidth-29)<=.5,$"WPF panel and quota bar layout {window.Profiles.ActualHeight} {bar.FiveButton.ActualWidth} {bar.WeekButton.ActualWidth}");
            StageChecks.Run(bar,window,vault,Assert);
        }
        finally
        {
            if(Path.GetDirectoryName(Path.GetFullPath(tmp))==Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()))) Directory.Delete(tmp,true);
        }
    });
}
