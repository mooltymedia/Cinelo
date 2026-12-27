param(
    [Parameter(Mandatory)][string]$SourceDirectory,
    [string]$OutputDirectory,
    [string]$Edge = (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

if (-not $OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot 'images' }

$source = (Resolve-Path $SourceDirectory).Path
$resources = Join-Path (Split-Path $PSScriptRoot) 'src\Cinelo.Mobile\Resources'
$posters = Join-Path (Split-Path $PSScriptRoot) 'src\Cinelo\Assets\Posters'
$work = Join-Path ([IO.Path]::GetTempPath()) ('cinelo-store-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work, $OutputDirectory | Out-Null

$titles = [ordered]@{
    duel     = @{ fr = 'Deux films.|Un seul choix.'; en = 'Two films.|One choice.' }
    ranking  = @{ fr = 'Ton vrai classement,|duel après duel'; en = 'Your true ranking,|duel after duel' }
    movie    = @{ fr = 'Chaque film|a son palmarès'; en = 'Every film|has its record' }
    child    = @{ fr = 'Des duels|pour les enfants'; en = 'Duels made|for kids' }
    profiles = @{ fr = 'Un profil|par personne'; en = 'One profile|per person' }
}
$sizes = @{ iphone = @(1206, 2622); android = @(1080, 1920) }

function Get-FileUrl([string]$path) { ([Uri]$path).AbsoluteUri }

function New-StoreImage([string]$name, [int]$width, [int]$height, [string]$style, [string]$body) {
    $page = Join-Path $work "$name.html"
    $raw = Join-Path $work "$name.png"
    $font = Get-FileUrl (Join-Path $resources 'Fonts\OpenSans-Semibold.ttf')
    $html = "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@font-face{font-family:Cinelo;src:url('$font')}*{margin:0;box-sizing:border-box}html,body{width:${width}px;height:${height}px;overflow:hidden}body{font-family:Cinelo;color:#fff;position:relative;background:#0F0F12;text-align:center}b{color:#E5A00D}$style</style></head><body>$body</body></html>"
    [IO.File]::WriteAllText($page, $html, (New-Object Text.UTF8Encoding $false))
    $arguments = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', '--allow-file-access-from-files', "--user-data-dir=`"$work\edge`"", "--window-size=$width,$($height + 200)", '--virtual-time-budget=3000', "--screenshot=`"$raw`"", (Get-FileUrl $page))
    Start-Process $Edge -ArgumentList $arguments -Wait -WindowStyle Hidden
    if (-not (Test-Path $raw)) { throw "Image non créée : $name" }
    $image = [Drawing.Image]::FromFile($raw)
    $bitmap = New-Object Drawing.Bitmap $width, $height, $(if ($name -eq 'google-icon') { [Drawing.Imaging.PixelFormat]::Format32bppArgb } else { [Drawing.Imaging.PixelFormat]::Format24bppRgb })
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.DrawImage($image, (New-Object Drawing.Rectangle 0, 0, $width, $height), 0, 0, $width, $height, [Drawing.GraphicsUnit]::Pixel)
    $graphics.Dispose(); $image.Dispose()
    $bitmap.Save((Join-Path $OutputDirectory "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    "$name ${width}x$height"
}

$position = 0
foreach ($scene in $titles.Keys) {
    $position++
    foreach ($phone in $sizes.Keys) {
        foreach ($language in 'fr', 'en') {
            $capture = Join-Path $source "$phone-$language-$scene.png"
            if (-not (Test-Path $capture)) { Write-Warning "Capture absente : $phone-$language-$scene"; continue }
            $width, $height = $sizes[$phone]
            $lines = $titles[$scene][$language].Split('|')
            $style = "body{background:radial-gradient(ellipse at 50% 0%,#4a3508 0%,#0F0F12 55%)}h1{font-size:$([int]($width * 0.078))px;line-height:1.18;padding-top:$([int]($height * 0.045))px}img{width:$([int]($width * 0.8))px;margin-top:$([int]($height * 0.035))px;border-radius:$([int]($width * 0.075))px;border:$([int]($width * 0.008))px solid #34343d;box-shadow:0 30px 90px #000}"
            New-StoreImage "$phone-$language-$position-$scene" $width $height $style "<h1>$($lines[0])<br><b>$($lines[1])</b></h1><img src='$(Get-FileUrl $capture)'>"
        }
    }
}

$icon = Join-Path $resources 'AppIcon'
New-StoreImage 'google-icon' 512 512 'img{position:absolute;left:0;top:0;width:512px;height:512px}img+img{transform:scale(1.5)}' "<img src='$(Get-FileUrl (Join-Path $icon 'appicon.svg'))'><img src='$(Get-FileUrl (Join-Path $icon 'appiconfg.svg'))'>"

New-StoreImage 'windows-icon' 300 300 'img{position:absolute;left:0;top:0;width:300px;height:300px}img+img{transform:scale(1.5)}' "<img src='$(Get-FileUrl (Join-Path $icon 'appicon.svg'))'><img src='$(Get-FileUrl (Join-Path $icon 'appiconfg.svg'))'>"

$documentation = Join-Path (Split-Path $PSScriptRoot) 'docs\images'
$windows = [ordered]@{ duel = @{ fr = 'duel.png'; en = 'en\duel.png' }; ranking = @{ fr = 'classement.png'; en = 'en\ranking.png' } }
$position = 0
foreach ($scene in $windows.Keys) {
    $position++
    foreach ($language in 'fr', 'en') {
        $lines = $titles[$scene][$language].Split('|')
        $style = 'body{background:radial-gradient(ellipse at 50% 0%,#4a3508 0%,#0F0F12 60%)}h1{font-size:62px;line-height:1.1;padding-top:44px}img{height:850px;margin-top:36px;border-radius:18px;border:3px solid #34343d;box-shadow:0 20px 70px #000}'
        New-StoreImage "windows-$language-$position-$scene" 1920 1080 $style "<h1>$($lines[0]) <b>$($lines[1])</b></h1><img src='$(Get-FileUrl (Join-Path $documentation $windows[$scene][$language]))'>"
    }
}

$taglines = @{ fr = 'Deux films. Un seul choix.'; en = 'Two films. One choice.' }
foreach ($language in 'fr', 'en') {
    $style = 'body{background:radial-gradient(ellipse at 50% 50%,#4a3508 0%,#0F0F12 65%)}img{position:absolute;top:70px;height:360px;border-radius:18px;box-shadow:0 15px 45px #000}h1{font-size:104px;line-height:1;padding-top:165px}p{font-size:28px;margin-top:26px;color:#d5d5dc}'
    $left = Get-FileUrl (Join-Path $posters 'Q44578.jpg')
    $right = Get-FileUrl (Join-Path $posters 'Q128518.jpg')
    New-StoreImage "google-banner-$language" 1024 500 $style "<img style='left:46px;transform:rotate(-5deg)' src='$left'><img style='right:46px;transform:rotate(5deg)' src='$right'><h1>Cin<b>elo</b></h1><p>$($taglines[$language])</p>"
}
