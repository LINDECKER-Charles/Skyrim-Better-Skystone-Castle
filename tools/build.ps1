<#
.SYNOPSIS
    Builds the plugins (Spriggit), the Papyrus scripts and the generated models and textures from the repository sources, into work/Data unless told otherwise.

.DESCRIPTION
    1. For each plugins/<Name>/ folder: Spriggit deserialize -> work/Data/<Name>.esp.
    2. Compiles scripts/Source/*.psc with the Creation Kit PapyrusCompiler into work/Data/Scripts. Skipped when neither the sources, the stubs
       nor the compiler changed since the last compilation into that folder, and each script still has its .pex (work/stamps).
    3. Builds the models and textures of assets/ (tools/containers.ps1): the containers into work/Data/meshes/BSC/Containers, the others
       under work/Data/meshes and work/Data/textures. What they take from other authors is gathered by tools/assets.ps1.
    Each step is skipped cleanly when its sources do not exist yet. Writes only under work/.
    The vanilla Papyrus sources are extracted once from <gamePath>\Data\Scripts.zip into work/vanilla-scripts.
    The SKSE sources are read from <gamePath>\Data\Scripts\Source, where the SKSE64 archive installs them.

.PARAMETER OutputPath
    Folder under work/ to build into. The default, work/Data, is the installed mod: tools/test.ps1 builds elsewhere.

.PARAMETER WithoutContainers
    Leaves the generated models and textures as they are: only a change of recipe needs them built again.
#>
[CmdletBinding()]
param([string] $OutputPath, [switch] $WithoutContainers)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$settings = Get-LocalSettings -Required 'gamePath', 'spriggitPath', 'papyrusCompilerPath'
$layout = Get-RepoLayout
$data = $layout.WorkData
if ($OutputPath) {
    $data = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
    New-Item -ItemType Directory -Force -Path $data | Out-Null
}
$scripts = Join-Path $data 'Scripts'

function Build-Plugins {
    $folders = @(Get-ChildItem -LiteralPath $layout.PluginsDir -Directory -ErrorAction SilentlyContinue)
    if ($folders.Count -eq 0) {
        Write-Host 'plugins/: no plugin yet, skipped.'
        return
    }
    if (-not (Test-Path -LiteralPath $data)) { throw 'work/Data not found. Run tools/setup-dev.ps1 first.' }

    Assert-File $settings.spriggitPath 'Spriggit CLI (spriggitPath)'
    $steps = @($folders | ForEach-Object {
            $target = Join-Path $data ($_.Name + '.esp')
            Write-Host "Spriggit deserialize $($_.Name) -> $target"
            @{ Name = $_.Name; File = $settings.spriggitPath; Arguments = Get-SpriggitArguments -Mode deserialize -InputPath $_.FullName -OutputPath $target }
        })
    # The first one alone: on a new machine, it downloads the package that the others then share.
    $logs = Join-Path $layout.Root 'work\logs\spriggit'
    $results = @(Invoke-Parallel -Steps $steps[0] -LogDir $logs)
    if ($steps.Count -gt 1) { $results += @(Invoke-Parallel -Steps $steps[1..($steps.Count - 1)] -LogDir $logs -Throttle 8) }
    $failed = @($results | Where-Object { $_.ExitCode -ne 0 })
    if ($failed.Count -gt 0) {
        $failed | ForEach-Object { Get-Content -LiteralPath $_.Log -Encoding UTF8 -Tail 20 | Write-Host }
        throw "Spriggit deserialize failed for $(($failed | ForEach-Object { $_.Name }) -join ', ')."
    }
}

# Vanilla sources and TESV_Papyrus_Flags.flg live in Data\Scripts.zip (Source\Scripts\*). Extracted under work/ only.
function Initialize-VanillaSources {
    $sourceDir = Join-Path $layout.WorkVanilla 'Source\Scripts'
    $flags = Join-Path $sourceDir 'TESV_Papyrus_Flags.flg'
    if (Test-Path -LiteralPath $flags) { return $sourceDir }

    $zip = Join-Path $settings.gamePath 'Data\Scripts.zip'
    Assert-File $zip 'Vanilla script archive (<gamePath>\Data\Scripts.zip)'
    Write-Host "Extracting vanilla Papyrus sources to $($layout.WorkVanilla) (once)..."
    # Not Expand-Archive: it takes minutes for these thousands of small files. The flags file comes last: it marks a complete extraction.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    New-Item -ItemType Directory -Force -Path $sourceDir | Out-Null
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $archive.Entries | Where-Object { $_.Name -and ($_.FullName -replace '\\', '/') -eq "Source/Scripts/$($_.Name)" } |
            Sort-Object { $_.Name -eq 'TESV_Papyrus_Flags.flg' } |
            ForEach-Object { [IO.Compression.ZipFileExtensions]::ExtractToFile($_, (Join-Path $sourceDir $_.Name), $true) }
    }
    finally { $archive.Dispose() }
    Assert-File $flags 'TESV_Papyrus_Flags.flg after extraction'
    $sourceDir
}

# SKSE redeclares vanilla scripts (Form, ObjectReference...) with its own functions, so its folder is imported before them.
function Get-SkseSources {
    $sourceDir = Join-Path $settings.gamePath 'Data\Scripts\Source'
    Assert-File (Join-Path $sourceDir 'SKSE.psc') 'SKSE64 script sources (Data\Scripts\Source of the SKSE64 archive)'
    $sourceDir
}

# What makes the .pex of a folder current: the hash of each of our sources and stubs; the size and date of each source of the game and of SKSE,
# and of the compiler.
function Get-ScriptsFingerprint {
    param([Parameter(Mandatory)] [string[]] $Ours, [Parameter(Mandatory)] [string[]] $Theirs)
    $read = { param($folders) @($folders | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Get-ChildItem -LiteralPath $_ -Filter '*.psc' -File } | Sort-Object FullName) }
    $lines = @(& $read $Ours | ForEach-Object { "$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash) $($_.Directory.Name)/$($_.Name)" })
    $lines += @(@(& $read $Theirs) + @(Get-Item -LiteralPath $settings.papyrusCompilerPath) | ForEach-Object { "$($_.FullName) $($_.Length) $($_.LastWriteTimeUtc.Ticks)" })
    $lines -join "`n"
}

function Build-Scripts {
    $sources = @(Get-ChildItem -LiteralPath $layout.PapyrusSource -Filter '*.psc' -File -ErrorAction SilentlyContinue)
    if ($sources.Count -eq 0) {
        Write-Host 'scripts/Source: no .psc yet, skipped.'
        return
    }
    if (-not (Test-Path -LiteralPath $data)) { throw 'work/Data not found. Run tools/setup-dev.ps1 first.' }
    Assert-File $settings.papyrusCompilerPath 'PapyrusCompiler.exe (papyrusCompilerPath)'

    $vanilla = Initialize-VanillaSources
    if (-not (Test-Path -LiteralPath $scripts)) { New-Item -ItemType Directory -Path $scripts | Out-Null }

    # Compiling the 125 scripts takes most of a build: a replay or a test that changed no script does without it.
    # Beside the build, never in it: a folder of the build can become a mod.
    $stamps = Join-Path $layout.Root 'work\stamps'
    New-Item -ItemType Directory -Force -Path $stamps | Out-Null
    $name = if ($scripts.StartsWith($layout.Root, [StringComparison]::OrdinalIgnoreCase)) { $scripts.Substring($layout.Root.Length) } else { $scripts }
    $stamp = Join-Path $stamps (($name.Trim('\') -replace '[\\/:]', '_') + '.sha256')
    $fingerprint = Get-ScriptsFingerprint -Ours $layout.PapyrusSource, $layout.PapyrusStubs -Theirs (Get-SkseSources), $vanilla
    $missing = @($sources | Where-Object { -not (Test-Path -LiteralPath (Join-Path $scripts ($_.BaseName + '.pex'))) })
    if ($missing.Count -eq 0 -and (Test-Path -LiteralPath $stamp) -and [IO.File]::ReadAllText($stamp) -ceq $fingerprint) {
        Write-Host "scripts/Source: unchanged since the last compilation into $scripts, not compiled again."
        return
    }
    if (Test-Path -LiteralPath $stamp) { Remove-Item -LiteralPath $stamp }

    # Stubs only declare members of other mods' scripts: imported, never compiled, so none of them can end up in Data.
    $imports = ($layout.PapyrusSource, $layout.PapyrusStubs, (Get-SkseSources), $vanilla) -join ';'
    & $settings.papyrusCompilerPath $layout.PapyrusSource `
        "-f=TESV_Papyrus_Flags.flg" "-i=$imports" "-o=$scripts" -all
    if ($LASTEXITCODE -ne 0) { throw "PapyrusCompiler failed with exit code $LASTEXITCODE." }
    [IO.File]::WriteAllText($stamp, $fingerprint)
    Write-Host "Compiled $($sources.Count) script(s) into $scripts"
}

function Build-Containers {
    if (-not (Test-Path -LiteralPath (Join-Path $layout.Root 'assets'))) {
        Write-Host 'assets: no recipe yet, skipped.'
        return
    }
    $result = @(Invoke-Parallel -Steps (New-ScriptStep 'containers' (Join-Path $PSScriptRoot 'containers.ps1') @('-DataPath', $data)) -LogDir (Join-Path $layout.Root 'work\logs'))[0]
    if ($result.ExitCode -ne 0) {
        Get-Content -LiteralPath $result.Log -Encoding UTF8 -Tail 20 | Write-Host
        throw 'The generated models and textures cannot be built.'
    }
    Select-String -LiteralPath $result.Log -Pattern '^(MISSING|FALLBACK|HEAVY) ' -Encoding UTF8 | ForEach-Object { Write-Host $_.Line }
    Write-Host "Built the generated models and textures into $data"
}

# Spriggit keeps no next FormID, and Mutagen then gives the highest record + 1: past the controller, among the FormIDs that scripts look
# up (0x0F0000 and up), where the Creation Kit would make its records. The plugin gets the works' value instead, as FormKeyStore.NextFormID
# computes it: past the blocks of the themes, and past every key below the looked-up ones. The audit's rule 13 checks the result.
# A patch gets the number after the last one it no longer uses (layouts/retired.json): a save would hide whatever took one of those.
function Set-NextFormId {
    $plugin = Join-Path $data 'BetterSkystoneCastle.esp'
    $works = Join-Path $layout.Root 'tools\works'
    $files = @(@(Join-Path $works 'formkeys.json') + @(Get-ChildItem -LiteralPath (Join-Path $works 'formkeys') -Filter '*.json' -File -ErrorAction SilentlyContinue |
                ForEach-Object { $_.FullName }) | Where-Object { Test-Path -LiteralPath $_ })
    if (-not (Test-Path -LiteralPath $plugin) -or $files.Count -eq 0) { return }

    $themesEnd = 0x048000
    $lookedUp = 0x0F0000
    $highest = 0
    foreach ($file in $files) {
        $keys = Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($id in $keys.PSObject.Properties | ForEach-Object { $_.Value }) {
            if ($id -lt $lookedUp -and $id -gt $highest) { $highest = $id }
        }
    }
    $next = [Math]::Max($themesEnd, $highest + 1)

    Write-NextFormId $plugin $next

    $retired = Get-Content -LiteralPath (Join-Path $works 'layouts\retired.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($patch in $retired.PSObject.Properties | Where-Object { $_.Name -ne 'BetterSkystoneCastle.esp' }) {
        $path = Join-Path $data $patch.Name
        if (Test-Path -LiteralPath $path) { Write-NextFormId $path ([Convert]::ToUInt32(($patch.Value -split '[ -]')[-1], 16) + 1) }
    }

    foreach ($file in @(Get-ChildItem -LiteralPath (Join-Path $works 'formkeys\patches') -Filter '*.json' -File -ErrorAction SilentlyContinue)) {
        $path = Join-Path $data "BetterSkystoneCastle-$($file.BaseName).esp"
        $keys = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        $last = ($keys.PSObject.Properties | ForEach-Object { $_.Value } | Measure-Object -Maximum).Maximum
        if (Test-Path -LiteralPath $path) { Write-NextFormId $path ([uint32]$last + 1) }
    }
}

# Raises the next FormID of a plugin, and never lowers that of a patch: what is above the retired numbers may be its own newer records.
function Write-NextFormId([string]$Plugin, [uint32]$Next) {
    # The TES4 record header (24 bytes), then HEDR: its type and size (6), the version (4), the number of records (4), the next FormID (4).
    $stream = [IO.File]::Open($Plugin, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite)
    try {
        $head = New-Object byte[] 42
        $read = $stream.Read($head, 0, $head.Length)
        if ($read -ne $head.Length -or [Text.Encoding]::ASCII.GetString($head, 0, 4) -ne 'TES4' -or [Text.Encoding]::ASCII.GetString($head, 24, 4) -ne 'HEDR') {
            throw "$Plugin does not start with a TES4 header and its HEDR."
        }
        if ((Split-Path -Leaf $Plugin) -ne 'BetterSkystoneCastle.esp') { $Next = [Math]::Max($Next, [BitConverter]::ToUInt32($head, 38)) }
        $stream.Position = 38
        $stream.Write([BitConverter]::GetBytes($Next), 0, 4)
    }
    finally { $stream.Dispose() }
    Write-Host ('{0}: next FormID {1:X6}' -f (Split-Path -Leaf $Plugin), $Next)
}

Build-Plugins
Set-NextFormId
Build-Scripts
if (-not $WithoutContainers) { Build-Containers }
Write-Host 'build: done.'
