using static CodexSwitch.Platform;
namespace CodexSwitch;

// Port of SwitcherCore/WeeklyUsageNormalizer.swift; support a single time window too.
record QuotaWindow(int Minutes, int Left, DateTimeOffset? Reset)
{
    public string Label=>Minutes switch{300=>Ui.Pick("5 小时","5h"),>=8640 and <=11520=>Ui.Pick("本周","Weekly"),_ when Minutes%60==0=>(Ui.English?$"{Minutes/60}h":$"{Minutes/60} 小时"),_=>(Ui.English?$"{Minutes} min":$"{Minutes} 分钟")};
    public string Deadline=>Reset?.ToLocalTime().ToString(Ui.Pick("M月d日 HH:mm:ss","MM/dd HH:mm:ss"))+Ui.Pick(" 重置"," reset");
    public string Countdown(DateTimeOffset now)
    {
        if(Reset==null)return "";
        var span=Reset.Value-now;
        if(span<=TimeSpan.Zero)return Ui.Pick("待更新","Pending");
        return (span.Days>0?span.Days+Ui.Pick("天 ","d "):"")+span.ToString(@"hh\:mm\:ss");
    }
}
record Meter(string Key,DateTimeOffset Time,QuotaWindow[] Windows)
{
    public string Detail=>string.Join("\n",Windows.Select(w=>(Ui.English?$"{w.Label} {w.Left}% left":$"{w.Label}剩余 {w.Left}%")+(w.Reset==null?"":"   "+w.Deadline)))+Ui.Pick("\n上次同步 ","\nLast updated ")+Time.ToLocalTime().ToString("HH:mm:ss");
    public static Meter Parse(JsonElement result,string key,string accountId)
    {
        if(result.TryGetProperty("accountId",out var account) && account.ValueKind==JsonValueKind.String)
            Expect(string.Equals(account.GetString(),accountId,StringComparison.Ordinal),Ui.Pick("登录已变化，等待重新同步。","Login changed. Waiting to sync."));
        if(!result.TryGetProperty("rateLimitsByLimitId",out var map)||map.ValueKind!=JsonValueKind.Object||!map.TryGetProperty("codex",out var limits))
            limits=result.GetProperty("rateLimits");
        var windows=new List<QuotaWindow>();
        foreach(var field in new[]{"primary","secondary"})
        {
            if(limits.ValueKind!=JsonValueKind.Object || !limits.TryGetProperty(field,out var part) || part.ValueKind!=JsonValueKind.Object)continue;
            if(!part.TryGetProperty("usedPercent",out var used)||used.ValueKind!=JsonValueKind.Number||
                !part.TryGetProperty("windowDurationMins",out var duration)||duration.ValueKind!=JsonValueKind.Number||duration.GetInt32()<=0)continue;
            DateTimeOffset? reset=part.TryGetProperty("resetsAt",out var t)&&t.ValueKind==JsonValueKind.Number&&t.TryGetInt64(out var seconds)&&seconds>0?DateTimeOffset.FromUnixTimeSeconds(seconds):null;
            windows.Add(new(duration.GetInt32(),(int)Math.Round(Math.Clamp(100-used.GetDouble(),0,100),MidpointRounding.AwayFromZero),reset));
        }
        Expect(windows.Count>0,Ui.Pick("当前账号没有可用的额度信息。","No quota data for this account."));
        return new(key,DateTimeOffset.Now,windows.OrderBy(w=>w.Minutes).ToArray());
    }
}
static class Quota
{
    internal static List<Profile> Others(Accounts store)
    {
        var current=store.Current();
        var key=current==null?null:Accounts.Key(current);
        return store.List(out _).Where(x=>x.Key!=key).ToList();
    }
    internal static Task<Meter> Read(Profile profile,CancellationToken ct) =>
        Isolated(new Accounts(Home,Vault),Vault,profile,Query,ct);

    internal static async Task<Meter> Isolated(Accounts store,string parent,Profile profile,
        Func<string,byte[],CancellationToken,Task<Meter>> query,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        Expect(!profile.RequiresLogin,Ui.Pick("请重新登录。","Sign in again."));
        var original=store.Load(profile);
        bool Inactive()=>store.Current() is not byte[] active || Accounts.Key(active)!=profile.Key;
        Expect(Inactive(),Ui.Pick("账号已切换。","The active account changed."));
        PrivateDirectory(parent);
        var temp=Path.Combine(parent,"usage-"+Guid.NewGuid().ToString("N"));
        PrivateDirectory(temp);
        try
        {
            var path=Path.Combine(temp,"auth.json");
            Atomic(path,original);
            var local=new Accounts(temp,parent);
            try
            {
                var meter=await query(temp,original,cancellation);
                Expect(meter.Key==profile.Key && Inactive(),Ui.Pick("额度对应的账号已经变化。","Quota belongs to a different account."));
                return meter;
            }
            finally
            {
                // If Codex rotates the login, retain the new version in the same encrypted slot only.
                var updated=local.Current();
                Expect(updated!=null && Accounts.Key(updated)==profile.Key,Ui.Pick("请重新登录。","Sign in again."));
                if(!updated!.SequenceEqual(original) && !profile.Legacy && Inactive())
                    store.UpdateExisting(profile,original,updated!);
            }
        }
        finally{SecureFiles.DeleteOwnedDirectory(parent,temp);}
    }
    static async Task<Meter> Query(string home,byte[] data,CancellationToken cancellation)
    {
        var key=Accounts.Key(data);
        using var auth=JsonDocument.Parse(data);
        var account=auth.RootElement.GetProperty("tokens").GetProperty("account_id").GetString()!;
        var info=new ProcessStartInfo(Cli(),"app-server --stdio"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,WorkingDirectory=home
        };
        foreach(var k in info.Environment.Keys.Where(k=>k.StartsWith("CODEX_")||k.StartsWith("OPENAI_")).ToArray())info.Environment.Remove(k);
        info.Environment["CODEX_HOME"]=home;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(16));
        using var p=Process.Start(info)!;
        var drain=p.StandardError.BaseStream.CopyToAsync(Stream.Null);
        var input=p.StandardInput;
        try
        {
            await input.WriteLineAsync("""{"id":1,"method":"initialize","params":{"clientInfo":{"name":"codex_switch_meter","version":"1.2.0"}}}""");
            while(await p.StandardOutput.ReadLineAsync(timeout.Token) is string line)
            {
                using var json=JsonDocument.Parse(line);
                var rpc=json.RootElement;
                if(!rpc.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.Number||!id.TryGetInt32(out var n))continue;
                if(!rpc.TryGetProperty("result",out var result))
                {
                    var rejected=rpc.TryGetProperty("error",out var err) && Regex.IsMatch(err.GetRawText(),@"(?i)\b401\b|sign in again|refresh_token_|unauthorized");
                    throw new Guard(rejected?Ui.Pick("请重新登录。","Sign in again."):Ui.Pick("额度暂不可用。","Quota unavailable."));
                }
                if(n==1)
                {
                    await input.WriteLineAsync("""{"method":"initialized","params":{}}""");
                    await input.WriteLineAsync("""{"id":2,"method":"account/rateLimits/read","params":{}}""");
                }
                if(n==2)
                {
                    Expect(result.TryGetProperty("accountId",out var returned) && returned.ValueKind==JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(account) && returned.GetString()==account,Ui.Pick("无法核实备用账号身份。","Could not verify the other account."));
                    return Meter.Parse(result,key,account);
                }
            }
            throw new Guard(Ui.Pick("额度服务暂不可用。","Quota service unavailable."));
        }
        finally
        {
            try{input.Close();}catch(IOException){}
            using var grace=new CancellationTokenSource(1600);
            try{await p.WaitForExitAsync(grace.Token);}
            catch(OperationCanceledException){if(!p.HasExited)p.Kill();}
            try{await drain.WaitAsync(TimeSpan.FromSeconds(1));}catch{}
        }
    }
    public static int Probe()
    {
        try
        {
            var store=new Accounts(Home,Vault);
            var before=store.Current();
            var inventory=Inventory.Read(Home);
            int success=0;
            foreach(var p in Others(store))
            {
                if(p.RequiresLogin){Console.WriteLine("EXPIRED: skipped");continue;}
                var m=Read(p,default).GetAwaiter().GetResult();
                Console.WriteLine("Inactive profile verified: "+(m.Key==p.Key));
                Console.WriteLine(m.Detail);
                success++;
            }
            Expect((store.Current()??[]).SequenceEqual(before??[]),Ui.Pick("当前登录文件发生变化。","Local login file changed."));
            inventory.Compare(Inventory.Read(Home));
            Console.WriteLine($"Live auth unchanged, {inventory.Threads.Count} original threads OK; inactive meters: {success}");
            return success>0?0:2;
        }
        catch(Exception ex){Console.WriteLine(Explain(ex));return 1;}
    }
}
