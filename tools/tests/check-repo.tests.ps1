<#
.SYNOPSIS
    Tests of check-repo.ps1 and of the functions the scripts share, on made-up files in a temporary folder.

.DESCRIPTION
    No test framework: Windows PowerShell 5.1 comes with Pester 3 and the CI runner with Pester 5, whose syntaxes differ.
    Needs git. Works on Windows PowerShell 5.1 and PowerShell 7.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../lib/Common.ps1')

$script:passed = 0
$script:failed = 0
$sandbox = Join-Path ([IO.Path]::GetTempPath()) "bsc-tests-$([guid]::NewGuid().ToString('N'))"

function Test-That {
    param([string] $Name, [scriptblock] $Body)
    try { & $Body; $script:passed++ }
    catch { $script:failed++; Write-Host "[FAIL] $Name`n       $($_.Exception.Message)" }
}

function Assert-Equal {
    param($Expected, $Actual)
    if ("$Expected" -cne "$Actual") { throw "expected '$Expected', got '$Actual'" }
}

function Assert-Match {
    param([string] $Pattern, $Actual)
    if ("$Actual" -notmatch $Pattern) { throw "expected something like '$Pattern', got '$Actual'" }
}

function Assert-Throws {
    param([string] $Pattern, [scriptblock] $Body)
    try { & $Body | Out-Null }
    catch { Assert-Match $Pattern $_.Exception.Message; return }
    throw "expected an error like '$Pattern'"
}

# Writes a file of the sandbox and returns its folder.
function New-File {
    param([string] $Path, [string[]] $Lines = @())
    $file = Join-Path $sandbox $Path
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $file) | Out-Null
    [IO.File]::WriteAllLines($file, $Lines)
    Split-Path -Parent $file
}

function New-List {
    param([string] $Case, [string] $Name, [int] $Count)
    $entries = @(for ($i = 0; $i -lt $Count; $i++) { "- 00080$($i):Mod.esp" })
    New-File "$Case/Mod/FormLists/$Name - 000804_Mod.esp.yaml" (@('Items:') + $entries) | Out-Null
    Join-Path $sandbox $Case
}

# Runs check-repo in a repository of its own, which holds one more file.
function Invoke-CheckRepo {
    param([string] $Case, [string] $File, [string[]] $Lines, [switch] $Untracked)
    $repo = Join-Path $sandbox $Case
    New-File "$Case/plugins/BetterSkystoneCastle/RecordData.yaml" 'FormKey: 000800:BetterSkystoneCastle.esp' | Out-Null
    New-File "$Case/scripts/Source/BSC_Hall.psc" 'Form Found = Game.GetFormFromFile(0x000800, "x")' | Out-Null
    New-File "$Case/.gitignore" '*.log' | Out-Null
    foreach ($tool in 'check-repo.ps1', 'lib/Common.ps1') {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent (Join-Path $repo "tools/$tool")) | Out-Null
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot "../$tool") -Destination (Join-Path $repo "tools/$tool")
    }
    if ($File) { New-File "$Case/$File" $Lines | Out-Null }
    & git -C $repo init --quiet
    & git -C $repo -c core.autocrlf=false -c core.safecrlf=false add .
    if ($File -and -not $Untracked) { & git -C $repo -c core.autocrlf=false -c core.safecrlf=false add --force $File }
    $result = Invoke-Parallel -Steps (New-ScriptStep $Case (Join-Path $repo 'tools/check-repo.ps1')) -LogDir (Join-Path $sandbox 'logs')
    [pscustomobject]@{ ExitCode = $result.ExitCode; Text = (Get-Content -LiteralPath $result.Log -Raw) }
}

try {
    # ---- Lists of a collection
    Test-That 'lists of the same length line up' {
        New-List 'aligned' 'BSC_A_Items' 3 | Out-Null
        Assert-Equal '' @(Get-CollectionListProblems -PluginsDir (New-List 'aligned' 'BSC_A_Pieces' 3))
    }
    Test-That 'a missing piece is reported' {
        New-List 'shifted' 'BSC_A_Items' 3 | Out-Null
        Assert-Match '3 entries, but BSC_A_Pieces has 2' @(Get-CollectionListProblems -PluginsDir (New-List 'shifted' 'BSC_A_Pieces' 2))
    }
    Test-That 'a missing list is reported' {
        Assert-Match 'BSC_A_Lights is missing' @(Get-CollectionListProblems -PluginsDir (New-List 'alone' 'BSC_A_Shards' 1))
    }
    Test-That 'empty lists are reported' {
        New-List 'empty' 'BSC_A_Items' 0 | Out-Null
        Assert-Match '0 entries' @(Get-CollectionListProblems -PluginsDir (New-List 'empty' 'BSC_A_Pieces' 0))
    }

    # ---- FormIDs
    Test-That 'a FormID of a script without a record is reported, with its line' {
        $plugin = New-File 'ids/Mod/RecordData.yaml' '- FormKey: 000862:Mod.esp'
        $scripts = New-File 'ids/scripts/A.psc' 'Game.GetFormFromFile(0x862, "Mod.esp")', 'Game.GetFormFromFile(0x000863, "Mod.esp")'
        Assert-Equal 'A.psc:2: no record 000863 in the main plugin' @(Get-ScriptFormIdProblems -ScriptsDir $scripts -PluginDir $plugin)
    }
    Test-That 'a FormID of another plugin is left to the audit' {
        $plugin = New-File 'others/Mod/RecordData.yaml' '- FormKey: 000862:Mod.esp'
        $scripts = New-File 'others/scripts/A.psc' 'Game.GetFormFromFile(0x7992C1, "Castle.esp")', 'Game.GetFormFromFile(0x000864, PluginName())'
        Assert-Equal 'A.psc:2: no record 000864 in the main plugin' @(Get-ScriptFormIdProblems -ScriptsDir $scripts -PluginDir $plugin)
    }
    Test-That 'a FormID of an optional plugin, named by a function of the script, is not one of ours' {
        $plugin = New-File 'optional/Mod/RecordData.yaml' '- FormKey: 000862:Mod.esp'
        $scripts = New-File 'optional/scripts/A.psc' 'Game.GetFormFromFile(0x00434F, FrameworkName())', 'Game.GetFormFromFile(0x000864, BSC_Hall.PluginName())'
        Assert-Equal 'A.psc:2: no record 000864 in the main plugin' @(Get-ScriptFormIdProblems -ScriptsDir $scripts -PluginDir $plugin)
    }
    Test-That 'a light plugin only has FormIDs 800 to FFF' {
        New-File 'light/Small/RecordData.yaml' 'ModHeader:', '  Flags:', '  - Small' | Out-Null
        New-File 'light/Small/Globals/A.yaml' 'FormKey: 000FFF:Small.esp' | Out-Null
        New-File 'light/Small/Globals/B.yaml' 'FormKey: 001000:Small.esp' | Out-Null
        New-File 'light/Full/RecordData.yaml' 'FormKey: 020000:Full.esp' | Out-Null
        Assert-Equal '001000:Small.esp is outside the FormID range of a light plugin' @(Get-LightPluginProblems -PluginsDir (Join-Path $sandbox 'light'))
    }

    # ---- Masters
    Test-That 'the masters of our plugins are listed once, our own left out' {
        New-File 'masters/Main/RecordData.yaml' '  - Master: Skyrim.esm', '  - Master: Castle.esp' | Out-Null
        New-File 'masters/Main-Ducks/RecordData.yaml' '  - Master: Main.esp', '  - Master: Castle.esp', '  - Master: World of Ducky.esp' | Out-Null
        $works = Join-Path $sandbox 'works'
        Assert-Equal 'Skyrim.esm Update.esm Dawnguard.esm HearthFires.esm Dragonborn.esm Castle.esp World of Ducky.esp' @(Get-MasterNames -PluginsDir (Join-Path $sandbox 'masters') -WorksDir $works)
        # A collection that is drawn and not built yet names its mod.
        New-File 'works/layouts/collections/Eggs.json' '{}' | Out-Null
        New-File 'works/layouts/collectibles/Eggs.json' '{"plugin": "Eggs.esp"}' | Out-Null
        Assert-Match 'World of Ducky\.esp Eggs\.esp$' (@(Get-MasterNames -PluginsDir (Join-Path $sandbox 'masters') -WorksDir $works) -join ' ')
    }
    $settings = [pscustomobject]@{ gamePath = Join-Path $sandbox 'game'; mo2ModsPath = Join-Path $sandbox 'mods' }
    New-File 'game/Data/Skyrim.esm' | Out-Null
    foreach ($file in 'Eggs/Eggs.esp', 'Eggs [ESL]/Eggs.esp', 'Ducks/Ducks.esp') { New-File "mods/$file" | Out-Null }
    Test-That 'a master is found in the game, then in the mods' {
        Assert-Match 'game.Data.Skyrim\.esm$' (Find-Master -Name 'Skyrim.esm' -Settings $settings)
        Assert-Match 'Ducks.Ducks\.esp$' (Find-Master -Name 'Ducks.esp' -Settings $settings)
        Assert-Throws 'Geese\.esp not found' { Find-Master -Name 'Geese.esp' -Settings $settings }
    }
    Test-That 'a master in two mods is never guessed' {
        Assert-Throws "in several mods: .*masterMods" { Find-Master -Name 'Eggs.esp' -Settings $settings }
        $settings | Add-Member -NotePropertyName masterMods -NotePropertyValue @('Eggs [ESL]')
        Assert-Match 'Eggs \[ESL\].Eggs\.esp$' (Find-Master -Name 'Eggs.esp' -Settings $settings)
    }

    # ---- Programs side by side
    Test-That 'arguments are quoted for Windows' {
        Assert-Equal 'plain' (Format-Argument 'plain')
        Assert-Equal '"two words"' (Format-Argument 'two words')
        Assert-Equal '"C:\my folder\\"' (Format-Argument 'C:\my folder\')
        Assert-Equal '""' (Format-Argument '')
    }
    Test-That 'each program keeps its exit code and its output, in the order given' {
        $folder = New-File 'parallel/exit.ps1' 'param([int] $Code)', 'Write-Output "said $Code"', 'exit $Code'
        $steps = @(3, 0 | ForEach-Object { New-ScriptStep "exit $_" (Join-Path $folder 'exit.ps1') "$_" })
        $results = @(Invoke-Parallel -Steps $steps -LogDir (Join-Path $sandbox 'parallel') -Throttle 2)
        Assert-Equal '3 0' @($results | ForEach-Object { $_.ExitCode })
        Assert-Match 'said 3' (Get-Content -LiteralPath $results[0].Log -Raw)
    }

    # Steps that write when they start and stop: gives the names of those that ran beside each one.
    function Get-Beside([hashtable[]] $Steps, [int] $Throttle) {
        $folder = New-File "parallel/$([guid]::NewGuid().ToString('N'))/turn.ps1" 'param([string] $Out, [int] $Milliseconds)', '$from = [DateTime]::UtcNow.Ticks', 'Start-Sleep -Milliseconds $Milliseconds', '[IO.File]::WriteAllText($Out, "$from $([DateTime]::UtcNow.Ticks)")'
        $runs = @($Steps | ForEach-Object { $run = New-ScriptStep $_.Name (Join-Path $folder 'turn.ps1') @((Join-Path $folder $_.Name), "$($_.Time)"); foreach ($key in 'Light', 'NotBeside') { if ($_[$key]) { $run[$key] = $_[$key] } }; $run })
        Invoke-Parallel -Steps $runs -LogDir (Join-Path $folder 'logs') -Throttle $Throttle | Out-Null
        $times = @{}
        foreach ($step in $Steps) { $times[$step.Name] = @([IO.File]::ReadAllText((Join-Path $folder $step.Name)) -split ' ' | ForEach-Object { [long]$_ }) }
        $beside = @{}
        foreach ($one in $times.Keys) { $beside[$one] = @($times.Keys | Where-Object { $_ -ne $one -and $times[$_][0] -lt $times[$one][1] -and $times[$one][0] -lt $times[$_][1] } | Sort-Object) -join ' ' }
        $beside
    }
    Test-That 'a light step takes no place' {
        $beside = Get-Beside -Throttle 1 @{ Name = 'light'; Time = 4000; Light = $true }, @{ Name = 'one'; Time = 300 }, @{ Name = 'two'; Time = 300 }
        Assert-Equal 'one two|light|light' "$($beside.light)|$($beside.one)|$($beside.two)"
    }
    Test-That 'a step waits for those it must not run beside, and a later one takes its place' {
        $beside = Get-Beside -Throttle 2 @{ Name = 'scenery'; Time = 3000 }, @{ Name = 'works'; Time = 300; NotBeside = '^scenery' }, @{ Name = 'small'; Time = 300 }
        Assert-Equal 'small||scenery' "$($beside.scenery)|$($beside.works)|$($beside.small)"
    }
    Test-That 'the memory of a program counts that of the programs it started' {
        $processes = @(@(1, 0, 1), @(2, 1, 2), @(3, 2, 4), @(4, 9, 8) | ForEach-Object { [pscustomobject]@{ ProcessId = $_[0]; ParentProcessId = $_[1]; WorkingSetSize = $_[2] * 1GB } })
        Assert-Equal '7' (Get-TreeMemory -Id 1 -Processes $processes)
        Assert-Equal '0' (Get-TreeMemory -Id 5 -Processes $processes)
    }

    # ---- check-repo as a whole
    Test-That 'a sound repository passes' {
        $result = Invoke-CheckRepo 'sound'
        if ($result.ExitCode -ne 0) { throw $result.Text }
    }
    Test-That 'a tracked plugin is refused' {
        $result = Invoke-CheckRepo 'binary' 'Mod.esp' 'TES4'
        Assert-Equal 1 $result.ExitCode
        Assert-Match 'forbidden file type: Mod\.esp' $result.Text
    }
    Test-That 'a picture of another author is refused' {
        Assert-Match 'only recipes go into assets: assets/materials/oak\.jpg' (Invoke-CheckRepo 'picture' 'assets/materials/oak.jpg' 'x').Text
    }
    Test-That 'a picture of ours needs the script that draws it' {
        Assert-Match 'no script beside this picture.*assets/pictures/bone\.png' (Invoke-CheckRepo 'drawn' 'assets/pictures/bone.png' 'x').Text
    }
    Test-That 'only pictures and their script go with our pictures' {
        Assert-Match 'only PNG pictures.*assets/pictures/bone\.jpg' (Invoke-CheckRepo 'drawn-jpg' 'assets/pictures/bone.jpg' 'x').Text
        Assert-Equal 0 (Invoke-CheckRepo 'drawn-script' 'assets/pictures/draw.py' 'x').ExitCode
    }
    Test-That 'tracked local settings are refused' {
        Assert-Match 'local\.settings\.json must not be tracked' (Invoke-CheckRepo 'settings' 'local.settings.json' '{}').Text
    }
    Test-That 'a JSON file that does not parse is refused' {
        Assert-Match 'invalid JSON: tools/works/formkeys\.json' (Invoke-CheckRepo 'json' 'tools/works/formkeys.json' '{ "quest": }').Text
    }
    Test-That 'a plugin source ignored by git is refused' {
        Assert-Match 'plugin source ignored by git: plugins/Mod/Hall\.log' (Invoke-CheckRepo 'ignored' 'plugins/Mod/Hall.log' 'x' -Untracked).Text
    }
}
finally { if (Test-Path -LiteralPath $sandbox) { Remove-Item -LiteralPath $sandbox -Recurse -Force } }

Write-Host "check-repo tests: $script:passed passed, $script:failed failed."
if ($script:failed -gt 0) { exit 1 }
