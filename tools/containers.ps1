<#
.SYNOPSIS
    Builds the models and textures that the base game does not have from the recipes in assets/, into work/Data unless told otherwise.

.DESCRIPTION
    assets/containers/X.json becomes meshes\BSC\Containers\X.nif: models of the base game put together, as each recipe says.
    assets/meshes/A/X.json becomes meshes\A\X.nif, and assets/textures/A/X.json becomes textures\A\X.dds.
    assets/materials/X.json becomes textures\BSC\X.dds with its maps. What comes from other authors is gathered first, by tools/assets.ps1:
    a line FALLBACK names each texture or model of the base game that stands in for a source that is missing. Do not publish such a build.
    assets/charts/X.json becomes the models and pictures of the Skyshard Observatory, under meshes\BSC\Sky and textures\BSC\Sky.
    Called by tools/build.ps1. See tools/containers/README.md.

.PARAMETER DataPath
    Folder to build into, when it is not work/Data.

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
param([string] $DataPath, [switch] $NoBuild, [switch] $Credits, [string] $List)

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

$settings = Get-LocalSettings -Required 'gamePath'
$data = if ($DataPath) { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath) } else { $layout.WorkData }
if (-not (Test-Path -LiteralPath $data)) { throw "$data not found. Run tools/setup-dev.ps1 first." }

$program = Get-Tool -Name 'containers' -NoBuild:$NoBuild
$masters = @('Skyrim.esm', 'Update.esm', 'Dawnguard.esm', 'HearthFires.esm', 'Dragonborn.esm' | ForEach-Object { Join-Path (Join-Path $settings.gamePath 'Data') $_ })
$masters | ForEach-Object { Assert-File $_ "$(Split-Path -Leaf $_) (gamePath)" }
& (Join-Path $PSScriptRoot 'assets.ps1')
& dotnet $program build $assets $data $sources $masters
exit $LASTEXITCODE
