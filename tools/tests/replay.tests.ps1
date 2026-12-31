<#
.SYNOPSIS
    Tests of the order of tools/replay.ps1 and of where it stops, in a temporary repository whose tools only say that they ran.

.DESCRIPTION
    No test framework, as tools/tests/check-repo.tests.ps1. Needs neither the game nor the .NET SDK.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../lib/Common.ps1')

$script:passed = 0
$script:failed = 0
$sandbox = Join-Path ([IO.Path]::GetTempPath()) "bsc-replay-tests-$([guid]::NewGuid().ToString('N'))"

function Test-That {
    param([string] $Name, [scriptblock] $Body)
    try { & $Body; $script:passed++ }
    catch { $script:failed++; Write-Host "[FAIL] $Name`n       $($_.Exception.Message)" }
}

function Assert-Equal {
    param($Expected, $Actual)
    if ("$Expected" -cne "$Actual") { throw "expected '$Expected', got '$Actual'" }
}

# Replays with these arguments, the step named $Fails returning 3. Gives the exit code, then the steps that ran, one at a time.
function Invoke-Replay {
    param([string[]] $Arguments, [string] $Fails = 'none')
    $repo = Join-Path $sandbox ([guid]::NewGuid().ToString('N'))
    $tools = Join-Path $repo 'tools'
    New-Item -ItemType Directory -Force -Path (Join-Path $tools 'lib'), (Join-Path $repo 'work/Data'), (Join-Path $repo 'plugins/BetterSkystoneCastle/Cells/6/3/BSC_Room - 010000_BetterSkystoneCastle.esp') | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../replay.ps1') -Destination $tools
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../lib/Common.ps1') -Destination (Join-Path $tools 'lib')
    # Each tool writes its name and its switches.
    foreach ($name in 'refit', 'build', 'works', 'scenery', 'sync') {
        [IO.File]::WriteAllText((Join-Path $tools "$name.ps1"), @"
`$said = (@('$name') + @(`$args | Where-Object { `$_ -like '-*' -and `$_ -notin '-NoBuild', '-Cell', '-ThemesOnlyIn' })) -join ' '
[IO.File]::AppendAllText('$repo\ran.txt', "`$said;")
if (`$said -eq '$Fails') { exit 3 }
exit 0
"@)
    }
    [IO.File]::WriteAllText((Join-Path $repo 'dotnet.cmd'), "@exit /b 0`r`n")
    [IO.File]::WriteAllText((Join-Path $repo 'modlist.txt'), '+A mod')
    $path = $env:PATH
    $env:PATH = "$repo;$path"
    try { $result = Invoke-Parallel -Steps (New-ScriptStep 'replay' (Join-Path $tools 'replay.ps1') (@($Arguments | ForEach-Object { $_ -replace '^modlist$', "$repo\modlist.txt" }) + '-Throttle', '1')) -LogDir (Join-Path $repo 'logs') }
    finally { $env:PATH = $path }
    $ran = Join-Path $repo 'ran.txt'
    "$($result.ExitCode) $(if (Test-Path -LiteralPath $ran) { [IO.File]::ReadAllText($ran) })"
}

try {
    Test-That 'the plugins are built before the works, and written back last' {
        Assert-Equal '0 build -WithoutContainers;works -Replace;scenery -Levels;scenery;scenery -Defects;sync -Force;' (Invoke-Replay '-Cell', 'BSC_Room')
    }
    Test-That 'the refit comes before the build' {
        Assert-Equal '0 refit;build -WithoutContainers;works -Replace;scenery -Levels;scenery;scenery -Defects;sync -Force;' (Invoke-Replay '-Cell', 'BSC_Room', '-Refit')
    }
    Test-That 'a build that fails: no replay' {
        Assert-Equal '3 build -WithoutContainers;' (Invoke-Replay '-Cell', 'BSC_Room' -Fails 'build -WithoutContainers')
    }
    Test-That 'a replay that fails: nothing is judged nor written back' {
        Assert-Equal '3 build -WithoutContainers;works -Replace;' (Invoke-Replay '-Cell', 'BSC_Room' -Fails 'works -Replace')
    }
    Test-That 'a room with a problem, a level or a defect: nothing is written back' {
        Assert-Equal '3 build -WithoutContainers;works -Replace;scenery -Levels;scenery;' (Invoke-Replay '-Cell', 'BSC_Room' -Fails 'scenery')
        Assert-Equal '3 build -WithoutContainers;works -Replace;scenery -Levels;scenery;' (Invoke-Replay '-Cell', 'BSC_Room' -Fails 'scenery -Levels')
        Assert-Equal '3 build -WithoutContainers;works -Replace;scenery -Levels;scenery;scenery -Defects;' (Invoke-Replay '-Cell', 'BSC_Room' -Fails 'scenery -Defects')
    }
    Test-That 'what the mods of a player change stops nothing' {
        Assert-Equal '0 build -WithoutContainers;works -Replace;scenery -Levels;scenery;scenery -Defects;scenery -Played;sync -Force;' (Invoke-Replay '-Cell', 'BSC_Room', '-Played', 'modlist' -Fails 'scenery -Played')
    }
    Test-That 'a room that no plugin has is refused before anything runs' {
        Assert-Equal '1 ' (Invoke-Replay '-Cell', 'BSC_Romo')
    }
}
finally { if (Test-Path -LiteralPath $sandbox) { Remove-Item -LiteralPath $sandbox -Recurse -Force } }

Write-Host "replay tests: $script:passed passed, $script:failed failed."
if ($script:failed -gt 0) { exit 1 }
