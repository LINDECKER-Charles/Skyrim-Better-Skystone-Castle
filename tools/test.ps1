<#
.SYNOPSIS
    Runs every check that does not need the game to run: repository rules, tests of the tools, and an audit of the plugins.

.DESCRIPTION
    Builds the committed sources into work/test, never into work/Data: the installed mod and what the Creation Kit saved there
    are left alone. Then runs side by side:
    - check-repo: forbidden files, form lists, FormIDs (tools/check-repo.ps1);
    - tools tests: the tools themselves, on made-up plugins (tools/tests);
    - audit: links, doors, script properties, collections, sorting rules, purchases, sections (tools/audit);
    - works: the generator of the works still runs on the current rooms (tools/works.ps1 -Replace -Check);
    - scenery: pieces turned the right way, held by something, within reach, in every state of the decoration themes (tools/scenery.ps1);
      in BSC_CollectionHall, only the pieces of the themes (-ThemesOnly);
    - levels of detail: what goes at each level leaves nothing in the air nor out of reach, and each level costs no more than
      the one before (tools/scenery.ps1 -Levels);
    - textures: each alternate texture of our records gives the number of the shape it names, and glass pieces leave nothing
      opaque; what we place looks like Skyrim (tools/scenery.ps1 -Textures);
    - stand-ins: each model and texture can also be built without the works of other authors (tools/containers.ps1 -WithoutSources);
    - navmesh: people can walk in our rooms as they are now, and through their doors, and the pieces of the themes keep out of their
      way in the castle's cells (tools/navmesh.ps1 -Check);
    - xEdit: its own error check, on each plugin.
    Fails when one of them does. Logs are in work/test/logs.

.PARAMETER WithoutGame
    Only the checks that need neither Skyrim nor the mods: check-repo and the tests of the tools, as in CI.

.PARAMETER Changed
    Before a commit: only what the files changed since -Since can reach (tools/lib/Scope.ps1, docs/WORKFLOW.md). Always: check-repo and the tests of the
    tools. What is left out is listed as SKIPPED. A path that no rule knows brings the whole run back. The whole run stays the one for a release.

.PARAMETER Since
    With -Changed: the revision to compare with, through its merge base with HEAD, main by default. Everything that differs from it counts, committed or not.
    It must have passed the whole run: what was already wrong there, or changed outside the repository (the game, the mods, local.settings.json), is not
    looked for. HEAD: only what is not committed yet, on a branch whose last commit passed.

.PARAMETER Throttle
    How many steps that read the game run side by side: 2 by default, 1 when little memory is left. The tests of the tools, which take about 1 GB, do not count.
    The replay of the works, the biggest step, never runs beside the scenery.

.EXAMPLE
    .\tools\test.ps1

.EXAMPLE
    .\tools\test.ps1 -Changed
#>
[CmdletBinding()]
param([switch] $WithoutGame, [switch] $Changed, [string] $Since = 'main', [ValidateRange(1, 32)] [int] $Throttle = 2)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')
. (Join-Path $PSScriptRoot 'lib\Scope.ps1')

$layout = Get-RepoLayout
$testDir = Join-Path $layout.Root 'work\test'
$logs = Join-Path $testDir 'logs'
$data = Join-Path $testDir 'Data'
$checkDir = Join-Path $testDir 'check'
$clock = [Diagnostics.Stopwatch]::StartNew()
$skipped = @()
$game = -not $WithoutGame
$scope = $null
if (-not $Changed -and $PSBoundParameters.ContainsKey('Since')) { throw '-Since goes with -Changed.' }
if ($Changed -and $game) {
    $changes = @(Get-ChangedPaths -Root $layout.Root -Since $Since)
    $base = Get-ScopeBase -Root $layout.Root -Since $Since
    $scope = Get-TestScope -Changes $changes -Reach { param($records) Get-ChangeReach -Root $layout.Root -Base $base -Records $records }
    $cellsSaid = if ($scope.AllCells) { 'all' } elseif ($scope.Cells.Count) { ($scope.Cells -join ', ') + ' and those joined to them' } else { 'none' }
    $askedFor = @('Audit', 'Textures', 'Navmesh', 'Works', 'Assets' | Where-Object { $scope.$_ })
    Write-Host "test -Changed: $($changes.Count) path(s) since $Since ($($base.Substring(0, 8))). Cells: $cellsSaid. Also: $(if ($askedFor.Count) { $askedFor -join ', ' } else { 'nothing' })."
    $scope.Reasons | Select-Object -First 10 | ForEach-Object { Write-Host "  $_" }
    if ($scope.Reasons.Count -gt 10) { Write-Host "  and $($scope.Reasons.Count - 10) more." }
}
# Whether the run needs a part of what test.ps1 checks: everything, without -Changed.
function Test-Asked([string] $Part) { $game -and (-not $scope -or $scope.$Part) }
$judged = $game -and (-not $scope -or $scope.AllCells -or $scope.Cells.Count -gt 0)
# The scenery, textures, navmesh and the works read the models that we make; the audit only reads the plugins.
$models = $judged -or (Test-Asked 'Textures') -or (Test-Asked 'Navmesh') -or (Test-Asked 'Works')

# xEdit always returns 0: its log tells whether it went to the end, and what it found in our plugins.
function Get-XEditExitCode {
    param([string] $Log)
    $finished = Select-String -LiteralPath $Log -Pattern 'All Done' -Quiet
    $errors = Select-String -LiteralPath $Log -Pattern 'Above errors were found in: .*BetterSkystoneCastle' -Quiet
    if ($finished -and -not $errors) { 0 } else { 1 }
}

function Write-Results {
    param([object[]] $Results)
    foreach ($result in $Results) {
        $state = if ($result.ExitCode -eq 0) { 'ok    ' } else { 'FAILED' }
        Write-Host ('  {0}  {1} ({2} s, {3:N1} GB)' -f $state, $result.Name, $result.Seconds, $result.PeakGB)
    }
    foreach ($result in @($Results | Where-Object { $_.ExitCode -ne 0 })) {
        Write-Host "`n--- $($result.Name): $($result.Log)"
        $lines = @(Get-Content -LiteralPath $result.Log -Encoding UTF8 | Where-Object { $_.Trim() })
        $telling = @($lines | Where-Object { $_ -match 'PROBLEM|FAILED|\[FAIL\]|::error::|ERROR ->|errors were found|: error ' })
        $(if ($telling.Count -gt 0) { $telling } else { $lines }) | Select-Object -Last 40 | ForEach-Object { Write-Host $_ }
    }
}

function Exit-OnFailure {
    param([object[]] $Results)
    $failed = @($Results | Where-Object { $_.ExitCode -ne 0 })
    if ($failed.Count -eq 0) { return }
    Write-Host "`ntest: $($failed.Count) of $($Results.Count) checks FAILED."
    exit 1
}

$prepare = @(@{ Name = 'tools build'; File = 'dotnet'; Arguments = @('build', (Join-Path $PSScriptRoot 'tests'), '-c', 'Release', '--nologo', '-v', 'quiet') })
if ($game) { $settings = Get-LocalSettings -Required 'gamePath', 'mo2ModsPath', 'spriggitPath', 'papyrusCompilerPath', 'castlePluginPath' }
if ($models -or (Test-Asked 'Audit')) { $prepare += New-ScriptStep 'plugins and scripts build' (Join-Path $PSScriptRoot 'build.ps1') @('-OutputPath', $data, '-WithoutContainers') }
$built = @(Invoke-Parallel -Steps $prepare -LogDir $logs -Throttle $Throttle -Watch)
$peak = $script:PeakGB
if ($models -and @($built | Where-Object { $_.ExitCode -ne 0 }).Count -eq 0) {
    # After the tools: compiling the same one twice at once fails.
    $built += @(Invoke-Parallel -Steps (New-ScriptStep 'containers build' (Join-Path $PSScriptRoot 'containers.ps1') @('-DataPath', $data, '-NoBuild')) -LogDir $logs -Watch)
    $peak = [Math]::Max($peak, $script:PeakGB)
}
Write-Results $built
Exit-OnFailure $built
foreach ($result in @($built | Where-Object { $_.Name -eq 'containers build' })) {
    $skipped += @(Select-String -LiteralPath $result.Log -Pattern '^FALLBACK (.+)$' -Encoding UTF8 | ForEach-Object { "source missing, the base game stands in: $($_.Matches[0].Groups[1].Value)" })
}

$steps = @(@(
        New-ScriptStep 'check-repo' (Join-Path $PSScriptRoot 'check-repo.ps1')
        New-ScriptStep 'check-repo tests' (Join-Path $PSScriptRoot 'tests\check-repo.tests.ps1')
        New-ScriptStep 'assets tests' (Join-Path $PSScriptRoot 'tests\assets.tests.ps1')
        New-ScriptStep 'release tests' (Join-Path $PSScriptRoot 'tests\release.tests.ps1')
        New-ScriptStep 'scope tests' (Join-Path $PSScriptRoot 'tests\scope.tests.ps1')
        New-ScriptStep 'papyrus tests' (Join-Path $PSScriptRoot 'tests\papyrus.tests.ps1')
        New-ScriptStep 'replay tests' (Join-Path $PSScriptRoot 'tests\replay.tests.ps1')
        @{ Name = 'tools tests'; File = 'dotnet'; Arguments = @('test', (Join-Path $PSScriptRoot 'tests'), '-c', 'Release', '--no-build', '--nologo') }
    ) | ForEach-Object { $_.Light = $true; $_ })
if ($game) {
    # Adds a step, or says that -Changed leaves it out.
    function Add-Step([bool] $Asked, [string] $Name, [string] $Script, [string[]] $Arguments, [string] $NotBeside = '') {
        if (-not $Asked) { $script:skipped += "$Name`: nothing it reads changed since $Since (-Changed)"; return }
        $step = New-ScriptStep $Name (Join-Path $PSScriptRoot $Script) $Arguments
        $step.NotBeside = $NotBeside
        $script:steps += $step
    }
    $hall = 'BSC_CollectionHall'
    $rooms = @(if ($scope -and -not $scope.AllCells) { $scope.Cells })
    $where = @('-NoBuild', '-DataPath', $data)
    $scenery = '^(scenery|levels of detail)'
    if ($rooms.Count) {
        # The changed cells and those joined to them, the hall among them judged on the pieces of its themes, as in the step of its own.
        $where += '-Cell', ($rooms -join ','), '-Neighbours'
        $skipped += "scenery and levels of detail of the cells that nothing joins to $($rooms -join ', ') (-Changed)"
    }
    # The longest first.
    Add-Step $judged 'levels of detail' 'scenery.ps1' (@('-Levels') + $where)
    if ($rooms.Count) { Add-Step $true 'scenery' 'scenery.ps1' (@('-ThemesOnlyIn', $hall) + $where) }
    else {
        Add-Step $judged 'scenery' 'scenery.ps1' (@('-Skip', $hall) + $where)
        Add-Step $judged "scenery of the themes in $hall" 'scenery.ps1' (@('-Cell', $hall, '-ThemesOnly') + $where)
    }
    Add-Step (Test-Asked 'Navmesh') 'navmesh' 'navmesh.ps1' @('-Check', '-NoBuild', '-DataPath', $data)
    $plugins = @(Get-ChildItem -LiteralPath $layout.PluginsDir -Directory | ForEach-Object { Join-Path $data ($_.Name + '.esp') })
    if (Test-Asked 'Audit') {
        Update-CheckFolder -Path $checkDir -Plugins $plugins -Settings $settings
        $steps += @{ Name = 'audit'; File = 'dotnet'; Arguments = @((Join-Path $PSScriptRoot 'audit\bin\Release\net9.0\audit.dll'), $checkDir, $layout.PapyrusSource, (Join-Path $PSScriptRoot 'works\formkeys.json')) }
    }
    else { $skipped += "audit: nothing it reads changed since $Since (-Changed)" }
    Add-Step (Test-Asked 'Textures') 'textures' 'scenery.ps1' @('-Textures', '-NoBuild', '-DataPath', $data)
    Add-Step (Test-Asked 'Assets') 'stand-ins' 'containers.ps1' @('-WithoutSources', '-NoBuild')
    # The biggest one goes after those it must not run beside; only the small dumps of xEdit are left to take its place.
    Add-Step (Test-Asked 'Works') 'works' 'works.ps1' @('-Replace', '-Check', '-NoBuild', '-DataPath', $data) $scenery
    $skipped += 'scenery of the own pieces of BSC_CollectionHall (most of its models have no line in tools/scenery/models.json yet; the pieces of the themes are judged)'

    $xDump = Get-OptionalSetting $settings 'xDumpPath' ''
    if ($xDump) {
        Assert-File $xDump 'xDump (xDumpPath)'
        $checked = @($plugins | ForEach-Object { Split-Path -Leaf $_ } | Where-Object { -not $scope -or $scope.Plugins -contains '*' -or $scope.Plugins -contains [IO.Path]::GetFileNameWithoutExtension($_) })
        if ($checked.Count -lt $plugins.Count) { $skipped += "xEdit of $($plugins.Count - $checked.Count) plugin(s): neither they nor their master changed since $Since (-Changed)" }
        $steps += @($checked | ForEach-Object {
                @{ Name = "xEdit $_"; File = $xDump; Arguments = @('-SSE', '-check', "-d:$checkDir\", (Join-Path $checkDir $_)) }
            })
    }
    else { $skipped += 'xEdit (xDumpPath is not set in local.settings.json)' }
}
else { $skipped += 'audit, works, scenery, levels of detail, textures, stand-ins, navmesh and xEdit (-WithoutGame)' }

$results = @(Invoke-Parallel -Steps $steps -LogDir $logs -Throttle $Throttle -Watch)
$peak = [Math]::Max($peak, $script:PeakGB)
foreach ($result in @($results | Where-Object { $_.Name -like 'xEdit *' -and $_.ExitCode -eq 0 })) { $result.ExitCode = Get-XEditExitCode $result.Log }
Write-Results $results
# A model that no installed mod ships is not checked: say so even when everything passed.
foreach ($result in @($results | Where-Object { $_.Name -eq 'textures' -and (Test-Path -LiteralPath $_.Log) })) {
    $skipped += @(Get-Content -LiteralPath $result.Log -Encoding UTF8 | Where-Object { $_ -like 'SKIPPED *' } | ForEach-Object { 'textures of ' + $_.Substring(8) })
}
$skipped | ForEach-Object { Write-Host "  SKIPPED $_" }
Exit-OnFailure ($built + $results)

Write-Host "`ntest: $($built.Count + $results.Count) checks passed, $($skipped.Count) skipped, in $([int]$clock.Elapsed.TotalSeconds) s. Peak of memory: $('{0:N1}' -f $peak) GB."
