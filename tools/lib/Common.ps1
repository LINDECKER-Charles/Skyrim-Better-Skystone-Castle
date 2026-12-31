# Shared helpers for the tools/ scripts. Dot-source it: . "$PSScriptRoot\lib\Common.ps1"
# PowerShell 5.1 compatible. Nothing here deletes or edits anything outside the repository.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:GameRelease = 'SkyrimSE'
$script:SpriggitPackageName = 'Spriggit.Yaml'

function Get-RepoRoot {
    (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
}

# Reads local.settings.json (git-ignored). Fails with an actionable message when it is missing or incomplete.
function Get-LocalSettings {
    param([string[]] $Required)

    $root = Get-RepoRoot
    $file = Join-Path $root 'local.settings.json'
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "local.settings.json not found. Copy local.settings.example.json to local.settings.json and fill in your paths."
    }

    $settings = Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($key in $Required) {
        $value = $settings.PSObject.Properties[$key]
        if ($null -eq $value -or [string]::IsNullOrWhiteSpace([string]$value.Value) -or [string]$value.Value -like 'C:\Path\To\*') {
            throw "local.settings.json: '$key' is missing or still holds the example value."
        }
    }
    $settings
}

function Get-OptionalSetting {
    param($Settings, [string] $Name, [string] $Default)
    $property = $Settings.PSObject.Properties[$Name]
    if ($null -eq $property -or [string]::IsNullOrWhiteSpace([string]$property.Value)) { return $Default }
    [string]$property.Value
}

function Assert-Directory {
    param([string] $Path, [string] $Label)
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) { throw "$Label not found: $Path" }
}

function Assert-File {
    param([string] $Path, [string] $Label)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "$Label not found: $Path" }
}

# Paths derived from the repository layout. work/Data is the MO2 mod folder (junction target).
function Get-RepoLayout {
    $root = Get-RepoRoot
    [pscustomobject]@{
        Root           = $root
        PluginsDir     = Join-Path $root 'plugins'
        PapyrusSource  = Join-Path $root 'scripts\Source'
        PapyrusStubs   = Join-Path $root 'scripts\Stubs'
        WorkData       = Join-Path $root 'work\Data'
        WorkVanilla    = Join-Path $root 'work\vanilla-scripts'
    }
}

# Single place that knows the Spriggit CLI syntax (verified against Spriggit.CLI 0.41.0 --help and a round trip).
#   serialize   : -i <plugin file>   -o <text folder>  -g <GameRelease> -p <package> -v <package version>
#   deserialize : -i <text folder>   -o <plugin file>  (package and version are read from spriggit-meta.json)
function Get-SpriggitArguments {
    param(
        [Parameter(Mandatory)] [ValidateSet('serialize', 'deserialize')] [string] $Mode,
        [Parameter(Mandatory)] [string] $InputPath,
        [Parameter(Mandatory)] [string] $OutputPath,
        [string] $PackageVersion
    )

    if ($Mode -eq 'deserialize') { return @('deserialize', '-i', $InputPath, '-o', $OutputPath) }
    if ([string]::IsNullOrWhiteSpace($PackageVersion)) {
        throw "Spriggit serialize requires a package version (spriggitPackageVersion in local.settings.json, e.g. 0.41.0)."
    }
    @('serialize', '-i', $InputPath, '-o', $OutputPath, '-g', $script:GameRelease,
        '-p', $script:SpriggitPackageName, '-v', $PackageVersion, '-c')
}

function Invoke-Spriggit {
    param(
        [Parameter(Mandatory)] [ValidateSet('serialize', 'deserialize')] [string] $Mode,
        [Parameter(Mandatory)] [string] $SpriggitPath,
        [Parameter(Mandatory)] [string] $InputPath,
        [Parameter(Mandatory)] [string] $OutputPath,
        [string] $PackageVersion
    )

    Assert-File $SpriggitPath 'Spriggit CLI (spriggitPath)'
    $arguments = Get-SpriggitArguments -Mode $Mode -InputPath $InputPath -OutputPath $OutputPath -PackageVersion $PackageVersion
    & $SpriggitPath @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Spriggit $Mode failed with exit code $LASTEXITCODE (input: $InputPath)."
    }
}

# True when $Path is a directory reparse point (junction or symlink) whose target is $Target.
function Test-JunctionTo {
    param([string] $Path, [string] $Target)
    if (-not (Test-Path -LiteralPath $Path)) { return $false }
    $item = Get-Item -LiteralPath $Path -Force
    if (-not ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { return $false }
    $linkTarget = @($item.Target)[0]
    if ([string]::IsNullOrWhiteSpace($linkTarget)) { return $false }
    $normalize = { param($p) [IO.Path]::GetFullPath($p).TrimEnd('\').ToLowerInvariant() }
    (& $normalize $linkTarget) -eq (& $normalize $Target)
}

# The scripts pair entry N of one form list with entry N of another. Deleting a displayed piece in the Creation Kit also
# drops it from its list and silently shifts every following pair: returns one message per pair that no longer lines up.
function Get-CollectionListProblems {
    param([Parameter(Mandatory)] [string] $PluginsDir)

    $countEntries = { param($file) @(Select-String -LiteralPath $file.FullName -Pattern '^\s*- [0-9A-F]{6}:').Count }
    foreach ($pair in @(@('Items', 'Pieces'), @('Shards', 'Lights'))) {
        foreach ($first in @(Get-ChildItem -LiteralPath $PluginsDir -Recurse -File -Filter "BSC_*_$($pair[0]) - *.yaml")) {
            $prefix = ($first.Name -split ' - ')[0] -replace "$($pair[0])$", $pair[1]
            $second = @(Get-ChildItem -LiteralPath $first.DirectoryName -File -Filter "$prefix - *.yaml")
            if ($second.Count -ne 1) { "$($first.Name): $prefix is missing"; continue }
            $expected = & $countEntries $first
            $actual = & $countEntries $second[0]
            if ($expected -eq 0 -or $expected -ne $actual) { "$($first.BaseName): $expected entries, but $prefix has $actual" }
        }
    }
}

# Some scripts look records up by a literal FormID (Game.GetFormFromFile), which no compiler checks: returns one message
# per literal without a matching record in the main plugin. The ones of another plugin are left to the audit when it is named in full. A function
# other than PluginName names an optional plugin: left to the audit too, which reads it when one of our patches needs it.
function Get-ScriptFormIdProblems {
    param([Parameter(Mandatory)] [string] $ScriptsDir, [Parameter(Mandatory)] [string] $PluginDir)

    $known = @(Get-ChildItem -LiteralPath $PluginDir -Recurse -File -Filter '*.yaml' |
            Select-String -Pattern '^\s*(?:- )?FormKey: ([0-9A-F]{6}):' | ForEach-Object { $_.Matches[0].Groups[1].Value })
    $elsewhere = ',\s*(?:"(?!' + [regex]::Escape((Split-Path -Leaf $PluginDir)) + '\.)[^"]+\.es[mpl]"|(?!(?:\w+\.)?PluginName\()(?:\w+\.)?\w+\(\))'
    Get-ChildItem -LiteralPath $ScriptsDir -File -Filter '*.psc' |
        Select-String -Pattern "GetFormFromFile\(0x([0-9A-Fa-f]+)(?!$elsewhere)\b" |
        Where-Object { $known -notcontains $_.Matches[0].Groups[1].Value.ToUpperInvariant().PadLeft(6, '0') } |
        ForEach-Object { "$($_.Filename):$($_.LineNumber): no record $($_.Matches[0].Groups[1].Value) in the main plugin" }
}

# A light (ESL-flagged) plugin only has FormIDs 800 to FFF. The Creation Kit can hand out one outside that range to a new
# object: the game would then read the wrong record.
function Get-LightPluginProblems {
    param([Parameter(Mandatory)] [string] $PluginsDir)

    foreach ($folder in @(Get-ChildItem -LiteralPath $PluginsDir -Directory)) {
        $header = Join-Path $folder.FullName 'RecordData.yaml'
        if (-not (Test-Path -LiteralPath $header) -or -not (Select-String -LiteralPath $header -Pattern '^\s*- Small\s*$' -Quiet)) { continue }

        $pattern = '^\s*(?:- )?FormKey: (?!000[89A-F])([0-9A-F]{6}:' + [regex]::Escape($folder.Name) + '\.es[pl])'
        Get-ChildItem -LiteralPath $folder.FullName -Recurse -File -Filter '*.yaml' | Select-String -Pattern $pattern |
            ForEach-Object { "$($_.Matches[0].Groups[1].Value) is outside the FormID range of a light plugin" }
    }
}

# Quotes an argument for a Windows command line. A backslash before the closing quote would escape it, so it is doubled.
function Format-Argument {
    param([Parameter(Mandatory)] [AllowEmptyString()] [string] $Value)
    if ($Value -and $Value -notmatch '[\s"]') { return $Value }
    '"' + ($Value -replace '(\\*)"', '$1$1\"' -replace '(\\+)$', '$1$1') + '"'
}

# A step of Invoke-Parallel that runs one of our scripts.
function New-ScriptStep {
    param([Parameter(Mandatory)] [string] $Name, [Parameter(Mandatory)] [string] $Script, [string[]] $Arguments = @())
    # By name: the path of the current process is not a shell when PowerShell 7 runs as a .NET tool.
    $shell = if ($PSVersionTable.PSEdition -eq 'Core') { 'pwsh' } else { 'powershell' }
    @{ Name = $Name; File = $shell; Arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $Script) + $Arguments }
}

# Memory of a program and of all those it started, in GB, from the list of every process (Win32_Process).
function Get-TreeMemory {
    param([Parameter(Mandatory)] [int] $Id, [Parameter(Mandatory)] [object[]] $Processes)
    $ids = New-Object 'System.Collections.Generic.HashSet[int]'
    [void]$ids.Add($Id)
    do { $more = @($Processes | Where-Object { $ids.Contains([int]$_.ParentProcessId) -and $ids.Add([int]$_.ProcessId) }) } while ($more.Count -gt 0)
    $bytes = 0.0 # None is left when it has just ended.
    foreach ($process in $Processes) { if ($ids.Contains([int]$process.ProcessId)) { $bytes += $process.WorkingSetSize } }
    $bytes / 1GB
}

# Runs programs side by side, at most $Throttle at a time. Each step has a Name, a File and Arguments, and writes to its own
# log. Two more keys are optional: Light, for a step that takes little memory and does not count in $Throttle; NotBeside, the pattern of the names that
# must not run at the same time (it waits, and a later step may take its place). -Watch also reads their memory every two seconds.
# Returns one result per step, in the same order: Name, ExitCode, Seconds, Log, PeakGB; the peak of all of them together goes to $script:PeakGB.
function Invoke-Parallel {
    param(
        [Parameter(Mandatory)] [object[]] $Steps,
        [Parameter(Mandatory)] [string] $LogDir,
        [int] $Throttle = 4,
        [switch] $Watch
    )

    New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
    $running = New-Object System.Collections.ArrayList
    $done = @{}
    $waiting = New-Object System.Collections.ArrayList (, $Steps)
    $sample = [Diagnostics.Stopwatch]::StartNew()
    if ($Watch) { $script:PeakGB = 0.0 }
    while ($waiting.Count -gt 0 -or $running.Count -gt 0) {
        foreach ($step in @($waiting)) {
            if (-not $step['Light'] -and @($running | Where-Object { -not $_.Step['Light'] }).Count -ge $Throttle) { continue }
            if (@($running | Where-Object { ($step['NotBeside'] -and $_.Step.Name -match $step['NotBeside']) -or ($_.Step['NotBeside'] -and $step.Name -match $_.Step['NotBeside']) }).Count -gt 0) { continue }
            $waiting.Remove($step)
            $log = Join-Path $LogDir (($step.Name -replace '[^\w.-]+', '-') + '.log')
            $arguments = (@($step.Arguments) | ForEach-Object { Format-Argument $_ }) -join ' '
            $process = Start-Process -FilePath $step.File -ArgumentList $arguments -NoNewWindow -PassThru `
                -RedirectStandardOutput $log -RedirectStandardError "$log.err"
            $null = $process.Handle # Without it, Windows PowerShell loses the exit code.
            [void]$running.Add([pscustomobject]@{ Step = $step; Process = $process; Log = $log; Clock = [Diagnostics.Stopwatch]::StartNew(); PeakGB = 0.0 })
        }

        if ($Watch -and $sample.Elapsed.TotalSeconds -ge 2) {
            $processes = @(Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId, WorkingSetSize)
            $total = 0.0
            foreach ($job in $running) {
                $used = Get-TreeMemory -Id $job.Process.Id -Processes $processes
                $job.PeakGB = [Math]::Max($job.PeakGB, $used)
                $total += $used
            }
            $script:PeakGB = [Math]::Max($script:PeakGB, $total)
            $sample.Restart()
        }

        foreach ($job in @($running | Where-Object { $_.Process.HasExited })) {
            $job.Process.WaitForExit()
            Get-Content -LiteralPath "$($job.Log).err" -Encoding UTF8 | Add-Content -LiteralPath $job.Log -Encoding UTF8
            $done[$job.Step.Name] = [pscustomobject]@{
                Name = $job.Step.Name; ExitCode = $job.Process.ExitCode; Seconds = [int]$job.Clock.Elapsed.TotalSeconds; Log = $job.Log; PeakGB = $job.PeakGB
            }
            $running.Remove($job)
        }
        Start-Sleep -Milliseconds 100
    }
    $Steps | ForEach-Object { $done[$_.Name] }
}

# Finds a master in the game folder, then in the mods of MO2. Several mods can hold plugins of the same name with other
# FormIDs (an ESL version next to the original): the one the player uses is then a setting, never a guess.
function Find-Master {
    param([Parameter(Mandatory)] [string] $Name, [Parameter(Mandatory)] $Settings)

    $inGame = Join-Path (Join-Path $Settings.gamePath 'Data') $Name
    if (Test-Path -LiteralPath $inGame -PathType Leaf) { return $inGame }

    $found = @(Get-ChildItem -LiteralPath $Settings.mo2ModsPath -Directory | Where-Object { [IO.File]::Exists((Join-Path $_.FullName $Name)) })
    if ($found.Count -eq 0) { throw "$Name not found in the game, nor in a mod of $($Settings.mo2ModsPath)." }
    if ($found.Count -gt 1) {
        $preferred = $Settings.PSObject.Properties['masterMods']
        $chosen = @($found | Where-Object { $preferred -and @($preferred.Value) -contains $_.Name })
        if ($chosen.Count -ne 1) {
            throw "$Name is in several mods: $(($found | ForEach-Object { $_.Name }) -join ', '). Add the one you play with to 'masterMods' in local.settings.json."
        }
        $found = $chosen
    }
    Join-Path $found[0].FullName $Name
}

# Collection patches that tools/works writes as a whole, by the end of their name.
function Get-DrawnCollections {
    param([string] $WorksDir = (Join-Path (Get-RepoRoot) 'tools\works'))

    @(Get-ChildItem -LiteralPath (Join-Path $WorksDir 'layouts\collections') -File -Filter '*.json' -ErrorAction SilentlyContinue | ForEach-Object { $_.BaseName })
}

# Masters of our plugins, read from their text. The masters of the game always count: third-party plugins need them too. A collection that
# tools/works has not written yet names its mod in what was measured of it.
function Get-MasterNames {
    param([Parameter(Mandatory)] [string] $PluginsDir, [string] $WorksDir = (Join-Path (Get-RepoRoot) 'tools\works'))

    $own = @(Get-ChildItem -LiteralPath $PluginsDir -Directory | ForEach-Object { $_.Name + '.esp' })
    $listed = @(Get-ChildItem -LiteralPath $PluginsDir -Directory | ForEach-Object { Join-Path $_.FullName 'RecordData.yaml' } |
            ForEach-Object { Select-String -LiteralPath $_ -Pattern '^\s*- Master: (.+?)\s*$' } | ForEach-Object { $_.Matches[0].Groups[1].Value })
    $drawn = @(Get-DrawnCollections -WorksDir $WorksDir | ForEach-Object { (Get-Content -LiteralPath (Join-Path $WorksDir "layouts\collectibles\$_.json") -Raw -Encoding UTF8 | ConvertFrom-Json).plugin })
    @('Skyrim.esm', 'Update.esm', 'Dawnguard.esm', 'HearthFires.esm', 'Dragonborn.esm') + $listed + $drawn | Where-Object { $own -notcontains $_ } | Select-Object -Unique
}

# Fills a folder under work/ with built plugins and every master they need, as the game would see them: this is what the audit and
# xEdit read. Masters are hard links, never changed: a link that is out of date is replaced, not written through.
function Update-CheckFolder {
    param(
        [Parameter(Mandatory)] [string] $Path,
        [Parameter(Mandatory)] [string[]] $Plugins,
        [Parameter(Mandatory)] $Settings
    )

    New-Item -ItemType Directory -Force -Path $Path | Out-Null
    foreach ($name in Get-MasterNames -PluginsDir (Get-RepoLayout).PluginsDir) {
        $source = Get-Item -LiteralPath (Find-Master -Name $name -Settings $Settings)
        $target = Join-Path $Path $name
        if (Test-Path -LiteralPath $target) {
            $current = Get-Item -LiteralPath $target
            if ($current.Length -eq $source.Length -and $current.LastWriteTimeUtc -eq $source.LastWriteTimeUtc) { continue }
            Remove-Item -LiteralPath $target
        }
        # Hard links do not cross volumes.
        try { New-Item -ItemType HardLink -Path $target -Value $source.FullName | Out-Null }
        catch { Copy-Item -LiteralPath $source.FullName -Destination $target }
    }
    foreach ($plugin in $Plugins) { Copy-Item -LiteralPath $plugin -Destination $Path -Force }
}

# Compiles a .NET tool of this repository and returns the path of its program.
function Get-Tool {
    param([Parameter(Mandatory)] [string] $Name, [switch] $NoBuild)
    $project = Join-Path (Join-Path (Get-RepoRoot) 'tools') $Name
    if (-not $NoBuild) {
        & dotnet build $project -c Release --nologo -v quiet | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "tools/$Name does not compile." }
    }
    # The folder has the name of the framework, which is not the same for all the tools.
    $framework = Select-String -LiteralPath (Join-Path $project "$Name.csproj") -Pattern '<TargetFramework>(.+)</TargetFramework>' | ForEach-Object { $_.Matches[0].Groups[1].Value }
    $program = Join-Path $project "bin\Release\$framework\$Name.dll"
    Assert-File $program "Program of tools/$Name"
    $program
}
