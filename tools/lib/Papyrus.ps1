# Compiles the Papyrus scripts only when something they are made from changed. Dot-sourced after Common.ps1.

# What the .pex of a folder are made from: the hash of each of our sources and stubs; the size and date of each source of the game and of SKSE,
# and of the compiler. One text for all of them: a script takes the types of the others, so a change in one compiles them all.
function Get-ScriptsFingerprint {
    param([Parameter(Mandatory)] [string[]] $Ours, [Parameter(Mandatory)] [string[]] $Theirs, [Parameter(Mandatory)] [string] $Compiler)
    $read = { param($folders) @($folders | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Get-ChildItem -LiteralPath $_ -Filter '*.psc' -File } | Sort-Object FullName) }
    $lines = @(& $read $Ours | ForEach-Object { "$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash) $($_.Directory.Name)/$($_.Name)" })
    $lines += @(@(& $read $Theirs) + @(Get-Item -LiteralPath $Compiler) | ForEach-Object { "$($_.FullName) $($_.Length) $($_.LastWriteTimeUtc.Ticks)" })
    $lines -join "`n"
}

# The hash of the .pex of each source, or 'missing': another build, or a hand, may have put others in the folder since.
function Get-CompiledFingerprint {
    param([Parameter(Mandatory)] [string[]] $Names, [Parameter(Mandatory)] [string] $Output)
    @($Names | Sort-Object | ForEach-Object {
            $file = Join-Path $Output ($_ + '.pex')
            $hash = if (Test-Path -LiteralPath $file) { (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash } else { 'missing' }
            "$hash $_.pex"
        }) -join "`n"
}

# Compiles every script of $Source into $Output, unless both what they are made from and what came out are as $Stamp says. Returns whether it compiled.
# $Imports are read in order, after our sources and stubs. The scripts are dealt out by size between $Processes compilers side by side, each with a folder of
# its own under $WorkDir: one compiler alone takes several times as long for all of them.
function Update-CompiledScripts {
    param(
        [Parameter(Mandatory)] [string] $Source, [Parameter(Mandatory)] [string] $Stubs, [Parameter(Mandatory)] [string[]] $Imports,
        [Parameter(Mandatory)] [string] $Compiler, [Parameter(Mandatory)] [string] $Output, [Parameter(Mandatory)] [string] $Stamp,
        [Parameter(Mandatory)] [string] $WorkDir, [ValidateRange(1, 32)] [int] $Processes = 8
    )
    $files = @(Get-ChildItem -LiteralPath $Source -Filter '*.psc' -File | Sort-Object @{ Expression = 'Length'; Descending = $true }, Name)
    $names = @($files | ForEach-Object { $_.BaseName })
    $made = Get-ScriptsFingerprint -Ours $Source, $Stubs -Theirs $Imports -Compiler $Compiler
    if ((Test-Path -LiteralPath $Stamp) -and [IO.File]::ReadAllText($Stamp) -ceq "$made`n$(Get-CompiledFingerprint -Names $names -Output $Output)") { return $false }

    # Gone while it compiles: a failure leaves no stamp.
    if (Test-Path -LiteralPath $Stamp) { Remove-Item -LiteralPath $Stamp }
    # Stubs only declare members of other mods' scripts: imported, never compiled, so none of them can end up in Data.
    $folders = (@($Source, $Stubs) + $Imports) -join ';'
    $count = [Math]::Min($Processes, $files.Count)
    $steps = @(foreach ($number in 0..($count - 1)) {
            $part = Join-Path $WorkDir "part$number"
            New-Item -ItemType Directory -Force -Path $part | Out-Null
            Get-ChildItem -LiteralPath $part -Filter '*.psc' -File | Remove-Item # What an earlier build dealt out.
            for ($at = $number; $at -lt $files.Count; $at += $count) { Copy-Item -LiteralPath $files[$at].FullName -Destination $part }
            @{ Name = "part$number"; File = $Compiler; Arguments = @($part, '-f=TESV_Papyrus_Flags.flg', "-i=$folders", "-o=$Output", '-all') }
        })
    $results = @(Invoke-Parallel -Steps $steps -LogDir (Join-Path $WorkDir 'logs') -Throttle $count)
    $failed = @($results | Where-Object { $_.ExitCode -ne 0 })
    if ($failed.Count -gt 0) {
        $failed | ForEach-Object { Get-Content -LiteralPath $_.Log -Encoding UTF8 -Tail 40 | Write-Host }
        throw "PapyrusCompiler failed with exit code $($failed[0].ExitCode)."
    }
    $compiled = Get-CompiledFingerprint -Names $names -Output $Output
    if ($compiled -match '(?m)^missing (.+)$') { throw "PapyrusCompiler said nothing, but made no $($Matches[1])." }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Stamp) | Out-Null
    [IO.File]::WriteAllText($Stamp, "$made`n$compiled")
    $true
}
