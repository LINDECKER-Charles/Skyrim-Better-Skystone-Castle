<#
.SYNOPSIS
    Gives the pedestals of the collection patches the dress of each decoration theme, in plugins/.

.DESCRIPTION
    Each pedestal of a patch follows the marker of the bare walls of the Collection Hall (BSC_Shell_CollectionHall), and gets one copy per
    theme that dresses these walls, which follows the marker of that theme (BSC_ThemeShell_<Theme>_CollectionHall). These markers are read in
    the text of the main plugin: run it after tools/works.ps1 -Replace and sync.ps1 (every plugin), and before tools/build.ps1. The copies of a
    theme that no longer dresses the hall are taken out.

    The last line tells how many pedestals and copies stand. It fails when it understands none, or fewer than the text of a patch names.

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
& dotnet $program supports $plugins
exit $LASTEXITCODE
