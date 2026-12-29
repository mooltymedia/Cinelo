param(
    [Parameter(Mandatory)] [string]$OutputDirectory,
    [Parameter(Mandatory)] [string]$InnoSetupCompiler
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path $PSScriptRoot -Parent
$version = ([xml](Get-Content "$repository\Directory.Build.props" -Raw)).SelectSingleNode('//Version').InnerText
$work = Join-Path ([IO.Path]::GetTempPath()) "mooltymovie-release-$([guid]::NewGuid().ToString('N'))"
$setup = Join-Path $OutputDirectory "MooltyMovie-$version-setup.exe"
$complete = Join-Path $OutputDirectory "MooltyMovie-$version-portable.zip"
$light = Join-Path $OutputDirectory "MooltyMovie-$version-portable-no-dotnet.zip"

foreach ($file in $setup, $complete, $light) {
    if (Test-Path $file) { throw "Le fichier existe déjà : $file" }
}

function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program a échoué (code $LASTEXITCODE)." }
}

& "$PSScriptRoot\get-posters.ps1" -Check

New-Item -ItemType Directory -Force $OutputDirectory, "$work\light", "$work\complete" | Out-Null

try {
    Invoke-Checked 'dotnet' @('publish', "$repository\src\MooltyMovie", '-p:PublishProfile=Portable', "-p:MooltyMoviePublishDir=$work/light/", '--artifacts-path', "$work\artifacts-light", '-nologo', '-v', 'q')
    Invoke-Checked 'dotnet' @('publish', "$repository\src\MooltyMovie", '-p:PublishProfile=Complete', "-p:MooltyMovieCompletePublishDir=$work/complete/", '--artifacts-path', "$work\artifacts-complete", '-nologo', '-v', 'q')

    Compress-Archive -Path "$work\light\*" -DestinationPath $light
    Compress-Archive -Path "$work\complete\*" -DestinationPath $complete
    Invoke-Checked $InnoSetupCompiler @('/Qp', "/DAppVersion=$version", "/DSourceDir=$work\complete", "/O$OutputDirectory", "$PSScriptRoot\MooltyMovie.iss")
}
finally {
    Remove-Item $work -Recurse -Force
}

Get-Item $setup, $complete, $light | ForEach-Object {
    [pscustomobject]@{ Name = $_.Name; Megabytes = [math]::Round($_.Length / 1MB, 1); Sha256 = (Get-FileHash $_.FullName).Hash.ToLowerInvariant() }
} | Format-Table -AutoSize -Wrap
