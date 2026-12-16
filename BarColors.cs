using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
namespace CodexSwitch;

partial class Bar
{
    string tone="#FFFFFF";
    string contrastBase="#FFFFFF";
    bool dark;
    static (string Name,string Color)[] tones=>[
        (Ui.Pick("瓷白","White"),"#FFFFFF"),(Ui.Pick("银灰","Silver"),"#E9ECF1"),(Ui.Pick("薄荷","Mint"),"#DDF3E8"),(Ui.Pick("雾蓝","Mist"),"#DCEBFF"),
        (Ui.Pick("淡紫","Lilac"),"#EFE6FF"),(Ui.Pick("杏色","Peach"),"#FFEDDA"),(Ui.Pick("深海","Ocean"),"#1F3549"),(Ui.Pick("石墨","Graphite"),"#27282B")
    ];
    internal static bool ValidColor(string input)=>Regex.IsMatch(input,@"\A#[0-9a-fA-F]{6}\z");
    internal static double Light(Color c)
    {
        static double Linear(double n)=>n<=.04045?n/12.92:Math.Pow((n+.055)/1.055,2.4);
        return .2126*Linear(c.R/255d)+.7152*Linear(c.G/255d)+.0722*Linear(c.B/255d);
    }
    string Primary=>dark?"#FFFFFF":"#10253D";
    string Subtle=>dark?"#F2F7FF":"#243D56";
    string Track=>dark?"#66FFFFFF":"#38113045";
    string OnSurface(string hex)
    {
        var a=Light(Ink(contrastBase).Color);
        var b=Light(Ink(hex).Color);
        return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05)>=4.5?hex:(a<.179?"#FFFFFF":"#000000");
    }
    void Swatches(StackPanel row)
    {
        row.Children.Clear();
        foreach(var (title,hex) in tones)
        {
            var chosen=hex==tone;
            var chip=new Border{Width=22,Height=22,Background=Ink(hex),CornerRadius=new CornerRadius(11),BorderThickness=new Thickness(1),BorderBrush=Ink("#24000000")};
            if(chosen)chip.Child=new TextBlock{Text="\uE73E",FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=Ink(Light(Ink(hex).Color)<.179?"#FFFFFF":"#202020")};
            var button=new Button{Style=(Style)FindResource("TextAction"),Padding=new Thickness(3),Content=chip,ToolTip=title+"  "+hex};
            AutomationProperties.SetName(button,Ui.Pick("背景色 ","Background ")+title);
            button.Click+=(_,_)=>ApplyTone(hex);
            row.Children.Add(button);
        }
    }
    internal void ApplyTone(string hex,bool save=true)
    {
        if(!ValidColor(hex))return;
        tone=hex.ToUpperInvariant();
        owner.Hex.Text=tone;
        Surface.Background=Ink(tone);
        Playfield.SetTint(Ink(tone));
        ApplyInk();
        Swatches(owner.ColorsRow);
        if(save)Remember();
    }
    void ApplyInk()
    {
        GlassSurface.Theme(options.Glass??new());
        contrastBase=options.Cartoon&&Playfield.Model.Weather.Style is not (Backdrop.Solid or Backdrop.Glass or Backdrop.Clear)?(Playfield.NightInk?"#24335A":"#EEF6FF"):tone;
        dark=Light(Ink(contrastBase).Color)<.179;
        Surface.BorderBrush=Ink(dark?"#4DFFFFFF":"#23000000");
        RenderMeter();
    }
}

public partial class MainWindow
{
    void ColorKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){e.Handled=true;ColorClick(sender,e);}
    }
    void ColorClick(object sender,RoutedEventArgs e)
    {
        var color="#"+Hex.Text.Trim().TrimStart('#');
        if(!Bar.ValidColor(color)){Status.Text=Ui.Pick("请输入 6 位十六进制颜色，如 #E9F5ED。","Enter six hex digits, such as #E9F5ED.");Hex.Focus();Hex.SelectAll();return;}
        Status.Text=Ui.Pick("已保存悬浮栏背景色。","Background saved.");
        bar?.ApplyTone(color);
    }
}
