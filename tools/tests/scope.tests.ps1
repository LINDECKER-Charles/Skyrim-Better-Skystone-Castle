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

# The scope of changed paths, each one 'M path' or 'D path'. What a record reaches is told by $Reach: nothing by default, for the rules alone.
function Get-Scope {
    param([string[]] $Lines, [scriptblock] $Reach = { param($records) $records | ForEach-Object { [pscustomobject]@{ Path = $_.Path; Cells = @(); Why = $null } } })
    Get-TestScope -Reach $Reach -Changes @($Lines | ForEach-Object { $status, $path = $_ -split ' ', 2; [pscustomobject]@{ Status = $status; Path = $path } })
}

# What a scope asks for, in one line.
function Format-Scope($Scope) {
    $cells = if ($Scope.AllCells) { 'all' } else { $Scope.Cells -join ',' }
    "cells=$cells plugins=$($Scope.Plugins -join ',')" + ((' Full', ' Audit', ' Textures', ' Navmesh', ' Works', ' Assets' | Where-Object { $Scope.($_.Trim()) }) -join '')
}

$everything = 'cells=all plugins=* Full Audit Textures Navmesh Works Assets'
$ofPlugin = ' Audit Textures Navmesh Works'
$main = 'plugins/BetterSkystoneCastle'
$ofMain = '_BetterSkystoneCastle.esp.yaml'
$wing = "$main/Cells/6/3/BSC_CraftingWing - 010000_BetterSkystoneCastle.esp/RecordData.yaml"
$hall = 'plugins/BetterSkystoneCastle-UniqueTreasures/Cells/8/4/BSC_CollectionHall - 000800_BetterSkystoneCastle.esp/RecordData.yaml'

# A repository with a room, a hall, and the records that they show. $Change edits it after its first commit; gives what test.ps1 -Changed would run.
function Get-ScopeOf {
    param([Parameter(Mandatory)] [scriptblock] $Change)
    $script:repo = Join-Path $sandbox ([guid]::NewGuid().ToString('N'))
    Write-Text $wing "Persistent:`n- FormKey: 010001:BetterSkystoneCastle.esp`n  Base: 000801:BetterSkystoneCastle.esp`n- FormKey: 010002:BetterSkystoneCastle.esp"
    Write-Text $hall "Persistent:`n- FormKey: 000900:BetterSkystoneCastle-UniqueTreasures.esp`n  Base: 000802:BetterSkystoneCastle.esp"
    Write-Text "$main/Statics/BSC_InWing - 000801$ofMain" "FormKey: 000801:BetterSkystoneCastle.esp`nModel: a.nif"
    Write-Text "$main/Statics/BSC_InHall - 000802$ofMain" "FormKey: 000802:BetterSkystoneCastle.esp`nModel: a.nif"
    Write-Text "$main/Statics/BSC_Listed - 000803$ofMain" "FormKey: 000803:BetterSkystoneCastle.esp`nModel: a.nif"
    Write-Text "$main/Statics/Rock - 000804_Skyrim.esm.yaml" "FormKey: 000804:Skyrim.esm`nModel: a.nif"
    Write-Text "$main/FormLists/BSC_List - 000805$ofMain" "FormKey: 000805:BetterSkystoneCastle.esp`nItems:`n- 000803:BetterSkystoneCastle.esp"
    Write-Text "$main/Npcs/BSC_Cook - 000806$ofMain" "FormKey: 000806:BetterSkystoneCastle.esp`nVirtualMachineAdapter:`n  Scripts:`n  - Name: BSC_Cook`n    Object: 000801:BetterSkystoneCastle.esp`nName: Cook"
    Write-Text 'tools/scenery/models.json' "{`n  `"a.nif`": { `"mount`": `"Stands`" }`n}"
    Write-Text 'tools/scenery/accepted.json' "[`n  { `"rule`": `"skin`", `"cell`": `"BSC_CollectionHall`", `"upTo`": 1 }`n]"
    & git -C $repo init --quiet -b main
    & git -C $repo config core.autocrlf false
    & git -C $repo add .
    & git -C $repo -c user.name=t -c user.email=t@t commit --quiet -m base
    & $Change
    $base = Get-ScopeBase -Root $repo -Since main
    Get-TestScope -Changes @(Get-ChangedPaths -Root $repo -Since main) -Reach { param($records) Get-ChangeReach -Root $repo -Base $base -Records $records }
}

function Write-Text([string] $Path, [string] $Text) {
    $file = Join-Path $repo $Path
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $file) | Out-Null
    [IO.File]::WriteAllText($file, "$Text`n")
}

function Edit-Text([string] $Path, [string] $Old, [string] $New) {
    $file = Join-Path $repo $Path
    $text = [IO.File]::ReadAllText($file)
    if (-not $text.Contains($Old)) { throw "$Path does not hold '$Old'" }
    [IO.File]::WriteAllText($file, $text.Replace($Old, $New))
}

try {
    # ---- The rules, on paths alone

    Test-That 'a cell of the main plugin: that cell, and everything that reads the plugins' {
        Assert-Equal "cells=BSC_CraftingWing plugins=*$ofPlugin" (Format-Scope (Get-Scope "M $wing"))
    }
    Test-That 'a cell of a patch: that cell, and the xEdit check of that patch alone' {
        Assert-Equal "cells=BSC_CollectionHall plugins=BetterSkystoneCastle-UniqueTreasures$ofPlugin" (Format-Scope (Get-Scope "M $hall"))
    }
    Test-That 'the header of a plugin: everything' {
        Assert-Equal $everything (Format-Scope (Get-Scope "M $main/RecordData.yaml"))
    }
    Test-That 'a group of cells, the outside, a list, a faction, a texture set or an unknown type: every cell' {
        foreach ($path in 'Cells/6/GroupRecordData.yaml', 'Worldspaces/Tamriel - 00003C_Skyrim.esm/RecordData.yaml', "FormLists/BSC_ThemeLayers - 030000$ofMain",
            "Factions/BSC_Shop - 030001$ofMain", "TextureSets/BSC_Gold - 030002$ofMain", "Grasses/BSC_New - 030003$ofMain") {
            Assert-Equal "cells=all plugins=*$ofPlugin" (Format-Scope (Get-Scope "M $main/$path"))
        }
    }
    Test-That 'what the scenery never reads: no cell' {
        foreach ($type in 'ConstructibleObjects', 'Globals', 'Keywords', 'LeveledItems', 'MagicEffects', 'Messages', 'NavigationMeshInfoMaps', 'Npcs', 'Packages', 'Quests', 'SoundDescriptors', 'SoundMarkers', 'Spells') {
            Assert-Equal "cells= plugins=*$ofPlugin" (Format-Scope (Get-Scope "M $main/$type/BSC_One - 030000$ofMain"))
        }
    }
    Test-That 'a record that can show anywhere: every cell, and the reason' {
        $scope = Get-Scope "M $main/Statics/BSC_One - 030000$ofMain" -Reach { param($records) [pscustomobject]@{ Path = $records[0].Path; Cells = @(); Why = 'because' } }
        Assert-Equal "cells=all plugins=*$ofPlugin|every cell: $main/Statics/BSC_One - 030000$ofMain (because)" "$(Format-Scope $scope)|$($scope.Reasons)"
    }
    Test-That 'the code of the scenery: everything' {
        Assert-Equal $everything (Format-Scope (Get-Scope 'M tools/scenery/Scene.cs'))
    }
    Test-That 'a recipe of a model: the stand-ins, every cell, and what reads models' {
        Assert-Equal 'cells=all plugins= Textures Navmesh Works Assets' (Format-Scope (Get-Scope 'M assets/containers/Barrel.json'))
    }
    Test-That 'the generator, its layouts and FormIDs: the replay, the audit and navmesh' {
        foreach ($path in 'tools/works/layouts/wing/rooms/library.json', 'tools/works/formkeys.json', 'tools/audit/Audit.cs', 'tools/navmesh/Walk.cs') {
            Assert-Equal 'cells= plugins= Audit Navmesh Works' (Format-Scope (Get-Scope "M $path"))
        }
    }
    Test-That 'a script of the game: the audit alone' {
        Assert-Equal 'cells= plugins= Audit' (Format-Scope (Get-Scope 'M scripts/Source/BSC_SortChest.psc'))
    }
    Test-That 'the tests and the docs: nothing that reads the game' {
        Assert-Equal 'cells= plugins=' (Format-Scope (Get-Scope 'M tools/tests/AuditTests.cs', 'M docs/WORKFLOW.md', 'M README.md', 'M .github/CHANGELOG.md', 'M tools/scenery/README.md'))
    }
    Test-That 'a script of the tools, or a path no rule knows: everything, and the reason' {
        $scope = Get-Scope 'M tools/test.ps1', 'A notes/plan.txt', 'M docs/WORKFLOW.md'
        Assert-Equal "$everything|whole run: no rule for tools/test.ps1;whole run: no rule for notes/plan.txt" "$(Format-Scope $scope)|$($scope.Reasons -join ';')"
    }
    Test-That 'the scripts that have no check to run again are run by no check' {
        foreach ($name in 'test', 'build', 'works', 'scenery', 'navmesh', 'containers', 'check-repo', 'lib/Common', 'lib/Scope', 'lib/Papyrus') {
            $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot "../$name.ps1")) -replace '(?m)^\s*(#|@\{ Pattern).*$', ''
            if ($text -match '(refit|replay)\.ps1') { throw "$name.ps1 runs $($Matches[0])" }
        }
    }
    Test-That 'nothing changed: nothing that reads the game' {
        Assert-Equal 'cells= plugins=' (Format-Scope (Get-TestScope -Changes @() -Reach { }))
    }

    # ---- What a change reaches, in a repository

    Test-That 'a record that one cell places shows in that cell, whichever plugin has it' {
        Assert-Equal 'BSC_CraftingWing' (Get-ScopeOf { Edit-Text "$main/Statics/BSC_InWing - 000801$ofMain" 'a.nif' 'b.nif' }).Cells
        Assert-Equal 'BSC_CollectionHall' (Get-ScopeOf { Edit-Text "$main/Statics/BSC_InHall - 000802$ofMain" 'a.nif' 'b.nif' }).Cells
    }
    Test-That 'a record that a list names can show in any cell' {
        $scope = Get-ScopeOf { Edit-Text "$main/Statics/BSC_Listed - 000803$ofMain" 'a.nif' 'b.nif' }
        Assert-Equal "True|every cell: $main/Statics/BSC_Listed - 000803$ofMain (named by $main/FormLists/BSC_List - 000805$ofMain)" "$($scope.AllCells)|$($scope.Reasons)"
    }
    Test-That 'a record of the game that we change can show in any cell, taken out too' {
        Assert-Equal $true (Get-ScopeOf { Edit-Text "$main/Statics/Rock - 000804_Skyrim.esm.yaml" 'a.nif' 'b.nif' }).AllCells
        Assert-Equal $true (Get-ScopeOf { Remove-Item -LiteralPath (Join-Path $repo "$main/Statics/Rock - 000804_Skyrim.esm.yaml") }).AllCells
    }
    Test-That 'a record of ours taken out, with what placed it: the cell that placed it' {
        $scope = Get-ScopeOf {
            Remove-Item -LiteralPath (Join-Path $repo "$main/Statics/BSC_InHall - 000802$ofMain")
            Edit-Text $hall '000802:BetterSkystoneCastle.esp' '000804:Skyrim.esm'
        }
        Assert-Equal 'False BSC_CollectionHall' "$($scope.AllCells) $($scope.Cells)"
    }
    Test-That 'a list taken out can change any cell' {
        Assert-Equal $true (Get-ScopeOf { Remove-Item -LiteralPath (Join-Path $repo "$main/FormLists/BSC_List - 000805$ofMain") }).AllCells
    }
    Test-That 'someone who changes, but not the scripts he carries: no cell' {
        Assert-Equal "cells= plugins=*$ofPlugin" (Format-Scope (Get-ScopeOf { Edit-Text "$main/Npcs/BSC_Cook - 000806$ofMain" 'Name: Cook' 'Name: Chef' }))
    }
    Test-That 'a script that names a record placed nowhere: no cell; a reference or a list: every cell' {
        $cook = "$main/Npcs/BSC_Cook - 000806$ofMain"
        Assert-Equal $false (Get-ScopeOf { Edit-Text $cook 'Object: 000801' 'Object: 000802' }).AllCells
        Assert-Equal $true (Get-ScopeOf { Edit-Text $cook 'Object: 000801' 'Object: 010002' }).AllCells
        Assert-Equal $true (Get-ScopeOf { Edit-Text $cook 'Object: 000801' 'Object: 000805' }).AllCells
        Assert-Equal $true (Get-ScopeOf { Write-Text "$main/Quests/BSC_New - 000807$ofMain" "VirtualMachineAdapter:`n  Object: 010002:BetterSkystoneCastle.esp" }).AllCells
    }
    Test-That 'a new line for a model reaches the replay alone; a line that changes, every cell' {
        Assert-Equal 'cells= plugins= Audit Navmesh Works' (Format-Scope (Get-ScopeOf { Edit-Text 'tools/scenery/models.json' '"Stands" }' "`"Stands`" },`n  `"b.nif`": { `"mount`": `"Hangs`" }" }))
        Assert-Equal $true (Get-ScopeOf { Edit-Text 'tools/scenery/models.json' 'Stands' 'Hangs' }).AllCells
    }
    Test-That 'an accepted defect, new or gone, is judged in its cell; without a cell, in all' {
        Assert-Equal 'BSC_CraftingWing' (Get-ScopeOf { Edit-Text 'tools/scenery/accepted.json' '1 }' "1 },`n  { `"rule`": `"skin`", `"cell`": `"BSC_CraftingWing`", `"upTo`": 1 }" }).Cells
        Assert-Equal 'BSC_CollectionHall' (Get-ScopeOf { Write-Text 'tools/scenery/accepted.json' "[`n]" }).Cells
        Assert-Equal $true (Get-ScopeOf { Edit-Text 'tools/scenery/accepted.json' '"cell": "BSC_CollectionHall", ' '' }).AllCells
    }
    Test-That 'changed paths count commits since the base, the working tree and untracked files, whatever git warns about' {
        $script:repo = Join-Path $sandbox 'repo'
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
