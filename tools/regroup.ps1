<#
.SYNOPSIS
    Carries the pieces of the collection patches into the gallery of the guests, in plugins/.

.DESCRIPTION
    Each stretch of plinths moves as one rigid group, with its pedestals, pieces, casts, register and chest, as tools/works/layouts/regroup.json says: how a
    piece was set on its pedestal by hand does not change. What a save keeps by its number gets a new one, and the old one is in
    tools/works/layouts/retired.json.

    It edits the text of the patches in place. Run again, it changes nothing. Nothing is built nor installed. Run it before tools/build.ps1.

.PARAMETER PluginsPath
    Folder of the text of the plugins. plugins/ by default.

.PARAMETER NoBuild
    Uses the tool as it was last built.

.EXAMPLE
    .\tools\regroup.ps1
#>
[CmdletBinding()]
param([string] $PluginsPath, [switch] $NoBuild)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$plugins = if ($PluginsPath) { (Resolve-Path -LiteralPath $PluginsPath).Path } else { (Get-RepoLayout).PluginsDir }
$program = Get-Tool -Name 'works' -NoBuild:$NoBuild
& dotnet $program regroup $plugins
exit $LASTEXITCODE
