using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace CodexSwitch;
partial class Bar
{
    internal static (Backdrop Mode,string Label)[] StyleList=>[
        (Backdrop.Seasons,Ui.Pick("随机轮换","Shuffle")),(Backdrop.Snow,Ui.Pick("积雪","Snow")),(Backdrop.Rain,Ui.Pick("雨池","Rain")),(Backdrop.Mist,Ui.Pick("远山","Hills")),
        (Backdrop.Solid,Ui.Pick("纯色","Solid")),(Backdrop.Glass,Ui.Pick("液态玻璃","Glass")),(Backdrop.Clear,Ui.Pick("全透明","Clear")),(Backdrop.Classic,Ui.Pick("经典","Classic")),
        (Backdrop.Blossom,Ui.Pick("樱吹雪","Bloom")),(Backdrop.Ocean,Ui.Pick("海岸","Coast")),(Backdrop.Aurora,Ui.Pick("极光","Aurora")),(Backdrop.Lanterns,Ui.Pick("灯会","Lanterns")),
        (Backdrop.Garden,Ui.Pick("花园","Garden")),(Backdrop.Orchestra,Ui.Pick("音乐会","Concert")),(Backdrop.Fireworks,Ui.Pick("烟花","Fireworks")),(Backdrop.Rainbow,Ui.Pick("彩虹","Rainbow")),
        (Backdrop.Stars,Ui.Pick("星座","Stars")),(Backdrop.Pond,Ui.Pick("锦鲤","Koi")),(Backdrop.Plane,Ui.Pick("纸飞机","Planes")),(Backdrop.Maple,Ui.Pick("红叶","Leaves")),(Backdrop.Mills,Ui.Pick("风车","Mills")),(Backdrop.Reef,Ui.Pick("水母","Jellies")),(Backdrop.Train,Ui.Pick("小火车","Train")),(Backdrop.City,Ui.Pick("夜城","City"))];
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
            Owner=this,Title=Ui.Pick("外观与互动","Appearance"),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Ui.English?640:532,SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height-32,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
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
        var hint=new TextBlock{Text=Ui.Pick("窗口和菜单实时取景。悬浮栏选择「液态玻璃」可同步显示。","Live glass works on menus and windows. Choose Glass for the overlay."),FontSize=13,Foreground=muted,Margin=new Thickness(0,5,0,14)};
        panel.Children.Add(new TextBlock{Text=Ui.Pick("外观与互动","Appearance"),FontSize=20,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(hint);
        void Save(PlayOptions next){options=next;change(options);}
        GlassOptions glass=(options.Glass??new()).Normalize();
        void FinishGlass(GlassOptions next){glass=next;Save(options with{Glass=next});}
        void Choice(string label,string[] names,int selected,Action<int> select)
        {
            var line=new DockPanel{Margin=new Thickness(0,4,0,10)};
            line.Children.Add(new TextBlock{Text=label,Width=Ui.English?112:92,VerticalAlignment=VerticalAlignment.Center});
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
                    AutomationProperties.SetItemStatus(btn,active?Ui.Pick("已选择"," selected"):"");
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
        panel.Children.Add(new TextBlock{Text=Ui.Pick("液体玻璃","Liquid glass"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
        void OpacitySlider(string caption,int initial,int setting)
        {
            var range=new DockPanel{Margin=new Thickness(0,4,0,11)};
            range.Children.Add(new TextBlock{Text=caption,Width=Ui.English?112:92,VerticalAlignment=VerticalAlignment.Center});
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
        OpacitySlider(Ui.Pick("背景透明度","Transparency"),glass.BackdropTransparency,1);
        Choice(Ui.Pick("实时背景","Live backdrop"),[Ui.Pick("关闭","Off"),Ui.Pick("开启","On")],glass.Live?1:0,i=>FinishGlass(glass with{Live=i==1}));
        panel.Children.Add(new TextBlock{Text=Ui.Pick("开启时仅在本机处理后窗像素，不保存、不上传。部分截图和共享工具会忽略玻璃窗口。","The backdrop is processed locally and never saved or uploaded. Some screen capture tools may omit the window."),FontSize=12,Foreground=muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
        OpacitySlider(Ui.Pick("背景折射","Refraction"),glass.Bend,2);
        OpacitySlider(Ui.Pick("背景模糊","Blur"),glass.Blur,3);
        Choice(Ui.Pick("悬浮栏毛玻璃","Frosted bar"),[Ui.Pick("关闭","Off"),Ui.Pick("开启","On")],glass.StripFrost?1:0,i=>FinishGlass(glass with{StripFrost=i==1}));
        OpacitySlider(Ui.Pick("悬浮栏透光度","Bar clarity"),glass.StripAlpha,4);
        OpacitySlider(Ui.Pick("环心透明度","Ring clarity"),glass.Transparency,0);
        Choice(Ui.Pick("环面光泽","Ring gloss"),[Ui.Pick("关闭","Off"),Ui.Pick("轻微","Subtle"),Ui.Pick("标准","Standard"),Ui.Pick("增强","Strong")],(int)glass.Power,i=>FinishGlass(glass with{Power=(LensPower)i}));
        Choice(Ui.Pick("边缘高光","Edge light"),[Ui.Pick("关闭","Off"),Ui.Pick("柔和","Soft"),Ui.Pick("明亮","Bright")],(int)glass.Rim,i=>FinishGlass(glass with{Rim=(RimLight)i}));
        Choice(Ui.Pick("悬停增强","Hover effect"),[Ui.Pick("关闭","Off"),Ui.Pick("开启","On")],glass.Focus?1:0,i=>FinishGlass(glass with{Focus=i==1}));
        Choice(Ui.Pick("静态光泽","Sheen"),[Ui.Pick("关闭","Off"),Ui.Pick("开启","On")],glass.Shine?1:0,i=>FinishGlass(glass with{Shine=i==1}));
        panel.Children.Add(new TextBlock{Text=Ui.Pick("哆啦 A 梦","Doraemon"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,6)});

        var styles=new System.Windows.Controls.Primitives.UniformGrid{Columns=Ui.English?4:6,Margin=new Thickness(0,0,0,10)};
        var group=new DockPanel();
        group.Children.Add(new TextBlock{Text=Ui.Pick("背景风格","Scenes"),Width=Ui.English?112:92,VerticalAlignment=VerticalAlignment.Center});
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
        Choice(Ui.Pick("角色","Character"),[Ui.Pick("关闭","Off"),Ui.Pick("显示哆啦 A 梦","Show Doraemon")],options.Cartoon?1:0,i=>{Save(options with{Cartoon=i==1});MarkStyle();});
        Choice(Ui.Pick("动作速度","Speed"),[Ui.Pick("慢速 40%","Slow 40%"),Ui.Pick("舒缓 60%","Easy 60%"),Ui.Pick("原速","Full")],(int)options.Pace,i=>Save(options with{Pace=(Pace)i}));
        Choice(Ui.Pick("走路方式","Walking"),[Ui.Pick("自然变化","Varied"),Ui.Pick("漫步","Stroll"),Ui.Pick("常速","Walk"),Ui.Pick("蹦跳","Skip"),Ui.Pick("小跑","Jog")],(int)options.Walking,i=>Save(options with{Walking=(WalkStyle)i}));
        Choice(Ui.Pick("活跃程度","Activity"),[Ui.Pick("安静","Quiet"),Ui.Pick("自然","Natural"),Ui.Pick("活泼","Lively")],(int)options.Activity,i=>Save(options with{Activity=(Activity)i}));
        Choice(Ui.Pick("背景场景","Lighting"),[Ui.Pick("自动","Auto"),Ui.Pick("晴天","Day"),Ui.Pick("黄昏","Dusk"),Ui.Pick("夜晚","Night"),Ui.Pick("清晨","Dawn"),Ui.Pick("深夜","Late")],(int)options.Scenery,i=>Save(options with{Scenery=(Scenery)i}));
        Choice(Ui.Pick("动画质量","Quality"),[Ui.Pick("省电","Saver"),Ui.Pick("标准","Standard"),Ui.Pick("流畅","Smooth")],(int)options.Quality,i=>Save(options with{Quality=(Quality)i}));
        Choice(Ui.Pick("互动音效","Sound"),[Ui.Pick("关闭","Off"),Ui.Pick("开启","On")],options.Sound?1:0,i=>Save(options with{Sound=i==1}));
        panel.Children.Add(new TextBlock{Text=Ui.Pick("透光度越高，后窗越清晰，景物越淡。角色和额度环保持清晰。双击角色可重演场景列表下两排的互动。点左右圆环查看额度。拖动空白处移动，双击空白处复位。","Higher clarity reveals more of the window behind the bar. Double-click the character to replay an interactive scene. Click a ring to see quotas. Drag empty space to move the bar or double-click to reset it."),Foreground=muted,FontSize=13,LineHeight=21,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,12)});
        var footer=new DockPanel();
        var ok=new Button{Content=Ui.Pick("完成","Done"),Style=(Style)FindResource("Primary"),IsCancel=true,IsDefault=true};
        DockPanel.SetDock(ok,Dock.Right);footer.Children.Add(ok);
        var reset=new Button{Content=Ui.Pick("恢复默认外观","Reset appearance"),Style=(Style)FindResource("TextAction"),Margin=new Thickness(0,0,9,0)};
        reset.Click+=(_,_)=>
        {
            var defaults=PlayOptions.Defaults;
            bar?.ApplyTone("#FFFFFF",false);Save(defaults);
            if(panel.Parent is ScrollViewer parent)parent.Content=BuildAppearance(defaults,change);
            else if(Window.GetWindow(panel)?.Content is ScrollViewer viewer)viewer.Content=BuildAppearance(defaults,change);
        };
        DockPanel.SetDock(reset,Dock.Right);footer.Children.Add(reset);
        footer.Children.Add(new TextBlock{Text=Ui.Pick("道具插画  OpenMoji · CC BY-SA 4.0","Props by OpenMoji · CC BY-SA 4.0"),Foreground=muted,FontSize=12,VerticalAlignment=VerticalAlignment.Center});
        panel.Children.Add(footer);
        return panel;
    }
}
