param(
    [Parameter(Mandatory)][string]$KeyStore,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$KeyAlias = 'cinelo'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src\MooltyMovie.Mobile\MooltyMovie.Mobile.csproj'
$keyPath = (Resolve-Path $KeyStore).Path

if ($keyPath.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'La clé doit rester hors du dépôt.' }

& "$root\installer\get-posters.ps1" -Check

$server = dotnet msbuild $project -getProperty:MooltyMovieSyncServer -p:TargetFramework=net11.0-android
if ($LASTEXITCODE -ne 0 -or -not "$server".Trim()) { throw "L'adresse du serveur manque dans Local.props : la liaison des appareils serait absente." }

$players = dotnet msbuild $project -getProperty:MooltyMoviePlayersServer -p:TargetFramework=net11.0-android
if ($LASTEXITCODE -ne 0 -or -not "$players".Trim()) { throw "L'adresse du serveur du classement des joueurs manque dans Local.props : ce classement serait absent." }

$version = ([xml](Get-Content "$root\Directory.Build.props" -Raw)).SelectSingleNode('//Version').InnerText
$output = (New-Item -ItemType Directory -Force $OutputDirectory).FullName
$target = Join-Path $output "MooltyMovie-$version-android.aab"
if (Test-Path $target) { throw "Le fichier existe déjà : $target" }

if (-not $env:MOOLTYMOVIE_KEY_PASSWORD) {
    $secret = Read-Host 'Mot de passe de la clé' -AsSecureString
    $env:MOOLTYMOVIE_KEY_PASSWORD = (New-Object Net.NetworkCredential '', $secret).Password
    $clear = $true
}

$work = Join-Path $env:TEMP ('mooltymovie-aab-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
try {
    $keytool = Get-ChildItem "$env:ProgramFiles\Android\openjdk\*\bin\keytool.exe" -ErrorAction SilentlyContinue | Select-Object -Last 1
    if ($keytool) {
        & $keytool.FullName -list -keystore $keyPath -alias $KeyAlias -storepass:env MOOLTYMOVIE_KEY_PASSWORD | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Mot de passe incorrect, ou clé introuvable dans ce fichier. Rien n''a été fabriqué.' }
    }

    dotnet publish $project -f net11.0-android -c Release -p:AndroidPackageFormat=aab -p:AndroidKeyStore=true "-p:AndroidSigningKeyStore=$keyPath" "-p:AndroidSigningKeyAlias=$KeyAlias" -p:AndroidSigningStorePass=env:MOOLTYMOVIE_KEY_PASSWORD -p:AndroidSigningKeyPass=env:MOOLTYMOVIE_KEY_PASSWORD --artifacts-path $work -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'La fabrication a échoué.' }
    $bundle = Get-ChildItem (Join-Path $work 'publish') -Recurse -Filter '*-Signed.aab' | Select-Object -First 1
    if (-not $bundle) { throw 'Aucun fichier signé.' }
    Copy-Item $bundle.FullName $target
}
finally {
    if ($clear) { Remove-Item Env:MOOLTYMOVIE_KEY_PASSWORD }
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
}

Get-Item $target | Select-Object Name, Length
