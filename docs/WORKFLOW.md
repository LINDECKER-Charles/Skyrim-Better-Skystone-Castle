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
6. `.\tools\test.ps1` before pushing: every check that does not need the game to run ([below](#tests)).

After a merge that changed the rooms of the hall or of the wing, replay the works: [`tools/works`](../tools/works/README.md#merging-the-works-with-other-branches).

Before switching branches, sync and commit (or stash) first: `work\Data` is not versioned and is not rebuilt by git.

## Tests

`.\tools\test.ps1` takes about 30 seconds. It builds the sources of the checkout into `work\test`, never into `work\Data`: the installed
mod is left alone. Logs are in `work\test\logs`.

| Check | What it catches |
|---|---|
| `check-repo` | Forbidden files, invalid JSON, collection lists that no longer line up, FormIDs out of range or unknown to the scripts |
| `check-repo tests`, `assets tests`, `release tests`, `tools tests` | A mistake in the tools: each check must report the defect planted in a made-up plugin (`tools/tests`) |
| `audit` | Links to nothing, doors, script properties, spots of the collections, sorting rules, purchases, staff, guests and services, closed sections (`tools/audit`) |
| `containers build` | A [model or a material](../tools/containers/README.md) that cannot be built from its recipe. A texture or a model of the base game that stands in for a missing source is reported as skipped |
| `stand-ins` | A stand-in that cannot take the place of a missing source: everything is built once more without the works of other authors, into `work\test\stand-ins` |
| `scenery` | Pieces of ours that float, lean, show their back or cannot be reached ([details](../tools/scenery/README.md)). The Collection Hall is reported as skipped: most of its models have not been looked at yet |
| `levels of detail` | A [level of detail](CASTLE-WORKS.md#levels-of-detail) that leaves something floating or out of reach, costs more than the one before, or puts out a light ([details](../tools/scenery/README.md#levels-of-detail)) |
| `textures` | An alternate texture whose number points at another shape than the one it names, in the model of the collection mod ([details](../tools/scenery/README.md#alternate-textures)). A model that no installed mod ships is reported as skipped |
| `works` | The [works](../tools/works/README.md) can no longer be replayed on the current rooms |
| `navmesh` | People can walk in the rooms of this mod as they are now, and through their doors ([details](../tools/navmesh/README.md)). Fails when furniture moved since the meshes were written: run `tools/navmesh.ps1`, then `tools/sync.ps1` |
| `xEdit` | Its own error check. Needs `xDumpPath` in `local.settings.json`, otherwise reported as skipped |

- `-WithoutGame` keeps the checks that need neither Skyrim nor the mods. CI runs it.
- An item lands in the wrong container: add it to `tools/audit/SortingExamples.cs`, run, then correct the rule.
- `scenery` refuses a model that nobody has looked at: draw it, find its front, add its line. Never guess it.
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
5. Install that archive in a mod manager and load a save.
6. Push, wait for CI, then tag `v0.1.0` and attach the archive to the GitHub release. The text of the release holds the requirements, the notice of the
   [Creation Kit licence](nexus/permissions.md#copies-of-game-geometry) and what was not seen in game.

A new patch needs its lines in the installer: `release tests` fails until it has them.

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
