<#
.SYNOPSIS
    Serializes the plugins saved by the Creation Kit (work/Data) back to Spriggit text in plugins/.

.DESCRIPTION
    Run it after every save in the CK or xEdit, before committing. Handles every BetterSkystoneCastle*.esp of work/Data
    (the main plugin and the collection patches), or only the ones named with -Plugin. Then prints
    `git status --short plugins`. Refuses when the text folder of a plugin has uncommitted changes that the
    serialization would overwrite (use -Force to serialize anyway).

.EXAMPLE
    .\tools\sync.ps1 -Plugin BetterSkystoneCastle-WorldOfDucky
#>
[CmdletBinding()]
param(
    [string[]] $Plugin,
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$settings = Get-LocalSettings -Required 'spriggitPath'
$layout = Get-RepoLayout
$defaultVersion = Get-OptionalSetting $settings 'spriggitPackageVersion' ''

function Get-PluginsToSync {
    $found = @(Get-ChildItem -LiteralPath $layout.WorkData -Filter 'BetterSkystoneCastle*.esp' -File -ErrorAction SilentlyContinue)
    if ($found.Count -eq 0) { throw "No BetterSkystoneCastle*.esp in $($layout.WorkData). Save a plugin from the Creation Kit first (see docs/WORKFLOW.md)." }
    if (-not $Plugin) { return $found }

    foreach ($name in $Plugin) {
        $match = @($found | Where-Object { $_.BaseName -eq [IO.Path]::GetFileNameWithoutExtension($name) })
        if ($match.Count -eq 0) { throw "$name not found in $($layout.WorkData)." }
        $match[0]
    }
}

# Existing text: reuse its Spriggit version so that a sync never silently upgrades the serialization format.
function Get-SerializationVersion {
    param([string] $TextFolder)
    $meta = Join-Path $TextFolder 'spriggit-meta.json'
    if (-not (Test-Path -LiteralPath $meta)) { return $defaultVersion }
    $recorded = (Get-Content -LiteralPath $meta -Raw -Encoding UTF8 | ConvertFrom-Json).Version
    if ($recorded) { [string]$recorded } else { $defaultVersion }
}

$jobs = @(Get-PluginsToSync | ForEach-Object {
        [pscustomobject]@{ Binary = $_.FullName; Text = Join-Path $layout.PluginsDir $_.BaseName }
    })

if (-not $Force) {
    $dirty = @($jobs | ForEach-Object { & git -C $layout.Root status --short -- $_.Text })
    if ($dirty.Count -gt 0) {
        throw "plugins/ has uncommitted changes. Commit or stash them first, or rerun with -Force.`n$($dirty -join "`n")"
    }
}

foreach ($job in $jobs) {
    Write-Host "Spriggit serialize $($job.Binary) -> $($job.Text)"
    Invoke-Spriggit -Mode serialize -SpriggitPath $settings.spriggitPath -InputPath $job.Binary `
        -OutputPath $job.Text -PackageVersion (Get-SerializationVersion $job.Text)
}

Write-Host ''
& git -C $layout.Root status --short -- plugins

$problems = @(Get-CollectionListProblems -PluginsDir $layout.PluginsDir)
if ($problems.Count -gt 0) {
    throw "A displayed piece was deleted, its collection would show the wrong objects. Undo the deletion (move the piece out of sight instead).`n$($problems -join "`n")"
}

$problems = @(Get-LightPluginProblems -PluginsDir $layout.PluginsDir)
if ($problems.Count -gt 0) {
    throw "New records do not fit in a light plugin. In xEdit, right-click the plugin and run 'Compact FormIDs for ESL', then sync again. Only do it before the plugin is used in a save.`n$($problems -join "`n")"
}
