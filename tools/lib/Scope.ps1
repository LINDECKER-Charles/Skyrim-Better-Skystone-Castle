# What tools/test.ps1 -Changed has to check again, from the files that changed. A path that no rule knows makes the whole run come back:
# the rules only ever leave out what a change cannot reach. Dot-sourced after Common.ps1.

# How one changed path reaches the checks. Rules are tried in order; the first match wins. Effects:
# - Cell: the scenery and the levels of detail of that cell (by EditorID), and of the cells joined to it;
# - Unread, Placed: a record outside the cells; Accepted, Reviewed: the lines that the scenery judges with. Get-ChangeReach reads what changed in them and
#   tells which cells it reaches, AllCells when it cannot tell;
# - AllCells: the scenery and the levels of detail of every cell;
# - Plugin: everything else that reads the plugins: the audit, the textures, navmesh, the replay of the works, and the xEdit check of that plugin
#   (of all of them for the main one, their master);
# - Works: the replay of the works (tools/works.ps1 -Replace -Check), the audit and navmesh, which read its FormIDs;
# - Audit: the audit alone;
# - Assets: the generated models and textures, with their stand-ins, and what reads models: textures, navmesh, works;
# - Full: everything, as without -Changed.
# check-repo and the tests of the tools always run.
$script:ScopeRules = @(
    # A cell of a plugin: Cells/<block>/<sub-block>/<EditorID> - <FormID>_<plugin>/...
    @{ Pattern = '^plugins/(?<plugin>[^/]+)/Cells/\d+/\d+/(?<cell>[^/]+?) - [0-9A-Fa-f]{6}_[^/]+/'; Effects = 'Cell', 'Plugin' }
    # The header (masters, next FormID) and the serialization version can change any record.
    @{ Pattern = '^plugins/[^/]+/(RecordData\.yaml|spriggit-meta\.json)$'; Effects = , 'Full' }
    # What tools/scenery never reads: neither the base of a placed object with a model, nor a type it looks up. Not Factions: it leaves the chest of their
    # merchants out. Of these, only the scripts can reach a room, by the references they name.
    @{ Pattern = '^plugins/(?<plugin>[^/]+)/(ConstructibleObjects|Globals|Keywords|LeveledItems|MagicEffects|Messages|NavigationMeshInfoMaps|Npcs|Packages|Quests|SoundDescriptors|SoundMarkers|Spells)/[^/]+\.yaml$'; Effects = 'Unread', 'Plugin' }
    # What a cell places: it shows only there. Not FormLists: the themes, the rooms of the hall and the unique items are read from them.
    @{ Pattern = '^plugins/(?<plugin>[^/]+)/(Activators|Armors|Books|Containers|Furniture|Ingestibles|Lights|MiscItems|MoveableStatics|Statics|Weapons)/[^/]+\.yaml$'; Effects = 'Placed', 'Plugin' }
    # Any other record (form lists, texture sets, factions, the outside, a type that is new here) can change any cell.
    @{ Pattern = '^plugins/(?<plugin>[^/]+)/'; Effects = 'AllCells', 'Plugin' }
    @{ Pattern = '^tools/scenery/accepted\.json$'; Effects = , 'Accepted' }
    @{ Pattern = '^tools/scenery/models(/[^/]+)?\.json$'; Effects = 'Reviewed', 'Works' }
    # The code of the scenery also reads the models for the works, navmesh and the containers.
    @{ Pattern = '^tools/scenery/(?!.*\.md$)'; Effects = , 'Full' }
    # The generated models change what stands in the rooms.
    @{ Pattern = '^(assets/|tools/containers/(?!.*\.md$)|tools/assets\.ps1$)'; Effects = 'Assets', 'AllCells' }
    # The generator, its rules and its FormIDs reach the rooms only through plugins/ (a replay).
    @{ Pattern = '^tools/(works|audit|navmesh)/(?!.*\.md$)'; Effects = , 'Works' }
    # Every build compiles the scripts that changed, and the audit reads them. Nothing that judges a room does.
    @{ Pattern = '^scripts/(Source|Stubs)/[^/]+\.psc$'; Effects = , 'Audit' }
    # They write the text of the plugins, which has its own rules: no check runs them.
    @{ Pattern = '^tools/(refit|replay)\.ps1$'; Effects = @() }
    # Text that no check of the game reads. The tests of the tools, which always run, read some of the docs.
    @{ Pattern = '^(tools/tests/|docs/|[^/]+\.md$|tools/.+\.md$|\.github/|local/README\.md$|\.gitignore$|\.gitattributes$|LICENSE$|local\.settings\.example\.json$)'; Effects = @() }
)

# The FormID and the plugin of a record in the name of its file: '<EditorID> - <FormID>_<plugin>.yaml', or '<FormID>_<plugin>.yaml'.
$script:RecordFile = '(?:^|/|- )(?<id>[0-9A-F]{6})_(?<owner>[^/]+\.es[mpl])\.yaml$'

# Runs git and returns its lines. Windows PowerShell turns what a program writes on stderr (a warning about line endings) into an error that stops
# the script. $Allowed: exit codes that are not a failure.
function Invoke-Git {
    param([Parameter(Mandatory)] [string] $Root, [Parameter(Mandatory)] [string[]] $Arguments, [int[]] $Allowed = @(0), [string] $Failure = "git $($Arguments[0]) failed.")
    $stop = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $lines = @(& git -C $Root -c core.quotepath=off @Arguments 2>$null) }
    finally { $ErrorActionPreference = $stop }
    if ($Allowed -notcontains $LASTEXITCODE) { throw $Failure }
    $lines
}

# The common ancestor of a revision and HEAD.
function Get-ScopeBase {
    param([Parameter(Mandatory)] [string] $Root, [string] $Since = 'main')
    @(Invoke-Git -Root $Root -Arguments 'merge-base', $Since, 'HEAD' -Failure "No common ancestor of '$Since' and HEAD: name another revision with -Since.")[0].Trim()
}

# Paths that differ between a revision (its merge base with HEAD) and the working tree: committed since, staged, unstaged and untracked.
# Repository-relative, with forward slashes. Each has a Status: A, M or D (a renamed file is a deletion and an addition).
function Get-ChangedPaths {
    param([Parameter(Mandatory)] [string] $Root, [string] $Since = 'main')

    $base = Get-ScopeBase -Root $Root -Since $Since
    $lines = @(Invoke-Git -Root $Root -Arguments 'diff', '--name-status', '--no-renames', $base, '--' -Failure "git diff failed against $Since.")
    $untracked = @(Invoke-Git -Root $Root -Arguments 'ls-files', '--others', '--exclude-standard')
    @($lines | ForEach-Object {
            $status, $path = $_ -split "`t", 2
            [pscustomobject]@{ Status = $status.Substring(0, 1); Path = $path }
        }) + @($untracked | ForEach-Object { [pscustomobject]@{ Status = 'A'; Path = $_ } })
}

# The scripts of a record, as its text has them: from their line to the next field of the record. Empty without scripts.
function Get-ScriptsText {
    param([AllowEmptyCollection()] [AllowEmptyString()] [string[]] $Lines)
    $inside = $false
    @(foreach ($line in $Lines) {
            if ($line -match '^\S' -and $line -notmatch '^-') { $inside = $line -like 'VirtualMachineAdapter:*' }
            if ($inside) { $line.TrimEnd() }
        }) -join "`n"
}

# The lines that differ between two versions of a file with one entry per line, whatever their order and the comma at their end.
function Get-LineChanges {
    param([AllowEmptyCollection()] [AllowEmptyString()] [string[]] $Before, [AllowEmptyCollection()] [AllowEmptyString()] [string[]] $After)
    $read = { param($lines) @($lines | ForEach-Object { $_.Trim().TrimEnd(',') } | Where-Object { $_ -and $_ -notmatch '^[\[\]{}]$' }) }
    $was, $now = @(& $read $Before), @(& $read $After)
    [pscustomobject]@{ Gone = @($was | Where-Object { $now -cnotcontains $_ }); New = @($now | Where-Object { $was -cnotcontains $_ }) }
}

# Where a change outside the cells shows: one result per change, with Cells (EditorIDs), or Why it can be anywhere.
# - A record of ours that only cells name shows in those cells. One that is gone and that nothing names shows nowhere any more: whatever placed it changed
#   too, with a rule of its own, and the audit refuses a link to nothing.
# - Its scripts change what the scenery judges only through the references of ours that they name, or a form list of them (Progress, in tools/scenery/Scene.cs).
# - A line more in models.json reaches no other cell than those that changed: the scenery refuses a model without a line, so none showed it. A line of
#   accepted.json only counts in its cell.
function Get-ChangeReach {
    param([Parameter(Mandatory)] [string] $Root, [Parameter(Mandatory)] [string] $Base, [Parameter(Mandatory)] [AllowEmptyCollection()] [object[]] $Records)

    if ($Records.Count -eq 0) { return }
    $keys = @{}
    foreach ($record in $Records) {
        if ($record.Path -match $script:RecordFile -and $Matches['owner'] -like 'BetterSkystoneCastle*') { $keys[$record.Path] = "$($Matches['id']):$($Matches['owner'])" }
    }

    # Every line of the text of the plugins that names one of them, in one reading. Its own file, in any plugin, does not count.
    $users = @{}
    $searched = @($Records | Where-Object { $_.Effect -eq 'Placed' -and $keys.ContainsKey($_.Path) } | ForEach-Object { $keys[$_.Path] } | Select-Object -Unique)
    if ($searched.Count -gt 0) {
        $patterns = [IO.Path]::GetTempFileName()
        try {
            [IO.File]::WriteAllText($patterns, ($searched -join "`n") + "`n")
            $found = @(Invoke-Git -Root $Root -Arguments 'grep', '--untracked', '--no-color', '-I', '-o', '-F', '-f', $patterns, '--', 'plugins' -Allowed 0, 1)
        }
        finally { Remove-Item -LiteralPath $patterns }
        foreach ($line in ($found | Select-Object -Unique)) {
            $path, $key = $line -split ':', 2
            if ($path.EndsWith((($key -replace ':', '_') + '.yaml'))) { continue }
            if (-not $users.ContainsKey($key)) { $users[$key] = @() }
            $users[$key] += $path
        }
    }

    $scripted = New-Object 'System.Collections.Generic.HashSet[string]'
    $folders = @($Records | ForEach-Object { $_.Path -replace '/[^/]+$', '/' } | Select-Object -Unique)
    foreach ($line in Invoke-Git -Root $Root -Arguments (@('grep', '-l', '-e', '^VirtualMachineAdapter', $Base, '--') + $folders) -Allowed 0, 1) { [void]$scripted.Add($line.Substring($Base.Length + 1)) }
    foreach ($line in Invoke-Git -Root $Root -Arguments (@('grep', '--untracked', '-l', '-e', '^VirtualMachineAdapter', '--') + $folders) -Allowed 0, 1) { [void]$scripted.Add($line) }
    $files = $null

    $textBefore = { param($record) if ($record.Status -ne 'A') { Invoke-Git -Root $Root -Arguments 'show', "${Base}:$($record.Path)" } }
    $textAfter = { param($record) if ($record.Status -ne 'D') { [IO.File]::ReadAllLines((Join-Path $Root $record.Path)) } }
    foreach ($record in $Records) {
        $path = $record.Path
        $cells = @()
        $why = $null
        if ($record.Effect -in 'Accepted', 'Reviewed') {
            $lines = Get-LineChanges -Before @(& $textBefore $record) -After @(& $textAfter $record)
            if ($record.Effect -eq 'Reviewed') { if ($lines.Gone.Count -gt 0) { $why = "changes $($lines.Gone[0])" } }
            else {
                foreach ($line in $lines.Gone + $lines.New) {
                    if ($line -match '"cell": "(?<cell>[^"]+)"') { $cells += $Matches['cell'] } else { $why = "changes $line"; break }
                }
            }
        }
        if ($record.Effect -eq 'Placed') {
            if (-not $keys.ContainsKey($path)) { $why = 'a record of another plugin' }
            elseif ($users.ContainsKey($keys[$path])) {
                foreach ($user in $users[$keys[$path]]) {
                    if ($user -match '^plugins/[^/]+/Cells/\d+/\d+/(?<cell>[^/]+?) - [0-9A-Fa-f]{6}_[^/]+/') { $cells += $Matches['cell'] } else { $why = "named by $user"; break }
                }
            }
        }
        if (-not $why -and $scripted.Contains($path)) {
            $before = Get-ScriptsText @(& $textBefore $record)
            $after = Get-ScriptsText @(& $textAfter $record)
            if ($before -cne $after) {
                if ($null -eq $files) {
                    # Our records that are neither placed in a cell nor lists: a script that names one of them tells the scenery nothing.
                    $files = New-Object 'System.Collections.Generic.HashSet[string]'
                    Get-ChildItem -Path (Join-Path $Root 'plugins/*/*') -Directory | Where-Object { 'Cells', 'Worldspaces', 'FormLists' -notcontains $_.Name } |
                        ForEach-Object { [IO.Directory]::GetFiles($_.FullName, '*.yaml') } | ForEach-Object { if (($_ -replace '\\', '/') -match $script:RecordFile) { [void]$files.Add("$($Matches['id']):$($Matches['owner'])") } }
                }
                $named = @([regex]::Matches("$before`n$after", '[0-9A-F]{6}:BetterSkystoneCastle[\w-]*\.es[mpl]') | ForEach-Object { $_.Value } | Select-Object -Unique | Where-Object { -not $files.Contains($_) })
                if ($named.Count -gt 0) { $why = "its scripts changed, and name $($named[0])" }
            }
        }
        [pscustomobject]@{ Path = $path; Cells = @($cells | Select-Object -Unique); Why = $why }
    }
}

# What the changed paths ask test.ps1 -Changed to run. Returns Full; Cells (EditorIDs, sorted) or AllCells; Plugins (names without .esp, sorted; '*' for all);
# Audit, Textures, Navmesh, Works, Assets; and Reasons: one line per path that made it judge every cell, or the whole run.
# $Reach stands in for Get-ChangeReach: it is given the changes, each with its Path, Status and Effect.
function Get-TestScope {
    param([Parameter(Mandatory)] [AllowEmptyCollection()] [object[]] $Changes, [Parameter(Mandatory)] [scriptblock] $Reach)

    $cells = New-Object 'System.Collections.Generic.SortedSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $plugins = New-Object 'System.Collections.Generic.SortedSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $scope = @{ Full = $false; AllCells = $false; Audit = $false; Textures = $false; Navmesh = $false; Works = $false; Assets = $false }
    $reasons = @()
    $records = @()
    foreach ($change in $Changes) {
        $path = $change.Path -replace '\\', '/'
        $rule = $null
        foreach ($candidate in $script:ScopeRules) {
            if ($path -match $candidate.Pattern) { $rule = $candidate; break }
        }
        if (-not $rule) {
            $scope.Full = $true
            $reasons += "whole run: no rule for $path"
            continue
        }
        $named = $Matches
        foreach ($effect in $rule.Effects) {
            switch ($effect) {
                'Full' { $scope.Full = $true; $reasons += "whole run: $path" }
                'Cell' { [void]$cells.Add($named['cell']) }
                'AllCells' { $scope.AllCells = $true; $reasons += "every cell: $path" }
                'Plugin' {
                    [void]$plugins.Add($(if ($named['plugin'] -eq 'BetterSkystoneCastle') { '*' } else { $named['plugin'] }))
                    $scope.Audit = $scope.Textures = $scope.Navmesh = $scope.Works = $true
                }
                'Works' { $scope.Works = $scope.Audit = $scope.Navmesh = $true }
                'Audit' { $scope.Audit = $true }
                'Assets' { $scope.Assets = $scope.Textures = $scope.Navmesh = $scope.Works = $true }
                default { $records += [pscustomobject]@{ Path = $path; Status = $change.Status; Effect = $effect } }
            }
        }
    }
    # Not when every cell is judged anyway.
    if (-not $scope.Full -and -not $scope.AllCells) {
        foreach ($record in @(& $Reach $records)) {
            if ($record.Why) { $scope.AllCells = $true; $reasons += "every cell: $($record.Path) ($($record.Why))" }
            foreach ($cell in $record.Cells) { [void]$cells.Add($cell) }
        }
    }
    [pscustomobject]@{
        Full = $scope.Full; AllCells = $scope.AllCells -or $scope.Full; Cells = @($cells); Plugins = @(if ($scope.Full -or $plugins.Contains('*')) { '*' } else { $plugins })
        Audit = $scope.Audit -or $scope.Full; Textures = $scope.Textures -or $scope.Full; Navmesh = $scope.Navmesh -or $scope.Full
        Works = $scope.Works -or $scope.Full; Assets = $scope.Assets -or $scope.Full; Reasons = $reasons
    }
}
