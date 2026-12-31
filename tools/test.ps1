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
    Only what the files changed since -Since can reach (tools/lib/Scope.ps1): the scenery and the levels of detail of the cells that changed and of
    the cells joined to them (doors, enable parents, links, script properties), the xEdit check of the plugins that changed, the stand-ins when a recipe changed, the replay of the works
    when a plugin or the works changed. Always: the builds, check-repo, the tests of the tools, the audit, the textures and navmesh. A path that
    no rule knows brings the whole run back. For a fix on the way; the whole run stays the one for a merge or a release.

.PARAMETER Since
    With -Changed: the revision to compare with, through its merge base with HEAD. main by default: everything the branch changed, committed or not.

.PARAMETER Throttle
    How many checks run side by side, 6 by default. Each step of the game takes 3 to 7 GB of memory: 1 on a machine that others share.

.EXAMPLE
    .\tools\test.ps1

.EXAMPLE
    .\tools\test.ps1 -Changed
#>
[CmdletBinding()]
param([switch] $WithoutGame, [switch] $Changed, [string] $Since = 'main', [ValidateRange(1, 32)] [int] $Throttle = 6)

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
$scope = $null
if ($Changed -and -not $WithoutGame) {
    $scope = Get-TestScope -Changes @(Get-ChangedPaths -Root $layout.Root -Since $Since)
    if ($scope.Full) {
        Write-Host "test -Changed: the whole run, because of $($scope.Reasons.Count) path(s):"
        $scope.Reasons | Select-Object -First 10 | ForEach-Object { Write-Host "  $_" }
        $scope = $null
    }
    else {
        $cellsSaid = if ($scope.AllCells) { 'all' } elseif ($scope.Cells.Count) { $scope.Cells -join ', ' } else { 'none' }
        $pluginsSaid = if ($scope.Plugins.Count) { $scope.Plugins -join ', ' } else { 'none' }
        Write-Host "test -Changed since $Since`: cells $cellsSaid; plugins $pluginsSaid; stand-ins $($scope.Assets); works $($scope.Works)"
    }
}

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
        Write-Host ('  {0}  {1} ({2} s)' -f $state, $result.Name, $result.Seconds)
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
if (-not $WithoutGame) {
    $settings = Get-LocalSettings -Required 'gamePath', 'mo2ModsPath', 'spriggitPath', 'papyrusCompilerPath', 'castlePluginPath'
    $prepare += New-ScriptStep 'plugins and scripts build' (Join-Path $PSScriptRoot 'build.ps1') @('-OutputPath', $data, '-WithoutContainers')
}
$built = @(Invoke-Parallel -Steps $prepare -LogDir $logs -Throttle $Throttle)
if (-not $WithoutGame -and @($built | Where-Object { $_.ExitCode -ne 0 }).Count -eq 0) {
    # After the tools: compiling the same one twice at once fails.
    $built += @(Invoke-Parallel -Steps (New-ScriptStep 'containers build' (Join-Path $PSScriptRoot 'containers.ps1') @('-DataPath', $data, '-NoBuild')) -LogDir $logs)
}
Write-Results $built
Exit-OnFailure $built
foreach ($result in @($built | Where-Object { $_.Name -eq 'containers build' })) {
    $skipped += @(Select-String -LiteralPath $result.Log -Pattern '^FALLBACK (.+)$' -Encoding UTF8 | ForEach-Object { "source missing, the base game stands in: $($_.Matches[0].Groups[1].Value)" })
}

$steps = @(
    New-ScriptStep 'check-repo' (Join-Path $PSScriptRoot 'check-repo.ps1')
    New-ScriptStep 'check-repo tests' (Join-Path $PSScriptRoot 'tests\check-repo.tests.ps1')
    New-ScriptStep 'assets tests' (Join-Path $PSScriptRoot 'tests\assets.tests.ps1')
    New-ScriptStep 'release tests' (Join-Path $PSScriptRoot 'tests\release.tests.ps1')
    New-ScriptStep 'scope tests' (Join-Path $PSScriptRoot 'tests\scope.tests.ps1')
    New-ScriptStep 'papyrus tests' (Join-Path $PSScriptRoot 'tests\papyrus.tests.ps1')
    @{ Name = 'tools tests'; File = 'dotnet'; Arguments = @('test', (Join-Path $PSScriptRoot 'tests'), '-c', 'Release', '--no-build', '--nologo') }
)
if (-not $WithoutGame) {
    $plugins = @(Get-ChildItem -LiteralPath $layout.PluginsDir -Directory | ForEach-Object { Join-Path $data ($_.Name + '.esp') })
    Update-CheckFolder -Path $checkDir -Plugins $plugins -Settings $settings
    $steps += @{ Name = 'audit'; File = 'dotnet'; Arguments = @((Join-Path $PSScriptRoot 'audit\bin\Release\net9.0\audit.dll'), $checkDir, $layout.PapyrusSource, (Join-Path $PSScriptRoot 'works\formkeys.json')) }
    $hall = 'BSC_CollectionHall'
    $rooms = @(if ($scope -and -not $scope.AllCells) { $scope.Cells })
    $roomsArguments = @(if ($rooms.Count) { '-Cell', ($rooms -join ','), '-Neighbours' })
    $unchanged = "unchanged since $Since (-Changed)"
    if (-not $scope -or $scope.Works) { $steps += New-ScriptStep 'works' (Join-Path $PSScriptRoot 'works.ps1') @('-Replace', '-Check', '-NoBuild', '-DataPath', $data) }
    else { $skipped += "works: neither the plugins nor the works $unchanged" }

    if ($rooms.Count) {
        # The changed cells and those joined to them, the hall among them judged on the pieces of its themes, as in the step of its own.
        $steps += New-ScriptStep 'scenery' (Join-Path $PSScriptRoot 'scenery.ps1') (@('-ThemesOnlyIn', $hall, '-NoBuild', '-DataPath', $data) + $roomsArguments)
    }
    elseif (-not $scope -or $scope.AllCells) {
        $steps += New-ScriptStep 'scenery' (Join-Path $PSScriptRoot 'scenery.ps1') @('-Skip', $hall, '-NoBuild', '-DataPath', $data)
        $steps += New-ScriptStep "scenery of the themes in $hall" (Join-Path $PSScriptRoot 'scenery.ps1') @('-Cell', $hall, '-ThemesOnly', '-NoBuild', '-DataPath', $data)
    }
    else { $skipped += "scenery: no cell $unchanged" }
    if (-not $scope -or $scope.AllCells -or $rooms.Count) {
        $steps += New-ScriptStep 'levels of detail' (Join-Path $PSScriptRoot 'scenery.ps1') (@('-Levels', '-NoBuild', '-DataPath', $data) + $roomsArguments)
    }
    else { $skipped += "levels of detail: no cell $unchanged" }
    if ($rooms.Count) { $skipped += "scenery and levels of detail of the cells that nothing joins to $($rooms -join ', '): $unchanged" }
    $steps += New-ScriptStep 'textures' (Join-Path $PSScriptRoot 'scenery.ps1') @('-Textures', '-NoBuild', '-DataPath', $data)
    if (-not $scope -or $scope.Assets) { $steps += New-ScriptStep 'stand-ins' (Join-Path $PSScriptRoot 'containers.ps1') @('-WithoutSources', '-NoBuild') }
    else { $skipped += "stand-ins: no recipe $unchanged" }
    $steps += New-ScriptStep 'navmesh' (Join-Path $PSScriptRoot 'navmesh.ps1') @('-Check', '-NoBuild', '-DataPath', $data)
    $skipped += 'scenery of the own pieces of BSC_CollectionHall (most of its models have no line in tools/scenery/models.json yet; the pieces of the themes are judged)'

    $xDump = Get-OptionalSetting $settings 'xDumpPath' ''
    if ($xDump) {
        Assert-File $xDump 'xDump (xDumpPath)'
        $checked = @($plugins | ForEach-Object { Split-Path -Leaf $_ } | Where-Object { -not $scope -or $scope.Plugins -contains [IO.Path]::GetFileNameWithoutExtension($_) })
        if ($scope -and $checked.Count -lt $plugins.Count) { $skipped += "xEdit of $($plugins.Count - $checked.Count) plugin(s): $unchanged" }
        $steps += @($checked | ForEach-Object {
                @{ Name = "xEdit $_"; File = $xDump; Arguments = @('-SSE', '-check', "-d:$checkDir\", (Join-Path $checkDir $_)) }
            })
    }
    else { $skipped += 'xEdit (xDumpPath is not set in local.settings.json)' }
}
else { $skipped += 'audit, works and xEdit (-WithoutGame)' }

$results = @(Invoke-Parallel -Steps $steps -LogDir $logs -Throttle $Throttle)
foreach ($result in @($results | Where-Object { $_.Name -like 'xEdit *' -and $_.ExitCode -eq 0 })) { $result.ExitCode = Get-XEditExitCode $result.Log }
Write-Results $results
# A model that no installed mod ships is not checked: say so even when everything passed.
foreach ($result in @($results | Where-Object { $_.Name -eq 'textures' -and (Test-Path -LiteralPath $_.Log) })) {
    $skipped += @(Get-Content -LiteralPath $result.Log -Encoding UTF8 | Where-Object { $_ -like 'SKIPPED *' } | ForEach-Object { 'textures of ' + $_.Substring(8) })
}
$skipped | ForEach-Object { Write-Host "  SKIPPED $_" }
Exit-OnFailure ($built + $results)

Write-Host "`ntest: $($built.Count + $results.Count) checks passed, $($skipped.Count) skipped, in $([int]$clock.Elapsed.TotalSeconds) s."
