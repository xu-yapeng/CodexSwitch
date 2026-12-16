using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace CodexSwitch;
partial class Bar
{
    internal static readonly (Backdrop Mode,string Label)[] StyleList=[
        (Backdrop.Seasons,"随机轮换"),(Backdrop.Snow,"积雪"),(Backdrop.Rain,"雨池"),(Backdrop.Mist,"远山"),
        (Backdrop.Solid,"纯色"),(Backdrop.Glass,"液态玻璃"),(Backdrop.Clear,"全透明"),(Backdrop.Classic,"经典"),
        (Backdrop.Blossom,"樱吹雪"),(Backdrop.Ocean,"海岸"),(Backdrop.Aurora,"极光"),(Backdrop.Lanterns,"灯会"),
        (Backdrop.Garden,"花园"),(Backdrop.Orchestra,"音乐会"),(Backdrop.Fireworks,"烟花"),(Backdrop.Rainbow,"彩虹"),
        (Backdrop.Stars,"星座"),(Backdrop.Pond,"锦鲤"),(Backdrop.Plane,"纸飞机"),(Backdrop.Maple,"红叶"),(Backdrop.Mills,"风车"),(Backdrop.Reef,"水母"),(Backdrop.Train,"小火车"),(Backdrop.City,"夜城")];
    internal PlayOptions Options=>options;
    internal void ApplyOptions(PlayOptions settings,bool save=true)
    {
        options=settings.Validated();
        Playfield.Configure(options);
        ShowLayers();
        ApplyInk();
        if(save)Remember();
        if(!IsVisible)SizeFor(1100);
        else Follow();
    }
    internal bool SizeFor(double hostWidth)
    {
        bool small=hostWidth<975;
        int baseWidth=small?339:590;
        double scale=FitScale(hostWidth,baseWidth,zoom);
        if(folded)baseWidth=38;
        owner.ZoomLabel.Text=$"{Math.Round(scale*100)}%";
        if(Width==baseWidth*scale && compact==small )return false;
        compact=small;
        CanvasRoot.Width=baseWidth;
        CanvasZoom.ScaleX=CanvasZoom.ScaleY=scale;
        Width=baseWidth*scale;
        Height=38*scale;
        RenderMeter();
        return true;
    }
}
public partial class MainWindow
{
    void AppearanceClick(object s,RoutedEventArgs e)=>OpenAppearance();
    internal void OpenAppearance()
    {
        if(Working||bar==null)return;
        void Save(PlayOptions value)=>bar.ApplyOptions(value);
        var panel=BuildAppearance(bar.Options,Save);
        var win=new Window{
            Owner=this,Title="外观与互动",WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=532,SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height-32,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            FontSize=14,FontFamily=FontFamily,
            Content=GlassWindow.Wrap(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=panel})
        };
        GlassWindow.Attach(win);
        win.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/CodexSwitch;component/Glass.xaml",UriKind.Relative)});
        win.ShowDialog();
    }
    internal StackPanel BuildAppearance(PlayOptions options,Action<PlayOptions> change)
    {
        var panel=new StackPanel{Margin=new Thickness(24),Background=Brushes.Transparent};
        var muted=GlassSurface.Secondary;
        var ink=GlassSurface.Label;
        var hint=new TextBlock{Text="窗口和菜单实时取景。悬浮栏选择「液态玻璃」可同步显示。",FontSize=13,Foreground=muted,Margin=new Thickness(0,5,0,14)};
        panel.Children.Add(new TextBlock{Text="外观与互动",FontSize=20,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(hint);
        void Save(PlayOptions next){options=next;change(options);}
        GlassOptions glass=(options.Glass??new()).Normalize();
        void FinishGlass(GlassOptions next){glass=next;Save(options with{Glass=next});}
        void Choice(string label,string[] names,int selected,Action<int> select)
        {
            var line=new DockPanel{Margin=new Thickness(0,4,0,10)};
            line.Children.Add(new TextBlock{Text=label,Width=92,VerticalAlignment=VerticalAlignment.Center});
            var group=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
            line.Children.Add(new GlassSurface{Background=GlassSurface.Track,CornerRadius=new CornerRadius(18),Padding=new Thickness(3),Child=group});
            void Mark(int index)
            {
                int i=0;
                foreach(Button btn in group.Children)
                {
                    bool active=i++==index;
                    btn.Foreground=active?Brushes.White:ink;
                    btn.Background=active?GlassSurface.Selection:Brushes.Transparent;
                    AutomationProperties.SetItemStatus(btn,active?"已选择":"");
                }
            }
            foreach(var title in names)
            {
                var index=group.Children.Count;
                var button=new Button{Content=title,Padding=new Thickness(4,5,4,5),Style=(Style)FindResource("TextAction")};
                button.Click+=(_,_)=>{Mark(index);select(index);};
                group.Children.Add(button);
            }
            Mark(selected);panel.Children.Add(line);
        }
        panel.Children.Add(new TextBlock{Text="液体玻璃",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
        void OpacitySlider(string caption,int initial,int setting)
        {
            var range=new DockPanel{Margin=new Thickness(0,4,0,11)};
            range.Children.Add(new TextBlock{Text=caption,Width=92,VerticalAlignment=VerticalAlignment.Center});
            var percent=new TextBlock{Text=initial+"%",TextAlignment=TextAlignment.Right,Width=54,VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(percent,Dock.Right);range.Children.Add(percent);
            var slider=new Slider{Style=(Style)FindResource(typeof(Slider)),Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,Value=initial,IsMoveToPointEnabled=true};
            AutomationProperties.SetName(slider,caption);
            GlassOptions Option(int v)=>setting switch{
                4=>glass with{StripAlpha=v},1=>glass with{BackdropTransparency=v},2=>glass with{Bend=v},3=>glass with{Blur=v},_=>glass with{Transparency=v}
            };
            void Commit(){var next=Option((int)Math.Round(slider.Value));if(next!=glass)FinishGlass(next);}
            slider.ValueChanged+=(_,_)=>{
                var v=(int)Math.Round(slider.Value);percent.Text=v+"%";
                if(slider.IsMouseCaptureWithin){if(setting!=0)GlassSurface.Theme(Option(v));}else Commit();
            };
            slider.LostMouseCapture+=(_,_)=>Commit();
            range.Children.Add(slider);panel.Children.Add(range);
        }
        OpacitySlider("背景透明度",glass.BackdropTransparency,1);
        Choice("实时背景",["关闭","开启"],glass.Live?1:0,i=>FinishGlass(glass with{Live=i==1}));
        panel.Children.Add(new TextBlock{Text="开启时仅在本机处理后窗像素，不保存、不上传。部分截图和共享工具会忽略玻璃窗口。",FontSize=12,Foreground=muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
        OpacitySlider("背景折射",glass.Bend,2);
        OpacitySlider("背景模糊",glass.Blur,3);
        Choice("悬浮栏毛玻璃",["关闭","开启"],glass.StripFrost?1:0,i=>FinishGlass(glass with{StripFrost=i==1}));
        OpacitySlider("悬浮栏透光度",glass.StripAlpha,4);
        OpacitySlider("环心透明度",glass.Transparency,0);
        Choice("环面光泽",["关闭","轻微","标准","增强"],(int)glass.Power,i=>FinishGlass(glass with{Power=(LensPower)i}));
        Choice("边缘高光",["关闭","柔和","明亮"],(int)glass.Rim,i=>FinishGlass(glass with{Rim=(RimLight)i}));
        Choice("悬停增强",["关闭","开启"],glass.Focus?1:0,i=>FinishGlass(glass with{Focus=i==1}));
        Choice("静态光泽",["关闭","开启"],glass.Shine?1:0,i=>FinishGlass(glass with{Shine=i==1}));
        panel.Children.Add(new TextBlock{Text="哆啦 A 梦",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,6)});

        var styles=new System.Windows.Controls.Primitives.UniformGrid{Columns=6,Margin=new Thickness(0,0,0,10)};
        var group=new DockPanel();
        group.Children.Add(new TextBlock{Text="背景风格",Width=92,VerticalAlignment=VerticalAlignment.Center});
        group.Children.Add(styles);
        panel.Children.Add(group);
        void MarkStyle()
        {
            foreach(Button btn in styles.Children)
            {
                bool active=options.Cartoon && (Backdrop)btn.Tag==options.Style;
                btn.Background=active?GlassSurface.Selection:GlassSurface.Mist;btn.Foreground=active?Brushes.White:ink;
            }
        }
        foreach(var item in Bar.StyleList)
        {
            var b=new Button{Content=item.Label,FontSize=12,Tag=item.Mode,Margin=new Thickness(2),Padding=new Thickness(3),Style=(Style)FindResource(typeof(Button))};
            b.Click+=(_,_)=>{Save(options with{Cartoon=true,Style=item.Mode});MarkStyle();
                if(Window.GetWindow(panel)?.Content is ScrollViewer viewer && viewer.Content==panel)
                {
                    var y=viewer.VerticalOffset;viewer.Content=BuildAppearance(options,change);viewer.ScrollToVerticalOffset(y);
                }
            };
            styles.Children.Add(b);
        }
        MarkStyle();
        Choice("角色",["关闭","显示哆啦 A 梦"],options.Cartoon?1:0,i=>{Save(options with{Cartoon=i==1});MarkStyle();});
        Choice("动作速度",["慢速 40%","舒缓 60%","原速"],(int)options.Pace,i=>Save(options with{Pace=(Pace)i}));
        Choice("走路方式",["自然变化","漫步","常速","蹦跳","小跑"],(int)options.Walking,i=>Save(options with{Walking=(WalkStyle)i}));
        Choice("活跃程度",["安静","自然","活泼"],(int)options.Activity,i=>Save(options with{Activity=(Activity)i}));
        Choice("背景场景",["自动","晴天","黄昏","夜晚","清晨","深夜"],(int)options.Scenery,i=>Save(options with{Scenery=(Scenery)i}));
        Choice("动画质量",["省电","标准","流畅"],(int)options.Quality,i=>Save(options with{Quality=(Quality)i}));
        Choice("互动音效",["关闭","开启"],options.Sound?1:0,i=>Save(options with{Sound=i==1}));
        panel.Children.Add(new TextBlock{Text="透光度越高，后窗越清晰，景物越淡。角色和额度环保持清晰。双击角色可重演场景列表下两排的互动。点左右圆环查看额度。拖动空白处移动，双击空白处复位。",Foreground=muted,FontSize=13,LineHeight=21,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,12)});
        var footer=new DockPanel();
        var ok=new Button{Content="完成",Style=(Style)FindResource("Primary"),IsCancel=true,IsDefault=true};
        DockPanel.SetDock(ok,Dock.Right);footer.Children.Add(ok);
        var reset=new Button{Content="恢复默认外观",Style=(Style)FindResource("TextAction"),Margin=new Thickness(0,0,9,0)};
        reset.Click+=(_,_)=>
        {
            var defaults=PlayOptions.Defaults;
            bar?.ApplyTone("#FFFFFF",false);Save(defaults);
            if(panel.Parent is ScrollViewer parent)parent.Content=BuildAppearance(defaults,change);
            else if(Window.GetWindow(panel)?.Content is ScrollViewer viewer)viewer.Content=BuildAppearance(defaults,change);
        };
        DockPanel.SetDock(reset,Dock.Right);footer.Children.Add(reset);
        footer.Children.Add(new TextBlock{Text="道具插画  OpenMoji · CC BY-SA 4.0",Foreground=muted,FontSize=12,VerticalAlignment=VerticalAlignment.Center});
        panel.Children.Add(footer);
        return panel;
    }
}
