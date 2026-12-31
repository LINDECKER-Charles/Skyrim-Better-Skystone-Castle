<#
.SYNOPSIS
    Refits the crafting wing in plugins/: takes out what its new rooms do without, and moves what stays.

.DESCRIPTION
    As tools/works/layouts/wing/refit.json says. What a save keeps in place gets a new marker and BSC_Fixture; what is taken out must be listed in
    tools/works/layouts/retired.json. See docs/CRAFTING-WING.md.

    It edits the text of the main plugin in place. Run again, it changes nothing. Nothing is built nor installed. Run it before tools/build.ps1.

.PARAMETER PluginsPath
    Folder of the text of the plugins. plugins/ by default.

.PARAMETER NoBuild
    Uses the tool as it was last built.

.EXAMPLE
    .\tools\refit.ps1
#>
[CmdletBinding()]
param([string] $PluginsPath, [switch] $NoBuild)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$plugins = if ($PluginsPath) { (Resolve-Path -LiteralPath $PluginsPath).Path } else { (Get-RepoLayout).PluginsDir }
$program = Get-Tool -Name 'works' -NoBuild:$NoBuild
& dotnet $program refit $plugins
exit $LASTEXITCODE
