<#
.SYNOPSIS
    One-time dev environment setup: validates paths, creates work/Data and the MO2 directory junction.

.DESCRIPTION
    Creates <mo2ModsPath>\<devModName> as a directory junction to <repo>\work\Data so that the Creation Kit,
    launched through MO2, saves BetterSkystoneCastle.esp inside the repository workspace.
    Never deletes anything. Refuses when the MO2 folder exists and is not already the expected junction.
    Does not touch modlist.txt, plugins.txt or any MO2 profile: enable the mod by hand in the dev instance's profile.
    mo2ModsPath is the mods folder of the dedicated dev MO2 instance, not of your main one.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$settings = Get-LocalSettings -Required 'gamePath', 'mo2ModsPath', 'spriggitPath', 'papyrusCompilerPath'
$layout = Get-RepoLayout
$modName = Get-OptionalSetting $settings 'devModName' 'Better Skystone Castle [dev]'

Assert-Directory $settings.gamePath 'Game folder (gamePath)'
Assert-File (Join-Path $settings.gamePath 'SkyrimSE.exe') 'SkyrimSE.exe in gamePath'
Assert-Directory $settings.mo2ModsPath 'MO2 mods folder (mo2ModsPath)'
Assert-File $settings.spriggitPath 'Spriggit CLI (spriggitPath)'
Assert-File $settings.papyrusCompilerPath 'PapyrusCompiler.exe (papyrusCompilerPath)'

if (-not (Test-Path -LiteralPath $layout.WorkData)) {
    New-Item -ItemType Directory -Path $layout.WorkData | Out-Null
    Write-Host "Created $($layout.WorkData)"
}

$junction = Join-Path $settings.mo2ModsPath $modName
if (Test-Path -LiteralPath $junction) {
    if (Test-JunctionTo -Path $junction -Target $layout.WorkData) {
        Write-Host "Junction already in place: $junction -> $($layout.WorkData)"
    }
    else {
        throw "'$junction' exists and is not a junction to '$($layout.WorkData)'. Refusing to touch it: move or rename it yourself, then rerun."
    }
}
else {
    New-Item -ItemType Junction -Path $junction -Target $layout.WorkData | Out-Null
    Write-Host "Created junction: $junction -> $($layout.WorkData)"
}

Write-Host ''
Write-Host 'Next (manual, in MO2): refresh the mod list, enable the mod in the dev instance''s profile, see docs/SDK.md.'
