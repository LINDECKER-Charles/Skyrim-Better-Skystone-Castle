# tools/works

Writes the [castle works](../../docs/CASTLE-WORKS.md) and the [household](../../docs/HOUSEHOLD.md) into `BetterSkystoneCastle.esp`: sections to build,
showroom and its decoration themes, people for hire, guests, and the services of each room. Run it through [`tools/works.ps1`](../works.ps1). Needs the .NET 9 SDK and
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
5. `.\tools\sync.ps1` (every plugin: the works also write the patches; `-Force` when the merge is not committed yet), `.\tools\supports.ps1`,
   `.\tools\build.ps1`, then `.\tools\test.ps1`. `supports.ps1` must end with `0 copies stand`, and with `291 pedestals` for
   the six patches of 2026-12-22, more with those that have a layout: commit the patches with the rest.
6. Commit `plugins/`, `tools/works/formkeys.json` and `tools/works/formkeys/` together.

**Do not replay after editing the works in the Creation Kit**: `-Replace` writes them again from the catalogue. Bring the change
into the catalogue first, or edit by hand from then on. Edits to anything else are kept, but not new records: the Creation Kit gives
them FormIDs from `048000` up, which `-Replace` takes out with the works (see below).

## When it refuses

| Message | Cause | Fix |
|---|---|---|
| `reference <id>, which locates the rooms, is gone` | The anchor of the cell was deleted | Pick another reference in `Rooms.cs` |
| `the plugin already holds the works` | Second run | `-Replace` |
| `PROBLEM ...` | Comparison: something other than the works changed. Audit (`tools/audit`): a link, a script property, a door, a menu or a list is wrong | Nothing was written. Fix the cause, run again |
| `the themes are refused: ...` | A theme file does not fit the castle: every refusal is listed, with its theme and element | Fix the theme file, never the rule |

After a change of place, look at the result too: `.\tools\scenery.ps1 -Cell <cell>` must find 0 problem. `.\tools\replay.ps1 -Cell <cell>` does it all: the build,
the replay, the judgment of the room, then the sync.

## Files

| File | Role |
|---|---|
| `Catalog.cs` | Sections and merchants of the wing: names, prices, texts, doors |
| `CastleDecor.cs` | Lazz's decoration, inside and outside: the ten kinds, and the statues of the outside, their families and variants, and how each piece falls into a group or a fixture, with what it holds. `HandDecor` names, by FormID, the records made by hand in the Creation Kit in a castle cell that are decoration too |
| `Themes.cs`, `layouts/themes/*.json` | The decoration themes: 30 elements each, with their price, what they show, copy, relight, hide and place, and the air of the rooms |
| `Delivered.cs`, `layouts/delivered.json` | What the version of 2026-12-22 let a theme hide of the bare castle: its walls, by zone, lights and things. A save may hold any of it as hidden. The list never changes |
| `Detail.cs`, `DetailPlan.cs`, `DetailWriter.cs`, `layouts/detail.json` | The [levels of detail](../../docs/CASTLE-WORKS.md#levels-of-detail): the shares that stay, what never goes, the lighter books and lights. `last` settles by hand the last level that shows a layer, a reference or a model. Written last, after the themes |
| `layouts/delivereddetail.json` | What the published versions hide at a level without a layer: a save may hold any of it as hidden. **When a version is published**, write there what `works detail <plugin>` prints. The list only grows |
| `layouts/walls.json` | The models that make walls, floors and ceilings: an element hides none of them where people walk |
| `Zones.cs`, `layouts/zones.json` | Zones of the castle and their sets, which the themes name |
| `OwnObjects.cs`, `layouts/objects.json` | Statics and lights of this mod that look like an object of the game, some in other textures or colours: the pedestals of the collections, the gilded and brass pieces of the hall. The collection patches and the theme files name them by FormID |
| `Supports.cs` | One pedestal under each piece of the collections, the same in every theme, for `tools/supports.ps1`: it edits the text of the patches in place |
| `Exterior.cs` | The outside of the castle: the cells that may enter the plugin, and what kind of reference a piece becomes (see below) |
| `Ways.cs` | The boxes that people walk around, under the pieces of the themes that stand in their way (see below) |
| `Solids.cs`, `layouts/solids.json` | How much room each model takes. Written by `tools/scenery.ps1 -Solids` |
| `Sizes.cs`, `layouts/sizes.json` | Bounds of the models named by their path. Written by the same command |
| `People.cs` | Everyone for hire: **prices and texts are here** |
| `BathWriter.cs` | The water of the bath, what undresses the player there, and what looks after people who undress in the baths of the castle |
| `Services.cs` | Dishes, baths, lessons, crops, destinations, expeditions |
| `LibraryWriter.cs`, `layouts/library.json` | The Great Library: its cell, light, doors and pieces, every board for books and the places of its containers. Its section is `0F0063` |
| `ArcanaeumWriter.cs`, `layouts/arcanaeum.json` | The Skyshard Arcanaeum, in the middle of that library: the war map and the flag of each capital, and the bookcases of the room that the Collection Hall had, out of sight, with the one that empties them. Its entrance, map and that bookcase have chosen FormIDs, `0F0060`, `0F0061` and `0F0064`: scripts and the audit look for them. `0F0040` to `0F0042` never serve again |
| `ShardMapWriter.cs`, `layouts/skyshards.json` | The Skyshards on that map, in their own patch: a crystal and a dull splinter for each, the lectern, what the bookcases of a hold show, and its crystals in gold, whose models `tools/containers` makes from the same layout. Their places on the drawing of the game were worked out once, from its towns and forts (see `docs/mods/skyshards.md`); the FormIDs follow the order of `BSC_SKY_Shards` |
| `layouts/rooms.json` | For each room of the castle: what is taken away, added, moved, used, and the places where people stand |
| `layouts/guests.json` | Guest rooms, and the three people who can stay in each: rent, food and drink, tip, gift. The guest register reads them in this order |
| `layouts/showroom.json` | The showroom: one open room, its 30 stands (what bears the ledger, its spot, the box of the pile, the wall or the rack that holds what hangs), the lecterns that tell where they are, the one that chooses the theme, and, by theme, what dresses the room (`touches`). A stand past the last element of the themes is not built |
| `layouts/vip.json` | Pieces of the VIP Quarters |
| `layouts/uniques.json` | Every unique item of the game: its records, its part of the collection, its suit, and how it is held up. `"enabled": false` leaves the whole collection out of a replay |
| `SortShowWriter.cs` | What [shows while the castle sorts](../../docs/CRAFTING-WING.md#what-shows-while-it-sorts), over the cart, the book return and the registers, found by their EditorIDs: written after them. `0F0340` to `0F0343`, and the sounds that end them, `0F0350` to `0F0353` |
| `Books.cs`, `BookPacker.cs`, `BookWriter.cs`, `layouts/books.json` | The books of the Great Library: the catalogue, their places on the boards, their records (see [its page](../../docs/BOOKS.md)) |
| `StudyShelvesWriter.cs` | The lectern of the library beside the Dining Hall, that [fills the shelves of the castle](../../docs/BOOKS.md#the-shelves-beside-the-dining-hall) with spare books: written after the books. It stands at the use `shelves` of `rooms.json`. The shelves are not overridden: a list reaches them. `0F0370` to `0F037F` are its own, `0F0370` to `0F0373` in use |
| `layouts/deliveredbooks.json` | Which chest of the Great Library holds each book and paper, once delivered. **A delivered title never changes chest**: a save holds its books there, and no script would look for them. The list only grows; add the records of a new title to it by hand, the audit names them |
| `layouts/replicas.json` | The Replica Workbench of the Deep Armory, and for each unique item that a quest takes back, or that the game wants elsewhere too: the quests and stages, and what its replica is made of |
| `layouts/hints/` | Where to find each piece that has an empty place, one file for the unique items and one per patch: [how to write them](../../docs/HINTS.md) |
| `layouts/deeparmory.json`, `layouts/deeparmory/*.json` | The Deep Armory: its shell, the shelves, chests, racks and mannequins that the player fills; then, one file per storey, its dressing, the places of the unique items and the registers of the sections |
| `ArmoryPlan.cs`, `layouts/armoryplan.json` | Its storeys, sections, voids and flights, for the tests and the audit |
| `GardenCrops.cs`, `layouts/gardens.json` | The Terraced Gardens: the crops, then the room, its beds, its planting plans and the building site of each part |
| `layouts/gallery.json` | The gallery of the Collection Hall: its walls, its dressing, the racks, plaques, cases and mannequins, its two doors and the places where guests stroll |
| `layouts/hallrooms.json` | The rooms of the Collection Hall, their patch and what joins them, read and checked by `HallPlan`: [which ones show](../../docs/mods/hall-rooms.md). `works plan <folder>` draws it, `works rooms <patches>` says which ones show with these patches |
| `layouts/hallwing.json` | The west wing of the Collection Hall: its shell, its dressing, its lamps, the room markers and the portal. See [The west wing](../../docs/mods/hall-wing.md) |
| `CollectionWriter.cs`, `CollectionLayout.cs`, `layouts/collections/*.json` | The collection patches that are written as a whole, one file each: see [Patches written from a layout](../../docs/mods/collections.md#patches-written-from-a-layout) |
| `Collectibles.cs`, `layouts/collectibles/*.json` | What the pieces of those mods are: paths, sizes, shapes, textures. Written by `works collectibles`, from the player's own copy of the mod |
| `Exhibits.cs` | What the collections of the Deep Armory and of the patches share: a piece, its cast, the shapes to hide, the marker of the chest |
| `layouts/regroup.json`, `layouts/retired.json` | How the collections were carried to the gallery, and the FormIDs that no record may use again: see [Carrying the collections](#carrying-the-collections) |
| `Rooms.cs` | Rooms of the hall and of the wing, relative to one reference per cell, so that a cell can move as a whole |
| `SectionWriter`, `MerchantWriter`, `ShowroomWriter`, `RoomWriter` | Records of the castle works |
| `CastleDecorWriter` | Every free piece of Lazz's decoration follows the layer of its group, which starts off; chandeliers and their glows follow the fixtures of their zone, which start on. Reserves the FormIDs of every group, variant copy and fixture, so that a theme never changes the main FormID file |
| `ThemePlanner`, `ThemeWriter` | Read the theme files, refuse what does not fit (all at once), work out what each element hides and needs, then write each theme in its own FormID block, and the controller with its lists |
| `PileWriter`, `PileMaker`, `StandModels`, `SampleRules` | Fill the stands of the showroom once the themes are written: see [Piles of the showroom](#piles-of-the-showroom) |
| `ShellWriter` | What brings the castle's own walls back in a save where a theme had hidden them (see [Walls of older saves](#walls-of-older-saves)) |
| `Ground.cs` | What may not go from a room: what people walk or stand on, use or take. Shared with the audit |
| `AirWriter` | Fog and light of the rooms: one reference per set of values, and the quest `BSC_AtmosphereQuest` |
| `PatchCells` | Gives our patches the records of the rooms as the main plugin leaves them: a patch loads last, and an older copy would take back the fog of a theme. `works.ps1` runs it after each replay; run `tools/sync.ps1` for all the plugins next |
| `MeshIndex.cs` | The models and textures a theme may name by path: the archives and loose files of the game's Data |
| `PeopleWriter`, `GuestWriter`, `ServiceWriter`, `HouseholdWriter` | Records of the household |
| `TableServiceWriter` | Quest of the service at the tables: the waitresses, the player who sits down, the drinks |
| `VipWriter` | Room, beds, quest, power and aimed spell of the VIP Quarters |
| `DisplayWriter` | Plaques, glass cases and mannequins, linked like the ones of the Display Hall |
| `Uniques.cs`, `UniquePacker`, `UniqueWriter`, `QuestMarks` | The unique items of the Deep Armory: what each one is, where it stands, its cast, its piece, the chests and the registers, and which quests need it. See [Unique items](../../docs/UNIQUE-ITEMS.md) |
| `Replicas.cs`, `ReplicaWriter` | The bench, the replicas and their recipes. See [Replicas](../../docs/REPLICAS.md) |
| `Hints.cs`, `Whereabouts.cs` | The texts of the empty places, and `works whereabouts`, that reads in the plugins where each piece is. See [Hints](../../docs/HINTS.md) |
| `DeepArmoryWriter` | Room, door, section and light of the Deep Armory |
| `SectionRegisterWriter` | The register of each section of the Deep Armory. Their list is `0F03B0` |
| `ShaftMoveWriter` | What lays by the door whatever lay about in the Deep Armory of 0.3: `0F03B1` |
| `WingMoveWriter` | What lays by the entrance of the sorting hall whatever lay about in the crafting wing of 1.0, called by `WingWriter`: `0F03C0` |
| `PostWriter` | Where each merchant of the crafting wing and the fence stand, and the package that keeps them there: `0F03C1` to `0F03C7` |
| `GardensWriter` | The Terraced Gardens: room, door, light, the five sections, the crops, the bag that they are planted from, the day of the gardener there |
| `GalleryWriter`, `HallMoveWriter` | The gallery with its exhibition room and its entrance; the closing of the Display Hall: the last visit, the chest of the former rooms and the doors of the armory |
| `HallWingWriter` | The west wing: its pieces, the boxes of the room markers of the whole hall, the portal of its doorway |
| `GalleryVisits` | The hours and the ways of the guests in the gallery, from its places to stop: a ring for each room that may close, two ways through the others |
| `HallRoomsWriter` | What makes the rooms of the Collection Hall [show or hide](../../docs/mods/hall-rooms.md): their markers, the walls of the doorways, the boxes that people walk around, the globals and the lists of `BSC_HallRooms`. `0F0380` to `0F039F` |
| `CouncilWriter` | The flag of the war council, on the map of the war room. The packages that sit the adventurers there are in `HouseholdWriter` |
| `NpcFactory`, `PackageFactory`, `GoodsFactory` | New people, their day, and what they eat, find and grow |
| `WorksRemover.cs` | Takes the previous works out before writing them again, and gives back the references of the castle |
| `WorksComparison.cs` | Compares the plugin before and after: nothing but the works may change. The checks of the result are in `tools/audit` |
| `formkeys.json`, `formkeys/<Theme>.json`, `formkeys/patches/<Patch>.json` | FormID of every record, by name: the main file, one file per theme, and one per collection patch that has a layout. Saves rely on them: never edit them, never delete them |

**Clicking**: anything the player must click (pages, guest keys, meal plates) is an invisible activator made by `PluginBuilder.ClickTrigger`, never a box without a model: the audit refuses those. A persistent trigger that must move on an old save also gets `PluginBuilder.Fix` (a marker heading and `BSC_Fixture`). The bath is a trigger over the pool (`BSC_BathWater`), so walking in serves it.

**Pools**: draining a pool of the castle leaves the trigger that undresses people in it. Take both out: the audit refuses the trigger without its water, and a mod that lays its own needs a line in a patch.

New records start at FormID `020000`. A record keeps its FormID from one run to the next, and a FormID that is no longer used is
never given to another record. A record that a script looks up by number gets a FormID chosen in the code, from `0F0000` up
(`FormKeyStore.Fixed`): it cannot depend on the order in which branches add records. `BSC_TableServiceQuest` is `0F0000`.
The controller of the themes, `BSC_DecorThemesRef`, is `0F0001`, the loading sign, `BSC_ProgressQuest`, `0F0002`, `BSC_AtmosphereQuest` `0F0003`, `BSC_ShowroomRef` `0F0007` and
`BSC_ThemeShellsRef` `0F0013`, with its lists `0F0020` to `0F0022`. The switch of the developer's pages, `BSC_DevMenu`, is `0F00A0` (`ConfigMenuWriter`). The aimed spell of the VIP Quarters, `BSC_VipAimedSpell`, is `0F0300`, and its messages `0F0301` to `0F0303` (`VipWriter`). `0F0380` to `0F039F` are kept for the rooms and doorways of the Collection Hall ([which is which](../../docs/mods/hall-rooms.md#the-script)), `0F03A0` to `0F03AF` for its new collections. `0F03B0` and `0F03B1` are of the Deep Armory (`SectionRegisterWriter`, `ShaftMoveWriter`). `0F03C0` to `0F03C7` are of the crafting wing (`WingMoveWriter`, `PostWriter`). `0F0200` to `0F023F` and `0F0600` to `0F07FF` belong to `layouts/replicas.json`, with the question `0F04A1`; `0F04A0` is the keyword of the hints (`Hints`). `0F0100` to `0F01FF` belong to `layouts/objects.json`: a patch or a theme
file names these numbers, so one that was delivered never changes nor serves again. Theme *n* takes its FormIDs from its own block, `030000 + (n - 1) × 8000`,
in `formkeys/<Theme>.json`. The plugin's next FormID is past every key below `0F0000` and never below `048000`, so that the Creation Kit
never makes a record in a block or among the FormIDs that scripts look up. Spriggit does not keep it: `tools/build.ps1` writes it after each
build, and the audit checks it. A record made in this plugin with the Creation Kit therefore gets `048000` or above: the audit reports it
as outside every block, and `-Replace` takes it out with the works. Bring it into the layouts first.

## Carrying the collections

`tools/regroup.ps1` moves the pieces of the collection patches, group by group, from the places of `layouts/regroup.json`: `from` and `to` are the origin of the group
before and after, with its turn, and every reference of the group follows as one block. It works on the text of `plugins/`, reports a reference that no group takes, and does nothing
when it runs again. A reference that a save knows takes a new number, from `first` up, and its old one is added to `layouts/retired.json`.

## Decoration themes

The castle starts bare: no piece of Lazz's decoration shows until an element of the theme the castle follows is bought, except the
chandeliers, which hang as built until an element hides them. What grows in a pot goes with it: its plants, flora and soil. Everything with a
use stays shown: what a script, a rack, a mannequin, a plaque, a display or a container manages, loose items (gems, soul gems, potions, food,
ingredients) and every piece around them, a bowl and the tray under it, books, flora growing in the ground or in the greenhouse beds,
critters, lights, crafting stations. Hidden with a layer, an item to take would be out of reach in every theme that does not show it: the
audit refuses one under a layer or a fixture. A record made by hand in the Creation Kit in a castle cell stays as it is, unless
`CastleDecor.HandDecor` names it: a new one that is decoration gets its FormID added there. The run prints, per theme, its elements, its price, its pieces, copies and
relit lights, the sections its elements need and what each element still lacks, then the layers that no element carries.

What a theme file must respect, and what the writer derives:

- A selector is `<Kind>[.<Style>]@<Zone|Cell|*|#Set>`. It must match something, over every zone it names; `except` leaves zones out of
  `castle`, `restyle` and `relight`.
- `replaces` names chandeliers only (`Fixture@Z`, `Fixture.Built@Z`, `Fixture.Common@Z`). The writer adds `Fixture.Built@Z` where the
  element shows a chandelier variant or restyles the chandeliers, and `Lights@Z` where it relights.
- An element that relights a zone relights every light of that zone that any theme relights: the lights of a zone go out together.
- No element touches the walls, floors and ceilings of the castle, nor its outside: a theme adds pieces to the castle that Lazz built.
- `hides` names, by FormKey, references of the bare castle that go while the element shows: the fire of a hearth, an emblem. Each has its own marker,
  `Hidden@Z`, that every theme shares. Refused: anything but a STAT, MSTT, SOUN or LIGH, what
  follows a marker already or was changed by hand, what a record names or the game keeps in mind (persistent), a light that a theme relights, a wall
  that people walk on or along, any other piece that they stand on (a navigation mesh within 12 units of its top: platform, pedestal, grate, rug too)
  or that is a mere box of collision, and what holds something to use or take. Of a MSTT only what lies on its top counts: the bounds of a mist hold
  half a room.
- `atmosphere`, for the element `Atmosphere` only, gives a fog and a lighting template to whole cells: a rule names every themed zone of its
  cells. None where the sky shows. New values come on a new reference, since a save keeps those of a reference it knows.
- `needs` is derived. When nothing the element shows lies in a zone open from the start, it lists every section its zones lie in, and the
  ledger asks for them all; otherwise it is empty. Bought on a new game, such an element would show nowhere the player can go: the audit
  refuses one that needs nothing.
- Samples are relative to their stand and stay in its box; dressing stays in the dressing boxes of `layouts/showroom.json`, never in a stand
  box. A piece is a STAT, MSTT, LIGH, SOUN or TREE without an ingredient, or a model that the game's archives hold: never something the player uses.
- A model of ours wears textures of the game or of Skystone Castle: `tools/scenery.ps1 -Textures` refuses any other. `"moves": true`, for a model given by its path,
  makes a movable static of it: a flag, or whatever moves by a behaviour graph.

### Walls of older saves

The version of 2026-12-22 hid the castle's own walls behind copies in the textures of a theme. The copies are gone; a save made then still holds the
walls as hidden, and the player may load it standing on one. `layouts/delivered.json` says what followed which marker, and `CastleDecorWriter.Keep`
gives each reference a marker that is on:

- The walls keep `BSC_Shell_<Zone>`, under the same FormID. It starts on, and no list of the controller holds it: nothing turns it off any more.
  `BSC_ThemeShells` turns them all on, first thing when a game is loaded.
- A script is too late for whoever stands on such a floor. So each wall has a **spare** one, the same static on the same spot, behind `BSC_Spare_<Zone>`:
  no save knows this marker, and the plugin starts it on. The floor is there with the room, before any script. Once pieces of both sets have their
  model around the player, the script turns the spare ones of that room off. A new game turns them all off at once.
- Lights and things that no theme relights or hides any more keep their `BSC_Lights_<Zone>` or `BSC_Hidden_<Zone>_<FormID>` marker, a fixture that no
  element replaces, hence on. A theme that relights part of a zone shows its other delivered lights as they are.
- The pedestals of the collections, in the patches, keep `BSC_Shell_CollectionHall`: `tools/supports.ps1` sees to it.
- The Deep Armory and the showroom were built again. A player who saved in one is moved outside its door on the first load, before anything else
  (`ShellWriter.Rebuilt`, `BSC_DecorThemes.Release` 4). The Deep Armory has no spare walls.

A reference whose marker was off when the game was saved holds a disabled state of **its own** there. Cut from that marker, or given to another, it stays
hidden for ever. So `delivered.json` lists whatever followed a marker of a theme, layers and patches included, and the audit refuses any that still
exists and no longer follows that very marker.

The audit (`ThemeShellChecks`) checks all of it against the plugin, and `OlderSaveTests` plays the real scripts on such saves. **Never** build a version
without these markers, nor take a line out of `delivered.json`: a save would keep a room without its floor.

### In the way of people

The navigation meshes of the castle and of the world stay as they are. A solid piece of a theme that stands on one gets a box of layer
`L_NAVCUT` with the same enable parent: people walk around it while it shows, and the way is open again when it goes. Inside as outside,
nothing to write in the theme file. In the rooms of this mod, `tools/navmesh` works the floor out around the pieces instead.

- Its size is the collision of the model, from `layouts/solids.json`: run `tools/scenery.ps1 -Solids` after a theme file changed, before the
  works. An arch, whose feet stand 90 apart or more under a height of 140, gets a box under each foot, and one between them when it is placed so small that less than 140 stay free; a floor that comes with a wall, a sill
  (people step over 24) and a vault higher than 250 take no room. A model that the file does not name takes the bounds of its record; one that has none is told by a `NOTE`, and gets no box.
- What people step over (24), what hangs 140 above their floor, and what has no collision cuts nothing.
- `tools/navmesh.ps1 -Check` (inside) and `tools/scenery.ps1 -Cell Tamriel` (outside) refuse a piece that people would walk through, and boxes
  that close a way or stand too near a door, a bed, a workbench or someone's post.

### Outside

A piece whose `cell` is `Tamriel` stands outside, in the coordinates of the world. Its zone is `Courtyard` or `Skyline`; `Wilds`, all the rest, takes
no piece. What it becomes follows from its place:

| Place | Reference |
|---|---|
| The four cells of the castle | Temporary, in that cell |
| Elsewhere | Persistent, in the persistent cell of the world |
| `Skyline`, 128 units or more in some direction | Persistent and `Is Full LOD`, so that it is drawn at any distance. Never a light |

- A piece is seen from afar when its middle lies in `Skyline`, wherever its origin is: that of a roof can be 768 under its foot.
- A model named by its path gets its bounds from `layouts/sizes.json`, which `tools/scenery.ps1 -Solids` writes too. The audit refuses one without
  bounds outside: nothing would tell how far it is seen.
- An arch or a gate gets one solid box, its opening included: the player walks under it, the others go around. Never put one over a way.
- The plugin copies only the records of these cells, without their ground or navigation meshes. The audit (`ExteriorChecks`) refuses anything else.
- The ground, its textures, the grass and the weather cannot follow a marker: no element can change them.
- `tools/scenery.ps1 -Cell Tamriel` judges the result.

### Piles of the showroom

A stand shows its element without any work in the theme file. `PileMaker` takes the models that the element shows in the castle, the largest
and the most frequent first, and composes a small scene that is the same on both sides: large things behind, lower ones before them, small ones on
the furniture. What is too large is shown as a model of itself. Two pieces of one model at most, four when the element has three models or fewer.

The room is open, so the place of a stand decides what it can show:

- **What hangs needs a wall of the room.** The smooth part of the wall between two piers bears banners, trophies and paintings. A stand in
  the middle has none: keep the elements that hang on the numbers of the walls.
- **What hangs from a ceiling** shows on 5 and 8, under a rack of posts and beam, and on 14, under a rail of the wall. Nowhere else. When the
  element of one of them brings nothing of the kind, a chandelier of the theme hangs there.
- **A pipe or a beam** stands upright by two on the platforms against a wall, and crosses over two posts of the same height. It never lies about.
- **Nothing in the middle is taller than about 130**, the rack apart: one sees the whole room from its door.
- **Nothing small lies on the floor**: a cup, a book or a candlestick goes on the furniture or is not shown.
- What leans, a tusk or a rib, goes by two, tops together, as an arch.
- One brazier, fire pot or candelabra is enough as soon as the element brings two other models: every theme has them everywhere, and the stands would
  look alike.

And for every stand:

- Each piece is judged by the check of `tools/scenery` before it is kept. A model without a line in `tools/scenery/models*` is therefore never
  piled: an element whose stand looks poor most often lacks reviews, and the run names the models it could not use.
- A model that has no shape left as glass is not piled either. A lit lamp whose flames cannot turn to glass gives way to its unlit twin when
  the game has one.
- A thing of a quest that nobody would buy, such as the sick vine of Peryite, stays off the stands: `Unfit` in `StandModels.cs`.
- The `sample` list of the theme file names what tells the element: it goes first, in the order of the list. See [Samples](#samples).
- The `dressing` of the theme files was written for a room of another shape and is not placed any more: `touches` of `layouts/showroom.json` takes its place.
- What the other themes already show on a stand, or the theme on the stands before it, comes last there, unless it is a sample. And beside a desk what an element brings less than once in fifty pieces is left out.
- Nothing stands between the ledger and the visitor, a rug apart.
- An element of rugs alone shows some of them upright, on a stand that has a wall.
- An element that brings only smoke, dust or glows has nothing that glass can show, and one whose pieces all hang from
  the ceiling leaves its platform bare: the stand borrows the lamps of `HallLight`. Better, give it solid samples.
- The player takes nothing from a stand: a base that he could use is copied as a static.
- Each piece of a pile has its twin in glass at the same place. The run prints how many there are per theme.

| Stand | Shown on | x | y (the visitor stands on the negative side) | z |
|---|---|---|---|---|
| 2, 6, 10, 11, 13, 14, 15 | a wall, over a wide desk | -174 to 174 | -222 to 69, the wall at 69 | 0 to 340; what hangs from 84 to 236, up to 326 when it is tall. 14 has a rail at 232 |
| 1, 21 to 25, 27 | a platform against a wall | -172 to 172 | -226 to 69, the wall at 69 | 10 to 340; what hangs from 96 to 236, up to 326 when it is tall |
| 3, 7, 26, 28, 29, 30 | a low platform in the middle | -152 to 152 | -262 to 40 | 10 to 142 |
| 4, 5, 8, 9, 12, 17 | the floor around a desk | -174 to 174 | -222 to 69 | 0 to 132; 5 and 8 up to the rack, 254 |
| 16, 18, 19, 20 | a table and two end tables | -174 to 174 | -222 to 69 | 0 to 132; the tops are at 64 |

### Samples

What an element shows on its stand, in its theme file. Within the limits below the stand comes out right whatever the samples are: at least three
pieces, none ill placed, none over the height of the stand (`SampleRulesTests` draws them at random on the 30 stands).

```json
"sample": [
  {"key": "chair", "base": "0C7CB4:Skyrim.esm", "at": [0, 0, 0]},
  {"key": "banner", "base": "10EA43:Skyrim.esm", "at": [100, 0, 0]},
  {"key": "brazier", "base": "08278D:Skyrim.esm", "at": [200, 0, 0]},
  {"key": "glow", "base": "0A0F3E:Skyrim.esm", "at": [200, 0, 80]}
]
```

- **3 to 6 different solid models**, the most telling first. Never the same twice: the stand repeats a model by itself. A room (stands 1, 21 to 27)
  needs a tall one, one that hangs and one piece of furniture.
- **The stand finds the place, the turn and the scale.** `at` only tells which flame or light burns over which sample: the same x and y, within 10. Give
  each solid sample its own x, and leave `turn` and `scale` out.
- **Size**: the bounds of the model as made, across x deep x high, against the place of the table. Up to these numbers it is shown whole; up to
  **four times** as large, as a model of itself; beyond, it is refused.
- **Light**: one per element at most, radius **256** at most (base and `radius` together), over a solid sample. Flames as well are over one.
- A model needs its line in `tools/scenery/models/`, and shapes that can turn to glass.
- What is under 45 high and 110 across never lies on the floor: it goes on furniture, best on the tables 16, 18, 19 and 20.

| Stands | Stands on the floor | On the furniture | Hangs on the wall | Rug | Under a ceiling | Height of the stand |
|---|---|---|---|---|---|---|
| 1, 21 to 25, 27 | 80 x 80 x 300 | none | 125 x 60 x 140 | 160 x 150 | none; beams and pipes stand as posts | 340 |
| 2, 6, 10, 11, 13, 15 | 80 x 80 x 330 | 24 x 50 x 60 | 125 x 60 x 140 | 160 x 160 | none | 340 |
| 14 | 80 x 80 x 330 | 24 x 50 x 60 | 125 x 60 x 140 | 160 x 160 | 80 x 80 x 110 | 340 |
| 3, 7, 26, 28, 29, 30 | 115 x 115 x 130 | none | none | 190 x 190 | none | 142 |
| 4, 9, 12, 17 | 120 x 120 x 130 | 20 x 26 x 60 | none | 160 x 160 | none | 132 |
| 5, 8 | 120 x 120 x 130 | 20 x 26 x 60 | none | 160 x 160 | 80 x 80 x 135 | 254, the rack |
| 16, 18, 19, 20 | 80 x 80 x 95 | 55 x 40 x 60 | none | 150 x 150 | none | 132 |

The numbers are those of `SampleRoom` in `SampleRules.cs`; a test holds each of them on every stand. To write the samples of a theme:

1. `.\tools\showroom.ps1 -Samples -Theme Dwemer`, after `tools\build.ps1`. Every fault names its sample: *SAMPLE sample arch of Dwemer.Columns, stand 13
   (arch.nif) is 434 x 128 x 456, and would be shown at 0.16 of its size, 0.25 at least: what stands has 80 x 80 x 330 on the floor*.
2. `.\tools\showroom.ps1` for the whole room in the three themes: samples, audit, orientation, ways, and what each theme shows, under
   `work/showroom/dump`. It writes `solids.json` and `sizes.json` again, and no plugin.

`tools/works.ps1` prints the same `SAMPLE` lines and goes on. Its audit refuses a stand of fewer than three pieces.

### Rules for every later version

1. Never rename a theme key or an element key once delivered. A renamed key gets new FormIDs, and saves lose the element.
2. Never change a theme's `number`.
3. A version that moves pieces from one marker to another raises `BSC_DecorThemes.Release`. Examples: a zone redrawn, a group carried
   differently, a fixture split. Every save then cycles every marker once, on its first load, and children whose state was stored catch up.
4. Anything that may grow goes into a FormList: elements, carries, replaces, needs, markers. Never into an array property.
5. A new script variable never relies on its initial value in an existing instance.
6. The FormIDs of what is gone, the walls in the textures of a theme and the 873 themed copies of the pedestals, are never given to anything new: a save
   would hide it. `layouts/retired.json` lists them. In the main plugin, `FormKeyStore` counts on from the highest number of its files, which keep the
   keys that nothing writes any more: never take a line out of them, nor write another record under such a key. In a patch, `tools/build.ps1` sets
   the next FormID past them. The audit (`RetiredChecks`) refuses any record that has one.
7. A room built again goes into `ShellWriter.Rebuilt`, with a new `Release`.
8. *Refresh the decorations*, on the page Settings of the configuration menu, repairs any save whose pieces disagree with their markers.
