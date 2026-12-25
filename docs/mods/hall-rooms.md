# The rooms of the Collection Hall, and which ones show

Design for 0.4.0, before the building. The plan and its rule exist and are tested; the runtime below is not written yet.
*Not verified* marks what only the game can tell.

- The plan is data: `tools/works/layouts/hallrooms.json`, read by `HallPlan`, checked by `HallPlanChecks`, tested by `HallPlanTests`.
- To draw it: `dotnet run --project tools/works -- plan work/plan` (four SVG pictures, labels in French).

## The plan

| Room | Patch | Reached through | Inside | Height | Pieces |
|---|---|---|---|---|---|
| Exhibition, passage, court | none: they never close (the passage and the court show pieces of Unique Treasures) | the two doors | as built | as built | as built |
| `banquet`, `treasury` | UniqueTreasures | court, banquet | as built | as built | as built |
| `west` (dolls) | HearthfireDolls | court | as built | as built | as built |
| `east` (globes), `northeast` (jars) | MoreColorfulCollectibles | court, `east` | as built | as built | as built |
| `northwest` (Lovecraft) | LovecraftBooks | `west` | as built | as built | as built |
| `southwest` (ducks) | WorldOfDucky | `west` | as built | as built | as built |
| `southeast` (eggs) | GoldenEggs | `east` | as built | as built | as built |
| `connecting` | none | exhibition, west wall | 2386 x 420 | 620 | 0 |
| `gremlinsJars` | BadGremlins | `connecting` | octagon, 1120 across | 680 | 27 jars, 22 fairies |
| `gremlinsFish` | BadGremlins | `connecting` | octagon, 1120 across | 680 | 16 fish, 12 trophies, the map in the middle |
| `stolenGoods` | StolenGoods | `connecting` | octagon, 1120 across | 680 | 31 along the walls, the deer and the horse in the middle |
| `skullTower` | DemonSkulls | `connecting` | octagon, 1400 across, four floors | 1360 | 100 |

**The rule.** A room shows when its patch is installed or when a room behind it shows. A doorway is open when both of its rooms show, and a wall otherwise.

**The court has four doorways only**, `rotunda:arch0`, `2`, `4` and `6`. The four rooms in the corners do not open on it: the ducks are behind the dolls, the eggs behind the globes, Lovecraft and the
jars between those and the banquet. World of Ducky alone therefore shows the room of the dolls, empty, on the way to the ducks. Lovecraft hangs on the room of the dolls rather than on the
banquet, which is larger and belongs to Unique Treasures; when the banquet shows too, the doorway between them opens.

**Where the new rooms go.** The exhibition and the passage have no free wall. The doorway takes the middle bay of the west wall of the exhibition, across from the door of the armory. North of the
connecting room are the ducks, whose outer wall is at y -1920: its own is at -1920.5, and it cannot be wider on that side. The tower ends 5,360 from the entrance marker with its height counted: under the 8,000 that
`BSC_GalleryEntrance` and `BSC_Hall.BringPlayerBack` look at.

**The kit.** Every panel and arch keeps a scale that the gallery already has: panels 0.77 to 1.105, arches 0.65 to 0.922. The octagons of 1120 are those of the ducks and eggs, the tower has the
walls of the treasury, two courses high. The floors and the flights of the tower are models of our own, as in the [Great Library](../GREAT-LIBRARY.md) (`assets/meshes/BSC/Library`): the kit has no
floor that can be seen from below. Railings: `CasPlatRail64`, `128` and `256`. Tiles of the floor (512 each) exist down to x -3314: the west of the Stolen Goods, of the fish and the whole tower need their own.

**Room for the pieces.** The supports are the pedestals of the other rooms (`BSC_Pedestal02Bare` at 0.9: 210 long), two on a side, tops at 80: pieces stand between 80 and 170, where eyes at 120 meet them.

| Room | Supports | Pieces on each | Widest piece, enlarged | Left to walk |
|---|---|---|---|---|
| `gremlinsJars` | 14 | 4 | 30 x 1.7 = 52 of 52 | 490 from the shelves to the middle |
| `gremlinsFish` | 10, and a stand 200 across | 3 | 32 x 1.8 = 57 of 70 | 390 |
| `stolenGoods` | 12, and a plinth 400 across | 3 | 63 x 1.1 = 70 of 70 | 290 |
| `skullTower` | 25 on four floors | 4 | 17 x 1.5 = 25 of 52 | 170 on the rings, 170 on the stairs |

Two people side by side ask for 150 (`HallPlanChecks.TwoAbreast`). Each flight of the tower crosses the well: from the north to the south, from the west to the east, then from the north to the south
again, 340 up for 920 along, 20 degrees. Whoever arrives walks a quarter of the ring to the next one. The ladders are scenery.

## What shows and hides

| What | How many today | Its enable parent |
|---|---|---|
| Walls, floors, columns, dressing of a room that closes, without a parent so far | 814 | The marker of the **room** |
| Pieces of a room that closes, which already have one (lights, themes, levels of detail) | 177, under 12 markers | A marker for that layer **and** that room: 44 of them |
| Arches of a doorway, the panel above them, vault ribs, carpet that goes through | 15 doorways | The marker of the **doorway** |
| Panel that closes a doorway, and what hangs on it | one for each side that one can see | The marker of the doorway, opposite |
| Box of layer `L_NAVCUT` in the passage | 1 for each doorway | The marker of the doorway, opposite |
| Everything in a collection patch | | None of this: see below |

1. **One reference has one parent.** That is why a chandelier of a theme in a room that closes cannot simply follow the room. It gets its own marker, for the pair of its layer and its room, and
   `BSC_DecorThemes` works that one out last, after `MarkDetail`: on when the layer is wanted **and** the room shows. What the layer has elsewhere, in the rooms that never close and in the rest of the castle, stays under the marker of today.
   Two lists that go side by side, like those of `BSC_Detail`, name the layers and the markers of the pairs.
2. **Lights are why this cannot be skipped.** A wall hides furniture, not the light that shines behind it. Every light of a room that closes goes off with it.
3. **The pairs change the parent of 177 references that a save may know as disabled.** Rule 3 of the [works](../../tools/works/README.md) applies: `Release` goes from 5 to 6, and every marker is
   cycled once. References without a parent before have no such state. Not verified for this hall.
4. **A patch has nothing to hide.** Every piece, pedestal, register and chest of a patch stands in the rooms of that patch, or in the court and the passage for Unique Treasures (checked on all 1,275
   references of the six patches). A room that does not show has no patch installed, or the pieces of its patch are not in the game. The patches keep `BSC_Shell_CollectionHall`. The three new ones follow it too.
5. **On is open.** Every marker starts enabled, the arches with it and the closing panels against it. A script that never runs leaves the whole hall open, without a wall in a passage.
6. **Both faces.** `HallPlan.Faces` says which sides need a panel, `HallPlan.Closing` gives its place, turn and scale: it is the panel that this side would have had, to the unit
   (`exhibition:wall10` is a test). A doorway between neighbours that are not parent and child closes on both sides at once. Its arch goes: no niche is left.
7. **The columns of a corner belong to the room that they stand in.** Two rooms that share one keep it with the parent.

Persistent and temporary references follow an enable parent alike; the castle's own layers have both, and `ThemeStates` reads both. `EnableNoWait` and `DisableNoWait` are only ever called on the
markers, which are persistent. A reference that has a parent cannot be disabled by itself: the comments of
`MannequinActivatorSCRIPT.ResetPosition`, one of the game's own scripts, say so and work around it.

### The wall of honour

The bay of the new doorway holds the suit of honour: the mannequin `02394A`, its marker `023948`, its click box `023949` and its base `023947`. The player may have dressed it.

- The suit moves for good to the middle of the exhibition, (0, -2245), in the place of the dragon skull on its pedestal (`023677`, `023678`, temporary), which goes to the bay and shows while the bay is a wall.
  From the plinth to the arcades there are 219 on each side.
- The four references keep their FormIDs. The mannequin and its click box are persistent: a save keeps them where they were. Each gets a new marker heading at the new place through `PluginBuilder.Fix`.
  `MannequinActivatorSCRIPT` also reads the linked reference, but only moves the mannequin when it cannot disable it: the marker linked for `BSC_Fixture` must be the one linked for the mannequin.
  Not verified with a dressed mannequin in an older save.
- The banner, the braziers, the axes and the sconces of the bay follow the doorway, opposite. The stop `exhibition:suitWest` turns to the new place of the suit.

## The script

`BSC_HallRooms`, on a persistent reference of the hall, `0F039F`.

| FormID | What |
|---|---|
| `0F0380` to `0F038C` | Markers of the 13 rooms that close, in the order of `hallrooms.json` |
| `0F038D`, `0F038E`, `0F038F` | Lists of the rooms, of the doorways, and of one global for each room, for the packages of the guests |
| `0F0390` to `0F039E` | Markers of the 15 doorways that close, in the order of the file |
| `0F039F` | `BSC_HallRoomsRef` |

None of `0F0380` to `0F03AF` is taken in `formkeys.json`, in the text of the plugins or in the scripts. A fourteenth room or a sixteenth doorway does not fit: it takes a new block.

- **The tables live in functions of the script** (patches, patch and parent of each room, the two rooms of each doorway), never in array properties, which a save would keep. A test compares them with
  `hallrooms.json`, by running the script against `HallPlan` over every set of patches, as `Papyrus.cs` allows.
- **When**: `BSC_WorksLoader`, in the pass that follows a load by one second, before `BSC_DecorThemes` applies its markers, which need to know the rooms. Also when the hall is attached or detached.
- **What**: `Game.IsPluginInstalled` for the nine patches (as `BSC_Tally.FindInstalled`), one pass from the last room to the first, then the markers that are not as they should be.
- **Cost**: 94 frames at worst, 1.6 seconds at 60 frames a second, measured with `ScriptTime` on a draft of the script that found the same rooms and doorways as `HallPlan` for the 512 sets of the nine patches.
  It runs after the load, away from any menu. Most of it is one frame for each question: 28 markers read twice, from a list then `IsDisabled`, and nine plugins. The 44 pairs of `BSC_DecorThemes` come on top, in its own pass: not measured.
- **Opens at once, closes behind the player.** With the player in the hall, a load only opens. What has to close waits for `OnCellDetach`, as the doors of `BSC_HallMove` do. No wall ever appears before his eyes or around him.
- A patch may come and go: each load starts again from what is installed. Nothing is remembered but what is still to be closed or swept.

### Nobody, and nothing of the player's, stays behind a wall

A room that closed sets a flag. The next time that the hall is attached, before anyone could look for anything:

1. **People**: whoever stands in a room or a passage that does not show goes to the entrance, `0F0082`. `BSC_LastVisit.SendPeople` already asks `IsInside` before it moves anyone. A follower told to wait is one of them.
2. **Things**: what the player laid there goes to the chest by the door, with `BSC_LastVisit.Gather`, `WasBrought` and `Lay`. `LearnOrigins` must know the three new patches, or their pieces pass for his. It needs SKSE64,
   as the whole mod does.
3. **How a place is told**: `IsInside` with the outlines of `hallrooms.json`. The bounding boxes of the rooms are enough: where two of them meet there is only wall.

The flag goes once a sweep went to its end; one that the player interrupts starts again at the next visit. Not verified: that `GetNumRefs` lists what lies in a closed room as soon as `OnCellAttach`; the last visit waits for it already.

**Chests.** The main plugin has no container in a room that can close. The chest of a collection belongs to its patch. When the patch goes, the game takes the chest and what it holds out of the save before any script runs:
nothing can be saved then, today as in 0.4.0, and [the page of the patches](collections.md) says to take everything back first. The same goes for the pieces of a mod that is gone.

### People

- **Navigation mesh**: written with every doorway open. `tools/navmesh` reads the collision of every state together, so it must leave out the closing panels, or they would cut every passage. It must instead ask, for each doorway,
  for a box with the same parent and flag as its panels. The box is as wide as the opening plus 60, as deep as the passage plus 40, and 200 high. A follower then never walks into a wall. Not verified in game for a passage this deep.
- **Guests.** The stops of today form two rings through all the rooms, and a ring cannot skip a stop: no vanilla or SKSE function changes a linked reference (only po3's `SetLinkedRef`, which is optional here).
  So the rings are cut by room. The stops keep their FormIDs, and each links to the next stop **of its room**. A room with a single stop on a side gets a second one.
- A visit of three hours becomes three packages of one hour, each for one room, chosen by turns from the guest's room and the hour. Its condition is the global of the room, beside those of today
  (`PackageCondition.GlobalIs`). Below them, a package over the three hours walks the exhibition, the passage and the court: a guest whose room does not show falls through to it. Then the rest in the court, unchanged.
- The globals start at 1: a hall whose script never ran is open, and its guests go everywhere.
- `GalleryVisits.Circuit` takes its rooms from `hallrooms.json`. `VisitChecks` then asks that each stop is on the way of a guest when its room shows, and that with no patch at all a visit has somewhere to go. `VisitCheck` walks each ring with
  the boxes of its state.

## Weight

From the table of [the works](../CASTLE-WORKS.md), level 0, heaviest theme, every patch. The new pieces are measured on their meshes (vertices, counted as 1.6 triangles each, as the human skull has); the rooms are estimates, from what the main
plugin has in the rooms of today.

| | References | Shapes | Thousands of triangles |
|---|---|---|---|
| The hall today | 2,165 | 7,058 | 3,763 |
| BadGremlins, 78 pieces | 78 | 1,088 | 960 |
| Stolen Goods, 33 pieces | 33 | 179 | 205 |
| Demon Skulls, 100 pieces | 100 | 200 | 112 |
| 61 pedestals and five rooms (estimate) | 780 | 1,700 | 370 |
| **The hall with everything** | **3,150** | **10,200** | **5,400** |

A piece and its cast never show together, so each counts once. The textures of the new mods are not measured; the hall already needs 3.1 GB with every patch.

What counts for the player is what stands before the camera. Without anything that hides rooms, every reference in front of it is drawn, behind walls too. For a view of 80 degrees, in references of the plugins:

| From | Heaviest direction today | With the new rooms |
|---|---|---|
| The door of the stairs | 2,373 | 2,373 |
| The door of the armory | 2,044 | 2,044 |
| North of the court | 996 | 1,953 |
| The end of the treasury | 2,540 | 3,542 |
| The end of the tower | | 3,823 |

**No loading door, on one condition.** The heaviest view from both doors stays the one of today, a room that does not show costs nothing, and a player who has one mod gets a lighter hall than today. But with everything, the heaviest view gains 40 %.
All the new rooms are behind a single doorway: one room marker around them and one portal in that doorway take them out of every view that does not look through it. The roadmap already plans to try both in two rooms; the new wing is where to
start, before its dressing. Not verified: our generator has never written either. If the trial fails, the same doorway takes a loading door and the new rooms a cell of their own, and nothing else of the plan changes.
