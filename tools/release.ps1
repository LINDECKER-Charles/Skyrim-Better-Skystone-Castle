<#
.SYNOPSIS
    Makes the archive of a version that players install: built from the committed sources, with an installer that offers the patches.

.DESCRIPTION
    1. Refuses uncommitted changes and an installer that forgets a plugin.
    2. Builds everything into a new folder, work/release/<version>-<commit>, never into work/Data (tools/build.ps1), and refuses a list of the levels of detail that is out of date.
    3. Keeps what the plugins use (tools/package.ps1), and takes the names of the account and of the computer out of the scripts.
    4. Zips it with the installer of tools/installer, the credits and the licence, then reads the archive back.
    Publishes nothing and deletes nothing. Run tools/test.ps1 on the same commit first.

.PARAMETER Version
    Semantic version, without a "v" before it.

.PARAMETER DataPath
    A build of this very commit, to save building it again.

.EXAMPLE
    tools/release.ps1 -Version 0.1.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$')] [string] $Version,
    [string] $DataPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')
. (Join-Path $PSScriptRoot 'lib\Release.ps1')

$layout = Get-RepoLayout
$installer = Join-Path $PSScriptRoot 'installer'
$changes = @(& git -C $layout.Root status --porcelain)
if ($LASTEXITCODE -ne 0) { throw 'git status failed.' }
if ($changes.Count -gt 0) { throw "Uncommitted changes: a version is made from a commit.`n$($changes -join "`n")" }
$problems = @(Get-InstallerProblems -ConfigPath (Join-Path $installer 'ModuleConfig.xml') -PluginsDir $layout.PluginsDir)
if ($problems.Count -gt 0) { throw "The installer does not fit the plugins:`n$($problems -join "`n")" }

$commit = & git -C $layout.Root rev-parse --short=8 HEAD
$folder = Join-Path $layout.Root "work\release\$Version-$commit"
if (Test-Path -LiteralPath $folder) { throw "$folder is there already: this commit was packed before. Move it away first." }
$package = Join-Path $folder 'package'
$content = Join-Path $folder 'content'
New-Item -ItemType Directory -Force -Path $content, (Join-Path $content 'Patches'), (Join-Path $content 'fomod') | Out-Null

$data = if ($DataPath) { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath) } else { Join-Path $folder 'build' }
if (-not $DataPath) { & (Join-Path $PSScriptRoot 'build.ps1') -OutputPath $data }
$published = @(& dotnet (Get-Tool 'works') 'detail' (Join-Path $data 'BetterSkystoneCastle.esp')) -join "`n"
if ($LASTEXITCODE -ne 0) { throw 'works detail failed.' }
$problems = @(Get-DetailProblems -Listed ([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'works\layouts\delivereddetail.json'))) -Published $published)
if ($problems.Count -gt 0) { throw "tools/works/layouts/delivereddetail.json does not hold what this version hides at a level of detail ($($problems.Count) pieces): write there what 'works detail <plugin>' prints.`n$(($problems | Select-Object -First 5) -join "`n")" }
& (Join-Path $PSScriptRoot 'package.ps1') -DataPath $data -OutputPath $package

Get-ChildItem -LiteralPath $package -File -Filter 'BetterSkystoneCastle-*.esp' | Move-Item -Destination (Join-Path $content 'Patches')
Move-Item -LiteralPath $package -Destination (Join-Path $content 'Core')
Get-ChildItem -LiteralPath (Join-Path $content 'Core\Scripts') -File -Filter '*.pex' | ForEach-Object { Clear-ScriptIdentity $_.FullName }

$utf8 = New-Object Text.UTF8Encoding $false
foreach ($file in @{ 'info.xml' = 'fomod\info.xml'; 'ModuleConfig.xml' = 'fomod\ModuleConfig.xml'; 'README.txt' = 'README.txt' }.GetEnumerator()) {
    $text = [IO.File]::ReadAllText((Join-Path $installer $file.Key)).Replace('{version}', $Version)
    [IO.File]::WriteAllText((Join-Path $content $file.Value), $text, $utf8)
}
Copy-Item -LiteralPath (Join-Path $layout.Root 'LICENSE'), (Join-Path $layout.Root 'docs\CREDITS.md') -Destination $content

$archive = Join-Path $folder "BetterSkystoneCastle-$Version.zip"
New-ReleaseArchive -Folder $content -Path $archive
$problems = @(Get-ArchiveProblems -Path $archive)
if ($problems.Count -gt 0) { throw "Not to be published, $archive`:`n$($problems -join "`n")" }

$size = [Math]::Round((Get-Item -LiteralPath $archive).Length / 1MB, 1)
Write-Host "release: $archive, $size MB, from commit $commit."
Write-Host "release: SHA-256 $((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant())"
