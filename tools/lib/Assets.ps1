# What comes from elsewhere: finds the files of assets/sources.json, fetches the missing ones and checks their hashes. Dot-source it after Common.ps1.
# Everything it reads comes from the web: a file only counts once its SHA-256 is the one of the manifest, and nothing is ever run.

$script:AssetClient = 'asset-fetch/1.0'

# Folders that may hold downloads: the one of this checkout, where new ones go, then the one of the main checkout when this is a worktree.
function Get-AssetFolders {
    param([Parameter(Mandatory)] [string] $Root)
    $folders = @(Join-Path $Root 'local\assets-online')
    $common = & git -C $Root rev-parse --path-format=absolute --git-common-dir
    if ($LASTEXITCODE -eq 0 -and $common) { $folders += Join-Path (Split-Path -Parent $common) 'local\assets-online' }
    $folders | ForEach-Object { [IO.Path]::GetFullPath($_) } | Select-Object -Unique
}

# The sources of the manifest that a recipe names, as "source/file": Name and Source.
function Get-UsedSources {
    param([Parameter(Mandatory)] [string] $AssetsDir, [Parameter(Mandatory)] $Manifest)
    $recipes = (@(Get-ChildItem -LiteralPath $AssetsDir -Directory | Get-ChildItem -Recurse -File -Filter '*.json' |
                ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) -join "`n")
    $Manifest.PSObject.Properties | Where-Object { $recipes.Contains('"' + $_.Name + '/') } | ForEach-Object { [pscustomobject]@{ Name = $_.Name; Source = $_.Value } }
}

function Get-Property {
    param($Object, [string] $Name)
    $property = $Object.PSObject.Properties[$Name]
    if ($null -ne $property) { $property.Value }
}

# Every file of the folders and of the zips in them, by name: downloads lie where their author or their finder put them.
function New-AssetIndex {
    param([string[]] $Folders)
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $index = @{}
    foreach ($folder in @($Folders | Where-Object { Test-Path -LiteralPath $_ })) {
        Get-ChildItem -LiteralPath $folder -Recurse -File | ForEach-Object { Add-ToAssetIndex -Index $index -File $_.FullName }
    }
    $index
}

function Add-ToAssetIndex {
    param([Parameter(Mandatory)] [hashtable] $Index, [Parameter(Mandatory)] [string] $File)
    $found = @([pscustomobject]@{ Name = [IO.Path]::GetFileName($File); File = $File; Entry = $null })
    if ($File -like '*.zip') {
        try {
            $zip = [IO.Compression.ZipFile]::OpenRead($File)
            try { $found += @($zip.Entries | Where-Object { $_.Name } | ForEach-Object { [pscustomobject]@{ Name = $_.Name; File = $File; Entry = $_.FullName } }) }
            finally { $zip.Dispose() }
        }
        catch [IO.InvalidDataException] { Write-Host "  $File is not a zip that can be read" }
    }
    foreach ($one in $found) {
        $key = $one.Name.ToLowerInvariant()
        if (-not $Index.ContainsKey($key)) { $Index[$key] = New-Object System.Collections.ArrayList }
        [void]$Index[$key].Add($one)
    }
}

function Get-Sha256 {
    param([Parameter(Mandatory)] [IO.Stream] $Stream)
    $hasher = [Security.Cryptography.SHA256]::Create()
    try { [BitConverter]::ToString($hasher.ComputeHash($Stream)).Replace('-', '').ToLowerInvariant() } finally { $hasher.Dispose() }
}

function Test-Sha256 {
    param([Parameter(Mandatory)] [string] $File, [Parameter(Mandatory)] [string] $Expected)
    if (-not (Test-Path -LiteralPath $File -PathType Leaf)) { return $false }
    $stream = [IO.File]::OpenRead($File)
    try { (Get-Sha256 $stream) -eq $Expected } finally { $stream.Dispose() }
}

# Copies the first file of that name whose hash is the right one. The target comes from the manifest, never from the name inside an archive.
function Copy-IndexedFile {
    param([Parameter(Mandatory)] [hashtable] $Index, [Parameter(Mandatory)] $File, [Parameter(Mandatory)] [string] $Target)
    $key = (Split-Path -Leaf $File.path).ToLowerInvariant()
    if (-not $Index.ContainsKey($key)) { return $false }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Target) | Out-Null
    # Under another name until it is known to be right: two builds may run at the same time.
    $draft = "$Target.$PID.tmp"
    foreach ($one in $Index[$key]) {
        if ($one.Entry) {
            $zip = [IO.Compression.ZipFile]::OpenRead($one.File)
            try { [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($one.Entry), $draft, $true) } finally { $zip.Dispose() }
        }
        else { [IO.File]::Copy($one.File, $draft, $true) }
        $right = Test-Sha256 -File $draft -Expected $File.sha256
        if ($right) { Copy-Item -LiteralPath $draft -Destination $Target -Force }
        Remove-Item -LiteralPath $draft
        if ($right) { return $true }
    }
    $false
}

# Downloads into a folder of its own. Returns the file, or $null after saying why there is none.
function Save-Download {
    param([Parameter(Mandatory)] [string] $Url, [Parameter(Mandatory)] [string] $Target)
    if ($Url -notlike 'https://*') { Write-Host "  $Url is not an https link"; return }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Target) | Out-Null
    $draft = "$Target.$PID.tmp"
    $progress = $ProgressPreference
    $ProgressPreference = 'SilentlyContinue' # Windows PowerShell spends most of a download drawing its bar.
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri $Url -OutFile $draft -UserAgent $script:AssetClient -UseBasicParsing -TimeoutSec 120
        Move-Item -LiteralPath $draft -Destination $Target -Force
        $Target
    }
    catch {
        if (Test-Path -LiteralPath $draft) { Remove-Item -LiteralPath $draft }
        Write-Host "  $Url cannot be fetched: $($_.Exception.Message)"
    }
    finally { $ProgressPreference = $progress }
}

# The files of a source that are not in $OutputDir\<name> yet, or are not the ones of the manifest.
function Get-MissingFiles {
    param([Parameter(Mandatory)] [string] $Name, [Parameter(Mandatory)] $Source, [Parameter(Mandatory)] [string] $OutputDir)
    foreach ($file in $Source.files) {
        if (-not (Test-Sha256 -File (Join-Path (Join-Path $OutputDir $Name) $file.path) -Expected $file.sha256)) { $file }
    }
}

# Puts the files of a source in $OutputDir\<name>. Returns the paths that are still missing.
function Install-Source {
    param(
        [Parameter(Mandatory)] [string] $Name, [Parameter(Mandatory)] $Source, [Parameter(Mandatory)] [hashtable] $Index,
        [Parameter(Mandatory)] [string] $OutputDir, [Parameter(Mandatory)] [string] $DownloadDir, [switch] $Offline
    )
    $install = {
        foreach ($file in @(Get-MissingFiles -Name $Name -Source $Source -OutputDir $OutputDir)) {
            $target = Join-Path (Join-Path $OutputDir $Name) $file.path
            if (Copy-IndexedFile -Index $Index -File $file -Target $target) { continue }
            # An older file under that name must not pass for the one that the manifest wants.
            if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target }
            $file
        }
    }
    $missing = @(& $install)
    if ($missing.Count -eq 0 -or $Offline -or (Get-Property $Source 'manual')) { return $missing | ForEach-Object { $_.path } }

    $archive = Get-Property $Source 'archive'
    $links = if ($archive) { @{ Url = $archive; Path = "$Name.zip" } } else { $missing | ForEach-Object { @{ Url = $_.url; Path = $_.path } } }
    foreach ($link in $links) {
        Write-Host "  fetching $($link.Url)"
        $file = Save-Download -Url $link.Url -Target (Join-Path (Join-Path $DownloadDir $Name) $link.Path)
        if ($file) { Add-ToAssetIndex -Index $Index -File $file }
    }
    & $install | ForEach-Object { $_.path }
}
