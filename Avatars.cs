using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static CodexSwitch.Platform;

namespace CodexSwitch;
static class Avatars
{
    static readonly Dictionary<string,(string Name,ImageSource Image)> cache=new();
    static readonly string[] colors=["#116C83","#6051AC","#B44364","#286B51","#A24D2B","#325BAC","#326E75","#9B426F"];
    static string FileFor(string folder,string key){
        Expect(Regex.IsMatch(key,@"\A[A-F0-9]{64}\z"),Ui.Pick("账号标识无效。","Invalid account ID."));
        return Path.Combine(folder,key+".portrait");
    }
    internal static ImageSource Get(string key,string name)
    {
        if(cache.TryGetValue(key,out var item)&&item.Name==name)return item.Image;
        ImageSource result=ReadPhoto(Vault,key)??Badge(key,name);
        cache[key]=(name,result);return result;
    }
    internal static ImageSource Badge(string key,string name)
    {
        var data=SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var baseColor=(Color)ColorConverter.ConvertFromString(colors[data[0]%colors.Length]);
        var light=Color.FromRgb((byte)(baseColor.R+32),(byte)(baseColor.G+40),(byte)(baseColor.B+46));
        var bg=new LinearGradientBrush(light,baseColor,62);
        var label=StringInfo.GetNextTextElement(string.IsNullOrWhiteSpace(name)?"?":name.Trim()).ToUpperInvariant();
        var glyph=new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Display, Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),
            46,Brushes.White,1);
        var drawing=new DrawingGroup();
        using(var d=drawing.Open()){
            d.DrawEllipse(bg,null,new Point(48,48),48,48);
            d.DrawText(glyph,new Point(48-glyph.Width/2,48-glyph.Height/2));
        }
        var image=new DrawingImage(drawing);image.Freeze();return image;
    }
    internal static BitmapSource? ReadPhoto(string directory,string key)
    {
        try{
            var path=FileFor(directory,key);
            if(!File.Exists(path)||new FileInfo(path).Length>512000)return null;
            SecureFiles.RejectLinks(path);
            var png=ProtectedData.Unprotect(File.ReadAllBytes(path),Encoding.UTF8.GetBytes(key),DataProtectionScope.CurrentUser);
            using var stream=new MemoryStream(png);
            var image=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            image.Freeze();return image;
        }catch{return null;}
    }
    internal static void Reset(string directory,string key)
    {
        var path=FileFor(directory,key);
        if(File.Exists(path)){SecureFiles.RejectLinks(path);File.Delete(path);}
        cache.Remove(key);
    }
    internal static void Save(string directory,string key,string source)
    {
        var path=FileFor(directory,key);
        Expect(new FileInfo(source).Length is >0 and <=16777216,Ui.Pick("请选择不超过 16 MB 的头像。","Choose a photo under 16 MB."));
        using var stream=File.OpenRead(source);
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        Expect(decoder is PngBitmapDecoder or JpegBitmapDecoder,Ui.Pick("仅支持 PNG 或 JPEG。","Choose a PNG or JPEG file."));
        var frame=decoder.Frames[0];
        Expect((long)frame.PixelWidth*frame.PixelHeight<=40000000,Ui.Pick("图片分辨率过高。","Image resolution is too high."));
        var visual=new DrawingVisual();
        using(var d=visual.RenderOpen()){
            var brush=new ImageBrush(frame){Stretch=Stretch.UniformToFill};
            d.DrawEllipse(brush,null,new Point(96,96),96,96);
        }
        var bitmap=new RenderTargetBitmap(192,192,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var bytes=new MemoryStream();encoder.Save(bytes);
        PrivateDirectory(directory);
        Atomic(path,ProtectedData.Protect(bytes.ToArray(),Encoding.UTF8.GetBytes(key),DataProtectionScope.CurrentUser));
        cache.Remove(key);
    }
}
public partial class MainWindow
{
    void AvatarMenu(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(Working || sender is not Button button)return;
        var key=button==CurrentAvatar?currentKey:(button.DataContext as Profile)?.Key;
        if(key==null)return;
        e.Handled=true;
        var menu=new ContextMenu{PlacementTarget=button};
        var reset=new MenuItem{Header=Ui.Pick("恢复姓名头像","Use initials")};
        reset.Click+=(_,_)=>{
            try{
                Avatars.Reset(Vault,key);
                RefreshView(Ui.Pick("已恢复姓名头像。","Initials restored."));bar?.RefreshPortraits();
            }catch{Status.Text=Ui.Pick("无法恢复姓名头像。","Could not restore initials.");}
        };
        menu.Items.Add(reset);menu.IsOpen=true;
    }
    void AvatarClick(object sender,RoutedEventArgs e)
    {
        if(Working)return;
        var key=sender==CurrentAvatar?currentKey:((sender as Button)?.DataContext as Profile)?.Key;
        if(key==null)return;
        var dialog=new Microsoft.Win32.OpenFileDialog{Title=Ui.Pick("选择本机头像","Choose a local photo"),Filter=Ui.Pick("头像图片|*.png;*.jpg;*.jpeg","Images|*.png;*.jpg;*.jpeg")};
        if(dialog.ShowDialog(this)!=true)return;
        try{
            Avatars.Save(Vault,key,dialog.FileName);
            RefreshView(Ui.Pick("已更新本机头像。","Photo updated on this PC."));
            bar?.RefreshPortraits();
        }catch{Status.Text=Ui.Pick("头像未更新，请使用不超过 16 MB 的 PNG 或 JPEG 图片。","Choose a PNG or JPEG up to 16 MB.");}
    }
}
partial class Bar
{
    internal void RefreshPortraits()=>DrawChoices();
}
