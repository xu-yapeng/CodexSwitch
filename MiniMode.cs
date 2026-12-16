using System.Windows;
using System.Windows.Threading;
namespace CodexSwitch;

partial class Bar
{
    bool folded;
    readonly DispatcherTimer miniClock=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(83)};
    PlayState? miniature;
    Doraemon3D? miniMesh;
    void WireMini()
    {
        miniClock.Tick+=(_,_)=>MiniFrame();
        MiniButton.IsVisibleChanged+=(_,_)=>{
            if(MiniButton.IsVisible){MiniFrame();miniClock.Start();}
            else miniClock.Stop();
        };
        MiniButton.MouseEnter+=(_,_)=>miniature?.Interact(Move.Wave);
    }
    internal void MiniFrame()
    {
        if(miniature==null){
            miniature=new PlayState();
            miniature.Configure(new(Activity:Activity.Quiet,Style:Backdrop.Clear));
            miniMesh=new Doraemon3D();
        }
        miniature.Advance(.083);
        MiniActor.Source=miniMesh!.Render(miniature);
    }
    void ShowLayers()
    {
        StageHost.Visibility=!folded&&options.Cartoon?Visibility.Visible:Visibility.Collapsed;
        Surface.Visibility=!folded&&!options.Cartoon?Visibility.Visible:Visibility.Collapsed;
        FiveButton.Visibility=WeekButton.Visibility=folded?Visibility.Collapsed:Visibility.Visible;
        MiniButton.Visibility=folded?Visibility.Visible:Visibility.Collapsed;
        FoldButton.Content=folded?Ui.Pick("展开","Expand"):Ui.Pick("折叠","Fold");
    }
    void ToggleFold(object sender,RoutedEventArgs e)=>SetFolded(!folded);
    internal void SetFolded(bool value,bool save=true)
    {
        if(folded==value)return;
        Flyout.IsOpen=false;
        folded=value;
        ShowLayers();
        if(watch.IsEnabled)Follow();else SizeFor(1100);
        if(save)Remember();
    }
}
