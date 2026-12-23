<#
.SYNOPSIS
    Fills the stands of the showroom again from the theme files, in a draft, and checks the whole room in the three themes.

.DESCRIPTION
    To run after a theme file changed. Needs work/Data as built by tools/build.ps1, and leaves the plugins and the FormIDs as they are:
    tools/works.ps1 -Replace writes them for good.
    1. Judges the samples of each element: a wrong one is named, with its stand and what to change (tools/works/README.md, Samples).
    2. Audits the draft: pieces, glass, lights and ledgers of each stand (tools/audit).
    3. Checks how every piece of the room stands, in every theme (tools/scenery).
    4. Writes the navigation meshes of the draft and checks them (tools/navmesh).
    5. Writes what each theme shows in the room under work/showroom/dump, one folder per theme, for the renders.
    Goes through all of them, then fails when one found something.

.PARAMETER Samples
    Only the first check: what the author of a theme needs while writing it.

.PARAMETER Theme
    Tells only the samples of this theme, by key: Hunters, Imperial or Dwemer.

.EXAMPLE
    tools/showroom.ps1 -Samples -Theme Dwemer

.EXAMPLE
    tools/showroom.ps1
#>
[CmdletBinding()]
param([switch] $Samples, [string] $Theme)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$Room = 'BSC_Showroom'
$settings = Get-LocalSettings -Required 'gamePath', 'mo2ModsPath', 'castlePluginPath'
$layout = Get-RepoLayout
$plugin = Join-Path $layout.WorkData 'BetterSkystoneCastle.esp'
Assert-File $plugin 'Main plugin. Run tools/build.ps1 first'
$themes = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'works\layouts\themes') -File -Filter '*.json' | ForEach-Object { $_.BaseName })
if ($Theme -and $themes -notcontains $Theme) { throw "No theme $Theme. There are: $($themes -join ', ')" }

$work = Join-Path $layout.Root 'work\showroom'
New-Item -ItemType Directory -Force -Path (Join-Path $work 'formkeys') | Out-Null
$failed = New-Object System.Collections.Generic.List[string]

# The files that the pieces of the themes need: how much room they take, and their bounds.
& (Join-Path $PSScriptRoot 'scenery.ps1') -Solids
if ($LASTEXITCODE -ne 0) { throw 'The sizes of the pieces of the themes could not be read.' }

$keys = Join-Path $PSScriptRoot 'works\formkeys'
$draftKeys = Join-Path $work 'formkeys.json'
Copy-Item -LiteralPath "$keys.json" -Destination $draftKeys -Force
Get-ChildItem -LiteralPath $keys -File -Filter '*.json' | Copy-Item -Destination (Join-Path $work 'formkeys') -Force
$works = Get-Tool 'works'
$said = @(& dotnet $works apply (Join-Path $settings.gamePath 'Data') $settings.castlePluginPath $plugin (Join-Path $work 'BetterSkystoneCastle.esp') $draftKeys '--replace')
if ($LASTEXITCODE -ne 0) {
    $said | Select-Object -Last 20 | Write-Host
    throw 'works failed before the stands were filled: see the refusal above.'
}
$said | Where-Object { $_ -like "showroom of $(if ($Theme) { $Theme } else { '*' }): *" } | Write-Host
$faults = @($said | Where-Object { $_ -like 'SAMPLE *' -and (-not $Theme -or $_ -like "* $Theme.*") })
$faults | Write-Host
Write-Host "samples: $($faults.Count) problem(s)"
if ($faults.Count -gt 0) { $failed.Add('samples') }

if (-not $Samples) {
    try { & (Join-Path $PSScriptRoot 'works.ps1') -Replace -Check -NoBuild | Where-Object { $_ -like 'PROBLEM*' -or $_ -like 'audit:*' } | Write-Host }
    catch { Write-Host $_.Exception.Message; $failed.Add('audit') }

    # The draft with our own models beside it, as in work/Data: the tool looks for them next to the plugins.
    $draft = Join-Path $work 'Data'
    New-Item -ItemType Directory -Force -Path $draft | Out-Null
    foreach ($folder in 'meshes', 'textures') {
        $source = Join-Path $layout.WorkData $folder
        $link = Join-Path $draft $folder
        if ((Test-Path -LiteralPath $source) -and -not (Test-JunctionTo -Path $link -Target $source)) { New-Item -ItemType Junction -Path $link -Value $source | Out-Null }
    }
    Get-ChildItem -LiteralPath (Join-Path $layout.Root 'work\works\check') -File -Filter 'BetterSkystoneCastle*.esp' | Copy-Item -Destination $draft -Force
    & (Join-Path $PSScriptRoot 'scenery.ps1') -Cell $Room -DataPath $draft -NoBuild
    if ($LASTEXITCODE -ne 0) { $failed.Add('scenery') }

    # Written into the draft alone, with its own FormIDs.
    $meshKeys = Join-Path $work 'navmesh-formkeys.json'
    Copy-Item -LiteralPath (Join-Path $layout.Root 'work\works\formkeys.json') -Destination $meshKeys -Force
    try {
        & (Join-Path $PSScriptRoot 'navmesh.ps1') -DataPath $draft -KeyFile $meshKeys | Out-Null
        & (Join-Path $PSScriptRoot 'navmesh.ps1') -Check -DataPath $draft -KeyFile $meshKeys -NoBuild
        if ($LASTEXITCODE -ne 0) { $failed.Add('navmesh') }
    }
    catch { Write-Host $_.Exception.Message; $failed.Add('navmesh') }

    foreach ($number in 1..$themes.Count) {
        & (Join-Path $PSScriptRoot 'scenery.ps1') -Cell $Room -Dump (Join-Path $work "dump\Theme$number") -State "Theme$number" -DataPath $draft -NoBuild
        if ($LASTEXITCODE -ne 0) { $failed.Add("dump of Theme$number") }
    }
}

if ($failed.Count -gt 0) {
    Write-Host "showroom: to correct: $($failed -join ', ')"
    exit 1
}
Write-Host 'showroom: 0 problem(s)'
exit 0
