<#
.SYNOPSIS
    Writes the works of the castle (sections to build, people for hire, guests, services of the rooms, decorations) into the main plugin.

.DESCRIPTION
    1. Takes work/Data/BetterSkystoneCastle.esp, as built by tools/build.ps1.
    2. Adds the works to a copy of it, from the catalogue in tools/works (see docs/CASTLE-WORKS.md and docs/HOUSEHOLD.md).
    3. Compares the copy with the original, then audits it with the collection patches (tools/audit).
    4. Only when nothing is wrong, puts the copy in place of the original.
    5. Writes the navigation meshes of our rooms again (tools/navmesh.ps1): they go with the furniture and the doors. Run tools/sync.ps1 next.
    It never touches the castle plugin, which it only reads. Writes under work/, tools/works/formkeys.json and tools/works/formkeys/ (the
    FormIDs of each decoration theme, one file per theme).

.PARAMETER Replace
    The plugin already holds the works: take them out and write them again. Needed after a merge that changed the rooms.
    What was changed on them in the Creation Kit is lost.

.PARAMETER Check
    Stop after the audit: neither the plugin nor the FormIDs are changed.

.PARAMETER DataPath
    Folder of the built plugins, work/Data by default.

.PARAMETER NoBuild
    Run the tools as they were last compiled: tools/test.ps1 has just done it.
#>
[CmdletBinding()]
param([switch] $Replace, [switch] $Check, [string] $DataPath, [switch] $NoBuild)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$settings = Get-LocalSettings -Required 'gamePath', 'mo2ModsPath', 'castlePluginPath'
$layout = Get-RepoLayout
$gameData = Join-Path $settings.gamePath 'Data'
$data = if ($DataPath) { (Resolve-Path -LiteralPath $DataPath).Path } else { $layout.WorkData }
$plugin = Join-Path $data 'BetterSkystoneCastle.esp'
$keys = Join-Path $PSScriptRoot 'works\formkeys.json'
Assert-Directory $gameData 'Game data (gamePath)'
Assert-File $settings.castlePluginPath 'Skystone Castle (castlePluginPath)'
Assert-File $plugin 'Main plugin. Run tools/build.ps1 first'

# The file name is the name of the plugin inside its own records: the copy keeps it, in a folder of its own.
$draftDir = Join-Path $layout.Root 'work\works'
$draft = Join-Path $draftDir 'BetterSkystoneCastle.esp'
$draftKeys = Join-Path $draftDir 'formkeys.json'
$themeKeys = Join-Path $PSScriptRoot 'works\formkeys'
$draftThemeKeys = Join-Path $draftDir 'formkeys'
New-Item -ItemType Directory -Force -Path $draftDir | Out-Null
if (Test-Path -LiteralPath $keys) { Copy-Item -LiteralPath $keys -Destination $draftKeys -Force }

# Copies the files of the theme FormIDs one by one: Copy-Item -Recurse onto an existing folder would nest it. Deletes nothing.
function Copy-ThemeKeys {
    param([Parameter(Mandatory)] [string] $From, [Parameter(Mandatory)] [string] $To)
    $files = @(if (Test-Path -LiteralPath $From) { Get-ChildItem -LiteralPath $From -File -Filter '*.json' })
    if ($files.Count -eq 0) { return }
    New-Item -ItemType Directory -Force -Path $To | Out-Null
    foreach ($file in $files) { Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $To $file.Name) -Force }
}

# A draft theme file that the repository does not have comes from a run that was not kept (-Check, or a failure): it is moved aside,
# never deleted, so that it hands out no FormID.
if (Test-Path -LiteralPath $draftThemeKeys) {
    $stale = @(Get-ChildItem -LiteralPath $draftThemeKeys -File -Filter '*.json' | Where-Object { -not (Test-Path -LiteralPath (Join-Path $themeKeys $_.Name)) })
    if ($stale.Count -gt 0) {
        $aside = Join-Path $draftDir ('formkeys-aside\' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
        New-Item -ItemType Directory -Force -Path $aside | Out-Null
        $stale | ForEach-Object { Move-Item -LiteralPath $_.FullName -Destination $aside }
        Write-Host "works: $($stale.Count) theme FormID file(s) of an earlier draft moved to $aside"
    }
}
Copy-ThemeKeys -From $themeKeys -To $draftThemeKeys

function Invoke-Tool {
    param([Parameter(Mandatory)] [string] $Program, [Parameter(Mandatory)] [string[]] $Arguments)
    & dotnet $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$([IO.Path]::GetFileNameWithoutExtension($Program)) failed: the plugin was left as it was." }
}

$works = Get-Tool 'works' -NoBuild:$NoBuild
$audit = Get-Tool 'audit' -NoBuild:$NoBuild

$apply = @('apply', $gameData, $settings.castlePluginPath, $plugin, $draft, $draftKeys)
if ($Replace) { $apply += '--replace' }
Invoke-Tool $works $apply
Invoke-Tool $works @('compare', $gameData, $settings.castlePluginPath, $plugin, $draft)

$checkDir = Join-Path $draftDir 'check'
$patches = @(Get-ChildItem -LiteralPath $data -File -Filter 'BetterSkystoneCastle-*.esp' | ForEach-Object { $_.FullName })
Update-CheckFolder -Path $checkDir -Plugins (@($draft) + $patches) -Settings $settings
# With the FormIDs of this draft: the copies of the themes, the room pieces that are decoration and the blocks are checked by key.
Invoke-Tool $audit @($checkDir, $layout.PapyrusSource, $draftKeys, '--draft')

if ($Check) {
    Write-Host "works: audit passed. Draft left in $draft"
    return
}
Copy-Item -LiteralPath $draft -Destination $plugin -Force
Copy-Item -LiteralPath $draftKeys -Destination $keys -Force
Copy-ThemeKeys -From $draftThemeKeys -To $themeKeys
Write-Host "works: written into $plugin."
& (Join-Path $PSScriptRoot 'navmesh.ps1') -DataPath $data
