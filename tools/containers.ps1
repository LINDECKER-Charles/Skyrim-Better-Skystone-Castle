<#
.SYNOPSIS
    Builds the models and textures that the base game does not have from the recipes in assets/, into work/Data unless told otherwise.

.DESCRIPTION
    assets/containers/X.json becomes meshes\BSC\Containers\X.nif: models of the base game put together, as each recipe says.
    assets/meshes/A/X.json becomes meshes\A\X.nif, and assets/textures/A/X.json becomes textures\A\X.dds.
    assets/materials/X.json becomes textures\BSC\X.dds with its maps. What comes from other authors is gathered first, by tools/assets.ps1:
    a line FALLBACK names each texture or model of the base game that stands in for a source that is missing. Do not publish such a build:
    BSC-DO-NOT-PUBLISH.txt lies in its folder, until a build has them all. A line HEAVY names a model that keeps far more triangles than its recipe asks for.
    It also makes the star that brings the player back from a journey: meshes\BSC\Sky\WayBack.nif and its picture,
    and the golden crystals of the holds whose Skyshards are all found: meshes\BSC\Arcanaeum\Gold*.nif.
    Called by tools/build.ps1. See tools/containers/README.md.

.PARAMETER DataPath
    Folder to build into, when it is not work/Data.

.PARAMETER WithoutSources
    Builds as a machine that has none of the sources would, into work/test/stand-ins: every stand-in must hold. Nothing is fetched.

.PARAMETER NoBuild
    The tool is already compiled.

.PARAMETER Credits
    Only writes docs/CREDITS.md again, after a change in the sources that the recipes use.

.PARAMETER List
    Only shows the nodes, materials and sizes of a model of a source ("source/file"), for the recipe that will import it.

.EXAMPLE
    tools/containers.ps1
#>
[CmdletBinding()]
param([string] $DataPath, [switch] $WithoutSources, [switch] $NoBuild, [switch] $Credits, [string] $List)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$layout = Get-RepoLayout
$assets = Join-Path $layout.Root 'assets'
$sources = Join-Path $layout.Root 'work\sources'
if ($Credits) {
    & dotnet (Get-Tool -Name 'containers' -NoBuild:$NoBuild) credits $assets (Join-Path $layout.Root 'docs\CREDITS.md')
    exit $LASTEXITCODE
}
if ($List) {
    & (Join-Path $PSScriptRoot 'assets.ps1') -Name ($List -split '/')[0]
    & dotnet (Get-Tool -Name 'containers' -NoBuild:$NoBuild) list (Join-Path $sources $List)
    exit $LASTEXITCODE
}

if ($WithoutSources) {
    # In a folder of its own: the materials that are kept from one build to the next lie beside the sources.
    $standIns = Join-Path $layout.Root 'work\test\stand-ins'
    $sources = Join-Path $standIns 'sources'
    $DataPath = Join-Path $standIns 'Data'
    New-Item -ItemType Directory -Force -Path $sources, $DataPath | Out-Null
}
$settings = Get-LocalSettings -Required 'gamePath'
$data = if ($DataPath) { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath) } else { $layout.WorkData }
if (-not (Test-Path -LiteralPath $data)) { throw "$data not found. Run tools/setup-dev.ps1 first." }

$program = Get-Tool -Name 'containers' -NoBuild:$NoBuild
$masters = @('Skyrim.esm', 'Update.esm', 'Dawnguard.esm', 'HearthFires.esm', 'Dragonborn.esm' | ForEach-Object { Join-Path (Join-Path $settings.gamePath 'Data') $_ })
$masters | ForEach-Object { Assert-File $_ "$(Split-Path -Leaf $_) (gamePath)" }
if (-not $WithoutSources) { & (Join-Path $PSScriptRoot 'assets.ps1') }
& dotnet $program build $assets $data $sources $masters
exit $LASTEXITCODE
