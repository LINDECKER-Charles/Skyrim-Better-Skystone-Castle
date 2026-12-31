<#
.SYNOPSIS
    Checks how the pieces of our rooms are placed: turned the right way, held by something, and within reach of the player.

.DESCRIPTION
    Reads the plugins of work/Data, as built by tools/build.ps1, with the models of the game and of the mods they need. Writes nothing but
    the picture asked for with -Sheet. See tools/scenery/README.md.

.PARAMETER DataPath
    Folder of the built plugins, when it is not work/Data.

.PARAMETER Cell
    Only this cell, by EditorID. All of them by default. Several by commas with the checks of the rooms and -Levels too.

.PARAMETER Neighbours
    With -Cell, for the checks of the rooms and -Levels: also the cells that a load door, an enable parent, a linked reference or a script property
    joins to these ones, either way: what one shows can follow from the other. A name that the main plugin does not have widens to every cell.
    This is how tools/test.ps1 -Changed judges only the cells that changed.

.PARAMETER ThemesOnlyIn
    For the checks of the rooms: judges this cell as -ThemesOnly would, and the others in full. For BSC_CollectionHall among other cells.

.PARAMETER Skip
    Leave this cell out, by EditorID.

.PARAMETER ThemesOnly
    Judges only the pieces that an element of the decoration themes shows: its own, and those of the layers it carries. The others are
    read, as what holds them, and only judged for reaching over an edge or having a wall through them; nor are the doors sealed. For a room whose own models do not all have a line yet.

.PARAMETER Dump
    Folder where to write, instead of checking, what -State shows in each cell: one JSON file per cell, for the renders.

.PARAMETER View
    Draws the outside of the castle in the state -State, from six places where people see it, instead of checking: the plain, the road, the
    gate, the courtyard. A PNG file.

.PARAMETER State
    The state of the decoration themes that -Dump writes or -View draws: NewGame, Bare, AsBuilt, Theme1..Theme3, Alone:<n>:<Element> or
    Owned:<n>:<Element1>,<Element2>..., Found or Found:<FormID>:<plugin> (what the player finds). With @1, @2 or @3 behind it, at that level of detail: Theme1@3.
    -Defects also takes Levels: every state that -Levels judges.

.PARAMETER Levels
    Judges the levels of detail instead: in -State, or with everything bought and no element at level 3, then in each theme at levels 1 to 3. Nothing may
    lose what holds it, nor get out of reach, and a level may only show less than the one before. Prints what each one shows.

.PARAMETER Sheet
    Text file with one model per line (meshes\...). Draws them from their six sides instead of checking the rooms: this is how a model is looked at
    before it gets its line in tools/scenery/models.json, or in a file of tools/scenery/models/.

.PARAMETER Picture
    Where to write that drawing, a PNG file.

.PARAMETER Textures
    Checks the alternate textures of our records instead of the rooms: the number of each one must be the one of the shape it names, in
    the model of the mod that ships it. Its files are looked for next to each master, then in every other mod that has a plugin of the
    same name (an ESL version installed apart from its meshes). A model found nowhere is skipped and said so.
    Also checks that every shape of the pieces that turn to glass can do so, or is hidden, and that what the themes, the Deep Armory and the showroom
    place wears textures of the game, its add-ons or Skystone Castle.

.PARAMETER Defects
    Looks for the defects of texture that a player notices: faces that flicker, stretched textures, missing maps, backs and voids, facets. In
    -Cell (several by commas, any cell of the game too), in -State, or in every state that the rooms are judged in. See the README.

.PARAMETER All
    With -Defects: those of the castle itself too, where none of our pieces has a part.

.PARAMETER Solids
    Writes again tools/works/layouts/solids.json: how much room each piece of the theme files takes, from the collision of its model. The works
    lay a box of that size, which people walk around, under what stands on a floor of the castle. To run after a theme file changed.

.PARAMETER Played
    The modlist.txt of a Mod Organizer 2 profile: the models that its mods replace are read as this player has them. By default the rooms are judged with the
    models of the game alone. A mod that replaces a model also replaces its collision and the names of its shapes.

.PARAMETER Patches
    The collection patches that the player has, without BetterSkystoneCastle- (UniqueTreasures, HearthfireDolls...), or None: the others are left out, and the rooms of
    the Collection Hall that need them are closed. All of them by default, with every room open.

.PARAMETER NoBuild
    The tool is already compiled.

.EXAMPLE
    tools/scenery.ps1 -Cell BSC_CraftingWing

.EXAMPLE
    tools/scenery.ps1 -Cell BSC_CollectionHall -ThemesOnly

.EXAMPLE
    tools/scenery.ps1 -Cell BSC_CollectionHall -Defects -State Theme1 -Patches LovecraftBooks

.EXAMPLE
    tools/scenery.ps1 -Cell 00Skystone -Dump work/dump/Theme2 -State Theme2

.EXAMPLE
    tools/scenery.ps1 -View work/theme2.png -State Theme2

.EXAMPLE
    tools/scenery.ps1 -Sheet work/models.txt -Picture work/models.png

.EXAMPLE
    tools/scenery.ps1 -Defects -Cell BSC_CraftingWing -State Theme2

.EXAMPLE
    tools/scenery.ps1 -Textures
#>
[CmdletBinding(DefaultParameterSetName = 'Check')]
param(
    [string] $DataPath,
    [Parameter(ParameterSetName = 'Check')] [Parameter(ParameterSetName = 'Dump')] [Parameter(ParameterSetName = 'Defects')] [Parameter(ParameterSetName = 'Levels')] [string] $Cell = '*',
    [Parameter(ParameterSetName = 'Check')] [Parameter(ParameterSetName = 'Dump')] [Parameter(ParameterSetName = 'Levels')] [string] $Skip = '-',
    [Parameter(ParameterSetName = 'Check')] [switch] $ThemesOnly,
    [Parameter(ParameterSetName = 'Check')] [Parameter(ParameterSetName = 'Levels')] [switch] $Neighbours,
    [Parameter(ParameterSetName = 'Check')] [string] $ThemesOnlyIn,
    [Parameter(ParameterSetName = 'Dump', Mandatory)] [string] $Dump,
    [Parameter(ParameterSetName = 'View', Mandatory)] [string] $View,
    [Parameter(ParameterSetName = 'Dump', Mandatory)] [Parameter(ParameterSetName = 'View', Mandatory)] [Parameter(ParameterSetName = 'Defects')] [Parameter(ParameterSetName = 'Levels')] [string] $State,
    [Parameter(ParameterSetName = 'Levels', Mandatory)] [switch] $Levels,
    [Parameter(ParameterSetName = 'Sheet', Mandatory)] [string] $Sheet,
    [Parameter(ParameterSetName = 'Sheet', Mandatory)] [string] $Picture,
    [Parameter(ParameterSetName = 'Textures', Mandatory)] [switch] $Textures,
    [Parameter(ParameterSetName = 'Defects', Mandatory)] [switch] $Defects,
    [Parameter(ParameterSetName = 'Defects')] [switch] $All,
    [Parameter(ParameterSetName = 'Solids', Mandatory)] [switch] $Solids,
    [string] $Played,
    [string[]] $Patches,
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
$names = @(Get-ChildItem -LiteralPath $layout.PluginsDir -Directory | Sort-Object Name | ForEach-Object Name)
$rooms = @()
if ($Neighbours) { $rooms += '--neighbours' }
if ($ThemesOnlyIn) { $rooms += '--themes-only-in', $ThemesOnlyIn }
if ($Patches) {
    $installed = @($Patches | Where-Object { $_ -ne 'None' })
    $names = @($names | Where-Object { $_ -eq 'BetterSkystoneCastle' -or $installed -contains $_.Substring('BetterSkystoneCastle-'.Length) })
    $works = Get-Tool -Name 'works' -NoBuild:$NoBuild
    $rooms = @('--rooms', (& dotnet $works rooms @installed))
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$ours = @($names | ForEach-Object { Join-Path $data ($_ + '.esp') })
# Other copies of the masters, installed apart (an ESL version and its original): their files are read last.
$mods = @(Get-ChildItem -LiteralPath $settings.mo2ModsPath -Directory)
$versions = @($masters | ForEach-Object { $master = $_; $mods | ForEach-Object { Join-Path $_.FullName (Split-Path -Leaf $master) } |
            Where-Object { $_ -ne $master -and [IO.File]::Exists($_) } })
if ($Played) {
    # The first line of the list is the mod that wins. Ours is read from -DataPath.
    $winners = @(Get-Content -LiteralPath (Resolve-UserPath $Played) -Encoding UTF8 | Where-Object { $_.StartsWith('+') } | ForEach-Object { Join-Path $settings.mo2ModsPath $_.Substring(1) } |
                Where-Object { [IO.Directory]::Exists((Join-Path $_ 'meshes')) })
    $list = Join-Path ([IO.Path]::GetTempPath()) "bsc-played-$PID.txt"
    [IO.File]::WriteAllLines($list, [string[]]$winners)
    $rooms += @('--played', $list)
}
if ($Textures) { & dotnet $program textures @masters @ours '--versions' @versions @rooms }
elseif ($Levels) { & dotnet $program levels $data $Cell $Skip $(if ($State) { $State } else { '*' }) @masters @ours '--versions' @versions @rooms }
elseif ($Defects) {
    $options = @(if ($All) { '--all' })
    & dotnet $program defects $data $Cell $(if ($State) { $State } else { '*' }) (Join-Path $layout.Root 'work\texture-scale.json') @options @masters @ours '--versions' @versions @rooms
}
elseif ($Solids) {
    $layouts = Join-Path $PSScriptRoot 'works\layouts'
    & dotnet $program solids (Join-Path $layouts 'solids.json') (Join-Path $layouts 'themes') $data @masters @ours '--versions' @versions @rooms
}
elseif ($Sheet) { & dotnet $program sheet (Resolve-UserPath $Sheet) (Resolve-UserPath $Picture) @masters @ours }
elseif ($View) { & dotnet $program view $data (Resolve-UserPath $View) $State @masters @ours '--versions' @versions @rooms }
elseif ($Dump) { & dotnet $program dump $data $Cell $Skip (Resolve-UserPath $Dump) $State @masters @ours '--versions' @versions @rooms }
else {
    $options = @(if ($ThemesOnly) { '--themes-only' })
    & dotnet $program check $data $Cell $Skip @options @masters @ours '--versions' @versions @rooms
}
$code = $LASTEXITCODE
if ($Played) { Remove-Item -LiteralPath $list }
exit $code
