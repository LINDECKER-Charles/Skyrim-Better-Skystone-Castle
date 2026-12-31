<#
.SYNOPSIS
    Replays the works after a change of their layouts, judges the rooms given, and writes the plugins back to plugins/ when nothing is wrong.

.DESCRIPTION
    The loop of a fix in a room, in one command:
    1. -Refit: tools/refit.ps1, which edits the text of the plugins.
    2. The tools and the plugins are built (tools/build.ps1 -WithoutContainers). Never left out: tools/works.ps1 -Replace starts from the plugin in work/Data, and
       an older one there would bring the former places back into plugins/.
    3. tools/works.ps1 -Replace: the replay, its comparison, its audit and the navigation meshes.
    4. Of the rooms alone: the scenery and the levels of detail, then the defects, and the scenery with the models of -Played.
    5. tools/sync.ps1 -Force, only when all of them found nothing. What -Played finds is said, but stops nothing: the mods of a player bring heavier
       models, that go over the budget of a room without a fault of ours.
    Stops at the first step that fails and returns its exit code; plugins/ then only has what -Refit wrote. Logs are in work/logs/replay.

    What was changed in the Creation Kit and not synced yet is lost: sync first. Before the commit: tools/test.ps1 -Changed.

.PARAMETER Cell
    The rooms to judge, by EditorID, several by commas.

.PARAMETER Refit
    Refits the crafting wing first, after a change of tools/works/layouts/wing/refit.json.

.PARAMETER Played
    The modlist.txt of a Mod Organizer 2 profile: also judges the scenery of the rooms with the models that its mods replace.

.PARAMETER Throttle
    How many judgments run side by side: 2, or 1 when little memory is left. Each one takes 3 to 4.5 GB.

.EXAMPLE
    .\tools\replay.ps1 -Cell BSC_CraftingWing
#>
[CmdletBinding()]
param([Parameter(Mandatory)] [string[]] $Cell, [switch] $Refit, [string] $Played, [ValidateRange(1, 2)] [int] $Throttle = 2)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$layout = Get-RepoLayout
$clock = [Diagnostics.Stopwatch]::StartNew()
$script:peak = 0.0

# Runs steps side by side, says how long each one took, and stops everything when one of them failed, $Advice aside.
function Invoke-Steps([object[]] $Steps, [string] $Advice = '') {
    $results = @(Invoke-Parallel -Steps $Steps -LogDir (Join-Path $layout.Root 'work\logs\replay') -Throttle $Throttle -Watch)
    $script:peak = [Math]::Max($script:peak, $script:PeakGB)
    foreach ($result in $results) {
        $state = if ($result.ExitCode -eq 0) { 'ok    ' } else { 'FAILED' }
        Write-Host ('  {0}  {1} ({2} s, {3:N1} GB)' -f $state, $result.Name, $result.Seconds, $result.PeakGB)
    }
    $failed = @($results | Where-Object { $_.ExitCode -ne 0 })
    foreach ($result in $failed) {
        Write-Host "`n--- $($result.Name): $($result.Log)"
        $lines = @(Get-Content -LiteralPath $result.Log -Encoding UTF8 | Where-Object { $_.Trim() })
        $telling = @($lines | Where-Object { $_ -match '^(PROBLEM|DEFECT) |: error ' })
        $(if ($telling.Count -gt 0) { $telling } else { $lines }) | Select-Object -Last 40 | ForEach-Object { Write-Host $_ }
    }
    $failed = @($failed | Where-Object { $_.Name -ne $Advice })
    if ($failed.Count -eq 0) { return }
    Write-Host "`nreplay: stopped after $([int]$clock.Elapsed.TotalSeconds) s, plugins/ was not written back."
    exit $failed[0].ExitCode
}
function New-Step([string] $Name, [string] $Script, [string[]] $Arguments = @()) { New-ScriptStep $Name (Join-Path $PSScriptRoot $Script) $Arguments }

# A name that no plugin has would be judged as a room without a problem.
$known = @(Get-ChildItem -Path (Join-Path $layout.PluginsDir '*\Cells\*\*\*') -Directory | ForEach-Object { $_.Name -replace ' - [0-9A-F]{6}_.*$', '' } | Select-Object -Unique)
$rooms = @($Cell | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$unknown = @($rooms | Where-Object { $known -cnotcontains $_ })
if ($rooms.Count -eq 0 -or $unknown.Count -gt 0) { throw "Not a cell of the plugins: $($unknown -join ', '). They are: $(($known | Sort-Object) -join ', ')." }
if ($Refit) { Assert-File (Join-Path $PSScriptRoot 'refit.ps1') 'The refit of the crafting wing' }
if ($Played) { Assert-File $Played 'The list of the mods (-Played)' }
Assert-Directory $layout.WorkData 'work/Data (tools/setup-dev.ps1)'

if ($Refit) { Invoke-Steps (New-Step 'refit' 'refit.ps1') }
Invoke-Steps @(
    # The tests bring every tool with them: each one is compiled once.
    @{ Name = 'tools build'; File = 'dotnet'; Arguments = @('build', (Join-Path $PSScriptRoot 'tests'), '-c', 'Release', '--nologo', '-v', 'quiet') }
    New-Step 'build' 'build.ps1' '-WithoutContainers'
)
Invoke-Steps (New-Step 'works' 'works.ps1' @('-Replace', '-NoBuild'))
$where = @('-NoBuild', '-Cell', ($rooms -join ','))
Invoke-Steps @(
    New-Step 'levels of detail' 'scenery.ps1' (@('-Levels') + $where)
    New-Step 'scenery' 'scenery.ps1' (@('-ThemesOnlyIn', 'BSC_CollectionHall') + $where)
)
$asPlayed = @(if ($Played) { New-Step 'scenery as played' 'scenery.ps1' (@('-ThemesOnlyIn', 'BSC_CollectionHall', '-Played', $Played) + $where) })
Invoke-Steps (@(New-Step 'defects' 'scenery.ps1' (@('-Defects') + $where)) + $asPlayed) -Advice 'scenery as played'
Invoke-Steps (New-Step 'sync' 'sync.ps1' '-Force')
Write-Host ("`nreplay: {0} judged without a problem, plugins/ written, in {1} s. Peak of memory: {2:N1} GB. Next: tools/test.ps1 -Changed." -f ($rooms -join ', '), [int]$clock.Elapsed.TotalSeconds, $script:peak)
