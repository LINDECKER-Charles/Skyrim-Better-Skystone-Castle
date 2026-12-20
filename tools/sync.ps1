<#
.SYNOPSIS
    Serializes the plugin saved by the Creation Kit (work/Data) back to Spriggit text in plugins/.

.DESCRIPTION
    Run it after every save in the CK or xEdit, before committing. Then prints `git status --short plugins`.
    Refuses when work/Data holds no BetterSkystoneCastle.esp, or when the plugin text folder has uncommitted changes
    that the serialization would overwrite (use -Force to serialize anyway).
#>
[CmdletBinding()]
param(
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$settings = Get-LocalSettings -Required 'spriggitPath'
$layout = Get-RepoLayout
$version = Get-OptionalSetting $settings 'spriggitPackageVersion' ''

if (-not (Test-Path -LiteralPath $layout.PluginBinary -PathType Leaf)) {
    throw "$($layout.PluginBinary) not found. Save the plugin from the Creation Kit first (see docs/WORKFLOW.md)."
}

# Existing text: reuse its Spriggit version so that a sync never silently upgrades the serialization format.
$meta = Join-Path $layout.PluginSource 'spriggit-meta.json'
if (Test-Path -LiteralPath $meta) {
    $recorded = (Get-Content -LiteralPath $meta -Raw -Encoding UTF8 | ConvertFrom-Json).Version
    if ($recorded) { $version = [string]$recorded }

    if (-not $Force) {
        $dirty = @(& git -C $layout.Root status --short -- $layout.PluginSource)
        if ($dirty.Count -gt 0) {
            throw "plugins/ has uncommitted changes. Commit or stash them first, or rerun with -Force.`n$($dirty -join "`n")"
        }
    }
}

Write-Host "Spriggit serialize $($layout.PluginBinary) -> $($layout.PluginSource)"
Invoke-Spriggit -Mode serialize -SpriggitPath $settings.spriggitPath -InputPath $layout.PluginBinary `
    -OutputPath $layout.PluginSource -PackageVersion $version

Write-Host ''
& git -C $layout.Root status --short -- plugins
