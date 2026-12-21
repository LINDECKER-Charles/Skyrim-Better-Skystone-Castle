<#
.SYNOPSIS
    Builds work/Data from the repository sources: plugins (Spriggit) and Papyrus scripts.

.DESCRIPTION
    1. For each plugins/<Name>/ folder: Spriggit deserialize -> work/Data/<Name>.esp.
    2. Compiles scripts/Source/*.psc with the Creation Kit PapyrusCompiler into work/Data/Scripts.
    Each step is skipped cleanly when its sources do not exist yet. Writes only under work/.
    The vanilla Papyrus sources are extracted once from <gamePath>\Data\Scripts.zip into work/vanilla-scripts.
    The SKSE sources are read from <gamePath>\Data\Scripts\Source, where the SKSE64 archive installs them.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$settings = Get-LocalSettings -Required 'gamePath', 'spriggitPath', 'papyrusCompilerPath'
$layout = Get-RepoLayout

function Build-Plugins {
    $folders = @(Get-ChildItem -LiteralPath $layout.PluginsDir -Directory -ErrorAction SilentlyContinue)
    if ($folders.Count -eq 0) {
        Write-Host 'plugins/: no plugin yet, skipped.'
        return
    }
    if (-not (Test-Path -LiteralPath $layout.WorkData)) { throw 'work/Data not found. Run tools/setup-dev.ps1 first.' }

    foreach ($folder in $folders) {
        $target = Join-Path $layout.WorkData ($folder.Name + '.esp')
        Write-Host "Spriggit deserialize $($folder.Name) -> $target"
        Invoke-Spriggit -Mode deserialize -SpriggitPath $settings.spriggitPath -InputPath $folder.FullName -OutputPath $target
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
    Expand-Archive -LiteralPath $zip -DestinationPath $layout.WorkVanilla -Force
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
    if (-not (Test-Path -LiteralPath $layout.WorkData)) { throw 'work/Data not found. Run tools/setup-dev.ps1 first.' }
    Assert-File $settings.papyrusCompilerPath 'PapyrusCompiler.exe (papyrusCompilerPath)'

    $vanilla = Initialize-VanillaSources
    if (-not (Test-Path -LiteralPath $layout.WorkScripts)) { New-Item -ItemType Directory -Path $layout.WorkScripts | Out-Null }

    # Stubs only declare members of other mods' scripts: imported, never compiled, so none of them can end up in Data.
    $imports = ($layout.PapyrusSource, $layout.PapyrusStubs, (Get-SkseSources), $vanilla) -join ';'
    & $settings.papyrusCompilerPath $layout.PapyrusSource `
        "-f=TESV_Papyrus_Flags.flg" "-i=$imports" "-o=$($layout.WorkScripts)" -all
    if ($LASTEXITCODE -ne 0) { throw "PapyrusCompiler failed with exit code $LASTEXITCODE." }
    Write-Host "Compiled $($sources.Count) script(s) into $($layout.WorkScripts)"
}

Build-Plugins
Build-Scripts
Write-Host 'build: done.'
