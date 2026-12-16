using static CodexSwitch.Platform;
namespace CodexSwitch;

static class Rollouts
{
    static readonly Regex Suffix=new(@"(?<id>[\da-fA-F]{8}-(?:[\da-fA-F]{4}-){3}[\da-fA-F]{12})\.jsonl(?:\.zst)?\z");
    public static Dictionary<string,string> Index(string home)
    {
        Dictionary<string,string> files=new(StringComparer.OrdinalIgnoreCase);
        void Walk(string path)
        {
            Plain(path);
            foreach(string file in Directory.EnumerateFiles(path))
            {
                var match=Suffix.Match(Path.GetFileName(file));
                if(!match.Success)continue;
                Plain(file);
                if(new FileInfo(file).Length>0) files[match.Groups["id"].Value]=file;
            }
            foreach(var dir in Directory.EnumerateDirectories(path))Walk(dir);
        }
        foreach(string dir in new[]{"sessions","archived_sessions"})
        {
            var p=Path.Combine(home,dir);
            if(Directory.Exists(p))Walk(p);
        }
        return files;
    }
    public static void Check(string home,IEnumerable<string> ids)
    {
        var files=Index(home);
        int missing=ids.Count(id=>Guid.TryParseExact(id,"D",out _) && !files.ContainsKey(id));
        Expect(missing==0,(Ui.English?$"Missing files for {missing} sessions. Check your data folder.":$"有 {missing} 条会话找不到对应的原始文件，请检查数据目录。"));
    }
}
