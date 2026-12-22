<#
.SYNOPSIS
    Fails when a forbidden binary or third-party file is tracked, when assets/ holds anything else than recipes and our own pictures, when local settings are tracked, when the form lists of
    a collection no longer line up, when a light plugin holds a FormID outside its range, when a script looks up a record
    that does not exist, when git ignores part of the plugin sources, or when a JSON file does not parse.

.DESCRIPTION
    The repository never holds mod binaries: plugins are versioned as Spriggit text (plugins/), the rest is built.
    Files that must be tracked despite their extension are listed in .github/binary-allowlist.txt (one path per line,
    '#' starts a comment). Used by CI and runnable locally. Works on Windows PowerShell 5.1 and PowerShell 7.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'lib/Common.ps1')

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$forbidden = '.esp', '.esm', '.esl', '.bsa', '.ba2', '.pex', '.nif', '.dds', '.fuz', '.xwm', '.hkx', '.7z', '.zip', '.rar'

$allowFile = Join-Path $root '.github\binary-allowlist.txt'
$allowed = @()
if (Test-Path -LiteralPath $allowFile) {
    $allowed = @(Get-Content -LiteralPath $allowFile -Encoding UTF8 |
            ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
}

$tracked = @(& git -C $root ls-files)
if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed.' }

$violations = @()
foreach ($path in $tracked) {
    $extension = [IO.Path]::GetExtension($path).ToLowerInvariant()
    if ($forbidden -contains $extension -and $allowed -notcontains $path) { $violations += "forbidden file type: $path" }
    # A work of another author would go there: only recipes, the manifest and the pictures that our own scripts draw are ours.
    if ($path -like 'assets/pictures/*') {
        $file = Join-Path $root $path
        $script = @($tracked | Where-Object { $_ -like '*.py' -and (Split-Path -Parent $_) -eq (Split-Path -Parent $path) })
        if ($extension -notin '.png', '.py') { $violations += "only PNG pictures and the script that draws them go into assets/pictures: $path" }
        elseif ($script.Count -eq 0) { $violations += "no script beside this picture tells how it was drawn: $path" }
        elseif ((Test-Path -LiteralPath $file) -and (Get-Item -LiteralPath $file).Length -gt 2MB) { $violations += "picture over 2 MB: $path" }
    }
    elseif ($path -like 'assets/*' -and $extension -ne '.json' -and $path -ne 'assets/.gitkeep') { $violations += "only recipes go into assets: $path" }
    if ($path -eq 'local.settings.json') { $violations += 'local.settings.json must not be tracked' }
    if ($extension -eq '.json') {
        try { Get-Content -LiteralPath (Join-Path $root $path) -Raw -Encoding UTF8 | ConvertFrom-Json | Out-Null }
        catch { $violations += "invalid JSON: $path" }
    }
}

# Spriggit names the folder of a cell after its plugin ("... - 000800_X.esp"), which an ignore rule on *.esp also matches.
$ignored = @(& git -C $root ls-files --others --ignored --exclude-standard -- plugins)
if ($LASTEXITCODE -ne 0) { throw 'git ls-files --ignored failed.' }
$violations += @($ignored | ForEach-Object { "plugin source ignored by git: $_" })

$pluginsDir = Join-Path $root 'plugins'
$violations += @(Get-CollectionListProblems -PluginsDir $pluginsDir) + @(Get-LightPluginProblems -PluginsDir $pluginsDir)
$violations += @(Get-ScriptFormIdProblems -ScriptsDir (Join-Path $root 'scripts/Source') -PluginDir (Join-Path $pluginsDir 'BetterSkystoneCastle'))

if ($violations.Count -gt 0) {
    $violations | ForEach-Object { Write-Host "::error::$_" }
    throw "$($violations.Count) violation(s): see above."
}
Write-Host "check-repo: $($tracked.Count) tracked files, no forbidden file, plugins consistent."
