<#
.SYNOPSIS
    Builds the models and textures that the base game does not have from the recipes in assets/, into work/Data unless told otherwise.

.DESCRIPTION
    assets/containers/X.json becomes meshes\BSC\Containers\X.nif: models of the base game put together, as each recipe says.
    assets/meshes/A/X.json becomes meshes\A\X.nif, and assets/textures/A/X.json becomes textures\A\X.dds.
    assets/charts/X.json becomes the models and pictures of the Skyshard Observatory, under meshes\BSC\Sky and textures\BSC\Sky.
    Called by tools/build.ps1. See tools/containers/README.md.

.PARAMETER DataPath
    Folder to build into, when it is not work/Data.

.PARAMETER NoBuild
    The tool is already compiled.

.EXAMPLE
    tools/containers.ps1
#>
[CmdletBinding()]
param([string] $DataPath, [switch] $NoBuild)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$settings = Get-LocalSettings -Required 'gamePath'
$layout = Get-RepoLayout
$data = if ($DataPath) { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath) } else { $layout.WorkData }
if (-not (Test-Path -LiteralPath $data)) { throw "$data not found. Run tools/setup-dev.ps1 first." }

$program = Get-Tool -Name 'containers' -NoBuild:$NoBuild
$master = Join-Path $settings.gamePath 'Data\Skyrim.esm'
Assert-File $master 'Skyrim.esm (gamePath)'
& dotnet $program (Join-Path $layout.Root 'assets') $data $master
exit $LASTEXITCODE
