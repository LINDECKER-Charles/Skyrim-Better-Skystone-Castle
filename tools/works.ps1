<#
.SYNOPSIS
    Writes the works of the castle (sections to build, merchants for hire, decorations of every room) into the main plugin.

.DESCRIPTION
    1. Takes work/Data/BetterSkystoneCastle.esp, as built by tools/build.ps1.
    2. Adds the works to a copy of it, from the catalogue in tools/works (see docs/CASTLE-WORKS.md).
    3. Audits the copy against the original, the Papyrus sources and the castle.
    4. Only when nothing is wrong, puts the copy in place of the original. Run tools/sync.ps1 next.
    It never touches the castle plugin, which it only reads. Writes under work/ and tools/works/formkeys.json.

.PARAMETER Replace
    The plugin already holds the works: take them out and write them again. Needed after a merge that changed the rooms.
    What was changed on them in the Creation Kit is lost.

.PARAMETER Check
    Stop after the audit: neither the plugin nor the FormIDs are changed.
#>
[CmdletBinding()]
param([switch] $Replace, [switch] $Check)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Common.ps1')

$settings = Get-LocalSettings -Required 'gamePath', 'castlePluginPath'
$layout = Get-RepoLayout
$project = Join-Path $PSScriptRoot 'works'
$gameData = Join-Path $settings.gamePath 'Data'
$plugin = Join-Path $layout.WorkData 'BetterSkystoneCastle.esp'
$keys = Join-Path $project 'formkeys.json'
Assert-Directory $gameData 'Game data (gamePath)'
Assert-File $settings.castlePluginPath 'Skystone Castle (castlePluginPath)'
Assert-File $plugin 'Main plugin. Run tools/build.ps1 first'

# The file name is the name of the plugin inside its own records: the copy keeps it, in a folder of its own.
$draftDir = Join-Path $layout.Root 'work\works'
$draft = Join-Path $draftDir 'BetterSkystoneCastle.esp'
$draftKeys = Join-Path $draftDir 'formkeys.json'
New-Item -ItemType Directory -Force -Path $draftDir | Out-Null
if (Test-Path -LiteralPath $keys) { Copy-Item -LiteralPath $keys -Destination $draftKeys -Force }

function Invoke-Works {
    param([Parameter(Mandatory)] [string[]] $Arguments)
    & dotnet (Join-Path $project 'bin\Release\net9.0\works.dll') @Arguments
    if ($LASTEXITCODE -ne 0) { throw "works $($Arguments[0]) failed: the plugin was left as it was." }
}

& dotnet build $project -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'tools/works does not compile.' }

$apply = @('apply', $gameData, $settings.castlePluginPath, $plugin, $draft, $draftKeys)
if ($Replace) { $apply += '--replace' }
Invoke-Works $apply
Invoke-Works @('audit', $gameData, $settings.castlePluginPath, $plugin, $draft, $layout.PapyrusSource)

if ($Check) {
    Write-Host "works: audit passed. Draft left in $draft"
    return
}
Copy-Item -LiteralPath $draft -Destination $plugin -Force
Copy-Item -LiteralPath $draftKeys -Destination $keys -Force
Write-Host 'works: written into work/Data/BetterSkystoneCastle.esp. Next: tools/sync.ps1.'
