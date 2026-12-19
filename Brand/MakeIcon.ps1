$ErrorActionPreference='Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework
[xml]$source=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Veyra-mark.svg') -Raw
$frames=@()
$converter=[Windows.Media.BrushConverter]::new()
foreach($side in @(16,20,24,32,40,48,64,96,128,256)){
    $visual=[Windows.Media.DrawingVisual]::new()
    $dc=$visual.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new(($side/80.0),($side/80.0)))
    $dc.DrawRoundedRectangle($converter.ConvertFromString('#0D0D0F'),$null,[Windows.Rect]::new(0,0,80,80),18,18)
    $dc.PushTransform([Windows.Media.TranslateTransform]::new(8,11))
    foreach($part in $source.svg.path){
        $fill=$part.fill
        if($side -le 24 -and $fill -eq '#356DFF'){$fill='#588BFF'}
        $dc.DrawGeometry($converter.ConvertFromString($fill),$null,[Windows.Media.Geometry]::Parse($part.d))
    }
    $dc.Pop(); $dc.Pop(); $dc.Close()
    $canvas=[Windows.Media.Imaging.RenderTargetBitmap]::new($side,$side,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $canvas.Render($visual)
    $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($canvas))
    $buffer=[IO.MemoryStream]::new()
    $png.Save($buffer)
    $frames+=@{side=$side;bytes=$buffer.ToArray()}
    if($side -eq 256){[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'Veyra.png'),$buffer.ToArray())}
    $buffer.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'Veyra.ico')))
try{
    $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$frames.Count)
    $offset=6+16*$frames.Count
    foreach($entry in $frames){
        $n=[byte]($entry.side % 256)
        $writer.Write($n);$writer.Write($n);$writer.Write([uint16]0)
        $writer.Write([uint16]1);$writer.Write([uint16]32)
        $writer.Write([uint32]$entry.bytes.Length);$writer.Write([uint32]$offset)
        $offset+=$entry.bytes.Length
    }
    foreach($entry in $frames){$writer.Write([byte[]]$entry.bytes)}
}finally{$writer.Dispose()}
