<#
.SYNOPSIS
    Copies what the mod ships out of a build, into an empty folder: the plugins, their scripts, and only the models and textures they use.

.DESCRIPTION
    A build holds every model and texture that has a recipe, and what earlier recipes left behind. This keeps the ones that a record or a
    script names, and the textures of these models; the others are listed with -Verbose. Run tools/build.ps1 first.
    Refuses a build that is marked BSC-DO-NOT-PUBLISH.txt (files of the base game stand in for missing sources), a model or texture that
    the plugins name and the build does not have, and an output folder that is not empty. Deletes nothing.

.PARAMETER DataPath
    The build, when it is not work/Data.

.PARAMETER OutputPath
    Where the copy goes: work/package when left out.

.EXAMPLE
    tools/package.ps1 -Verbose
#>
[CmdletBinding()]
param([string] $DataPath, [string] $OutputPath)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')
. (Join-Path $PSScriptRoot 'lib\Package.ps1')

$layout = Get-RepoLayout
$resolve = { param($path) $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($path).TrimEnd('\', '/') }
$data = if ($DataPath) { & $resolve $DataPath } else { $layout.WorkData }
$output = if ($OutputPath) { & $resolve $OutputPath } else { Join-Path $layout.Root 'work\package' }
Assert-Directory $data 'The build'
if (Test-Path -LiteralPath (Join-Path $data 'BSC-DO-NOT-PUBLISH.txt')) { throw "$data holds copies of files of the base game: see its BSC-DO-NOT-PUBLISH.txt, then build with every source." }
if ((Test-Path -LiteralPath $output) -and @(Get-ChildItem -LiteralPath $output -Force).Count -gt 0) { throw "$output is not empty: choose another folder with -OutputPath." }

$reached = @(Get-ReachedFiles -DataPath $data -SourceDirs $layout.PluginsDir, $layout.PapyrusSource)
$missing = @($reached | Where-Object { -not (Test-Path -LiteralPath (Join-Path $data $_) -PathType Leaf) })
if ($missing.Count -gt 0) { throw "The build does not have what the plugins name: $($missing -join ', ')." }

$plugins = @(Get-ChildItem -LiteralPath $layout.PluginsDir -Directory | ForEach-Object { $_.Name + '.esp' })
$scripts = @(Get-ChildItem -LiteralPath $layout.PapyrusSource -File -Filter '*.psc' | ForEach-Object { "Scripts\$($_.BaseName).pex" })
foreach ($file in $plugins + $scripts) { Assert-File (Join-Path $data $file) 'File of the build' }
foreach ($file in $plugins + $scripts + $reached) {
    $target = Join-Path $output $file
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    Copy-Item -LiteralPath (Join-Path $data $file) -Destination $target
}

$generated = @('meshes', 'textures' | ForEach-Object { Join-Path $data "$_\BSC" } | Where-Object { Test-Path -LiteralPath $_ } | Get-ChildItem -Recurse -File)
$left = @($generated | Where-Object { $reached -notcontains $_.FullName.Substring($data.Length + 1).ToLowerInvariant() })
$left | ForEach-Object { Write-Verbose "left out: $($_.FullName.Substring($data.Length + 1))" }
$size = { param($files) [int]((@($files | Measure-Object -Property Length -Sum).Sum) / 1MB) }
Write-Host "package: $($plugins.Count) plugins, $($scripts.Count) scripts and $($reached.Count) models and textures in $output."
Write-Host "package: $($left.Count) of the $($generated.Count) generated files left out, $(& $size $left) of $(& $size $generated) MB."
