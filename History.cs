using System.Runtime.InteropServices;
using static CodexSwitch.Platform;

namespace CodexSwitch;
record ThreadRow(string Id,bool Archived);
sealed class Db : IDisposable
{
    const string Lib="winsqlite3.dll";
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)]string name,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr stmt,int col);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text(IntPtr stmt,int i,[MarshalAs(UnmanagedType.LPUTF8Str)]string value,int n,IntPtr d);
    readonly IntPtr handle;
    public Db(string path)
    {
        Plain(path);
        if(sqlite3_open_v2(path,out handle,1,IntPtr.Zero)!=0)
        {
            Dispose();
            throw new Guard(Ui.Pick("无法只读打开历史库，请检查 Codex 数据目录。","Cannot read the history database. Check the Codex data directory."));
        }
        sqlite3_busy_timeout(handle,2000);
    }
    public IEnumerable<string[]> Rows(string sql,int count,string? value=null)
    {
        string error=Ui.Pick("历史库忙碌或结构已变更，请稍后刷新。","The history database is busy or its format changed. Refresh later.");
        Expect(sqlite3_prepare_v2(handle,sql,-1,out var stmt,IntPtr.Zero)==0,error);
        try
        {
            if(value!=null) Expect(sqlite3_bind_text(stmt,1,value,-1,new IntPtr(-1))==0,error);
            int code;
            while((code=sqlite3_step(stmt))==100)
            {
                var row=new string[count];
                for(int i=0;i<count;i++) row[i]=Marshal.PtrToStringUTF8(sqlite3_column_text(stmt,i))??"";
                yield return row;
            }
            Expect(code==101,error);
        }
        finally {sqlite3_finalize(stmt);}
    }
    public void Dispose() => sqlite3_close(handle);
}
static class History
{
    public static List<ThreadRow> Threads(string home)
    {
        using var db=new Db(Path.Combine(home,"state_5.sqlite"));
        return db.Rows("SELECT id,archived FROM threads",2).Select(row=>new ThreadRow(row[0],row[1]=="1")).ToList();
    }
    public static Dictionary<string,long> Counts(string home)
    {
        using var db=new Db(Path.Combine(home,"thread_history_1.sqlite"));
        return db.Rows("SELECT thread_id,count(*) FROM thread_items GROUP BY thread_id",2).ToDictionary(x=>x[0],x=>long.Parse(x[1]));
    }
}
