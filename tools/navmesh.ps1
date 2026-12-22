<#
.SYNOPSIS
    Writes the navigation meshes of the interior cells that our main plugin adds, so that followers and merchants can walk there.

.DESCRIPTION
    1. Takes work/Data/BetterSkystoneCastle.esp, as built by tools/build.ps1, after tools/works.ps1.
    2. Works the floors out from the collision of the models, in a copy of the plugin, and links the load doors on both sides (tools/navmesh).
    3. Checks the copy. Only when nothing is wrong, puts it in place of the original. Run tools/sync.ps1 next.
    It never touches the castle plugin, which it only reads. Writes under work/ and tools/works/formkeys.json.

.PARAMETER DataPath
    Folder of the built plugins, work/Data by default.

.PARAMETER KeyFile
    File of the FormIDs, tools/works/formkeys.json by default.

.PARAMETER Check
    Changes nothing: fails when the meshes of the plugin are wrong, or no longer the ones of its rooms, or when a piece of the decoration
    themes stands where the people of a castle cell walk (see tools/navmesh/README.md).

.PARAMETER Picture
    Changes nothing: draws each room from above with its meshes, as PNG files in this folder.

.PARAMETER Prove
    Changes nothing: compares what the tool works out with what the Creation Kit wrote in the interiors of the game and of the castle.

.PARAMETER NoBuild
    The tool is already compiled.

.EXAMPLE
    tools/navmesh.ps1

.EXAMPLE
    tools/navmesh.ps1 -Picture work/navmesh/pictures
#>
[CmdletBinding(DefaultParameterSetName = 'Apply')]
param(
    [string] $DataPath,
    [string] $KeyFile,
    [Parameter(ParameterSetName = 'Check', Mandatory)] [switch] $Check,
    [Parameter(ParameterSetName = 'Picture', Mandatory)] [string] $Picture,
    [Parameter(ParameterSetName = 'Prove', Mandatory)] [switch] $Prove,
    [switch] $NoBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

function Resolve-UserPath([string] $Path) { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path) }

function Invoke-Navmesh {
    param([Parameter(Mandatory)] [string[]] $Arguments)
    & dotnet $program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "navmesh $($Arguments[0]) failed: nothing was changed." }
}

$settings = Get-LocalSettings -Required 'gamePath', 'mo2ModsPath', 'castlePluginPath'
$layout = Get-RepoLayout
$gameData = Join-Path $settings.gamePath 'Data'
Assert-Directory $gameData 'Game data (gamePath)'
Assert-File $settings.castlePluginPath 'Skystone Castle (castlePluginPath)'
$program = Get-Tool -Name 'navmesh' -NoBuild:$NoBuild
if ($Prove) {
    Invoke-Navmesh @('prove', $gameData, $settings.castlePluginPath)
    return
}

$data = if ($DataPath) { Resolve-UserPath $DataPath } else { $layout.WorkData }
$keys = if ($KeyFile) { Resolve-UserPath $KeyFile } else { Join-Path $PSScriptRoot 'works\formkeys.json' }
$plugin = Join-Path $data 'BetterSkystoneCastle.esp'
Assert-File $plugin 'Main plugin. Run tools/build.ps1 first'
Assert-File $keys 'File of the FormIDs'

# Masters of the collection patches: their pieces stand on our floors too.
$known = @('Skyrim.esm', 'Update.esm', 'Dawnguard.esm', 'HearthFires.esm', 'Dragonborn.esm', 'SkystoneCastle.esp')
$others = @(Get-MasterNames -PluginsDir $layout.PluginsDir | Where-Object { $known -notcontains $_ } | ForEach-Object { Find-Master -Name $_ -Settings $settings })

if ($Picture) {
    Invoke-Navmesh (@('picture', $gameData, $settings.castlePluginPath, $data, $plugin, (Resolve-UserPath $Picture)) + $others)
    return
}
if ($Check) {
    Invoke-Navmesh @('verify', $plugin)
    Invoke-Navmesh (@('check', $gameData, $settings.castlePluginPath, $data, $plugin, $keys) + $others)
    return
}

# The file name is the name of the plugin inside its own records: the copy keeps it, in a folder of its own.
$draftDir = Join-Path $layout.Root 'work\navmesh\draft'
$draft = Join-Path $draftDir 'BetterSkystoneCastle.esp'
$draftKeys = Join-Path $draftDir 'formkeys.json'
New-Item -ItemType Directory -Force -Path $draftDir | Out-Null
Copy-Item -LiteralPath $keys -Destination $draftKeys -Force
Invoke-Navmesh (@('apply', $gameData, $settings.castlePluginPath, $data, $plugin, $draft, $draftKeys) + $others)
Invoke-Navmesh @('verify', $draft)
Copy-Item -LiteralPath $draft -Destination $plugin -Force
Copy-Item -LiteralPath $draftKeys -Destination $keys -Force
Write-Host "navmesh: written into $plugin. Next: tools/sync.ps1."
