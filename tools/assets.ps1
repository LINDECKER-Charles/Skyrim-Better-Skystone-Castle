<#
.SYNOPSIS
    Gathers the textures and models of other authors that the recipes of assets/ use, listed in assets/sources.json, into work/sources.

.DESCRIPTION
    For each source that a recipe names:
    1. looks for its files in local/assets-online, wherever they are there and also inside zips; in a worktree, in the one of the main checkout too;
    2. fetches what is missing from its direct link into local/assets-online/<source>, unless the manifest says that someone has to do it by hand;
    3. checks the SHA-256 of each file, and copies it to work/sources/<source>.
    A source that is still missing is reported with its page, and is not an error: the build then takes the texture or the model of the base
    game that the recipe gives in "fallback". Called by tools/containers.ps1, itself called by tools/build.ps1.
    See tools/containers/README.md.

.PARAMETER Name
    Only these sources, even when no recipe uses them yet: to look at a model before writing its recipe.

.PARAMETER Offline
    Fetches nothing.

.EXAMPLE
    tools/assets.ps1 -Name bull_head
#>
[CmdletBinding()]
param([string[]] $Name, [switch] $Offline)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')
. (Join-Path $PSScriptRoot 'lib\Assets.ps1')

$root = Get-RepoRoot
$assets = Join-Path $root 'assets'
$manifestFile = Join-Path $assets 'sources.json'
if (-not (Test-Path -LiteralPath $manifestFile)) { Write-Host 'assets: no source.'; return }

$manifest = Get-Content -LiteralPath $manifestFile -Raw -Encoding UTF8 | ConvertFrom-Json
if ($Name) {
    $sources = @($Name | ForEach-Object {
            $source = Get-Property $manifest $_
            if ($null -eq $source) { throw "assets/sources.json has no source $_." }
            [pscustomobject]@{ Name = $_; Source = $source }
        })
}
else { $sources = @(Get-UsedSources -AssetsDir $assets -Manifest $manifest) }
if ($sources.Count -eq 0) { Write-Host 'assets: no recipe uses a source.'; return }

$folders = @(Get-AssetFolders -Root $root)
$output = Join-Path $root 'work\sources'
# Most builds find everything in place: reading the list of all the downloads can wait.
$incomplete = @($sources | Where-Object { @(Get-MissingFiles -Name $_.Name -Source $_.Source -OutputDir $output).Count -gt 0 })
$index = if ($incomplete.Count -gt 0) { New-AssetIndex -Folders $folders }
$lacking = 0
foreach ($one in $incomplete) {
    $missing = @(Install-Source -Name $one.Name -Source $one.Source -Index $index -OutputDir $output -DownloadDir $folders[0] -Offline:$Offline)
    if ($missing.Count -eq 0) { continue }
    $lacking++
    $why = Get-Property $one.Source 'manual'
    Write-Host "MISSING $($one.Name): download $($missing -join ', ') from $($one.Source.page) into local/assets-online$(if ($why) { " ($why)" })"
}
Write-Host "assets: $($sources.Count - $lacking) of $($sources.Count) sources ready in work/sources."
