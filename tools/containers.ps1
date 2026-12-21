<#
.SYNOPSIS
    Builds the models of the storage containers from the recipes in assets/containers, into work/Data unless told otherwise.

.DESCRIPTION
    Puts models of the base game together, as each recipe says, and writes one model per container in meshes\BSC\Containers.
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
& dotnet $program (Join-Path $layout.Root 'assets\containers') (Join-Path $data 'meshes\BSC\Containers') $master
exit $LASTEXITCODE
