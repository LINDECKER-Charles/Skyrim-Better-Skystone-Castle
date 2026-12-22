<#
.SYNOPSIS
    Builds the plugins (Spriggit), the Papyrus scripts and the generated models and textures from the repository sources, into work/Data unless told otherwise.

.DESCRIPTION
    1. For each plugins/<Name>/ folder: Spriggit deserialize -> work/Data/<Name>.esp.
    2. Compiles scripts/Source/*.psc with the Creation Kit PapyrusCompiler into work/Data/Scripts.
    3. Builds the models and textures of assets/ (tools/containers.ps1): the containers into work/Data/meshes/BSC/Containers, the others
       under work/Data/meshes and work/Data/textures.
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

    # Stubs only declare members of other mods' scripts: imported, never compiled, so none of them can end up in Data.
    $imports = ($layout.PapyrusSource, $layout.PapyrusStubs, (Get-SkseSources), $vanilla) -join ';'
    & $settings.papyrusCompilerPath $layout.PapyrusSource `
        "-f=TESV_Papyrus_Flags.flg" "-i=$imports" "-o=$scripts" -all
    if ($LASTEXITCODE -ne 0) { throw "PapyrusCompiler failed with exit code $LASTEXITCODE." }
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
    Write-Host "Built the generated models and textures into $data"
}

Build-Plugins
Build-Scripts
if (-not $WithoutContainers) { Build-Containers }
Write-Host 'build: done.'
