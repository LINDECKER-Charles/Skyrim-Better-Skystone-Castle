# tools/works

Writes the [castle works](../../docs/CASTLE-WORKS.md) and the [household](../../docs/HOUSEHOLD.md) into `BetterSkystoneCastle.esp`: sections to build,
showroom, people for hire, guests, and the services of each room. Run it through [`tools/works.ps1`](../works.ps1). Needs the .NET 9 SDK and
`castlePluginPath` in `local.settings.json`: the plugin of Skystone Castle, only read. Each checkout has its own `local.settings.json`, so add it there first.

`plugins/` stays the source of truth. This tool exists because the works touch every room: when another branch rebuilds a room,
replaying them is safer than merging thousands of lines of YAML.

## Merging the works with other branches

When the target branch is an ancestor of the branch that holds the works (`git merge-base --is-ancestor <target> <works branch>`), the
merge is a fast-forward: build, and nothing has to be replayed. Otherwise:

1. Merge the branches. For each file in conflict under `plugins/BetterSkystoneCastle/`, take the whole file **from the branch that
   rebuilt that cell**: `BSC_CollectionHall` from the hall, `BSC_CraftingWing` and `00SkystoneArmory` from the wing. Do not resolve it line by
   line: step 4 puts the works back. Never take the whole folder from one branch: it would drop the cells that only the other has.
2. Settle the other conflicts as usual.
3. `.\tools\build.ps1`. It overwrites `work/Data`: first make sure that what the Creation Kit saved there is synced and committed.
4. `.\tools\works.ps1 -Replace`. It writes nothing unless its audit finds no problem, then runs [`tools/navmesh.ps1`](../navmesh/README.md): the meshes go with the rooms.
5. `.\tools\sync.ps1 -Plugin BetterSkystoneCastle` (`-Force` when the merge is not committed yet), `.\tools\build.ps1`, then `.\tools\test.ps1`.
6. Commit `plugins/` and `tools/works/formkeys.json` together.

**Do not replay after editing the works in the Creation Kit**: `-Replace` writes them again from the catalogue. Bring the change
into the catalogue first, or edit by hand from then on. Edits to anything else are kept.

## When it refuses

| Message | Cause | Fix |
|---|---|---|
| `reference <id>, which locates the rooms, is gone` | The anchor of the cell was deleted | Pick another reference in `Rooms.cs` |
| `the plugin already holds the works` | Second run | `-Replace` |
| `PROBLEM ...` | Comparison: something other than the works changed. Audit (`tools/audit`): a link, a script property, a door, a menu or a list is wrong | Nothing was written. Fix the cause, run again |

After a change of place, look at the result too: `.\tools\scenery.ps1 -Cell <cell>` must find 0 problem.

## Files

| File | Role |
|---|---|
| `Catalog.cs` | Sections and merchants of the wing: names, prices, texts, doors |
| `Decorations.cs` | The ten kinds of decoration: what belongs to each, prices, styles |
| `People.cs` | Everyone for hire: **prices and texts are here** |
| `Services.cs` | Dishes, baths, lessons, crops, destinations, expeditions |
| `layouts/rooms.json` | For each room of the castle: what is taken away, added, moved, used, and the places where people stand |
| `layouts/guests.json` | Guest rooms, and the three people who can stay in each: rent, food and drink, tip, gift. The guest register reads them in this order |
| `layouts/showroom.json`, `layouts/vip.json` | Pieces of the showroom and of the VIP Quarters |
| `Rooms.cs` | Rooms of the hall and of the wing, relative to one reference per cell, so that a cell can move as a whole |
| `SectionWriter`, `MerchantWriter`, `ShowroomWriter`, `KindWriter`, `RoomWriter` | Records of the castle works |
| `PeopleWriter`, `GuestWriter`, `ServiceWriter`, `HouseholdWriter` | Records of the household |
| `TableServiceWriter` | Quest of the service at the tables: the waitresses, the player who sits down, the drinks |
| `VipWriter` | Room, beds, quest and power of the VIP Quarters |
| `CouncilWriter` | The flag of the war council, on the map of the war room. The packages that sit the adventurers there are in `HouseholdWriter` |
| `NpcFactory`, `PackageFactory`, `GoodsFactory` | New people, their day, and what they eat, find and grow |
| `WorksRemover.cs` | Takes the previous works out before writing them again, and gives back the references of the castle |
| `WorksComparison.cs` | Compares the plugin before and after: nothing but the works may change. The checks of the result are in `tools/audit` |
| `formkeys.json` | FormID of every record, by name. Saves rely on it: never edit it, never delete it |

**Clicking**: anything the player must click (pages, guest keys, meal plates) is an invisible activator made by `PluginBuilder.ClickTrigger`, never a box without a model: the audit refuses those. A persistent trigger that must move on an old save also gets `PluginBuilder.Fix` (a marker heading and `BSC_Fixture`). The bath is a trigger over the pool (`BSC_BathWater`), so walking in serves it.

New records start at FormID `020000`. A record keeps its FormID from one run to the next, and a FormID that is no longer used is
never given to another record. A record that a script looks up by number gets a FormID chosen in the code, from `0F0000` up
(`FormKeyStore.Fixed`): it cannot depend on the order in which branches add records. `BSC_TableServiceQuest` is `0F0000`.
