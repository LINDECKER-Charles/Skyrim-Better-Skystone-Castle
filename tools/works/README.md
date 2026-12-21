# tools/works

Writes the [castle works](../../docs/CASTLE-WORKS.md) into `BetterSkystoneCastle.esp`: sections to build, merchants to hire, and a
decoration ledger in every room. Run it through [`tools/works.ps1`](../works.ps1). Needs the .NET 9 SDK and `castlePluginPath` in
`local.settings.json`: the plugin of Skystone Castle, only read. Each checkout has its own `local.settings.json`, so add it there first.

`plugins/` stays the source of truth. This tool exists because the works touch every room of the hall and of the wing: when
another branch rebuilds a room, replaying them is safer than merging thousands of lines of YAML.

## Merging the works with other branches

When the target branch is an ancestor of the branch that holds the works (`git merge-base --is-ancestor <target> <works branch>`), the
merge is a fast-forward: build, and nothing has to be replayed. Otherwise:

1. Merge the branches. For each file in conflict under `plugins/BetterSkystoneCastle/`, take the whole file **from the branch that
   rebuilt that cell**: `BSC_CollectionHall` from the hall, `BSC_CraftingWing` and `00SkystoneArmory` from the wing. Do not resolve it line by
   line: step 4 puts the works back. Never take the whole folder from one branch: it would drop the cells that only the other has.
2. Settle the other conflicts as usual. The scripts of the works all start with `BSC_Decor`, `BSC_Merchant`, `BSC_Purchase`, `BSC_Section`
   or `BSC_Works`: no other branch edits them.
3. `.\tools\build.ps1`. It overwrites `work/Data`: first make sure that what the Creation Kit saved there is synced and committed.
4. `.\tools\works.ps1 -Replace`. It writes nothing unless its audit finds no problem. Its report gives, for each room, the place of the
   ledger and the number of pieces of each kind.
5. `.\tools\sync.ps1 -Plugin BetterSkystoneCastle` (`-Force` when the merge is not committed yet), `.\tools\build.ps1`, then `.\tools\test.ps1`.
6. Commit `plugins/` and `tools/works/formkeys.json` together.

A merge that leaves the main plugin alone but changes a collection patch needs steps 3 to 6 too: new pieces can stand where a
ledger is, and the tool then moves the ledger.

**Do not replay after editing the works in the Creation Kit**: `-Replace` writes them again from the catalogue. Bring the change
into the catalogue first, or edit by hand from then on. Edits to anything else are kept.

## When it refuses

| Message | Cause | Fix |
|---|---|---|
| `no free spot for the lectern of <room>` | Furniture now stands on every spot listed for the room | Add a spot in `Rooms.cs` |
| `nothing to decorate in <room>` | The room moved, or lost its carpets, banners, plants and chandeliers | Correct its box in `Rooms.cs`, or remove the room |
| `reference <id>, which locates the rooms, is gone` | The anchor of the cell was deleted | Pick another reference in `Rooms.cs` |
| `the plugin already holds the works` | Second run | `-Replace` |
| `PROBLEM ...` | Comparison: something other than the works changed. Audit (`tools/audit`): a link, a script property, a door, a menu or a list is wrong | Nothing was written. Fix the cause, run again |

## Files

| File | Role |
|---|---|
| `Catalog.cs` | What is sold: names, prices, texts, meshes. **Change a price or add a style here** |
| `Rooms.cs` | Rooms with a ledger, relative to one reference per cell, so that a cell can move as a whole |
| `SectionWriter`, `MerchantWriter`, `DecorWriter`, `WorksWriter` | The records |
| `WorksRemover.cs` | Takes the previous works out before writing them again |
| `WorksComparison.cs` | Compares the plugin before and after: nothing but the works may change. The checks of the result are in `tools/audit` |
| `formkeys.json` | FormID of every record, by name. Saves rely on it: never edit it, never delete it |

New records start at FormID `020000`. A record keeps its FormID from one run to the next, and a FormID that is no longer used is
never given to another record.
