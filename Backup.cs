using static CodexSwitch.Platform;
namespace CodexSwitch;

record Stamp(string Path,long Size,long Time);
record CopyEntry(Stamp File,List<string> Chunks);
record Inventory(List<string> Threads,Dictionary<string,long> Items)
{
    public static Inventory Read(string home)
    {
        var ids=History.Threads(home).Select(t=>t.Id).Order().ToList();
        Rollouts.Check(home,ids);
        return new(ids,History.Counts(home));
    }
    public void Compare(Inventory now)
    {
        int missing=Threads.Except(now.Threads).Count();
        int reduced=Items.Count(x=>now.Items.GetValueOrDefault(x.Key)<x.Value);
        Expect(missing==0 && reduced==0,(Ui.English?$"Missing threads: {missing}. Shorter histories: {reduced}. Check your local history.":$"与核对记录相比，缺少 {missing} 个会话 ID，{reduced} 个会话的记录数减少。请检查本地历史。"));
    }
}
record Snapshot(Inventory Data,List<CopyEntry> Files);
sealed class Backup(string home,string store)
{
    const int ChunkSize=8*1024*1024;
    string Objects => Path.Combine(store,"chunks");
    public string Catalog => Path.Combine(store,"snapshots");
    const string Pattern=@"^((state|thread_history|turn_metadata|goals|queue|memories)_\d+|\.codex-global-state)\.sqlite(-wal)?$|^\.codex-global-state\.json(\.bak)?$|^(session_index|history)\.jsonl$";
    static bool Include(string relative)
    {
        var parts=relative.Split(Path.DirectorySeparatorChar);
        if(parts.Length==1) return Regex.IsMatch(relative,Pattern);
        if(parts.Length==2 && parts[0]=="sqlite") return Regex.IsMatch(parts[1],@"^codex[-\w]*\.db(-wal)?$");
        return parts[0] is "sessions" or "archived_sessions" or "attachments";
    }
    public List<Stamp> Scan()
    {
        var list=new List<Stamp>();
        void Walk(string folder,bool recursive)
        {
            Plain(folder);
            foreach(var file in new DirectoryInfo(folder).EnumerateFiles())
            {
                var path=Path.GetRelativePath(home,file.FullName);
                if(!Include(path)) continue;
                Plain(file.FullName);
                list.Add(new Stamp(path,file.Length,file.LastWriteTimeUtc.Ticks));
            }
            if(recursive) foreach(var child in Directory.EnumerateDirectories(folder)) Walk(child,true);
        }
        Walk(home,false);
        foreach(string top in new[]{"sessions","archived_sessions","attachments","sqlite"})
        {
            var dir=Path.Combine(home,top);
            if(Directory.Exists(dir)) Walk(dir,top!="sqlite");
        }
        return list.OrderBy(x=>x.Path,StringComparer.Ordinal).ToList();
    }
    static string Hash(ReadOnlySpan<byte> data) => Convert.ToHexString(SHA256.HashData(data));
    string Block(string id)
    {
        Expect(Regex.IsMatch(id,@"\A[A-F0-9]{64}\z"),Ui.Pick("快照中的校验值无效。","Invalid snapshot checksum."));
        return Path.Combine(Objects,id);
    }
    public string[] CatalogFiles() => !Directory.Exists(Catalog)?[]:Directory.GetFiles(Catalog,"*.json").OrderDescending().ToArray();
    public Snapshot Read(string file)
    {
        Plain(file);
        var data=File.ReadAllBytes(file);
        Expect(Path.GetFileNameWithoutExtension(file).EndsWith("-"+Hash(data),StringComparison.Ordinal),Ui.Pick("快照清单校验失败。","Snapshot manifest verification failed."));
        return JsonSerializer.Deserialize<Snapshot>(data)??throw new Guard(Ui.Pick("快照无法读取。","Cannot read the snapshot."));
    }
    public void CheckStable(Snapshot snap)
    {
        Expect(snap.Files.Select(x=>x.File).SequenceEqual(Scan()),Ui.Pick("检测到会话文件发生变化，已停止备份。请退出相关程序并重试。","Session files changed. Close related apps and retry the backup."));
        snap.Data.Compare(Inventory.Read(home));
    }
    public Snapshot Create(Action idle,Action<string> progress,CancellationToken token)
    {
        idle();
        PrivateDirectory(store);
        Directory.CreateDirectory(Objects);
        Directory.CreateDirectory(Catalog);
        Plain(Objects); Plain(Catalog);
        progress(Ui.Pick("正在核对本地会话和历史记录…","Checking local history…"));
        var state=Inventory.Read(home);
        var files=Scan();
        var total=files.Sum(x=>x.Size);
        Expect(state.Threads.Count>0 && files.Any(x=>x.Path.StartsWith(@"sessions\")),Ui.Pick("本机会话库为空，已暂停操作。","No local sessions found."));
        var snapshot=new Snapshot(state,[]);
        byte[] buffer=new byte[ChunkSize];
        long done=0;
        var timer=Stopwatch.StartNew();
        foreach(var file in files)
        {
            token.ThrowIfCancellationRequested();
            var entry=new CopyEntry(file,[]);
            snapshot.Files.Add(entry);
            using var src=File.Open(Path.Combine(home,file.Path),FileMode.Open,FileAccess.Read,FileShare.Read);
            for(long left=file.Size;left>0;)
            {
                token.ThrowIfCancellationRequested();
                int size=(int)Math.Min(buffer.Length,left);
                var bytes=buffer.AsSpan(0,size);
                src.ReadExactly(bytes);
                var id=Hash(bytes);
                var path=Block(id);
                if(!File.Exists(path))
                {
                    Expect(new DriveInfo(Path.GetPathRoot(store)!).AvailableFreeSpace>ChunkSize+512L*1024*1024,Ui.Pick("备份盘空间不足，至少保留 512 MB。","Keep at least 512 MB free on the backup drive."));
                    Atomic(path,bytes.ToArray());
                }
                Plain(path);
                using(var verify=File.OpenRead(path))
                    Expect(verify.Length==size && Convert.ToHexString(SHA256.HashData(verify))==id,Ui.Pick("数据块校验失败，已停止备份。","Data verification failed. Backup stopped."));
                entry.Chunks.Add(id);
                done+=size;
                left-=size;
                if(timer.ElapsedMilliseconds>350)
                {
                    idle();
                    progress((Ui.English?$"Verifying backup    {done*100.0/total:F0}%    ·    {done/1048576:N0} / {total/1048576:N0} MB":$"备份并校验会话    {done*100.0/total:F0}%    ·    {done/1048576:N0} / {total/1048576:N0} MB"));
                    timer.Restart();
                }
            }
        }
        token.ThrowIfCancellationRequested();
        idle();
        CheckStable(snapshot);
        var json=JsonSerializer.SerializeToUtf8Bytes(snapshot);
        var pathJson=Path.Combine(Catalog,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Hash(json)+".json");
        Atomic(pathJson,json);
        return Read(pathJson);
    }
    public string Export(string file,Action<string> progress,CancellationToken token)
    {
        PrivateDirectory(store);
        Plain(Objects);
        var snap=Read(file);
        var dir=Path.Combine(store,"recovered-"+Guid.NewGuid().ToString("N"));
        PrivateDirectory(dir);
        int n=0;
        var timer=Stopwatch.StartNew();
        foreach(var entry in snap.Files)
        {
            token.ThrowIfCancellationRequested();
            var rel=entry.File.Path;
            Expect(!Path.IsPathRooted(rel) && rel.IndexOfAny([':', '/'])<0 && !rel.Split('\\').Any(x=>x.EndsWith('.')||x.EndsWith(' ')||x.Length==0)
                && Include(rel),Ui.Pick("快照清单包含异常路径。","Unexpected path in snapshot manifest."));
            var target=Path.GetFullPath(Path.Combine(dir,rel));
            Expect(target.StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase),Ui.Pick("快照路径异常。","Unexpected snapshot path."));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                foreach(var id in entry.Chunks)
                {
                    token.ThrowIfCancellationRequested();
                    var path=Block(id);
                    Plain(path);
                    Expect(new FileInfo(path).Length<=ChunkSize,Ui.Pick("备份数据损坏。","Backup is damaged."));
                    var data=File.ReadAllBytes(path);
                    Expect(Hash(data)==id,Ui.Pick("备份校验失败。","Backup verification failed."));
                    output.Write(data);
                    if(timer.ElapsedMilliseconds>300){ progress((Ui.English?$"Restoring to a separate folder    {n} / {snap.Files.Count}":$"正在恢复到独立目录    {n} / {snap.Files.Count}"));timer.Restart(); }
                }
                Expect(output.Length==entry.File.Size,Ui.Pick("恢复文件不完整。","Restored files are incomplete."));
            }
            File.SetLastWriteTimeUtc(target,new DateTime(entry.File.Time,DateTimeKind.Utc));
            n++;
        }
        snap.Data.Compare(Inventory.Read(dir));
        return dir;
    }
}
