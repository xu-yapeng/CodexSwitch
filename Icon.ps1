$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
function New-SwitchGradient($a,$b,$angle) {
    [Windows.Media.LinearGradientBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($a),[Windows.Media.ColorConverter]::ConvertFromString($b),[double]$angle)
}
function New-SwitchIconFrame([int]$size) {
    $visual=[Windows.Media.DrawingVisual]::new()
    $ctx=$visual.RenderOpen()
    $ctx.PushTransform([Windows.Media.ScaleTransform]::new($size/256.0,$size/256.0))
    $tile=[Windows.Media.Geometry]::Parse('M128 6 C225 6 250 23 250 128 C250 229 232 250 128 250 C24 250 6 229 6 128 C6 23 31 6 128 6 Z')
    $rim=New-SwitchGradient '#FFFFFFFF' '#7493A8' 56
    $glass=New-SwitchGradient '#D1E9F3FA' '#B524394C' 62
    $glass.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.ColorConverter]::ConvertFromString('#C26C8194'),.37))
    $glass.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.ColorConverter]::ConvertFromString('#DB162435'),.73))
    $ctx.DrawGeometry($glass,[Windows.Media.Pen]::new((New-SwitchGradient '#526478' '#131B29' 74),3),$tile)
    $ctx.PushClip($tile)
    $ctx.DrawGeometry($null,[Windows.Media.Pen]::new($rim,7),$tile)
    $ctx.DrawGeometry((New-SwitchGradient '#03FFFFFF' '#91C8E3F7' 90),$null,[Windows.Media.Geometry]::Parse('M0 219 Q112 245 256 103 L256 256 L0 256 Z'))
    $ctx.DrawGeometry((New-SwitchGradient '#ABFFFFFF' '#00FFFFFF' 85),$null,[Windows.Media.Geometry]::Parse('M0 0 L256 0 Q180 6 0 170 Z'))
    $ctx.Pop()
    $width=if($size -le 24){10}else{4}
    foreach($n in 0,1){
        $x=91-42*$n
        $y=45+45*$n
        $box=[Windows.Rect]::new($x,$y,116,119)
        $ctx.DrawRoundedRectangle((New-SwitchGradient '#38051123' '#73051123' 70),$null,[Windows.Rect]::new($x-2,$y+6,118,120),32,32)
        $body=if($n){New-SwitchGradient '#FCFFFFFF' '#ADAFD0E4' 60}else{New-SwitchGradient '#8E36495B' '#7DF2FBFF' 68}
        $ctx.DrawRoundedRectangle($body,[Windows.Media.Pen]::new((New-SwitchGradient '#FFFFFF' '#DAF4FF' 55),$width),$box,31,31)
        if($n -eq 1){
            $ctx.DrawGeometry((New-SwitchGradient '#B4FFFFFF' '#23FFFFFF' 100),$null,[Windows.Media.Geometry]::Parse('M54 159 L54 120 Q54 95 80 95 L134 95 Q158 95 160 113 Q115 112 54 159 Z'))
            $ctx.DrawGeometry($null,[Windows.Media.Pen]::new((New-SwitchGradient '#45738EA3' '#B1FFFFFF' 70),3),[Windows.Media.Geometry]::Parse('M92 94 L92 131 Q92 164 124 164 L161 164'))
        }
    }
    $ctx.Pop()
    $ctx.Close()
    $image=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $image.Render($visual)
    $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $memory=[IO.MemoryStream]::new()
    $png.Save($memory)
    $data=$memory.ToArray()
    $memory.Dispose()
    return ,$data
}
$sizes=16,20,24,32,40,48,64,96,128,256
$frames=@{}
foreach($size in $sizes){$frames[$size]=New-SwitchIconFrame $size}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'switch.ico')))
try {
    $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    foreach($size in $sizes){
        $writer.Write([byte]($size%256));$writer.Write([byte]($size%256));$writer.Write([uint16]0)
        $writer.Write([uint16]1);$writer.Write([uint16]32)
        $writer.Write([int]$frames[$size].Length);$writer.Write([int]$offset)
        $offset+=$frames[$size].Length
    }
    foreach($size in $sizes){$writer.Write([byte[]]$frames[$size])}
} finally {$writer.Dispose()}
if(Test-Path "$PSScriptRoot/obj"){[IO.File]::WriteAllBytes("$PSScriptRoot/obj/icon.png",$frames[256])}
