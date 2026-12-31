# What tools/test.ps1 -Changed has to check again, from the files that changed. A path that no rule knows makes the whole run come back:
# the rules only ever leave out what a change cannot reach. Dot-sourced after Common.ps1.

# How one changed path reaches the checks. Rules are tried in order; the first match wins. Effects:
# - Cell: the scenery and the levels of detail of that cell (by EditorID), and of the cells joined to it by a load door;
# - Plugin: the xEdit check of that plugin;
# - AllCells: the scenery and the levels of detail of every cell (a base record or a model can stand in any of them);
# - Assets: the generated models and textures, and their stand-ins;
# - Works: the replay of the works (tools/works.ps1 -Replace -Check);
# - Full: everything, as without -Changed.
# Audit, textures, navmesh, check-repo and the tests of the tools always run: they are cheap, or they cross every cell.
$script:ScopeRules = @(
    # A cell of a plugin: Cells/<block>/<sub-block>/<EditorID> - <FormID>_<plugin>/...
    @{ Pattern = '^plugins/(?<plugin>[^/]+)/Cells/\d+/\d+/(?<cell>[^/]+?) - [0-9A-Fa-f]{6}_[^/]+/'; Effects = 'Cell', 'Plugin', 'Works' }
    # The header (masters, next FormID) and the serialization version can change any record.
    @{ Pattern = '^plugins/[^/]+/(RecordData\.yaml|spriggit-meta\.json)$'; Effects = , 'Full' }
    # Navigation meshes and messages show nothing in a room; navmesh and the audit always run.
    @{ Pattern = '^plugins/(?<plugin>[^/]+)/(NavigationMeshInfoMaps|Messages)/'; Effects = 'Plugin', 'Works' }
    # A record taken out: a reference that still used it is a link to nothing, which the audit and xEdit refuse.
    @{ Pattern = '^plugins/(?<plugin>[^/]+)/[^/]+/[^/]+\.yaml$'; Status = 'D'; Effects = 'Plugin', 'Works' }
    # Any other record (statics, lights, form lists of the themes, the outside...) can be shown in any cell.
    @{ Pattern = '^plugins/(?<plugin>[^/]+)/'; Effects = 'Plugin', 'AllCells', 'Works' }
    # What the scenery judges with: the reviewed fronts of the models, the accepted defects, its code.
    @{ Pattern = '^tools/scenery/'; Effects = , 'AllCells' }
    # The generated models change what stands in the rooms.
    @{ Pattern = '^(assets/|tools/containers/|tools/assets\.ps1$)'; Effects = 'Assets', 'AllCells' }
    # The generator and its rules reach the rooms only through plugins/ (a replay): here, only the replay check sees them.
    @{ Pattern = '^tools/(works|audit|navmesh)/'; Effects = , 'Works' }
    # The scripts are built every time; the audit, which always runs, reads them.
    @{ Pattern = '^(scripts/|tools/tests/)'; Effects = @() }
    # Text that no check of the game reads (the tests of the tools, which always run, read some of the docs).
    @{ Pattern = '^(docs/|[^/]+\.md$|\.github/|local/README\.md$|\.gitignore$|\.gitattributes$|LICENSE$|local\.settings\.example\.json$)'; Effects = @() }
)

# Paths that differ between a revision (its merge base with HEAD) and the working tree: committed since, staged, unstaged and untracked.
# Repository-relative, with forward slashes. Each has a Status: A, M or D (a renamed file is a deletion and an addition).
function Get-ChangedPaths {
    param([Parameter(Mandatory)] [string] $Root, [string] $Since = 'main')

    # Windows PowerShell turns what a program writes on stderr (a warning about line endings) into an error that stops the script.
    $stop = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $base = & git -C $Root merge-base $Since HEAD 2>$null
        if ($LASTEXITCODE -ne 0 -or -not $base) { throw "No common ancestor of '$Since' and HEAD: name another revision with -Since." }
        $lines = @(& git -C $Root -c core.quotepath=off diff --name-status --no-renames $base.Trim() -- 2>$null)
        if ($LASTEXITCODE -ne 0) { throw "git diff failed against $Since." }
        $untracked = @(& git -C $Root -c core.quotepath=off ls-files --others --exclude-standard 2>$null)
        if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed.' }
    }
    finally { $ErrorActionPreference = $stop }
    $changes = @($lines | ForEach-Object {
            $status, $path = $_ -split "`t", 2
            [pscustomobject]@{ Status = $status.Substring(0, 1); Path = $path }
        })
    $untracked = @($untracked | ForEach-Object { [pscustomobject]@{ Status = 'A'; Path = $_ } })
    @($changes) + @($untracked)
}

# What the changed paths ask test.ps1 -Changed to run. Returns Full, Cells (EditorIDs, sorted), AllCells, Plugins (names without .esp,
# sorted), Assets, Works, and Reasons: one line per path that made the run whole.
function Get-TestScope {
    param([Parameter(Mandatory)] [AllowEmptyCollection()] [object[]] $Changes)

    $cells = New-Object 'System.Collections.Generic.SortedSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $plugins = New-Object 'System.Collections.Generic.SortedSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $scope = [ordered]@{ Full = $false; AllCells = $false; Assets = $false; Works = $false; Reasons = @() }
    foreach ($change in $Changes) {
        $path = $change.Path -replace '\\', '/'
        $rule = $null
        foreach ($candidate in $script:ScopeRules) {
            if ($candidate.ContainsKey('Status') -and $candidate.Status -ne $change.Status) { continue }
            if ($path -match $candidate.Pattern) { $rule = $candidate; break }
        }
        if (-not $rule) {
            $scope.Full = $true
            $scope.Reasons += "no rule for $path"
            continue
        }
        foreach ($effect in $rule.Effects) {
            switch ($effect) {
                'Full' { $scope.Full = $true; $scope.Reasons += "$path changes every record" }
                'Cell' { [void]$cells.Add($Matches['cell']) }
                'Plugin' { [void]$plugins.Add($Matches['plugin']) }
                'AllCells' { $scope.AllCells = $true }
                'Assets' { $scope.Assets = $true }
                'Works' { $scope.Works = $true }
            }
        }
    }
    [pscustomobject]@{
        Full = $scope.Full; AllCells = $scope.AllCells -or $scope.Full; Cells = @($cells); Plugins = @($plugins)
        Assets = $scope.Assets -or $scope.Full; Works = $scope.Works -or $scope.Full; Reasons = @($scope.Reasons)
    }
}
