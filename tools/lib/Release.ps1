# What turns a package into the archive that players download. Dot-source it after Common.ps1.

# The Papyrus compiler writes the name of the Windows account and of the computer in the header of each script. Both are replaced here.
function Clear-ScriptIdentity {
    param([Parameter(Mandatory)] [string] $Path)
    $latin = [Text.Encoding]::GetEncoding(28591)
    $bytes = [IO.File]::ReadAllBytes($Path)
    $header = Get-ScriptHeader $bytes $Path
    $name = $latin.GetBytes('BSC')
    $entry = [byte[]](0, $name.Length) + $name
    $stream = New-Object IO.MemoryStream
    try {
        $stream.Write($bytes, 0, $header.UserAt)
        1..2 | ForEach-Object { $stream.Write($entry, 0, $entry.Length) }
        $stream.Write($bytes, $header.End, $bytes.Length - $header.End)
        [IO.File]::WriteAllBytes($Path, $stream.ToArray())
    }
    finally { $stream.Dispose() }
}

# Header of a compiled script of Skyrim, in big-endian order: magic number (4 bytes), version (2), game (2), date (8), then the source file, the account and the computer,
# each one a length (2) and its characters.
function Get-ScriptHeader {
    param([Parameter(Mandatory)] [byte[]] $Bytes, [Parameter(Mandatory)] [string] $Path)
    if ($Bytes.Length -lt 22 -or [BitConverter]::ToString($Bytes, 0, 4) -ne 'FA-57-C0-DE') { throw "$Path is not a compiled script of Skyrim." }
    $latin = [Text.Encoding]::GetEncoding(28591)
    $at = 16
    $texts = foreach ($field in 'Source', 'User', 'Computer') {
        $length = 256 * $Bytes[$at] + $Bytes[$at + 1]
        if ($at + 2 + $length -gt $Bytes.Length) { throw "$Path has a broken header." }
        [pscustomobject]@{ At = $at; Text = $latin.GetString($Bytes, $at + 2, $length) }
        $at += 2 + $length
    }
    [pscustomobject]@{ Source = $texts[0].Text; User = $texts[1].Text; Computer = $texts[2].Text; UserAt = $texts[1].At; End = $at }
}

# A save made at a low level of detail holds as hidden what the version put behind the markers of the levels. The next versions only know it by tools/works/layouts/delivereddetail.json.
# One message per piece that the list does not hold as the plugin does.
function Get-DetailProblems {
    param([Parameter(Mandatory)] [string] $Listed, [Parameter(Mandatory)] [string] $Published)
    $known = $Listed | ConvertFrom-Json
    foreach ($piece in ($Published | ConvertFrom-Json).PSObject.Properties) {
        $line = $known.PSObject.Properties[$piece.Name]
        if (-not $line) { "$($piece.Name): goes at level $($piece.Value), and is not in the list" }
        elseif ($line.Value -ne $piece.Value) { "$($piece.Name): goes at level $($piece.Value), and the list says $($line.Value)" }
    }
}

# What the archive takes from tools/installer: the texts with the version written in them, and the pictures as they are.
function Copy-InstallerFiles {
    param([Parameter(Mandatory)] [string] $Installer, [Parameter(Mandatory)] [string] $Content, [Parameter(Mandatory)] [string] $Version)
    $images = Join-Path $Content 'fomod\images'
    New-Item -ItemType Directory -Force -Path $images | Out-Null
    $utf8 = New-Object Text.UTF8Encoding $false
    foreach ($file in @{ 'info.xml' = 'fomod\info.xml'; 'ModuleConfig.xml' = 'fomod\ModuleConfig.xml'; 'README.txt' = 'README.txt' }.GetEnumerator()) {
        $text = [IO.File]::ReadAllText((Join-Path $Installer $file.Key)).Replace('{version}', $Version)
        [IO.File]::WriteAllText((Join-Path $Content $file.Value), $text, $utf8)
    }
    Get-ChildItem -LiteralPath (Join-Path $Installer 'images') -File | Copy-Item -Destination $images
}

# A player who ticks a patch without its mod cannot start the game. One message per plugin that the installer forgets, installs twice or offers without asking for its masters,
# and per option that installs nothing without being a box that the player can only read.
function Get-InstallerProblems {
    param([Parameter(Mandatory)] [string] $ConfigPath, [Parameter(Mandatory)] [string] $PluginsDir)
    $main = 'BetterSkystoneCastle.esp'
    $config = New-Object Xml.XmlDocument
    $config.Load($ConfigPath)
    $offered = @{}
    foreach ($plugin in @($config.SelectNodes('//plugin'))) {
        $files = @($plugin.SelectNodes('files/file'))
        if ($files.Count -eq 0 -and -not ($plugin.SelectSingleNode("typeDescriptor/type[@name='Required']") -and $plugin.SelectSingleNode("ancestor::group[@type='SelectAll']"))) {
            "$($plugin.GetAttribute('name')): installs nothing, and only a Required option of a SelectAll group may"
        }
        foreach ($file in $files) {
            $name = Split-Path -Leaf $file.source
            if ($offered.ContainsKey($name)) { "${name}: offered twice" }
            if ($file.destination -ne $name) { "${name}: installed as '$($file.destination)'" }
            $offered[$name] = $plugin
        }
    }
    foreach ($folder in @(Get-ChildItem -LiteralPath $PluginsDir -Directory)) {
        $name = $folder.Name + '.esp'
        if ($name -eq $main) { continue }
        if (-not $offered.ContainsKey($name)) { "${name}: not in the installer"; continue }
        $header = Join-Path $folder.FullName 'RecordData.yaml'
        $masters = @(Select-String -LiteralPath $header -Pattern '^\s*- Master: (.+?)\s*$' | ForEach-Object { $_.Matches[0].Groups[1].Value })
        $needed = @($masters | Where-Object { $_ -notmatch '^(Skyrim|Update|Dawnguard|HearthFires|Dragonborn)\.esm$' -and $_ -ne 'SkystoneCastle.esp' -and $_ -ne $main })
        $type = $offered[$name].SelectSingleNode('typeDescriptor/dependencyType')
        if (-not $type -or $type.SelectSingleNode('defaultType').name -ne 'NotUsable') { "${name}: can be ticked without the mod it needs"; continue }
        foreach ($pattern in @($type.SelectNodes('patterns/pattern'))) {
            $asked = @($pattern.SelectNodes('dependencies/fileDependency') | ForEach-Object { $_.file })
            $needed | Where-Object { $asked -notcontains $_ } | ForEach-Object { "${name}: offered as $($pattern.type.name) without asking for $_" }
        }
        $offered.Remove($name)
    }
    $offered.Keys | Sort-Object | ForEach-Object { "${_}: offered, and no plugin has this name" }
}

# Entry names with slashes: Windows PowerShell writes backslashes by itself, which some mod managers cannot read.
function New-ReleaseArchive {
    param([Parameter(Mandatory)] [string] $Folder, [Parameter(Mandatory)] [string] $Path)
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($Path, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in [IO.Directory]::GetFiles($Folder, '*', 'AllDirectories') | Sort-Object) {
            $entry = $file.Substring($Folder.TrimEnd('\').Length + 1).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file, $entry, [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally { $archive.Dispose() }
}

# The installer shows a picture only if its path is the one of an entry, to the letter and to the case.
function Get-PictureProblems {
    param([Parameter(Mandatory)] [IO.Compression.ZipArchive] $Archive)
    $pictures = @($Archive.Entries | ForEach-Object { $_.FullName } | Where-Object { $_ -like 'fomod/images/*' })
    $named = @()
    $entry = $Archive.GetEntry('fomod/ModuleConfig.xml')
    if ($entry) {
        $config = New-Object Xml.XmlDocument
        $stream = $entry.Open()
        try { $config.Load($stream) } finally { $stream.Dispose() }
        $named = @($config.SelectNodes('//moduleImage | //image') | ForEach-Object { $_.GetAttribute('path') } | Sort-Object -Unique -CaseSensitive)
    }
    $named | Where-Object { $pictures -cnotcontains $_ } | ForEach-Object { "${_}: named by the installer, and not in the archive under this path" }
    $pictures | Where-Object { $named -cnotcontains $_ } | ForEach-Object { "${_}: a picture that the installer does not name" }
}

# Reads the archive back: one message for each thing that must not be published.
function Get-ArchiveProblems {
    param([Parameter(Mandatory)] [string] $Path)
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $latin = [Text.Encoding]::GetEncoding(28591)
    $archive = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        foreach ($entry in $archive.Entries) {
            if ($entry.FullName -notmatch '^(fomod/(info|ModuleConfig)\.xml|fomod/images/banner\.jpg|(README\.txt|CREDITS\.md|LICENSE)|Core/(BetterSkystoneCastle\.esp|Scripts/BSC_\w+\.pex|(meshes|textures)/bsc/.+\.(nif|dds))|Patches/BetterSkystoneCastle-\w+\.esp)$') {
                "$($entry.FullName): not something that the mod ships"
                continue
            }
            $memory = New-Object IO.MemoryStream
            $stream = $entry.Open()
            try { $stream.CopyTo($memory) } finally { $stream.Dispose() }
            $bytes = $memory.ToArray()
            $memory.Dispose()
            if ($entry.Name -like '*.pex') {
                $header = Get-ScriptHeader $bytes $entry.FullName
                if ($header.User -ne 'BSC' -or $header.Computer -ne 'BSC' -or $header.Source -match '[\\/]') { "$($entry.FullName): its header names the machine that compiled it" }
            }
            if ($latin.GetString($bytes) -match '(?i)[a-z]:\\(Users|Git)\\') { "$($entry.FullName): holds the path '$($Matches[0])'" }
        }
        Get-PictureProblems -Archive $archive
    }
    finally { $archive.Dispose() }
}
