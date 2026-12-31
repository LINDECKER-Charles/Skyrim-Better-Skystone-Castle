<#
.SYNOPSIS
    Tests of what tools/test.ps1 -Changed checks again (tools/lib/Scope.ps1), on made-up lists of changed files and in a temporary repository.

.DESCRIPTION
    No test framework, as tools/tests/check-repo.tests.ps1. Needs git. Works on Windows PowerShell 5.1 and PowerShell 7.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../lib/Common.ps1')
. (Join-Path $PSScriptRoot '../lib/Scope.ps1')

$script:passed = 0
$script:failed = 0
$sandbox = Join-Path ([IO.Path]::GetTempPath()) "bsc-scope-tests-$([guid]::NewGuid().ToString('N'))"

function Test-That {
    param([string] $Name, [scriptblock] $Body)
    try { & $Body; $script:passed++ }
    catch { $script:failed++; Write-Host "[FAIL] $Name`n       $($_.Exception.Message)" }
}

function Assert-Equal {
    param($Expected, $Actual)
    if ("$Expected" -cne "$Actual") { throw "expected '$Expected', got '$Actual'" }
}

# The scope of changed paths, each one 'M path' or 'D path'.
function Get-Scope {
    param([string[]] $Lines)
    Get-TestScope -Changes @($Lines | ForEach-Object { $status, $path = $_ -split ' ', 2; [pscustomobject]@{ Status = $status; Path = $path } })
}

$wing = 'plugins/BetterSkystoneCastle/Cells/6/3/BSC_CraftingWing - 010000_BetterSkystoneCastle.esp/RecordData.yaml'
$hall = 'plugins/BetterSkystoneCastle-UniqueTreasures/Cells/8/4/BSC_CollectionHall - 000800_BetterSkystoneCastle.esp/RecordData.yaml'

try {
    Test-That 'a cell of a plugin is judged alone, with its plugin and the replay of the works' {
        $scope = Get-Scope "M $wing"
        Assert-Equal 'False False BSC_CraftingWing BetterSkystoneCastle False True' "$($scope.Full) $($scope.AllCells) $($scope.Cells) $($scope.Plugins) $($scope.Assets) $($scope.Works)"
    }
    Test-That 'a cell that a collection patch adds to is that cell, in that patch' {
        $scope = Get-Scope "M $hall", "M $wing"
        Assert-Equal 'BSC_CollectionHall BSC_CraftingWing|BetterSkystoneCastle BetterSkystoneCastle-UniqueTreasures' "$($scope.Cells)|$($scope.Plugins)"
    }
    Test-That 'a replay of the wing as committed on 2026-12-31 keeps to the wing' {
        $scope = Get-Scope "M $wing", 'M plugins/BetterSkystoneCastle/Messages/BSC_MenuFence - 026123_BetterSkystoneCastle.esp.yaml',
        'M plugins/BetterSkystoneCastle/NavigationMeshInfoMaps/012FB4_Skyrim.esm.yaml', 'D plugins/BetterSkystoneCastle/Statics/BSC_Static_norhosmuralbear01 - 02605B_BetterSkystoneCastle.esp.yaml',
        'M tools/works/layouts/wing/rooms/sorting.json'
        Assert-Equal 'False False BSC_CraftingWing True' "$($scope.Full) $($scope.AllCells) $($scope.Cells) $($scope.Works)"
    }
    Test-That 'a record that is changed, not taken out, can stand in any cell' {
        $scope = Get-Scope 'M plugins/BetterSkystoneCastle/Statics/BSC_Static_norhosmuralbear01 - 02605B_BetterSkystoneCastle.esp.yaml'
        Assert-Equal 'False True' "$($scope.Full) $($scope.AllCells)"
    }
    Test-That 'a form list of the themes reaches every cell' {
        Assert-Equal 'True' (Get-Scope 'M plugins/BetterSkystoneCastle/FormLists/BSC_ThemeLayers - 030000_BetterSkystoneCastle.esp.yaml').AllCells
    }
    Test-That 'the outside reaches every cell' {
        Assert-Equal 'True' (Get-Scope 'M plugins/BetterSkystoneCastle/Worldspaces/Tamriel - 00003C_Skyrim.esm/RecordData.yaml').AllCells
    }
    Test-That 'the header of a plugin brings the whole run back' {
        $scope = Get-Scope 'M plugins/BetterSkystoneCastle/RecordData.yaml'
        Assert-Equal 'True True True True' "$($scope.Full) $($scope.AllCells) $($scope.Assets) $($scope.Works)"
    }
    Test-That 'a group of cells, not a cell, reaches every cell' {
        Assert-Equal 'True' (Get-Scope 'M plugins/BetterSkystoneCastle/Cells/6/GroupRecordData.yaml').AllCells
    }
    Test-That 'a reviewed model reaches every cell, nothing else' {
        $scope = Get-Scope 'M tools/scenery/models.json'
        Assert-Equal 'False True False False' "$($scope.Full) $($scope.AllCells) $($scope.Assets) $($scope.Works)"
    }
    Test-That 'a recipe of a model builds the stand-ins again and reaches every cell' {
        $scope = Get-Scope 'M assets/containers/Barrel.json'
        Assert-Equal 'True True' "$($scope.Assets) $($scope.AllCells)"
    }
    Test-That 'a layout of the works only asks for the replay check' {
        $scope = Get-Scope 'M tools/works/layouts/wing/rooms/library.json'
        Assert-Equal 'False False 0 True' "$($scope.Full) $($scope.AllCells) $($scope.Cells.Count) $($scope.Works)"
    }
    Test-That 'scripts, tests and docs ask for nothing more than what always runs' {
        $scope = Get-Scope 'M scripts/Source/BSC_SortChest.psc', 'M tools/tests/AuditTests.cs', 'M docs/WORKFLOW.md', 'M README.md', 'M .github/CHANGELOG.md'
        Assert-Equal 'False False 0 0 False False' "$($scope.Full) $($scope.AllCells) $($scope.Cells.Count) $($scope.Plugins.Count) $($scope.Assets) $($scope.Works)"
    }
    Test-That 'a script of the tools, or a path no rule knows, brings the whole run back and says why' {
        $scope = Get-Scope 'M tools/test.ps1', 'A notes/plan.txt'
        Assert-Equal 'True|no rule for tools/test.ps1;no rule for notes/plan.txt' "$($scope.Full)|$($scope.Reasons -join ';')"
    }
    Test-That 'nothing changed: nothing more than what always runs' {
        $scope = Get-TestScope -Changes @()
        Assert-Equal 'False False 0 0' "$($scope.Full) $($scope.AllCells) $($scope.Cells.Count) $($scope.Plugins.Count)"
    }
    Test-That 'changed paths count commits since the base, the working tree and untracked files, whatever git warns about' {
        $repo = Join-Path $sandbox 'repo'
        New-Item -ItemType Directory -Force -Path (Join-Path $repo 'docs'), (Join-Path $repo 'tools') | Out-Null
        Set-Content -LiteralPath (Join-Path $repo 'docs/a.md') -Value 'a'
        Set-Content -LiteralPath (Join-Path $repo 'tools/gone.ps1') -Value 'x'
        & git -C $repo init --quiet -b main
        & git -C $repo add .
        & git -C $repo -c user.name=t -c user.email=t@t commit --quiet -m base
        & git -C $repo checkout --quiet -b work
        Set-Content -LiteralPath (Join-Path $repo 'docs/b.md') -Value 'b'
        & git -C $repo add .
        & git -C $repo -c user.name=t -c user.email=t@t commit --quiet -m next
        # A file with other line endings than git keeps makes it warn on stderr, which Windows PowerShell would turn into an error.
        & git -C $repo config core.autocrlf true
        & git -C $repo config core.safecrlf warn
        [IO.File]::WriteAllText((Join-Path $repo 'docs/a.md'), "changed`n")
        Remove-Item -LiteralPath (Join-Path $repo 'tools/gone.ps1')
        Set-Content -LiteralPath (Join-Path $repo 'new.txt') -Value 'n'
        $changes = @(Get-ChangedPaths -Root $repo -Since main | Sort-Object Path | ForEach-Object { "$($_.Status) $($_.Path)" })
        Assert-Equal 'M docs/a.md;A docs/b.md;A new.txt;D tools/gone.ps1' ($changes -join ';')
    }
    Test-That 'a base that is not there is said so' {
        try { Get-ChangedPaths -Root (Join-Path $sandbox 'repo') -Since 'no-such-branch' | Out-Null; throw 'no error' }
        catch { if ($_.Exception.Message -notmatch 'No common ancestor') { throw } }
    }
}
finally { if (Test-Path -LiteralPath $sandbox) { Remove-Item -LiteralPath $sandbox -Recurse -Force } }

Write-Host "scope tests: $script:passed passed, $script:failed failed."
if ($script:failed -gt 0) { exit 1 }
