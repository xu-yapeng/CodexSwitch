using static CodexSwitch.Platform;
namespace CodexSwitch;

record Profile(string Key,string Name,string Source,bool Legacy,DateTime Updated,string Hint,bool RequiresLogin=false)
{
    public string AccountName {get;init;}="";
    public string DisplayName=>Title(AccountName,Hint);
    internal static string Title(string name,string email)=>name.Length>0?name:email.Length>0?email:"ChatGPT";
    public string Email=>Hint.Length>0?Hint:"未提供邮箱";
    public System.Windows.Media.ImageSource Portrait=>Avatars.Get(Key,DisplayName);
    internal Meter? Reading {get;init;}
    internal bool Stale {get;init;}
    public string QuotaSummary => RequiresLogin ? "重新登录后可查询额度" :
        Reading==null ? (Stale?"额度暂不可用，请刷新":"正在查询额度…") :
        (Stale?"上次数据  ·  ":"")+string.Join("     ",Reading.Windows.Select(w=>$"{w.Label}剩余 {w.Left}%"))+
        "    ·    "+Reading.Time.ToString("HH:mm:ss");
    public string ResetText => Reading==null?"":string.Join("    ",Reading.Windows.Select(w=>w.Label+" "+(w.Reset?.ToLocalTime().ToString("M/d HH:mm")??"时间未知")+" 重置"));
    public string FullQuota => Reading?.Detail??QuotaSummary;
    public string Info => DisplayName+"\n"+Email+"\n"+(RequiresLogin ? "登录已过期" : Legacy ? "旧版记录" : "已保存") + "  ·  " + Updated.ToString("yyyy/M/d");
    public string ActionText => RequiresLogin ? "重新登录" : "切换";
}
record Secret(string Name, byte[] Auth);
sealed class Accounts(string home,string vault)
{
    public string Active => Path.Combine(home,"auth.json");
    static readonly byte[] Entropy = "CodexSwitch/1"u8.ToArray();
    static string Required(JsonElement root,string name)
    {
        if(root.TryGetProperty(name,out var prop) && prop.ValueKind==JsonValueKind.String && !string.IsNullOrWhiteSpace(prop.GetString())) return prop.GetString()!;
        throw new Guard("登录信息不完整，请用浏览器重新登录。");
    }
    public static string Key(byte[] bytes)=>Describe(bytes).Key;
    static bool OldLoginExpired(byte[] bytes)
    {
        try
        {
            using var auth=JsonDocument.Parse(bytes);
            var access=Required(auth.RootElement.GetProperty("tokens"),"access_token");
            var payload=access.Split('.')[1].Replace('-','+').Replace('_','/');
            using var claims=JsonDocument.Parse(Convert.FromBase64String(payload.PadRight((payload.Length+3)/4*4,'=')));
            return claims.RootElement.GetProperty("exp").GetInt64()<DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
        catch{return false;}
    }
    public static (string Key,string Hint,string AccountName) Describe(byte[] bytes)
    {
        using var doc=JsonDocument.Parse(bytes);
        var root=doc.RootElement;
        if(root.TryGetProperty("auth_mode",out var mode) && mode.ValueKind!=JsonValueKind.Null)
            Expect(mode.GetString()=="chatgpt","本机版只支持 ChatGPT 登录。");
        if(!root.TryGetProperty("tokens",out var t)) throw new Guard("未找到 ChatGPT 登录信息。");
        Required(t,"refresh_token");
        Required(t,"access_token");
        var parts=Required(t,"id_token").Split('.');
        Expect(parts.Length==3,"登录记录格式错误。");
        var payload=parts[1].Replace('-','+').Replace('_','/');
        using var claims=JsonDocument.Parse(Convert.FromBase64String(payload.PadRight((payload.Length+3)/4*4,'=')));
        var sub=Required(claims.RootElement,"sub");
        // Same identity precedence as SwitcherCore/ParsedCredential, scoped to the person too.
        var account=t.TryGetProperty("account_id",out var selected) ? selected.GetString():null;
        if(string.IsNullOrWhiteSpace(account))
        {
            Expect(claims.RootElement.TryGetProperty("https://api.openai.com/auth",out var auth),"缺少登录工作区。");
            account=Required(auth,"chatgpt_account_id");
        }
        string Field(string field){
            if(!claims.RootElement.TryGetProperty(field,out var v)||v.ValueKind!=JsonValueKind.String)return "";
            var value=v.GetString()!.Trim();
            return value.Length<=320&&!value.Any(char.IsControl)?value:"";
        }
        string hint=Field("email");
        if(!hint.Contains('@'))hint="";
        // This is a local matching key only. The official client handles authorization.
        return (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sub+"\0"+account))),hint,Field("name"));
    }

    static byte[] Read(string p)
    {
        Plain(p);
        Expect(new FileInfo(p).Length is >0 and <1048576,"账号文件大小异常。");
        return File.ReadAllBytes(p);
    }
    public byte[]? Current() => File.Exists(Active)?Read(Active):null;
    public byte[] Load(Profile p)
    {
        var auth=p.Legacy ? Read(p.Source) : Decrypt(p.Source).Auth;
        Expect(Key(auth)==p.Key,"账号记录已经变化，请刷新后重试。");
        return auth;
    }
    static Secret Decrypt(string path) => JsonSerializer.Deserialize<Secret>(
        ProtectedData.Unprotect(Read(path),Entropy,DataProtectionScope.CurrentUser)) ?? throw new Guard("无法读取本机加密账号。");
    static byte[] Protect(Secret data)=>ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(data),Entropy,DataProtectionScope.CurrentUser);
    string Alias(string key)=>Path.Combine(vault,key+".legacy");
    string VaultFile(string key)=>Path.Combine(vault,key+".vault");
    Profile Resolve(Profile expected)
    {
        var found=List(out _).SingleOrDefault(p=>p.Key==expected.Key);
        Expect(found!=null && found.Source==expected.Source && found.Name==expected.Name &&
            found.Legacy==expected.Legacy && found.Updated==expected.Updated,"账号记录已经变化，请刷新后重试。");
        return found!;
    }
    public void Remove(Profile expected)
    {
        var p=Resolve(expected);
        PrivateDirectory(vault);
        // Empty override hides all legacy duplicates, including previous names for this identity.
        // Write it first so a crash can never resurrect an obsolete login.
        SecureFiles.AtomicWrite(Alias(p.Key),[],()=>Resolve(p));
        if(!p.Legacy)
        {
            var file=VaultFile(p.Key);
            Expect(file==p.Source && Regex.IsMatch(p.Key,@"\A[A-F0-9]{64}\z"),"账号文件位置异常。");
            Resolve(p);
            SecureFiles.RejectLinks(file);
            File.Delete(file);
        }
        Expect(!List(out _).Any(x=>x.Key==p.Key),"账号仍在列表中，请刷新后查看。");
    }
    internal void UpdateExisting(Profile p,byte[] original,byte[] updated)
    {
        Expect(!p.Legacy && p.Source==Path.Combine(vault,p.Key+".vault") && Key(updated)==p.Key,"禁止跨账号写入。");
        var saved=Decrypt(p.Source);
        var blob=Protect(new Secret(saved.Name,updated));
        SecureFiles.AtomicWrite(p.Source,blob,()=>Expect(Load(Resolve(p)).SequenceEqual(original),"账号记录已更改。"));
    }
    public List<Profile> List(out int invalid)
    {
        int skipped=0;
        Dictionary<string,Profile> map=new();
        void Add(string f,bool legacy,string label="")
        {
            try
            {
                var item=legacy?new Secret(label,Read(f)):Decrypt(f);
                var (key,hint,profileName)=Describe(item.Auth);
                if(!legacy) Expect(Path.GetFileNameWithoutExtension(f)==key,"加密记录不匹配。");
                if(map.TryGetValue(key,out var prior) && (!prior.Legacy || prior.Updated>=File.GetLastWriteTime(f))) return;
                var name=item.Name;
                if(legacy && File.Exists(Alias(key)))
                {
                    var alias=Alias(key);
                    Plain(alias);
                    if(new FileInfo(alias).Length==0)return;
                    name=Encoding.UTF8.GetString(ProtectedData.Unprotect(Read(alias),Entropy,DataProtectionScope.CurrentUser));
                }
                map[key]=new Profile(key,name,f,legacy,File.GetLastWriteTime(f),hint,legacy && OldLoginExpired(item.Auth)){AccountName=profileName};
            }
            catch { skipped++; }
        }
        if(Directory.Exists(vault))
        {
            PrivateDirectory(vault);
            foreach(var path in Directory.EnumerateFiles(vault,"*.vault")) Add(path,false);
        }
        var root=Path.Combine(home,"accounts");
        var profiles=Path.Combine(root,"profiles");
        if(Directory.Exists(root))
        {
            Plain(root);
            if(Directory.Exists(profiles))
            {
                Plain(profiles);
                foreach(var dir in Directory.EnumerateDirectories(profiles).Order())
                {
                    Plain(dir);
                    var file=Path.Combine(dir,"auth.json");
                    if(File.Exists(file)) Add(file,true,"旧账号 "+Path.GetFileName(dir));
                }
            }
            foreach(var file in Directory.EnumerateFiles(root,"*.auth.json").Order())
                Add(file,true,"旧账号 "+Path.GetFileName(file)[..^10]);
        }
        invalid=skipped;
        return map.Values.OrderBy(x=>x.Legacy).ThenByDescending(x=>x.Updated).ToList();
    }
    public Profile Save(byte[] bytes,string name)
    {
        var (key,hint,profileName)=Describe(bytes);
        name=Profile.Title(profileName,hint);
        PrivateDirectory(vault);
        var file=VaultFile(key);
        var blob=Protect(new Secret(name,bytes));
        Atomic(file,blob);
        Expect(Decrypt(file).Auth.SequenceEqual(bytes),"加密保存校验未通过。");
        return new Profile(key,name,file,false,File.GetLastWriteTime(file),hint){AccountName=profileName};
    }
    internal Profile SaveLogin(byte[] data,string name,string? expectedKey)
    {
        var key=Key(data);
        var active=Current();
        Expect(active==null || Key(active)!=key,"浏览器返回了当前账号。请在浏览器中选择另一个账号。");
        Expect(expectedKey==null || key==expectedKey,"登录身份与所选账号不一致，未覆盖原记录。");
        var existing=List(out _).SingleOrDefault(x=>x.Key==key);
        return Save(data,existing?.Name??name);
    }
    public async Task<Profile> Login(string name,CancellationToken token,string? expectedKey=null)
    {
        string cli=Cli();
        PrivateDirectory(vault);
        string temp=Path.Combine(vault,"login-"+Guid.NewGuid().ToString("N"));
        PrivateDirectory(temp);
        try
        {
            var info=new ProcessStartInfo(cli,"login"){WorkingDirectory=temp,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
            info.Environment["CODEX_HOME"]=temp;
            foreach(string k in new[]{"OPENAI_API_KEY","CODEX_API_KEY","CODEX_ACCESS_TOKEN","CODEX_SQLITE_HOME","CODEX_LOG_DIR"}) info.Environment.Remove(k);
            using var p=Process.Start(info)!;
            var stdout=p.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            var stderr=p.StandardError.BaseStream.CopyToAsync(Stream.Null);
            try { await p.WaitForExitAsync(token); }
            catch(OperationCanceledException)
            {
                if(!p.HasExited) p.Kill();
                await p.WaitForExitAsync();
                throw;
            }
            await Task.WhenAll(stdout,stderr);
            var file=Path.Combine(temp,"auth.json");
            Expect(p.ExitCode==0 && File.Exists(file),"浏览器登录未完成，原账号未切换。");
            var data=Read(file);
            return SaveLogin(data,name,expectedKey);
        }
        finally
        {
            // Only the private, randomly generated CLI login workspace is temporary.
            SecureFiles.DeleteOwnedDirectory(vault,temp);
        }
    }
}
