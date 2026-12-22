<#
.SYNOPSIS
    Tests of the functions that gather the works of other authors (tools/lib/Assets.ps1), and of those that choose what is shipped
    (tools/lib/Package.ps1), on made-up files in a temporary folder. Nothing is fetched.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../lib/Common.ps1')
. (Join-Path $PSScriptRoot '../lib/Assets.ps1')
. (Join-Path $PSScriptRoot '../lib/Package.ps1')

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

# Writes a file of the sandbox and returns the hash of its text.
function New-Download {
    param([string] $Path, [string] $Text)
    $file = Join-Path $sandbox $Path
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $file) | Out-Null
    [IO.File]::WriteAllText($file, $Text)
    $stream = [IO.File]::OpenRead($file)
    try { Get-Sha256 $stream } finally { $stream.Dispose() }
}

function New-Source {
    param([object[]] $Files, [hashtable] $More = @{})
    $source = @{ page = 'https://example.org/'; files = $Files } + $More
    $source | ConvertTo-Json -Depth 5 | ConvertFrom-Json
}

# Installs a source from the downloads of the case, and returns what is still missing.
function Invoke-Install {
    param([string] $Case, $Source, [switch] $Online)
    $index = New-AssetIndex -Folders (Join-Path $sandbox "$Case/downloads")
    @(Install-Source -Name 'Work' -Source $Source -Index $index -OutputDir (Join-Path $sandbox "$Case/out") -DownloadDir (Join-Path $sandbox "$Case/new") -Offline:(-not $Online)) -join ' '
}

# Stands in for the web: what each link gives, and what was asked.
$script:web = @{}
$script:asked = @()
function Invoke-WebRequest {
    param($Uri, $OutFile, $UserAgent, [switch] $UseBasicParsing, $TimeoutSec)
    $script:asked += "$Uri as $UserAgent"
    if (-not $script:web.ContainsKey("$Uri")) { throw '404' }
    Copy-Item -LiteralPath $script:web["$Uri"] -Destination $OutFile
}

try {
    New-Item -ItemType Directory -Force -Path $sandbox | Out-Null

    Test-That 'a file is found wherever it lies, and keeps the place of the manifest' {
        $hash = New-Download 'loose/downloads/some/where/wood.jpg' 'wood'
        Assert-Equal '' (Invoke-Install 'loose' (New-Source @(@{ path = 'textures/wood.jpg'; sha256 = $hash })))
        Assert-Equal 'wood' ([IO.File]::ReadAllText((Join-Path $sandbox 'loose/out/Work/textures/wood.jpg')))
    }
    Test-That 'a file is found inside a zip' {
        $hash = New-Download 'zip/content/deep/wood.jpg' 'wood in a zip'
        New-Item -ItemType Directory -Force -Path (Join-Path $sandbox 'zip/downloads') | Out-Null
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $sandbox 'zip/content'), (Join-Path $sandbox 'zip/downloads/a.zip'))
        Assert-Equal '' (Invoke-Install 'zip' (New-Source @(@{ path = 'wood.jpg'; sha256 = $hash })))
        Assert-Equal 'wood in a zip' ([IO.File]::ReadAllText((Join-Path $sandbox 'zip/out/Work/wood.jpg')))
    }
    Test-That 'of two files of the same name, the one with the right hash is taken' {
        New-Download 'twins/downloads/a/wood.jpg' 'another wood' | Out-Null
        $hash = New-Download 'twins/downloads/b/wood.jpg' 'the wood'
        Assert-Equal '' (Invoke-Install 'twins' (New-Source @(@{ path = 'wood.jpg'; sha256 = $hash })))
        Assert-Equal 'the wood' ([IO.File]::ReadAllText((Join-Path $sandbox 'twins/out/Work/wood.jpg')))
    }
    Test-That 'a file with a wrong hash is never used, even when it was there before' {
        New-Download 'wrong/downloads/wood.jpg' 'changed' | Out-Null
        New-Download 'wrong/out/Work/wood.jpg' 'old' | Out-Null
        Assert-Equal 'wood.jpg' (Invoke-Install 'wrong' (New-Source @(@{ path = 'wood.jpg'; sha256 = '0' * 64 })))
        Assert-Equal 0 @(Get-ChildItem -LiteralPath (Join-Path $sandbox 'wrong/out/Work')).Count
    }
    Test-That 'a zip that is damaged stops nothing' {
        New-Download 'damaged/downloads/a.zip' 'not a zip' | Out-Null
        $hash = New-Download 'damaged/downloads/wood.jpg' 'wood'
        Assert-Equal '' (Invoke-Install 'damaged' (New-Source @(@{ path = 'wood.jpg'; sha256 = $hash })))
    }
    Test-That 'a missing file is fetched from its link, under a name that says nothing of who asks' {
        $hash = New-Download 'web/site/wood.jpg' 'from the web'
        $script:web['https://example.org/x?file=1'] = Join-Path $sandbox 'web/site/wood.jpg'
        Assert-Equal '' (Invoke-Install 'web' (New-Source @(@{ path = 'wood.jpg'; sha256 = $hash; url = 'https://example.org/x?file=1' })) -Online)
        Assert-Equal 'https://example.org/x?file=1 as asset-fetch/1.0' $script:asked[-1]
        Assert-Equal 'from the web' ([IO.File]::ReadAllText((Join-Path $sandbox 'web/out/Work/wood.jpg')))
    }
    Test-That 'what the web gives is checked too' {
        New-Download 'liar/site/wood.jpg' 'something else' | Out-Null
        $script:web['https://example.org/liar'] = Join-Path $sandbox 'liar/site/wood.jpg'
        Assert-Equal 'wood.jpg' (Invoke-Install 'liar' (New-Source @(@{ path = 'wood.jpg'; sha256 = 'a' * 64; url = 'https://example.org/liar' })) -Online)
    }
    Test-That 'nothing is fetched by hand, offline, without https, nor twice as a failure' {
        $count = $script:asked.Count
        $file = @{ path = 'wood.jpg'; sha256 = 'a' * 64; url = 'https://example.org/none' }
        Assert-Equal 'wood.jpg' (Invoke-Install 'none' (New-Source @($file) @{ manual = 'a reason' }) -Online)
        Assert-Equal 'wood.jpg' (Invoke-Install 'none' (New-Source @($file)))
        Assert-Equal 'wood.jpg' (Invoke-Install 'none' (New-Source @(@{ path = 'wood.jpg'; sha256 = 'a' * 64; url = 'http://example.org/none' })) -Online)
        Assert-Equal $count $script:asked.Count
        Assert-Equal 'wood.jpg' (Invoke-Install 'none' (New-Source @($file)) -Online)
    }
    Test-That 'only the sources that a recipe names are gathered' {
        New-Download 'used/assets/materials/A.json' '{ "colour": "Oak/a.jpg" }' | Out-Null
        New-Download 'used/assets/sources.json' '{ "Oak/": 0 }' | Out-Null
        $manifest = '{ "Oak": { "page": "" }, "Oak2": { "page": "" }, "Pine": { "page": "" } }' | ConvertFrom-Json
        Assert-Equal 'Oak' @(Get-UsedSources -AssetsDir (Join-Path $sandbox 'used/assets') -Manifest $manifest | ForEach-Object { $_.Name })
    }
    Test-That 'what the plugins and scripts name is shipped, with the textures of these models, and nothing else' {
        New-Download 'ship/plugins/Mod/Statics/A.yaml' "Model:`n  File: BSC\Hall\Chair.nif`n  Other: Furniture\Bed.nif" | Out-Null
        New-Download 'ship/plugins/Mod/TextureSets/B.yaml' 'Diffuse: BSC\Oak.dds' | Out-Null
        New-Download 'ship/scripts/C.psc' 'String Shown = "meshes\\BSC\\Glass.nif"' | Out-Null
        New-Download 'ship/data/meshes/BSC/Hall/Chair.nif' "`0`0textures\BSC\Hall\Chair_n.dds`0x`0textures\clutter\bed.dds`0" | Out-Null
        New-Download 'ship/data/BetterSkystoneCastle.esp' "TES4`0MODL`0BSC\Replayed.nif`0" | Out-Null
        New-Download 'ship/data/meshes/BSC/Unused.nif' 'textures\BSC\Unused.dds' | Out-Null
        Assert-Equal 'meshes\bsc\glass.nif meshes\bsc\hall\chair.nif meshes\bsc\replayed.nif textures\bsc\hall\chair_n.dds textures\bsc\oak.dds' `
            @(Get-ReachedFiles -DataPath (Join-Path $sandbox 'ship/data') -SourceDirs (Join-Path $sandbox 'ship/plugins'), (Join-Path $sandbox 'ship/scripts'))
    }
}
finally { if (Test-Path -LiteralPath $sandbox) { Remove-Item -LiteralPath $sandbox -Recurse -Force } }

Write-Host "assets tests: $script:passed passed, $script:failed failed."
if ($script:failed -gt 0) { exit 1 }
