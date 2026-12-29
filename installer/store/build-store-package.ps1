param(
    [Parameter(Mandatory)] [string]$OutputDirectory,
    [string]$IdentityName = '36373MooltyMedia.Cinelo',
    [string]$Publisher = 'CN=86048441-BD21-42C5-99F7-26C6E8F9BC68',
    [string]$PublisherDisplayName = 'MooltyMedia',
    [string]$Version,
    [string]$ProgramDirectory
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $Version) {
    $Version = ([xml](Get-Content "$repository\Directory.Build.props" -Raw)).SelectSingleNode('//Version').InnerText
}

$package = Join-Path $OutputDirectory "MooltyMovie-$Version-store.msix"
if (Test-Path $package) { throw "Le fichier existe déjà : $package" }

function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    $output = & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program a échoué (code $LASTEXITCODE).`n$($output -join "`n")" }
}

function Find-SdkTool([string]$Name) {
    $paths = @("$env:USERPROFILE\.nuget\packages\microsoft.windows.sdk.buildtools\*\bin\*\x64\$Name", "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\$Name")
    $tool = Get-ChildItem $paths -ErrorAction SilentlyContinue | Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
    if (-not $tool) { throw "$Name est introuvable : installe le SDK Windows." }
    $tool.FullName
}

function New-Logo([Drawing.Image]$Source, [string]$Name, [int]$Size, [double]$Part) {
    $bitmap = New-Object Drawing.Bitmap $Size, $Size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.InterpolationMode = 'HighQualityBicubic'
    $graphics.PixelOffsetMode = 'HighQuality'
    $side = [int]($Size * $Part)
    $margin = [int](($Size - $side) / 2)
    $graphics.DrawImage($Source, $margin, $margin, $side, $side)
    $graphics.Dispose()
    $bitmap.Save("$layout\Assets\$Name.png", [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
}

if (-not $ProgramDirectory) { & "$repository\installer\get-posters.ps1" -Check }

$makeappx = Find-SdkTool 'makeappx.exe'
$makepri = Find-SdkTool 'makepri.exe'
$work = Join-Path ([IO.Path]::GetTempPath()) "mooltymovie-store-$([guid]::NewGuid().ToString('N'))"
$layout = "$work\layout"
New-Item -ItemType Directory -Force $OutputDirectory, "$layout\Assets", "$work\program" | Out-Null

try {
    $manifest = New-Object Xml.XmlDocument
    $manifest.Load("$PSScriptRoot\AppxManifest.xml")
    $manifest.Package.Identity.Name = $IdentityName
    $manifest.Package.Identity.Publisher = $Publisher
    $manifest.Package.Identity.Version = "$Version.0"
    $manifest.Package.Properties.PublisherDisplayName = $PublisherDisplayName
    $manifest.Save("$layout\AppxManifest.xml")

    Add-Type -AssemblyName System.Drawing
    $icon = New-Object Drawing.Icon "$repository\src\MooltyMovie\Assets\mooltymovie.ico", 256, 256
    $logo = $icon.ToBitmap()
    try {
        foreach ($scale in 100, 125, 150, 200, 400) {
            New-Logo $logo "StoreLogo.scale-$scale" ([int](50 * $scale / 100)) 1
            New-Logo $logo "Square44x44Logo.scale-$scale" ([int](44 * $scale / 100)) 1
            New-Logo $logo "Square150x150Logo.scale-$scale" ([int](150 * $scale / 100)) 0.66
        }

        foreach ($size in 16, 24, 32, 48, 256) {
            foreach ($form in '', '_altform-unplated', '_altform-lightunplated') {
                New-Logo $logo "Square44x44Logo.targetsize-$size$form" $size 1
            }
        }
    }
    finally {
        $logo.Dispose()
        $icon.Dispose()
    }

    Invoke-Checked $makepri @('createconfig', '/cf', "$work\priconfig.xml", '/dq', 'en-US', '/pv', '10.0.0', '/o')
    $configuration = New-Object Xml.XmlDocument
    $configuration.Load("$work\priconfig.xml")
    $packaging = $configuration.resources.packaging
    if ($packaging) { $configuration.resources.RemoveChild($packaging) | Out-Null }
    $configuration.Save("$work\priconfig.xml")
    Invoke-Checked $makepri @('new', '/pr', $layout, '/cf', "$work\priconfig.xml", '/mn', "$layout\AppxManifest.xml", '/of', "$layout\resources.pri", '/o')

    if (-not $ProgramDirectory) {
        $ProgramDirectory = "$work\program"
        Invoke-Checked 'dotnet' @('publish', "$repository\src\MooltyMovie", '-p:PublishProfile=Complete', "-p:MooltyMovieCompletePublishDir=$ProgramDirectory/", '--artifacts-path', "$work\artifacts", '-nologo', '-v', 'q')
    }

    Copy-Item "$ProgramDirectory\*" $layout -Recurse
    foreach ($name in 'config.json', 'mooltymovie.db') {
        if (Test-Path "$layout\$name") { throw "$name ne doit pas être dans le paquet." }
    }

    Invoke-Checked $makeappx @('pack', '/d', $layout, '/p', $package, '/o')
}
finally {
    Remove-Item $work -Recurse -Force
}

Get-Item $package | ForEach-Object {
    [pscustomobject]@{ Name = $_.Name; Megabytes = [math]::Round($_.Length / 1MB, 1); Sha256 = (Get-FileHash $_.FullName).Hash.ToLowerInvariant() }
} | Format-Table -AutoSize -Wrap
