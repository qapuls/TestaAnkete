$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$assetDirectory=Join-Path $PSScriptRoot 'assets'
New-Item -ItemType Directory -Force -Path $assetDirectory | Out-Null
function Brush([string]$hex) { [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($hex)) }
function Draw-Text($graphics,[string]$text,[float]$size,[float]$x,[float]$y,[string]$color,[bool]$bold=$false) {
    $style=if($bold){[Drawing.FontStyle]::Bold}else{[Drawing.FontStyle]::Regular}
    $font=[Drawing.Font]::new('Segoe UI',$size,$style,[Drawing.GraphicsUnit]::Pixel)
    $brush=Brush $color
    $graphics.DrawString($text,$font,$brush,$x,$y)
    $font.Dispose();$brush.Dispose()
}
function Draw-Mark($graphics,[float]$x,[float]$y,[float]$size) {
    $state=$graphics.Save();$graphics.TranslateTransform($x,$y);$graphics.ScaleTransform(($size/456),($size/456))
    $purple=Brush '#635BFF';$white=Brush '#FFFFFF';$gold=Brush '#FFCA80'
    $graphics.FillRectangle($purple,0,0,456,456)
    $graphics.FillPolygon($white,[Drawing.PointF[]]@([Drawing.PointF]::new(116,116),[Drawing.PointF]::new(178,116),[Drawing.PointF]::new(340,340),[Drawing.PointF]::new(278,340)))
    $graphics.FillPolygon($gold,[Drawing.PointF[]]@([Drawing.PointF]::new(278,116),[Drawing.PointF]::new(340,116),[Drawing.PointF]::new(178,340),[Drawing.PointF]::new(116,340)))
    $graphics.FillPolygon($white,[Drawing.PointF[]]@([Drawing.PointF]::new(200,232),[Drawing.PointF]::new(231,189),[Drawing.PointF]::new(262,232),[Drawing.PointF]::new(231,275)))
    $purple.Dispose();$white.Dispose();$gold.Dispose();$graphics.Restore($state)
}
$copy=@{
    en=@('ASSESSMENT STUDIO','Assess.','Understand.','Move forward.','A focused space for learning.','DEMO EDITION','Your work stays here.','No server required.','VERSION')
    lv=@('TESTĒŠANAS VIDE','Pārbaudi.','Izproti.','Attīsties.','Pārdomāta vide mācībām.','DEMO VERSIJA','Darbs paliek šeit.','Serveris nav nepieciešams.','VERSIJA')
    ru=@('СИСТЕМА ТЕСТИРОВАНИЯ','Проверяй.','Понимай.','Развивайся.','Пространство для знаний.','ДЕМО-ВЕРСИЯ','Данные остаются здесь.','Сервер не требуется.','ВЕРСИЯ')
}
foreach($language in @('en','lv','ru')) {
    $text=$copy[$language];$bitmap=[Drawing.Bitmap]::new(328,628);$g=[Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias;$g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([Drawing.ColorTranslator]::FromHtml('#252044'))
    Draw-Mark $g 32 40 48
    Draw-Text $g 'Examiq' 29 94 46 '#FFFFFF' $true
    Draw-Text $g $text[0] 12 32 114 '#C2BCDF'
    Draw-Text $g $text[1] 30 28 185 '#FFFFFF' $true
    Draw-Text $g $text[2] 30 28 230 '#FFFFFF' $true
    Draw-Text $g $text[3] 30 28 275 '#FFCA80' $true
    Draw-Text $g $text[4] 15 32 342 '#D5D1EE'
    $accent=Brush '#635BFF';$g.FillRectangle($accent,32,465,4,76);$accent.Dispose()
    Draw-Text $g $text[5] 14 48 465 '#FFCA80' $true
    Draw-Text $g $text[6] 14 48 493 '#FFFFFF'
    Draw-Text $g $text[7] 14 48 516 '#D5D1EE'
    Draw-Text $g ('WINDOWS x64  /  '+$text[8]+' 3.2') 11 32 582 '#C2BCDF'
    $suffix=if($language -eq 'en'){''}else{'-'+$language}
    $bitmap.Save((Join-Path $assetDirectory ('wizard-panel'+$suffix+'.bmp')),[Drawing.Imaging.ImageFormat]::Bmp)
    if($language -eq 'en'){$bitmap.Save((Join-Path $assetDirectory 'wizard-preview.png'),[Drawing.Imaging.ImageFormat]::Png)}
    $g.Dispose();$bitmap.Dispose()
}
$bitmap=[Drawing.Bitmap]::new(110,110);$g=[Drawing.Graphics]::FromImage($bitmap);$g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
Draw-Mark $g 0 0 110
$bitmap.Save((Join-Path $assetDirectory 'wizard-mark.bmp'),[Drawing.Imaging.ImageFormat]::Bmp)
$g.Dispose();$bitmap.Dispose()
