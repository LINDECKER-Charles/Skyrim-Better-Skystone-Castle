# Workflow

## Daily loop

One-time environment setup is in [`SDK.md`](SDK.md#first-time-setup). New to the Creation Kit: start with the
[beginner's guide](CREATION-KIT-GUIDE.md) ([français](CREATION-KIT-GUIDE.fr.md)).

```
build  ->  edit in CK / xEdit (through MO2)  ->  save  ->  sync  ->  review diff  ->  commit
```

1. `.\tools\build.ps1`: after a pull or a branch switch, regenerates every `work\Data\BetterSkystoneCastle*.esp` from
   `plugins/` and compiles `scripts/Source` into `work\Data\Scripts`.
2. Close the game, then start the Creation Kit (CKPE) or xEdit from MO2. Load and activate **one** of our plugins.
3. Save. The junction means the file is already in the repository workspace.
4. `.\tools\sync.ps1`: serializes the plugins of `work\Data` into `plugins/` (only some of them with `-Plugin <name>`) and
   prints `git status --short plugins`. It refuses when `plugins/` already has uncommitted changes (use `-Force` to
   override), when the lists of a collection no longer line up, or when a light plugin has a FormID out of range.
5. Review the diff **per record**. Commit only intended changes.
6. `.\tools\test.ps1 -Changed` before a commit, `.\tools\test.ps1` before a release: the checks that do not need the game to run ([below](#tests)).

After a merge that changed the rooms of the hall or of the wing, replay the works: [`tools/works`](../tools/works/README.md#merging-the-works-with-other-branches).

Before switching branches, sync and commit (or stash) first: `work\Data` is not versioned and is not rebuilt by git.

## Tests

Three commands, from the quickest to the one that decides. The last two build the sources of the checkout into `work\test`, never into `work\Data`: the
installed mod is left alone. Logs are in `work\test\logs`; each step says how long it took and the most memory it used.

| When | Command | What it runs | What it lets through |
|---|---|---|---|
| A fix in a room | `.\tools\replay.ps1 -Cell <cell>` (`-Refit`, `-Played <modlist.txt>`) | Build, replay of the works, then the scenery, the levels of detail and the defects of that room. Writes `plugins/` only when all of them find nothing | Every other room, the tests of the tools, xEdit |
| Before a commit | `.\tools\test.ps1 -Changed` | What the changed files can reach, and always `check-repo` and the tests of the tools | What was already wrong at `-Since`, and what changed outside the repository: the game, the mods, `local.settings.json` |
| Before a release | `.\tools\test.ps1` | Everything | What only shows in the game |

Measured on 2026-12-31, on a machine in use:

| Step | Time |
|---|---|
| `test.ps1`, everything, two steps at a time | 9 min, 14.2 GB |
| `test.ps1 -Changed` after a change of a script and its tests | 4.5 min, 5 GB: the tests of the tools take 4 of them |
| `test.ps1 -Changed` after a change in the crafting wing | About 5 min, 10 GB |
| Build without the models | 36 s when a script changed, 17 s otherwise |
| The 125 scripts | 16 s and 4.1 GB with eight compilers side by side, 85 s with one, 1 s when nothing changed |
| Replay of the works, with its audit and navmesh | 3.5 min |
| Scenery, levels, defects of the crafting wing, and its scenery as played, four side by side | 1 min for all |
| Tests of the tools (5946) | 3.5 min and about 1 GB. Neither another garbage collector (3 min) nor three processes (3.5 min) make them worth more settings |
| Every cell, one step at a time | Levels of detail 3 to 7 min, scenery 3.5 min, themes of the Collection Hall 1.5 to 2 min |
| Others | Replay check 2.5 to 4 min, navmesh 1 to 1.5 min, audit 30 to 70 s, xEdit under 1 min, textures and stand-ins 10 s each |

`replay.ps1` has not been timed from end to end yet. Six steps at a time took 25 GB of memory: test.ps1 runs two (`-Throttle`), and never the replay of
the works beside the scenery.

`-Changed` compares the working tree with the common ancestor of `HEAD` and `-Since` (`main` by default). That revision must have passed the whole run: nothing
looks for what was already wrong there. `-Since HEAD` takes what is not committed yet, on a branch whose last commit passed.

| Changed | Checked again |
|---|---|
| A cell of a plugin | The scenery and the levels of detail of that cell and of the cells joined to it by a reference (load door, enable parent, linked reference, script property), and what reads the plugins: audit, textures, navmesh, replay of the works, xEdit |
| A record that cells place (statics, activators, containers, lights...) | The same, for the cells that place it. Every cell when anything else names it, or when it belongs to another plugin |
| A record that the scenery never reads (people, packages, messages, globals, quests...) | No cell, unless its scripts change and name a reference or a form list |
| Any other record: form lists, factions, texture sets, the outside, a type that is new here | Every cell |
| `tools/scenery/accepted.json` | The cell of each line that changed |
| `tools/scenery/models.json`, `models/` | The replay; every cell when a line changes or goes, none for a new one: a model without a line was refused |
| `assets/`, `tools/containers/` | Every cell, the stand-ins, textures, navmesh, the replay |
| `tools/works/`, `tools/audit/`, `tools/navmesh/` | The replay, the audit, navmesh |
| `scripts/` | The compilation and the audit |
| `docs/`, `tools/tests/` | Nothing more |
| The header of a plugin, the code of `tools/scenery/`, a script of `tools/`, any path the rules do not know | Everything, as without `-Changed` |

The rules are in `tools/lib/Scope.ps1`, each with its test in `tools/tests/scope.tests.ps1`. What was left out is listed as `SKIPPED`, never as passed.

| Check | What it catches |
|---|---|
| `check-repo` | Forbidden files, invalid JSON, collection lists that no longer line up, FormIDs out of range or unknown to the scripts |
| `check-repo tests`, `assets tests`, `release tests`, `papyrus tests`, `replay tests`, `tools tests` | A mistake in the tools: each check must report the defect planted in a made-up plugin (`tools/tests`) |
| `audit` | Links to nothing, doors, script properties, spots of the collections, sorting rules, purchases, staff, guests and services, closed sections, [what the player has stored](#what-the-player-has-stored) (`tools/audit`) |
| `containers build` | A [model or a material](../tools/containers/README.md) that cannot be built from its recipe. A texture or a model of the base game that stands in for a missing source is reported as skipped |
| `stand-ins` | A stand-in that cannot take the place of a missing source: everything is built once more without the works of other authors, into `work\test\stand-ins` |
| `scenery` | Pieces of ours that float, lean, show their back or cannot be reached ([details](../tools/scenery/README.md)). The Collection Hall is reported as skipped: most of its models have not been looked at yet |
| `levels of detail` | A [level of detail](CASTLE-WORKS.md#levels-of-detail) that leaves something floating or out of reach, costs more than the one before, or puts out a light ([details](../tools/scenery/README.md#levels-of-detail)) |
| `textures` | An alternate texture whose number points at another shape than the one it names, in the model of the collection mod ([details](../tools/scenery/README.md#alternate-textures)). A model that no installed mod ships is reported as skipped |
| `works` | The [works](../tools/works/README.md) can no longer be replayed on the current rooms |
| `navmesh` | People can walk in the rooms of this mod as they are now, and through their doors ([details](../tools/navmesh/README.md)). Fails when furniture moved since the meshes were written: run `tools/navmesh.ps1`, then `tools/sync.ps1` |
| `xEdit` | Its own error check. Needs `xDumpPath` in `local.settings.json`, otherwise reported as skipped |
| `scope tests` | A rule of `-Changed` that would leave out a check that a change can reach |

- `-WithoutGame` keeps the checks that need neither Skyrim nor the mods. CI runs it.
- An item lands in the wrong container: add it to `tools/audit/SortingExamples.cs`, run, then correct the rule.
- `scenery` refuses a model that nobody has looked at: draw it, find its front, add its line. Never guess it.
- What the player has stored: a [list of exceptions](#what-the-player-has-stored) says which script carries the content of a place that changes.
- The audit replays the sorting rules with a C# copy of `BSC_SortChest`. When the script changes how it chooses a container, change
  `tools/audit/SortingRules.cs` too.
- **Nothing runs in the game**: menus, payments, merchants, lighting and saves still have to be tested by hand ([roadmap](ROADMAP.md)).

## Release

1. Move what is under `[Unreleased]` of the [changelog](../.github/CHANGELOG.md) to the new version, and re-check each row of the
   [permissions](nexus/permissions.md) of the mods that this version needs.
2. On the merged commit, run `.\tools\test.ps1` and `.\tools\scenery.ps1 -Defects`: no failure, no defect.
3. Write in `tools/works/layouts/delivereddetail.json` what `dotnet tools/works/bin/Release/net9.0/works.dll detail work/Data/BetterSkystoneCastle.esp` prints, and commit it. It only grows:
   saves made at a low level of detail hold these pieces as hidden. The next step refuses a list that is out of date.
4. `.\tools\release.ps1 -Version 0.1.0` builds the commit into `work\release`, never into `work\Data`, and makes the archive: only the models that the plugins use, an installer
   ([`tools/installer`](../tools/installer/ModuleConfig.xml)) that offers a patch only when its mod is active and ends on a page of thanks with the banner (`tools/installer/images`), the credits, the licence. It takes the names of the Windows account and of the
   computer out of the compiled scripts, then reads the archive back and refuses anything that is not ours.
5. Install that archive in a mod manager and load a copy of a save that holds things: they are all there.
6. Push, wait for CI, then tag `v0.1.0` and attach the archive to the GitHub release. The text of the release holds the requirements, the notice of the
   [Creation Kit licence](nexus/permissions.md#copies-of-game-geometry) and what was not seen in game.

7. Write what this version lets the player store, from the plugins of the release with their masters beside them, and commit it: every later version is compared with it.
   `dotnet tools/audit/bin/Release/net9.0/audit.dll --holdings <folder> scripts/Source > tools/audit/published/0.1.0.json`, from Git Bash: Windows PowerShell would write another
   encoding. This file is never changed afterwards, nor taken away: a save may come from any version.
   The same with `--places`, into `tools/audit/published/places/0.1.0.json`, for [what a save keeps in place](#what-a-save-keeps-in-place): it only says what no earlier file says.

A new patch needs its lines in the installer: `release tests` fails until it has them.

### Sending a version to Nexus

Publishing the GitHub release starts [`nexus.yml`](../.github/workflows/nexus.yml), which adds its archive to the file of the [mod page](https://www.nexusmods.com/skyrimspecialedition/mods/204950) declared in
[`release/nexus.json`](../release/nexus.json). Nothing is built on the way: the workflow downloads `BetterSkystoneCastle-<version>.zip` from the release and checks it against the SHA-256 that GitHub computed.
Attach the archive **before** the release is published, or the workflow finds nothing to send.

- **It needs** the variable `NEXUS_PUBLISH` at `true`, and the secret `NEXUS_API_KEY` in the environment `nexus-mods`, which only `main` and the tags `v*` may use. Without the variable, the job is skipped.
- **It sends** the version, which archives the previous one and becomes that of the mod, then the lines of the changelog since the version that Nexus already had. The text and the pictures of the page are changed by hand, from
  [`docs/nexus`](nexus/page.md).
- **It refuses** a pre-release, a version below the one of Nexus, and an archive with another name. A version that Nexus already has is never sent again.
- **After a failure**, run the workflow by hand from `main` with the number of the version.

CI checks the texts of the page and the changelog at each push. The same on this computer:

```powershell
python -m unittest discover --start-directory release/tests --top-level-directory .
python -m release.nexus check --version 1.1.0
python -m release.nexus preview --version 1.1.0
```

## What the player has stored

A save finds by its FormID whatever he put something in. The audit compares the build with each file of `tools/audit/published`, one for each published version (`0.3.0.json` stands for 0.1.0 and 0.2.0 too: it lacks nothing of theirs), and refuses:

- a container, a rack, a shelf, a stand or a mannequin that is gone, has another base, another cell or no longer stays loaded, starts out of sight or behind another marker,
  respawns, moves without a marker to bring it back, or ends up where nobody walks;
- an item that its chest no longer knows, or a record of ours that is gone or became something else: an item, a global, a container;
- a script that is gone from its record, or one of its properties that changes: a save keeps the former value. What is new goes on a new reference, or into the FormList that the property names;
- a container or a stand of the castle that we take out of sight, move or delete, even one that no earlier version touched;
- a room that is gone, resets, loses its last door, or whose former floor is out of reach: he may have laid something there.

### What a save keeps in place

A reference that moves from one version to the next does not always move in a save. Read in five saves of one player, made with 0.3.0 and 0.4.0 on 2026-12-25 and 2026-12-26:

| Kept where the save met it | Read from the plugin again as its cell loads |
|---|---|
| Whatever is persistent. The save tells its place whenever the player saved in that room, and often later | Temporary walls, furniture, lights, activators, plants |
| What a script holds still (`BSC_Hall.Freeze`): the glass casts, which are temporary. The save marks them as moved by Havok | |
| What the player could carry, once it fell or was pushed | |

In 0.4.0 the Deep Armory was made anew: its pieces followed a marker, their 335 glass casts did not, and stood in the walls where 0.3.0 had them. So did 13 casts of Skyrim's Unique Treasures, a few
units off. `tools/audit/published/places` says where each published version had all of this, and the audit refuses what moved or turned since any of them, unless:

- it is linked, without a keyword, to an `XMarkerHeading` at its new place, **that no published version had elsewhere**: a save keeps the marker too, so a second move needs a second marker;
- the marker is turned as the reference is: a script that goes there takes its angle too, in every game;
- and its script goes there: `BSC_Fixture` or `BSC_FixtureBody` on the reference, or `BSC_CollectionSpot`, `BSC_CollectionVault`, `BSC_LibraryChest` by themselves. The last one does not see a turn.

An `XMarker` is only on or off and may move. A movable static that Havok pushes is not seen: nothing in the plugin tells it from the others. `accepted.json` lists what harms nothing where it is, and why.

To make this comparison alone, on a folder that has the built plugins and their masters: `dotnet tools/audit/bin/Release/net9.0/audit.dll --stored <folder> scripts/Source`.

A room may still be made anew. A script takes the content out first, and a line of `tools/audit/published/exceptions.json` says so:

```json
{ "rule": "hidden", "list": "BSC_ArmoryRetired2", "carrier": "0F0XXX:BetterSkystoneCastle.esp", "script": "BSC_SomeMove", "test": "SomeMoveTests.Everything_reaches_the_chest", "why": "Its content goes to the chest by the door." }
```

- `rule` is one of `hidden`, `follows`, `moved`, `out of reach`, `unlisted`, `named`, `floor`. Nothing excuses the others: no script opens a holder that is gone.
- `list` is the FormList that the script empties; `what` gives the holders one by one instead: `<chest> <item>` for `unlisted`, `<record> <script> <property>` for `named`, the cell for `floor`.
- The test plays the real script and counts every item before and after, with the script stopped at each of its calls (`HallMoveTests.Cuts.cs`).
- **A script that has run does not run again**: it remembers in the save that it is done. A new move goes on a new reference. For a carrier that a published version had already, `again` names the test
  that proves that it goes again in a save where it had finished.

## Rules

- **Edits are overrides in our plugin.** Never save into `SkystoneCastle.esp`. In the CK, tick both plugins in the data
  dialog but **Set as Active File** on one of our plugins only. Keep xEdit's "Edit" mode on our files.
- **Never activate `BetterSkystoneCastle.esp` with a collection patch loaded**: an edited patch object would make the main
  plugin depend on its own patch.
- **Never delete a displayed piece**: see [`mods/collections.md`](mods/collections.md#how-it-works).
- **The scripts never touch an MO2 profile, load order or ini.** Do it by hand in MO2.
- **Never commit binaries.** `.esp .esl .bsa .pex .nif .dds` are ignored; CI fails if one is tracked.
- **The YAML is not byte-stable.** A re-serialization can flip float `-0` to `0` or reorder some lists (for instance
  package data) without any real change: 27 of 983 files in a measured round trip of Skystone Castle. If a file differs
  only that way and you did not touch the record, restore it with `git checkout -- <file>`.
- **One topic per branch**, `type/short-kebab-description`; merge conflicts in YAML are resolved per record. If two
  branches added records, Spriggit's `formid-collision` command (run after a merge) fixes colliding FormIDs.
- **Localized plugins**: keep our plugin non-localized (the CK default). Spriggit writes a `Strings` folder otherwise.

## Local working folder

`local/` is git-ignored (only `local/README.md` is tracked) and holds anything that may not be published: downloaded
archives in `local/downloads/`, reference extractions in `local/extracted/<mod>/`. For example, to inspect Skystone
meshes: `BSArch64.exe unpack SkystoneCastle.bsa local\extracted\skystone-castle`. Never commit or attach its content.

## Finding Skystone cells and FormIDs

In xEdit (through MO2, load `SkystoneCastle.esp`):

1. Search by EditorID or name: filter the plugin tree on `Cell`, or use the filter "Filter by Name" for `Skystone`.
   Interior cells are under `Cell` -> `Block`/`Sub-Block`; exterior placements under `Worldspace` -> `Tamriel` and the
   castle's grid cell (the castle is at the foot of the hills near Secunda's Kiss).
2. Select a reference (`REFR`): its FormID's first byte is the load-order index of `SkystoneCastle.esp`.
   Our overrides keep the same local FormID; Spriggit records them by FormKey (`<local id>:SkystoneCastle.esp`).
3. "Referenced By" on a base object or a door lists every placement: useful before moving or replacing an object.
4. In the Creation Kit use the Cell View (world: `Tamriel`, or the interior cell list filtered on `Skystone`) and
   Ctrl+F5 on a placed object to copy its FormID.
5. Record every FormID you rely on in the relevant `docs/mods/` page (our integrations) or in a design note, not in code
   comments alone.

## Adding an integrated mod

1. Read the mod's Nexus permissions, quote them in [`nexus/permissions.md`](nexus/permissions.md) with the date.
2. Copy [`mods/README.md`](mods/README.md)'s template to `docs/mods/<slug>.md`.
3. Choose the patch strategy: require only, INI-only preset, or a master-dependent patch. A mod of
   collectibles gets its own [collection patch](mods/collections.md).
4. Add the credit to the README and the changelog.
