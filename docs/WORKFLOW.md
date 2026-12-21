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
6. `.\tools\check-repo.ps1` before pushing (CI runs it too).

After a merge that changed the rooms of the hall or of the wing, replay the works: [`tools/works`](../tools/works/README.md#merging-the-works-with-other-branches).

Before switching branches, sync and commit (or stash) first: `work\Data` is not versioned and is not rebuilt by git.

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
