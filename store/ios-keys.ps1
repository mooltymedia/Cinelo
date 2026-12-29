param(
    [Parameter(Mandatory)][string]$Directory,
    [string]$IssuerId,
    [string]$AppleAppId,
    [string]$Repository = 'mooltymedia/MooltyMovie'
)

$ErrorActionPreference = 'Stop'
$bundleId = 'com.mooltymedia.cinelo'
$root = Split-Path $PSScriptRoot -Parent
$folder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Directory).TrimEnd('\')

if (($folder + '\').StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Les clés doivent rester hors du dépôt.' }

$null = New-Item -ItemType Directory -Force $folder
$keyPath = Join-Path $folder 'cle-privee.pfx'
$passwordPath = Join-Path $folder 'mot-de-passe.txt'
$requestPath = Join-Path $folder 'MooltyMovie.certSigningRequest'
$exportable = [Security.Cryptography.X509Certificates.X509KeyStorageFlags]::Exportable
$pfx = [Security.Cryptography.X509Certificates.X509ContentType]::Pfx

function Get-SingleFile([string]$Filter, [string]$Label) {
    $files = @(Get-ChildItem $folder -File | Where-Object Name -like $Filter)
    if ($files.Count -ne 1) { throw "Il faut un seul fichier $Filter dans $folder ($Label), trouvé : $($files.Count)." }
    $files[0].FullName
}

if (-not (Test-Path $keyPath)) {
    $bytes = New-Object byte[] 24
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $password = [BitConverter]::ToString($bytes).Replace('-', '')
    $rsa = New-Object Security.Cryptography.RSACng 2048
    $request = New-Object Security.Cryptography.X509Certificates.CertificateRequest 'CN=MooltyMovie', $rsa, ([Security.Cryptography.HashAlgorithmName]::SHA256), ([Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $own = $request.CreateSelfSigned([DateTimeOffset]::Now.AddDays(-1), [DateTimeOffset]::Now.AddYears(5))
    $content = [Convert]::ToBase64String($request.CreateSigningRequest(), 'InsertLineBreaks')
    ConvertTo-SecureString $password -AsPlainText -Force | ConvertFrom-SecureString | Set-Content $passwordPath -Encoding ascii
    [IO.File]::WriteAllBytes($keyPath, $own.Export($pfx, $password))
    Set-Content $requestPath "-----BEGIN CERTIFICATE REQUEST-----`r`n$content`r`n-----END CERTIFICATE REQUEST-----" -Encoding ascii
    Write-Host "Demande de certificat créée : $requestPath"
    Write-Host 'Envoie ce fichier à Apple, puis pose dans le même dossier le .cer, le .mobileprovision et le .p8 téléchargés.'
    return
}

if (-not $IssuerId -or -not $AppleAppId) { throw 'Relance avec -IssuerId et -AppleAppId.' }
if ($IssuerId -notmatch '^[0-9a-fA-F-]{36}$') { throw "L'Issuer ID doit ressembler à 12345678-1234-1234-1234-123456789012." }
if ($AppleAppId -notmatch '^\d+$') { throw "L'Apple ID de l'application ne contient que des chiffres." }

$certificatePath = Get-SingleFile '*.cer' 'certificat Apple Distribution'
$profilePath = Get-SingleFile '*.mobileprovision' 'profil App Store Connect'
$apiKeyPath = Get-SingleFile 'AuthKey_*.p8' 'clé App Store Connect'
$apiKeyId = [IO.Path]::GetFileNameWithoutExtension($apiKeyPath).Substring(8)
if ($apiKeyId -notmatch '^[A-Z0-9]+$') { throw "Garde le nom d'origine de la clé, AuthKey_XXXXXXXXXX.p8." }

$password = (New-Object Net.NetworkCredential '', (Get-Content $passwordPath | ConvertTo-SecureString)).Password
$own = New-Object Security.Cryptography.X509Certificates.X509Certificate2 $keyPath, $password, $exportable
$certificate = New-Object Security.Cryptography.X509Certificates.X509Certificate2 $certificatePath

if ($certificate.Subject -notmatch 'Apple Distribution') { throw "Ce certificat n'est pas du type Apple Distribution : $($certificate.Subject)" }
if ($certificate.GetPublicKeyString() -ne $own.GetPublicKeyString()) { throw "Ce certificat ne vient pas de la demande de ce dossier." }

$profileText = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($profilePath))
if ($profileText -notmatch "<string>[A-Z0-9]+\.$([regex]::Escape($bundleId))</string>") { throw "Ce profil n'est pas pour $bundleId." }
if ($profileText -match '<key>ProvisionedDevices</key>|<key>ProvisionsAllDevices</key>') { throw "Ce profil n'est pas du type App Store Connect." }
if ($profileText -notmatch 'com\.apple\.developer\.ubiquity-kvstore-identifier') { throw "iCloud n'est pas activé pour $bundleId : l'activer, puis refaire le profil." }

$signing = [Security.Cryptography.X509Certificates.RSACertificateExtensions]::CopyWithPrivateKey($certificate, [Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($own))
$secrets = @(
    "IOS_CERTIFICATE=$([Convert]::ToBase64String($signing.Export($pfx, $password)))"
    "IOS_CERTIFICATE_PASSWORD=$password"
    "IOS_PROFILE=$([Convert]::ToBase64String([IO.File]::ReadAllBytes($profilePath)))"
    "APPLE_KEY=$([Convert]::ToBase64String([IO.File]::ReadAllBytes($apiKeyPath)))"
    "APPLE_KEY_ID=$apiKeyId"
    "APPLE_ISSUER_ID=$IssuerId"
)

$secretsPath = Join-Path $folder ([guid]::NewGuid().ToString('N') + '.env')
try {
    [IO.File]::WriteAllLines($secretsPath, $secrets)
    gh api --silent -X PUT "repos/$Repository/environments/testflight"
    if ($LASTEXITCODE -ne 0) { throw "L'environnement testflight n'a pas pu être créé sur GitHub." }
    gh secret set --repo $Repository --env testflight -f $secretsPath
    if ($LASTEXITCODE -ne 0) { throw "Les clés n'ont pas pu être envoyées à GitHub." }
    gh variable set APPLE_APP_ID --repo $Repository --env testflight --body $AppleAppId
    if ($LASTEXITCODE -ne 0) { throw "L'identifiant de l'application n'a pas pu être envoyé à GitHub." }
}
finally {
    if (Test-Path $secretsPath) { Remove-Item $secretsPath -Force }
}

Write-Host "Clés envoyées à GitHub. Le certificat expire le $($certificate.NotAfter.ToString('dd/MM/yyyy'))."
