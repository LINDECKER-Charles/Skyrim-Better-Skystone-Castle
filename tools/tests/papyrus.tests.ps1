<#
.SYNOPSIS
    Tests of when tools/build.ps1 compiles the Papyrus scripts again (tools/lib/Papyrus.ps1), with a made-up compiler in a temporary folder.

.DESCRIPTION
    No test framework, as tools/tests/check-repo.tests.ps1. Works on Windows PowerShell 5.1 and PowerShell 7.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../lib/Common.ps1')
. (Join-Path $PSScriptRoot '../lib/Papyrus.ps1')

$script:passed = 0
$script:failed = 0
$sandbox = Join-Path ([IO.Path]::GetTempPath()) "bsc-papyrus-tests-$([guid]::NewGuid().ToString('N'))"

# Each test starts from two scripts, one that uses the other, a stub and a source of the game, compiled once.
function Test-That {
    param([string] $Name, [scriptblock] $Body)
    try {
        $script:folder = Join-Path $sandbox ([guid]::NewGuid().ToString('N'))
        $script:build = @{ Stamp = Join-Path $folder 'stamps/Scripts.sha256'; Compiler = Join-Path $folder 'compiler.cmd'; WorkDir = Join-Path $folder 'work' }
        foreach ($part in 'Source', 'Stubs', 'Game', 'Output') {
            $script:build[$part] = Join-Path $folder $part
            New-Item -ItemType Directory -Force -Path $build[$part] | Out-Null
        }
        Write-Text 'Source/BSC_Chest.psc' 'Scriptname BSC_Chest extends Chest'
        Write-Text 'Source/BSC_Sorter.psc' 'Scriptname BSC_Sorter; uses BSC_Chest and OtherMod'
        Write-Text 'Stubs/OtherMod.psc' 'Scriptname OtherMod'
        Write-Text 'Game/Chest.psc' 'Scriptname Chest'
        # A program, as the real one: it cannot be the .ps1 itself.
        Write-Text 'compiler.cmd' "@powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0compiler.ps1`" %*`r`n@exit /b %ERRORLEVEL%`r`n"
        # As the real one with -all: each script of the source folder, into the folder of -o. A script that says 'error' fails after the first .pex.
        Write-Text 'compiler.ps1' @'
param([Parameter(ValueFromRemainingArguments)] [string[]] $Options)
$output = ($Options | Where-Object { $_ -like '-o=*' }).Substring(3)
foreach ($script in Get-ChildItem -LiteralPath $Options[0] -Filter '*.psc' | Sort-Object Name) {
    $text = [IO.File]::ReadAllText($script.FullName)
    if ($text -match 'error') { Write-Output "$($script.Name): this is an error"; exit 1 }
    if ($text -match 'silent') { continue }
    [IO.File]::WriteAllText((Join-Path $output ($script.BaseName + '.pex')), "compiled: $text")
}
exit 0
'@
        Assert-Equal $true (Invoke-Build)
        & $Body
        $script:passed++
    }
    catch { $script:failed++; Write-Host "[FAIL] $Name`n       $($_.Exception.Message)" }
}

function Assert-Equal {
    param($Expected, $Actual)
    if ("$Expected" -cne "$Actual") { throw "expected '$Expected', got '$Actual'" }
}

function Write-Text([string] $Path, [string] $Text) { [IO.File]::WriteAllText((Join-Path $folder $Path), $Text) }

function Read-Pex([string] $Name) { [IO.File]::ReadAllText((Join-Path $build.Output "$Name.pex")) }

function Invoke-Build {
    Update-CompiledScripts -Source $build.Source -Stubs $build.Stubs -Imports $build.Game -Compiler $build.Compiler -Output $build.Output -Stamp $build.Stamp -WorkDir $build.WorkDir -Processes 2
}

try {
    Test-That 'nothing changed: not compiled again' {
        Assert-Equal $false (Invoke-Build)
    }
    Test-That 'a script that changed is compiled, and the next build has nothing to do' {
        Write-Text 'Source/BSC_Chest.psc' 'Scriptname BSC_Chest extends Chest; changed'
        Assert-Equal $true (Invoke-Build)
        Assert-Equal 'compiled: Scriptname BSC_Chest extends Chest; changed' (Read-Pex 'BSC_Chest')
        Assert-Equal $false (Invoke-Build)
    }
    Test-That 'a change of the same length, with the date of before, is seen' {
        $file = Get-Item -LiteralPath (Join-Path $build.Source 'BSC_Chest.psc')
        $date = $file.LastWriteTimeUtc
        Write-Text 'Source/BSC_Chest.psc' 'Scriptname BSC_Chest extends Chesu'
        $file.LastWriteTimeUtc = $date
        Assert-Equal $true (Invoke-Build)
    }
    Test-That 'a script that uses the one that changed is compiled too' {
        [IO.File]::WriteAllText((Join-Path $build.Output 'BSC_Sorter.pex'), 'of before')
        Write-Text 'Source/BSC_Chest.psc' 'Scriptname BSC_Chest extends Chest; changed'
        Assert-Equal $true (Invoke-Build)
        Assert-Equal 'compiled: Scriptname BSC_Sorter; uses BSC_Chest and OtherMod' (Read-Pex 'BSC_Sorter')
    }
    Test-That 'a new script, a stub, a source of the game or the compiler that changed compile them all' {
        Write-Text 'Source/BSC_New.psc' 'Scriptname BSC_New'
        Assert-Equal $true (Invoke-Build)
        Write-Text 'Stubs/OtherMod.psc' 'Scriptname OtherMod; changed'
        Assert-Equal $true (Invoke-Build)
        Write-Text 'Game/Chest.psc' 'Scriptname Chest; changed'
        Assert-Equal $true (Invoke-Build)
        [IO.File]::AppendAllText($build.Compiler, "@rem changed`r`n")
        Assert-Equal $true (Invoke-Build)
        Assert-Equal $false (Invoke-Build)
    }
    Test-That 'a .pex that is gone is made again' {
        Remove-Item -LiteralPath (Join-Path $build.Output 'BSC_Sorter.pex')
        Assert-Equal $true (Invoke-Build)
        Assert-Equal $true (Test-Path -LiteralPath (Join-Path $build.Output 'BSC_Sorter.pex'))
    }
    Test-That 'a .pex of another build is made again' {
        [IO.File]::WriteAllText((Join-Path $build.Output 'BSC_Chest.pex'), 'of another version')
        Assert-Equal $true (Invoke-Build)
        Assert-Equal 'compiled: Scriptname BSC_Chest extends Chest' (Read-Pex 'BSC_Chest')
    }
    Test-That 'every script is compiled once, whatever the number of compilers' {
        1..7 | ForEach-Object { Write-Text "Source/BSC_More$_.psc" "Scriptname BSC_More$_" }
        Assert-Equal $true (Invoke-Build)
        $dealt = @(Get-ChildItem -LiteralPath $build.WorkDir -Recurse -Filter '*.psc' | ForEach-Object { $_.Name } | Sort-Object)
        Assert-Equal (@(Get-ChildItem -LiteralPath $build.Source | ForEach-Object { $_.Name } | Sort-Object) -join ' ') ($dealt -join ' ')
        Assert-Equal 9 @(Get-ChildItem -LiteralPath $build.Output -Filter '*.pex').Count
    }
    Test-That 'a script that is gone is no longer dealt out' {
        Remove-Item -LiteralPath (Join-Path $build.Source 'BSC_Chest.psc'), (Join-Path $build.Output 'BSC_Chest.pex')
        Assert-Equal $true (Invoke-Build)
        Assert-Equal $false (Test-Path -LiteralPath (Join-Path $build.Output 'BSC_Chest.pex'))
    }
    Test-That 'a compiler that makes nothing and says nothing is a failure' {
        Remove-Item -LiteralPath (Join-Path $build.Output 'BSC_Sorter.pex')
        Write-Text 'Source/BSC_Sorter.psc' 'silent'
        try { Invoke-Build | Out-Null; throw 'no error' }
        catch { if ($_.Exception.Message -notmatch 'made no BSC_Sorter\.pex') { throw } }
    }
    Test-That 'a failure is said, and the next build compiles again' {
        Write-Text 'Source/BSC_Sorter.psc' 'error'
        try { Invoke-Build | Out-Null; throw 'no error' }
        catch { if ($_.Exception.Message -notmatch 'PapyrusCompiler failed with exit code 1') { throw } }
        # Back to the text of before, with the .pex it left: only the lack of a stamp says that they are not all sound.
        Write-Text 'Source/BSC_Sorter.psc' 'Scriptname BSC_Sorter; uses BSC_Chest and OtherMod'
        Assert-Equal $true (Invoke-Build)
    }
}
finally { if (Test-Path -LiteralPath $sandbox) { Remove-Item -LiteralPath $sandbox -Recurse -Force } }

Write-Host "papyrus tests: $script:passed passed, $script:failed failed."
if ($script:failed -gt 0) { exit 1 }
