<#
.SYNOPSIS
    Checks how the pieces of our rooms are placed: turned the right way, held by something, and within reach of the player.

.DESCRIPTION
    Reads the plugins of work/Data, as built by tools/build.ps1, with the models of the game and of the mods they need. Writes nothing but
    the picture asked for with -Sheet. See tools/scenery/README.md.

.PARAMETER DataPath
    Folder of the built plugins, when it is not work/Data.

.PARAMETER Cell
    Only this cell, by EditorID. All of them by default.

.PARAMETER Skip
    Leave this cell out, by EditorID.

.PARAMETER Sheet
    Text file with one model per line (meshes\...). Draws them from their six sides instead of checking the rooms: this is how a model is looked at
    before it gets its line in tools/scenery/models.json.

.PARAMETER Picture
    Where to write that drawing, a PNG file.

.PARAMETER Textures
    Checks the alternate textures of our records instead of the rooms: the number of each one must be the one of the shape it names, in
    the model of the mod that ships it. Its files are looked for next to each master, then in every other mod that has a plugin of the
    same name (an ESL version installed apart from its meshes). A model found nowhere is skipped and said so.

.PARAMETER NoBuild
    The tool is already compiled.

.EXAMPLE
    tools/scenery.ps1 -Cell BSC_CraftingWing

.EXAMPLE
    tools/scenery.ps1 -Sheet work/models.txt -Picture work/models.png

.EXAMPLE
    tools/scenery.ps1 -Textures
#>
[CmdletBinding(DefaultParameterSetName = 'Check')]
param(
    [string] $DataPath,
    [Parameter(ParameterSetName = 'Check')] [string] $Cell = '*',
    [Parameter(ParameterSetName = 'Check')] [string] $Skip = '-',
    [Parameter(ParameterSetName = 'Sheet', Mandatory)] [string] $Sheet,
    [Parameter(ParameterSetName = 'Sheet', Mandatory)] [string] $Picture,
    [Parameter(ParameterSetName = 'Textures', Mandatory)] [switch] $Textures,
    [switch] $NoBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

function Resolve-UserPath([string] $Path) { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path) }

$settings = Get-LocalSettings -Required 'gamePath', 'mo2ModsPath'
$layout = Get-RepoLayout
$data = if ($DataPath) { Resolve-UserPath $DataPath } else { $layout.WorkData }
$program = Get-Tool -Name 'scenery' -NoBuild:$NoBuild

$masters = @(Get-MasterNames -PluginsDir $layout.PluginsDir | ForEach-Object { Find-Master -Name $_ -Settings $settings })
$ours = @(Get-ChildItem -LiteralPath $layout.PluginsDir -Directory | Sort-Object Name | ForEach-Object { Join-Path $data ($_.Name + '.esp') })
# Other copies of the masters, installed apart (an ESL version and its original): their files are read last.
$mods = @(Get-ChildItem -LiteralPath $settings.mo2ModsPath -Directory)
$versions = @($masters | ForEach-Object { $master = $_; $mods | ForEach-Object { Join-Path $_.FullName (Split-Path -Leaf $master) } |
            Where-Object { $_ -ne $master -and [IO.File]::Exists($_) } })
if ($Textures) { & dotnet $program textures @masters @ours '--versions' @versions }
elseif ($Sheet) { & dotnet $program sheet (Resolve-UserPath $Sheet) (Resolve-UserPath $Picture) @masters @ours }
else { & dotnet $program check $data $Cell $Skip @masters @ours '--versions' @versions }
exit $LASTEXITCODE
