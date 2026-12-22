<#
.SYNOPSIS
    Gives the pedestals of the collection patches the dress of each decoration theme, in plugins/.

.DESCRIPTION
    Each pedestal of a patch follows the marker of the bare walls of the Collection Hall (BSC_Shell_CollectionHall), and gets one copy per
    theme that dresses these walls, which follows the marker of that theme (BSC_ThemeShell_<Theme>_CollectionHall). The FormIDs of these
    markers come from tools/works/formkeys*: run it after tools/works.ps1 -Replace, sync.ps1 and before tools/build.ps1.

    It edits the text of the patches in place and touches nothing but the pedestals. Run again, it changes nothing, unless a pedestal was
    moved, added or taken out in the Creation Kit. Nothing is built nor installed.

.PARAMETER PluginsPath
    Folder of the text of the plugins. plugins/ by default.

.PARAMETER NoBuild
    Uses the tool as it was last built.

.EXAMPLE
    .\tools\supports.ps1
#>
[CmdletBinding()]
param([string] $PluginsPath, [switch] $NoBuild)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$plugins = if ($PluginsPath) { (Resolve-Path -LiteralPath $PluginsPath).Path } else { (Get-RepoLayout).PluginsDir }
$program = Get-Tool -Name 'works' -NoBuild:$NoBuild
& dotnet $program supports (Join-Path $PSScriptRoot 'works\formkeys.json') $plugins
exit $LASTEXITCODE
