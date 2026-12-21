<#
.SYNOPSIS
    Writes the works of the castle (sections to build, people for hire, guests, services of the rooms, decorations) into the main plugin.

.DESCRIPTION
    1. Takes work/Data/BetterSkystoneCastle.esp, as built by tools/build.ps1.
    2. Adds the works to a copy of it, from the catalogue in tools/works (see docs/CASTLE-WORKS.md and docs/HOUSEHOLD.md).
    3. Compares the copy with the original, then audits it with the collection patches (tools/audit).
    4. Only when nothing is wrong, puts the copy in place of the original.
    5. Writes the navigation meshes of our rooms again (tools/navmesh.ps1): they go with the furniture and the doors. Run tools/sync.ps1 next.
    It never touches the castle plugin, which it only reads. Writes under work/ and tools/works/formkeys.json.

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
New-Item -ItemType Directory -Force -Path $draftDir | Out-Null
if (Test-Path -LiteralPath $keys) { Copy-Item -LiteralPath $keys -Destination $draftKeys -Force }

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
Invoke-Tool $audit @($checkDir, $layout.PapyrusSource)

if ($Check) {
    Write-Host "works: audit passed. Draft left in $draft"
    return
}
Copy-Item -LiteralPath $draft -Destination $plugin -Force
Copy-Item -LiteralPath $draftKeys -Destination $keys -Force
Write-Host "works: written into $plugin."
& (Join-Path $PSScriptRoot 'navmesh.ps1') -DataPath $data
