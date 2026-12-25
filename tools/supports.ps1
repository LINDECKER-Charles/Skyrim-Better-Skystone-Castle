<#
.SYNOPSIS
    Leaves one pedestal under each piece of the collection patches, the same in every decoration theme, in plugins/.

.DESCRIPTION
    The patches used to hold one copy of each pedestal per theme, and markers that showed one of them at a time. This takes the copies out.
    The pedestals that stay follow the marker of the walls of the hall, BSC_Shell_CollectionHall, and get it back when it is missing: a save made
    under a theme holds them as disabled, and only that marker turns them on again. Run it before tools/build.ps1.

    Two long pedestals side by side are brought together until their tops touch: the piece in the middle would stand over the groove between them.

    The last line tells how many pedestals stand. It fails when it finds none, or understands fewer than the text of a patch names.

    It edits the text of the patches in place and touches nothing but the pedestals. Run again, it changes nothing. Nothing is built nor
    installed.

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
