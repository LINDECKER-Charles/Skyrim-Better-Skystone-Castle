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
        WorkScripts    = Join-Path $root 'work\Data\Scripts'
        WorkVanilla    = Join-Path $root 'work\vanilla-scripts'
    }
}

# Single place that knows the Spriggit CLI syntax (verified against Spriggit.CLI 0.41.0 --help and a round trip).
#   serialize   : -i <plugin file>   -o <text folder>  -g <GameRelease> -p <package> -v <package version>
#   deserialize : -i <text folder>   -o <plugin file>  (package and version are read from spriggit-meta.json)
function Invoke-Spriggit {
    param(
        [Parameter(Mandatory)] [ValidateSet('serialize', 'deserialize')] [string] $Mode,
        [Parameter(Mandatory)] [string] $SpriggitPath,
        [Parameter(Mandatory)] [string] $InputPath,
        [Parameter(Mandatory)] [string] $OutputPath,
        [string] $PackageVersion
    )

    Assert-File $SpriggitPath 'Spriggit CLI (spriggitPath)'

    if ($Mode -eq 'serialize') {
        if ([string]::IsNullOrWhiteSpace($PackageVersion)) {
            throw "Spriggit serialize requires a package version (spriggitPackageVersion in local.settings.json, e.g. 0.41.0)."
        }
        $arguments = @('serialize', '-i', $InputPath, '-o', $OutputPath, '-g', $script:GameRelease,
            '-p', $script:SpriggitPackageName, '-v', $PackageVersion, '-c')
    }
    else {
        $arguments = @('deserialize', '-i', $InputPath, '-o', $OutputPath)
    }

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
# per literal without a matching record in the main plugin.
function Get-ScriptFormIdProblems {
    param([Parameter(Mandatory)] [string] $ScriptsDir, [Parameter(Mandatory)] [string] $PluginDir)

    $known = @(Get-ChildItem -LiteralPath $PluginDir -Recurse -File -Filter '*.yaml' |
            Select-String -Pattern '^\s*(?:- )?FormKey: ([0-9A-F]{6}):' | ForEach-Object { $_.Matches[0].Groups[1].Value })
    Get-ChildItem -LiteralPath $ScriptsDir -File -Filter '*.psc' |
        Select-String -Pattern 'GetFormFromFile\(0x([0-9A-Fa-f]+)' |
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
