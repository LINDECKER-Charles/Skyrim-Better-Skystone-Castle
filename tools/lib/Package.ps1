# What the plugins need among the generated models and textures. Dot-source it after Common.ps1. Reads only.

# Paths under Data of the models and textures of ours that a text names, as records and scripts write them: without "meshes\" or "textures\".
function Get-NamedFiles {
    param([Parameter(Mandatory)] [AllowEmptyString()] [string] $Text)
    [regex]::Matches($Text, '(?i)(?:(?:meshes|textures)\\+)?(BSC\\[\x20-\x21\x23-\x7e]*?\.(nif|dds))') | ForEach-Object {
        $folder = if ($_.Groups[2].Value -ieq 'nif') { 'meshes' } else { 'textures' }
        "$folder\$($_.Groups[1].Value -replace '\\+', '\')".ToLowerInvariant()
    } | Select-Object -Unique
}

# The generated files that the plugins and the scripts name, and the textures that these models name: paths under Data, in lower case.
# The built plugins count besides their text: after a replay of the works, one is ahead of the other until tools/sync.ps1.
function Get-ReachedFiles {
    param([Parameter(Mandatory)] [string] $DataPath, [Parameter(Mandatory)] [string[]] $SourceDirs)
    $latin = [Text.Encoding]::GetEncoding(28591)
    $built = @([IO.Directory]::GetFiles($DataPath, 'BetterSkystoneCastle*.esp'))
    $reached = New-Object 'System.Collections.Generic.HashSet[string]'
    foreach ($file in $built + @($SourceDirs | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { [IO.Directory]::GetFiles($_, '*', 'AllDirectories') } | Where-Object { $_ -match '\.(yaml|psc)$' })) {
        $text = if ($file -like '*.esp') { $latin.GetString([IO.File]::ReadAllBytes($file)) } else { [IO.File]::ReadAllText($file) }
        if ($text.IndexOf('BSC\', [StringComparison]::OrdinalIgnoreCase) -lt 0) { continue }
        foreach ($name in @(Get-NamedFiles $text)) { [void]$reached.Add($name) }
    }
    foreach ($model in @($reached | Where-Object { $_ -like '*.nif' })) {
        $file = Join-Path $DataPath $model
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { continue }
        foreach ($name in @(Get-NamedFiles $latin.GetString([IO.File]::ReadAllBytes($file)))) { [void]$reached.Add($name) }
    }
    $reached | Sort-Object
}
