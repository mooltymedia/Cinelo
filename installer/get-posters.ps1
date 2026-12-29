param(
    [string]$ConfigFile,
    [switch]$Check,
    [string]$ApiAddress = 'https://api.themoviedb.org/3/',
    [string]$ImageAddress = 'https://image.tmdb.org/t/p/w500'
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path $PSScriptRoot -Parent
$catalogFile = Join-Path $repository 'src/MooltyMovie.Core/Catalog/catalog.json'
$posters = Join-Path $repository 'src/MooltyMovie/Assets/TmdbPosters'
$complete = Join-Path $posters 'complete.txt'
$limit = (Get-Date).AddDays(-150)

$movies = @([IO.File]::ReadAllText($catalogFile) | ConvertFrom-Json | ForEach-Object { $_ })
$englishOnly = @(([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'english-posters.json')) | ConvertFrom-Json).PSObject.Properties.Name)
$numbers = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'posters.json')) | ConvertFrom-Json
$unknown = @($movies | Where-Object { -not $numbers.($_.id) })
if ($unknown.Count -gt 0) { throw "Numéro TMDB absent de installer\posters.json : $($unknown.titles.fr -join ', ')" }

function Test-Recent([string]$Path) {
    (Test-Path $Path) -and (Get-Item $Path).LastWriteTime -gt $limit
}

$targets = @(foreach ($movie in $movies) {
    $language = if ($movie.region -eq 'FR') { 'fr-FR' } else { 'en-US' }
    [pscustomobject]@{ Movie = $movie; Language = $language; File = Join-Path $posters "$($movie.id).jpg" }
    if ($movie.region -eq 'WORLD' -and $movie.id -notin $englishOnly) {
        [pscustomobject]@{ Movie = $movie; Language = 'fr-FR'; File = Join-Path $posters "fr/$($movie.id).jpg" }
    }
})

if (Test-Path $posters) {
    Get-ChildItem $posters -Recurse -Filter *.jpg | Where-Object { $_.BaseName -notin $movies.id -or ($_.Directory.Name -eq 'fr' -and $_.BaseName -in $englishOnly) } | Remove-Item
}

if ($Check) {
    $missing = @($movies | Where-Object { -not (Test-Recent (Join-Path $posters "$($_.id).jpg")) })
    if ($missing.Count -gt 0 -or -not (Test-Recent $complete)) {
        throw "Affiches absentes ou de plus de 150 jours ($($missing.Count) sur $($movies.Count)) : lance installer\get-posters.ps1."
    }

    "Les affiches des $($movies.Count) films sont là."
    return
}

$key = $env:TMDB_KEY
if (-not $key -and $ConfigFile) { $key = ([IO.File]::ReadAllText((Resolve-Path $ConfigFile)) | ConvertFrom-Json).MooltyMovie.TmdbApiKey }
if (-not $key) { throw 'Il faut une clé TMDB : -ConfigFile <config.json de MooltyMovie>, ou la variable TMDB_KEY.' }
$key = $key.Trim()
$isToken = $key.StartsWith('eyJ') -and $key.Contains('.')

Add-Type -AssemblyName System.Net.Http
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
[Net.ServicePointManager]::DefaultConnectionLimit = 10
$client = New-Object Net.Http.HttpClient
$client.Timeout = [TimeSpan]::FromSeconds(60)

function Test-Jpeg([byte[]]$Bytes) {
    $Bytes.Length -ge 3 -and $Bytes[0] -eq 0xFF -and $Bytes[1] -eq 0xD8
}

function Convert-WebP([byte[]]$Bytes, [string]$File) {
    $source = "$File.webp"
    $target = "$File.converted.jpg"
    try {
        [IO.File]::WriteAllBytes($source, $Bytes)
        sips -s format jpeg -s formatOptions 90 $source --out $target | Out-Null
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $target)) { throw 'conversion impossible' }
        , [IO.File]::ReadAllBytes($target)
    }
    finally { Remove-Item $source, $target -ErrorAction SilentlyContinue }
}

function Send-All([object[]]$Items, [scriptblock]$CreateRequest, [scriptblock]$Receive) {
    $remaining = $Items
    for ($attempt = 1; $attempt -le 4 -and $remaining.Count -gt 0; $attempt++) {
        if ($attempt -gt 1) { Start-Sleep -Seconds (5 * ($attempt - 1)) }
        $remaining = @(Send-Batches $remaining $CreateRequest $Receive)
    }

    $remaining.Count
}

function Send-Batches([object[]]$Items, [scriptblock]$CreateRequest, [scriptblock]$Receive) {
    for ($start = 0; $start -lt $Items.Count; $start += 10) {
        $batch = @($Items[$start..([Math]::Min($start + 9, $Items.Count - 1))])
        $tasks = @($batch | ForEach-Object { , $client.SendAsync((& $CreateRequest $_)) })
        for ($index = 0; $index -lt $tasks.Count; $index++) {
            $item = $batch[$index]
            try {
                $response = $tasks[$index].GetAwaiter().GetResult()
                if ([int]$response.StatusCode -eq 401) { throw 'TMDB refuse la clé.' }
                if (-not $response.IsSuccessStatusCode) { throw "erreur $([int]$response.StatusCode)" }
                $bytes = $response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
                try { & $Receive $item $bytes }
                catch { throw "$($_.Exception.Message) ($($response.Content.Headers.ContentType), $($bytes.Length) octets)" }
            }
            catch {
                if ($_.Exception.Message -like '*refuse*') { throw 'TMDB refuse la clé.' }
                Write-Warning "$($item.Movie.titles.fr) : $($_.Exception.Message)"
                $item
            }
        }
    }
}

New-Item -ItemType Directory -Force $posters, (Join-Path $posters 'fr') | Out-Null
$paths = @{}
$searches = $targets

"Recherche de $($searches.Count) affiches..."
$failures = Send-All $searches {
    param($item)
    $address = "$($ApiAddress)movie/$($numbers.($item.Movie.id))?language=$($item.Language)"
    if (-not $isToken) { $address += "&api_key=$([Uri]::EscapeDataString($key))" }
    $request = New-Object Net.Http.HttpRequestMessage ([Net.Http.HttpMethod]::Get), $address
    if ($isToken) { $request.Headers.Authorization = New-Object Net.Http.Headers.AuthenticationHeaderValue 'Bearer', $key }
    $request
} {
    param($item, [byte[]]$bytes)
    $path = ([Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json).poster_path
    if (-not $path) { throw 'aucune affiche' }
    $paths["$($item.Language)/$($item.Movie.id)"] = $path
}

$chosen = @(foreach ($search in $searches) {
    $path = $paths["$($search.Language)/$($search.Movie.id)"]
    $isSecond = $search.Movie.region -eq 'WORLD' -and $search.Language -eq 'fr-FR'
    if ($path -and -not ($isSecond -and $path -eq $paths["en-US/$($search.Movie.id)"])) {
        [pscustomobject]@{ Movie = $search.Movie; Address = "$ImageAddress$path"; File = $search.File }
    }
})
$downloads = @($chosen | Where-Object { -not (Test-Recent $_.File) })

"Téléchargement de $($downloads.Count) images..."
if ($downloads.Count -gt 0) {
    $failures += Send-All $downloads {
        param($item)
        $request = New-Object Net.Http.HttpRequestMessage ([Net.Http.HttpMethod]::Get), "$($item.Address)$(if ($attempt -gt 1) { "?essai=$attempt" })"
        $request.Headers.Accept.ParseAdd('image/jpeg')
        $request
    } {
        param($item, [byte[]]$bytes)
        if (-not (Test-Jpeg $bytes) -and $bytes.Length -gt 12 -and [Text.Encoding]::ASCII.GetString($bytes, 8, 4) -eq 'WEBP' -and (Get-Command sips -ErrorAction SilentlyContinue)) {
            $bytes = Convert-WebP $bytes $item.File
        }

        if (-not (Test-Jpeg $bytes)) { throw 'image illisible' }
        [IO.File]::WriteAllBytes("$($item.File).tmp", $bytes)
        Move-Item "$($item.File).tmp" $item.File -Force
    }
}

if ($failures -gt 0) { throw "$failures échec(s) : relance le script, il reprend où il en était." }
[IO.File]::WriteAllText($complete, (Get-Date).ToString('yyyy-MM-dd'))
Get-ChildItem $posters -Recurse -Filter *.jpg | Where-Object { $_.FullName -notin @($chosen | ForEach-Object { [IO.Path]::GetFullPath($_.File) }) } | Remove-Item
$files = @(Get-ChildItem $posters -Recurse -Filter *.jpg)
"Terminé : $($files.Count) images, $([Math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB)) Mo."
