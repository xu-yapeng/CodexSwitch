using System.Windows;
namespace CodexSwitch;
static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Ui.Initialize(args);
        if(args.Contains("--test"))return Checks.Test();
        if(args.Length==1 && args[0]=="--probe")return Checks.Probe();
        if(args.Length==1 && args[0]=="--quota")return Quota.Probe();
        bool follow=args.Contains("--follow")||args.Contains("--bar");
        if(follow && BarPreferences.Read(Platform.Vault).Hidden)return 0;
        using var mutex=new Mutex(true,@"Local\CodexSwitch-v1",out var created);
        using var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CodexSwitch-Panel");
        if(!created) { if(!follow)wake.Set();return 0; }
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.DispatcherUnhandledException+=(_,e)=>{MessageBox.Show(Platform.Explain(e.Exception),Ui.Pick("Codex 账号切换器","CodexSwitch"));e.Handled=true;};
        var main=new MainWindow();
        app.MainWindow=main;
        var listener=ThreadPool.RegisterWaitForSingleObject(wake,(_,_)=>app.Dispatcher.BeginInvoke(()=>main.OpenPanel()),null,Timeout.Infinite,false);
        app.Startup+=(_,_)=>main.Begin(follow);
        try{return app.Run();}finally{listener.Unregister(null);}
    }
}
