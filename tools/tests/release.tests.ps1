<#
.SYNOPSIS
    Tests of lib/Release.ps1, on made-up files in a temporary folder, then of the real installer against the real plugins.

.DESCRIPTION
    No test framework, for the reason given in check-repo.tests.ps1. Works on Windows PowerShell 5.1 and PowerShell 7.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../lib/Common.ps1')
. (Join-Path $PSScriptRoot '../lib/Release.ps1')

$script:passed = 0
$script:failed = 0
$sandbox = Join-Path ([IO.Path]::GetTempPath()) "bsc-release-$([guid]::NewGuid().ToString('N'))"
$latin = [Text.Encoding]::GetEncoding(28591)

function Test-That {
    param([string] $Name, [scriptblock] $Body)
    try { & $Body; $script:passed++ }
    catch { $script:failed++; Write-Host "[FAIL] $Name`n       $($_.Exception.Message)" }
}

function Assert-Equal {
    param($Expected, $Actual)
    if ("$Expected" -cne "$Actual") { throw "expected '$Expected', got '$Actual'" }
}

function Assert-Match {
    param([string] $Pattern, $Actual)
    if ("$Actual" -notmatch $Pattern) { throw "expected something like '$Pattern', got '$Actual'" }
}

function Assert-Throws {
    param([string] $Pattern, [scriptblock] $Body)
    try { & $Body | Out-Null }
    catch { Assert-Match $Pattern $_.Exception.Message; return }
    throw "expected an error like '$Pattern'"
}

function New-File {
    param([string] $Path, [byte[]] $Bytes = @(1))
    $file = Join-Path $sandbox $Path
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $file) | Out-Null
    [IO.File]::WriteAllBytes($file, $Bytes)
    $file
}

# The header of a compiled script, then a body that must come out untouched.
function New-Script {
    param([string] $Path, [string] $Source = 'BSC_A.psc', [string] $User = 'someone', [string] $Computer = 'SOMEWHERE')
    $bytes = [byte[]](0xFA, 0x57, 0xC0, 0xDE, 3, 2, 0, 1, 0, 0, 0, 0, 1, 2, 3, 4)
    foreach ($text in $Source, $User, $Computer) { $bytes += [byte[]]([Math]::Floor($text.Length / 256), ($text.Length % 256)) + $latin.GetBytes($text) }
    New-File $Path ($bytes + [byte[]](9, 8, 7))
}

# The installer of one patch, and the plugins it is judged against.
function Get-Problems {
    param([string] $Case, [string] $Default = 'NotUsable', [string] $Asks = 'Ducks.esp', [string] $File = 'Main-Ducks.esp', [string] $Destination = $File, [switch] $Twice)
    $plugin = "<plugin name='Ducks'><files><file source='Patches\$File' destination='$Destination'/></files><typeDescriptor><dependencyType><defaultType name='$Default'/>" +
    "<patterns><pattern><dependencies><fileDependency file='$Asks' state='Active'/></dependencies><type name='Recommended'/></pattern></patterns></dependencyType></typeDescriptor></plugin>"
    $config = New-File "$Case/ModuleConfig.xml" ($latin.GetBytes("<config><plugins>$plugin$(if ($Twice) { $plugin })</plugins></config>"))
    New-File "$Case/plugins/BetterSkystoneCastle/RecordData.yaml" ($latin.GetBytes("  - Master: SkystoneCastle.esp`n")) | Out-Null
    New-File "$Case/plugins/Main-Ducks/RecordData.yaml" ($latin.GetBytes("  - Master: Skyrim.esm`n  - Master: BetterSkystoneCastle.esp`n  - Master: Ducks.esp`n")) | Out-Null
    @(Get-InstallerProblems -ConfigPath $config -PluginsDir (Join-Path $sandbox "$Case/plugins"))
}

# An installer with one option that installs nothing.
function Get-OptionProblems {
    param([string] $Case, [string] $Group = 'SelectAll', [string] $Type = 'Required')
    $config = New-File "$Case/ModuleConfig.xml" ($latin.GetBytes("<config><group type='$Group'><plugins><plugin name='Thanks'><typeDescriptor><type name='$Type'/></typeDescriptor></plugin></plugins></group></config>"))
    New-Item -ItemType Directory -Force -Path (Join-Path $sandbox "$Case/plugins") | Out-Null
    @(Get-InstallerProblems -ConfigPath $config -PluginsDir (Join-Path $sandbox "$Case/plugins"))
}

function Get-Installer {
    param([string] $Header = 'fomod/images/banner.jpg', [string] $Option = 'fomod/images/banner.jpg')
    $latin.GetBytes("<config><moduleImage path='$Header'/><plugin><image path='$Option'/></plugin></config>")
}

# What the archive says of one file more than a sound content.
function Get-ProblemsWith {
    param([string] $Case, [string] $Path, [byte[]] $Bytes = @(1))
    New-File "$Case/content/Core/BetterSkystoneCastle.esp" | Out-Null
    Clear-ScriptIdentity (New-Script "$Case/content/Core/Scripts/BSC_A.pex")
    if ($Path) { New-File "$Case/content/$Path" $Bytes | Out-Null }
    $archive = Join-Path $sandbox "$Case/mod.zip"
    New-ReleaseArchive -Folder (Join-Path $sandbox "$Case/content") -Path $archive
    @(Get-ArchiveProblems -Path $archive)
}

try {
    # ---- Names in the scripts
    Test-That 'the account and the computer leave the script, the rest stays' {
        $file = New-Script 'names/BSC_A.pex'
        Clear-ScriptIdentity $file
        $bytes = [IO.File]::ReadAllBytes($file)
        $header = Get-ScriptHeader $bytes $file
        Assert-Equal 'BSC_A.psc BSC BSC' "$($header.Source) $($header.User) $($header.Computer)"
        Assert-Equal '09-08-07' ([BitConverter]::ToString($bytes, $header.End))
        Assert-Equal 'False' ($latin.GetString($bytes) -match 'someone|SOMEWHERE')
    }
    Test-That 'a long name is measured on two bytes' {
        $file = New-Script 'long/BSC_A.pex' -Computer ('X' * 300)
        Clear-ScriptIdentity $file
        Assert-Equal 'BSC' (Get-ScriptHeader ([IO.File]::ReadAllBytes($file)) $file).Computer
    }
    Test-That 'what is not a script, or is cut short, is refused' {
        Assert-Throws 'not a compiled script' { Clear-ScriptIdentity (New-File 'broken/A.pex' ([byte[]](1..40))) }
        Assert-Throws 'broken header' { Clear-ScriptIdentity (New-File 'broken/B.pex' ([byte[]](0xFA, 0x57, 0xC0, 0xDE) + [byte[]](, 0 * 12) + [byte[]](0, 200, 1, 2, 3, 4, 5, 6))) }
    }

    # ---- Installer
    Test-That 'a patch offered with the mod it needs passes' { Assert-Equal '' (Get-Problems 'sound') }
    Test-That 'a patch that could be ticked alone is refused' { Assert-Match 'Main-Ducks\.esp: can be ticked without the mod it needs' (Get-Problems 'free' -Default 'Optional') }
    Test-That 'a patch that asks for another mod is refused' { Assert-Match 'as Recommended without asking for Ducks\.esp' (Get-Problems 'other' -Asks 'Geese.esp') }
    Test-That 'a patch left out and a name without a plugin are reported' {
        $problems = Get-Problems 'forgotten' -File 'Main-Geese.esp'
        Assert-Match 'Main-Ducks\.esp: not in the installer' $problems
        Assert-Match 'Main-Geese\.esp: offered, and no plugin has this name' $problems
    }
    Test-That 'a patch installed twice or under another name is refused' {
        Assert-Match 'offered twice' (Get-Problems 'twice' -Twice)
        Assert-Match "installed as 'Patches" (Get-Problems 'renamed' -Destination 'Patches\Main-Ducks.esp')
    }
    Test-That 'the real installer fits the real plugins' {
        Assert-Equal '' @(Get-InstallerProblems -ConfigPath (Join-Path $PSScriptRoot '../installer/ModuleConfig.xml') -PluginsDir (Join-Path $PSScriptRoot '../../plugins'))
    }

    Test-That 'an option that installs nothing passes only when it is Required in a SelectAll group' {
        Assert-Equal '' (Get-OptionProblems 'thanks')
        Assert-Match 'Thanks: installs nothing' (Get-OptionProblems 'optional' -Type 'Optional')
        Assert-Match 'Thanks: installs nothing' (Get-OptionProblems 'unticked' -Group 'SelectAny')
    }

    # ---- Levels of detail
    Test-That 'a list that holds what the version hides passes, with more from older ones' {
        Assert-Equal '' @(Get-DetailProblems -Listed '{ "000001:A.esp": 2, "000002:A.esp": 1 }' -Published '{ "000001:A.esp": 2 }')
        Assert-Equal '' @(Get-DetailProblems -Listed '{}' -Published '{}')
    }
    Test-That 'a piece that the list forgets, or holds at another level, is reported' {
        $problems = @(Get-DetailProblems -Listed '{ "000001:A.esp": 2 }' -Published '{ "000001:A.esp": 1, "000002:A.esp": 3 }')
        Assert-Equal 2 $problems.Count
        Assert-Match '000001:A\.esp: goes at level 1, and the list says 2' $problems[0]
        Assert-Match '000002:A\.esp: goes at level 3, and is not in the list' $problems[1]
    }

    # ---- Archive
    Test-That 'a sound archive passes, its names with slashes' {
        Assert-Equal '' (Get-ProblemsWith 'archive' 'Patches/BetterSkystoneCastle-Ducks.esp')
        $archive = [IO.Compression.ZipFile]::OpenRead((Join-Path $sandbox 'archive/mod.zip'))
        try { Assert-Equal 'Core/BetterSkystoneCastle.esp Core/Scripts/BSC_A.pex Patches/BetterSkystoneCastle-Ducks.esp' @($archive.Entries | ForEach-Object { $_.FullName }) }
        finally { $archive.Dispose() }
    }
    Test-That 'a file of another mod is refused' {
        Assert-Match 'Core/SkystoneCastle\.esp: not something that the mod ships' (Get-ProblemsWith 'castle' 'Core/SkystoneCastle.esp')
        Assert-Match 'not something that the mod ships' (Get-ProblemsWith 'model' 'Core/meshes/clutter/bowl.nif')
        Assert-Match 'not something that the mod ships' (Get-ProblemsWith 'script' 'Core/Scripts/SKI_ConfigBase.pex')
    }
    Test-That 'the pictures that the installer names, in the archive under these paths, pass' {
        New-File 'shown/content/fomod/images/banner.jpg' | Out-Null
        Assert-Equal '' (Get-ProblemsWith 'shown' 'fomod/ModuleConfig.xml' (Get-Installer))
    }
    Test-That 'a picture that is named and not there is refused, the header as the option' {
        Assert-Match 'fomod/images/banner\.jpg: named by the installer, and not in the archive' (Get-ProblemsWith 'absent' 'fomod/ModuleConfig.xml' (Get-Installer))
        New-File 'option/content/fomod/images/banner.jpg' | Out-Null
        Assert-Match 'other\.jpg: named by the installer' (Get-ProblemsWith 'option' 'fomod/ModuleConfig.xml' (Get-Installer -Option 'fomod/images/other.jpg'))
    }
    Test-That 'a path that differs by its case or its slashes is refused' {
        New-File 'case/content/fomod/images/banner.jpg' | Out-Null
        Assert-Match 'Banner\.jpg: named by the installer' (Get-ProblemsWith 'case' 'fomod/ModuleConfig.xml' (Get-Installer -Header 'fomod/images/Banner.jpg'))
        New-File 'slash/content/fomod/images/banner.jpg' | Out-Null
        Assert-Match 'named by the installer' (Get-ProblemsWith 'slash' 'fomod/ModuleConfig.xml' (Get-Installer -Header 'fomod\images\banner.jpg'))
    }
    Test-That 'a picture that no line names, or another than the banner, is refused' {
        Assert-Match 'banner\.jpg: a picture that the installer does not name' (Get-ProblemsWith 'unnamed' 'fomod/images/banner.jpg')
        Assert-Match 'other\.jpg: not something that the mod ships' (Get-ProblemsWith 'another' 'fomod/images/other.jpg')
    }
    Test-That 'the real installer goes into an archive with its pictures, and its banner stays light' {
        $content = Join-Path $sandbox 'real/content'
        Copy-InstallerFiles -Installer (Join-Path $PSScriptRoot '../installer') -Content $content -Version '9.9.9'
        $archive = Join-Path $sandbox 'real/mod.zip'
        New-ReleaseArchive -Folder $content -Path $archive
        Assert-Equal '' @(Get-ArchiveProblems -Path $archive)
        Assert-Equal 'True' ((Get-Item -LiteralPath (Join-Path $content 'fomod/images/banner.jpg')).Length -lt 250KB)
    }
    Test-That 'a script that names a computer, or a file that holds a path of one, is refused' {
        $script = [IO.File]::ReadAllBytes((New-Script 'loose/BSC_B.pex'))
        Assert-Match 'BSC_B\.pex: its header names the machine' (Get-ProblemsWith 'machine' 'Core/Scripts/BSC_B.pex' $script)
        Assert-Match "clear\.nif: holds the path 'C:\\Users" (Get-ProblemsWith 'path' 'Core/meshes/bsc/clear.nif' ($latin.GetBytes('x C:\Users\someone\clear.png')))
    }
}
finally { if (Test-Path -LiteralPath $sandbox) { Remove-Item -LiteralPath $sandbox -Recurse -Force } }

Write-Host "release tests: $script:passed passed, $script:failed failed."
if ($script:failed -gt 0) { exit 1 }
