# The rooms of the Collection Hall, and which ones show

Thirteen rooms may close: the 8 of 0.3.0 and the 5 of [the west wing](hall-wing.md). A room marked `new` in the plan is one to come: it keeps its number, and nothing asks for it until it is built.
*Not verified* marks what only the game can tell.

- The plan is data: `tools/works/layouts/hallrooms.json`, read by `HallPlan`, checked by `HallPlanChecks`, tested by `HallPlanTests`.
- What it takes in the plugin: `HallRoomsWriter`. The script: `BSC_HallRooms`. The rules: `HallRoomsChecks`, `VisitChecks`, and `VisitCheck` in `tools/navmesh`.
- To see it as someone with one patch does: `tools/scenery.ps1 -Cell BSC_CollectionHall -Patches LovecraftBooks`, or `-Patches None`.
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
| `stolenGoods` | StolenGoods | `connecting` | octagon, 1120 across | 680 | 30 along the walls, 3 in the middle |
| `skullTower` | DemonSkulls | `connecting` | octagon, 1400 across, four floors | 1360 | 100 |

**The rule.** A room shows when its patch is installed, or when a room behind it shows that has no second way open. A doorway is open when both of its rooms show, and a wall otherwise.

**The court has four doorways only**, `rotunda:arch0`, `2`, `4` and `6`. The four rooms in the corners do not open on it: the ducks are behind the dolls, the eggs behind the globes, Lovecraft and the
jars between those and the banquet. World of Ducky alone therefore shows the room of the dolls, with its ordinary dressing, on the way to the ducks.

**The second way.** Lovecraft hangs on the room of the dolls, and names the banquet as its second way (`secondWay`): with Unique Treasures it is reached from there, and the dolls do not show for its sake.
Without them, the banquet stays closed and the way goes through the dolls. A room that is the second way of another may not hang on one that has a second way itself: each would count on the other.
For each of the 1,024 sets of patches, a test walks from both doors to every room that shows, by rooms that show.

**Where the new rooms go.** The exhibition and the passage have no free wall. The doorway takes the middle bay of the west wall of the exhibition, across from the door of the armory. North of the
connecting room are the ducks, whose outer wall is at y -1920: its own is at -1920.5, and it cannot be wider on that side. The tower ends 5,360 from the entrance marker with its height counted: under the 8,000 that
`BSC_GalleryEntrance` and `BSC_Hall.BringPlayerBack` look at.

**The kit.** Every panel and arch keeps a scale that the gallery already has: panels 0.77 to 1.105, arches 0.65 to 0.922. The octagons of 1120 are those of the ducks and eggs, the tower has the
walls of the treasury, two courses high. The floors and the flights of the tower are models of our own, as in the [Great Library](../GREAT-LIBRARY.md) (`assets/meshes/BSC/Library`): the kit has no
floor that can be seen from below. Railings: `CasPlatRail64`, `128` and `256`. Tiles of the floor (512 each) exist down to x -3314: the west of the Stolen Goods, of the fish and the whole tower need their own.

**Room for the pieces.** The supports are the pedestals of the other rooms (`BSC_Pedestal02Bare` at 0.9: 210 long, 50 deep), two on a side with tops at 80, and a row of one on a side in front, with tops at 40.
Pieces stand between 40 and 170, below eyes at 120 or level with them. This estimate set the size of the rooms. What was built is in [the west wing](hall-wing.md): the pedestal is really 145 by 87, and the Stolen Goods stand on crates and barrels.

| Room | Supports | Pieces on each, and places | Largest piece, enlarged | Length and depth for each | Left to walk |
|---|---|---|---|---|---|
| `gremlinsJars` | 14, and 7 in front | 2, and 3 in front, so 49 for 49 | 41 x 30, x 1.5 = 61 x 45 | 105 x 50, 70 x 50 in front | 400 from the shelves to the middle |
| `gremlinsFish` | 14, and a stand 200 across for the map | 2, so 28 for 28 | 32 x 31, x 1.5 = 48 x 47 | 105 x 50 | 390 |
| `stolenGoods` | 14, and 4 in front, and a plinth 400 across | 2, so 36 for 30 | 75 x 41, x 1.1 = 83 x 45 | 105 x 50 | 200 |
| `skullTower` | 25 on four floors, of 62 that the walls take | 4, so 100 for 100 | 17 x 12, x 1.5 = 25 x 18 | 52 x 50 | 170 on the rings, 170 on the stairs |

The plinth of the Stolen Goods takes the horse, the deer and Nocturnal's Raven, too deep for a pedestal. The Fairy Map is 89 across. *Katariah in a Bottle* is 42 by 80 on what shows, though its mesh says 7,964 across. The doubt about BadGremlins was right: one such room has 49 places at this spacing, for 78 pieces.

Two people side by side ask for 150 (`HallPlanChecks.TwoAbreast`). Each flight of the tower crosses the well: from the north to the south, from the west to the east, then from the north to the south
again, 340 up for 920 along, 20 degrees. Whoever arrives walks a quarter of the ring to the next one. The ladders are scenery.

## What shows and hides

| What | How many in 0.3.0 | Its enable parent |
|---|---|---|
| Walls, ceilings, columns, dressing of a room that closes, without a parent so far | 758 | The marker of the **room** |
| Pieces of a room that closes, which already have one (lights, themes, levels of detail) | 183 | A marker for that layer **and** that room: 45 of them |
| Arches of a doorway, the panel above them, vault ribs, the lid and the sides of a passage with several arches | 30 in 10 doorways, 15 with the wing; 16 more since 0.4.0 | The marker of the **doorway** |
| Panel that closes a doorway, and what hangs on it | one for each side that one can see, 52 pieces with the boxes | The marker of the doorway, opposite |
| Box of layer `L_NAVCUT` in the passage | 1 for each doorway | The marker of the doorway, opposite |
| Everything in a collection patch | | None of this: see below |

1. **One reference has one parent.** That is why a chandelier of a theme in a room that closes cannot simply follow the room. It gets its own marker, for the pair of its layer and its room, and
   `BSC_DecorThemes` works that one out last, after `MarkDetail`: on when the layer is wanted **and** the room shows. What the layer has elsewhere, in the rooms that never close and in the rest of the castle, stays under the marker of today.
   Two lists for each room that go side by side, like those of `BSC_Detail`, name the layers and the markers of the pairs: `BSC_HallLayers_<room>` and `BSC_HallPairs_<room>`.
   For the tools, a piece behind a pair still belongs to its layer: `HallRooms.StandsFor`.
2. **Lights are why this cannot be skipped.** A wall hides furniture, not the light that shines behind it. Every light of a room that closes goes off with it.
3. **The pairs change the parent of 183 references that a save may know as disabled.** Rule 3 of the [works](../../tools/works/README.md) applies: `Release` goes from 5 to 6, and every marker is
   cycled once. The 45 new ones join the list `Markers` that this pass goes through. References without a parent before have no such state. Not verified for this hall.
4. **A patch has nothing to hide.** Every piece, pedestal, register and chest of a patch stands in the rooms of that patch, or in the court and the passage for Unique Treasures (checked on all 1,275
   references of the six patches). A room that does not show has no patch installed, or the pieces of its patch are not in the game. The patches keep `BSC_Shell_CollectionHall`. The three new ones follow it too.
5. **On is open.** Every marker starts enabled, the arches with it and the closing panels against it. A script that never runs leaves the whole hall open, without a wall in a passage.
6. **Both faces.** `HallPlan.Faces` says which sides need a panel, `HallPlan.Closing` gives its place, turn and scale: it is the panel that this side would have had, to the unit.
   What hangs there is copied from a wall of the same room (`walls` in `hallrooms.json`: the panel it looks like, and its pieces): cloth, ivy, boards, a picture; in the connecting room, a sideboard under two candles or a bench under a window. No lamp is copied: its light would shine without one.
   For the doorway of the exhibition it **is** the panel that stands there, `exhibition:wall10` (`0234D2`): the same record gains a parent, and so does what hangs on it. Nothing is replaced. A doorway between neighbours that are not parent and child closes on both sides at once. Its arch goes: no niche is left.
7. **The floor is one grid of tiles, not one floor for each room.** Tiles go under the walls: `floor:1:-2` has its middle in the connecting room and its edge in the exhibition. `HallPlan.RoomOfTile` says which room a tile goes
   with: none when it reaches into a room that never closes, otherwise the room nearest to the doors among those it reaches into. A tile that only reaches under a wall counts as reaching into the room: the foot of a wall is a little behind its face, and the floor shows there. No ceiling reaches into two rooms.
   The tiles that lie under no room keep showing, as they do today: nobody sees them.
8. **The columns of a corner belong to the room that they stand in.** Two rooms that share one keep it with the parent.

Persistent and temporary references follow an enable parent alike; the castle's own layers have both, and `ThemeStates` reads both. `EnableNoWait` and `DisableNoWait` are only ever called on the
markers, which are persistent. A reference that has a parent cannot be disabled by itself: the comments of
`MannequinActivatorSCRIPT.ResetPosition`, one of the game's own scripts, say so and work around it.

### The wall of honour

The bay of the new doorway held the suit of honour: the mannequin `02394A`, its marker `023948`, its click box `023949` and its base `023947`. The player may have dressed it.

- The suit moves for good to the middle of the exhibition, (0, -2245), in the place of the dragon skull on its pedestal (`023677`, `023678`, temporary), which goes to the bay and shows while the bay is a wall.
  From the plinth to the arcades there are 219 on each side.
- The four references keep their FormIDs. The mannequin and its click box are persistent: a save keeps them where they were. Each gets a new marker heading at the new place through `PluginBuilder.Fix`: see [the west wing](hall-wing.md#the-suit-of-honour).
  `MannequinActivatorSCRIPT` also reads the linked reference, but only moves the mannequin when it cannot disable it: the marker linked for `BSC_FixtureBody` is the one linked for the mannequin.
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
- **When**: a tenth of a second after its first `OnInit`, and after each load, when `BSC_WorksLoader` says so. Also when the hall is attached or detached.
  `BSC_DecorThemes` never waits for it: it asks which rooms show when it works a pair out, and a room that opens or closes has it work them out again.
- **What**: `Game.IsPluginInstalled` for the nine patches (as `BSC_Tally.FindInstalled`), one pass from the last room to the first, then the markers that are not as they should be.
- **Cost**: 83 frames for the 13 rooms and 15 doorways, 1.4 seconds at 60 frames a second, measured with `ScriptTime`; 237 with the pass of `BSC_DecorThemes` that a change asks for.
  It runs after the load, away from any menu. Most of it is one frame for each question: 28 markers read twice, from a list then `IsDisabled`, and nine plugins.
- **Without SKSE** nothing closes: `Game.IsPluginInstalled` is not there to ask.
- **Opens at once, closes behind the player.** With the player in the hall, a load only opens. What has to close waits for `OnCellDetach`, as the doors of `BSC_HallMove` do. No wall ever appears before his eyes or around him.
- A patch may come and go: each load starts again from what is installed. Nothing is remembered but what is still to be closed or swept.

### Nobody, and nothing of the player's, stays behind a wall

A room that closes counts one more in `Closed`, and a sweep that went to its end copies that number into `Swept`: while they differ, there is something to look for. The next time that the hall is attached, before anyone could look for anything:

1. **People**: whoever stands in a room or a passage that does not show goes to the entrance, `0F0082`. `BSC_LastVisit.SendPeople` already asks `IsInside` before it moves anyone. A follower told to wait is one of them.
2. **Things**: what the player laid there goes to the chest by the door, with `BSC_LastVisit.Gather`, `WasBrought` and `Lay`: `BSC_HallRooms` extends that script. `LearnOrigins` knows the patches, or their pieces would pass for his. It needs SKSE64,
   as the whole mod does.
3. **How a place is told**: `IsInside` with the five numbers of `Outline.Where` for each room (the middle, half of each side, and the most that both distances add up to, which cuts the corners of an octagon), and one box for each doorway that is a
   wall, from its place, turn, width and depth: a thing can lie in a passage, and the one between the dolls and Lovecraft is 512 deep. Plain boxes are not enough: the one of the tower reaches into two rooms.

A sweep that the player interrupts starts again at the next visit. Not verified: that `GetNumRefs` lists what lies in a closed room as soon as `OnCellAttach`; the last visit waits for it already.

**What is inside a container is not swept.** The sweep collects what lies about and whoever stands there. It opens no chest and empties no stand: before a patch goes, the player has to empty the chest of its collection.
So nothing else that he can fill may stand in a room or a passage that closes, neither a container, nor a mannequin, nor a rack: only the chest of a collection, in a room of its own patch (`HallRoomsChecks`, whatever the plugin that places it).
The script may die at any of its calls: a test cuts it at each one and counts everything again.

**Chests.** The main plugin has no container in a room that can close. The chest of a collection belongs to its patch. When the patch goes, the game takes the chest and what it holds out of the save before any script runs:
nothing can be saved then, today as in 0.4.0, and [the page of the patches](collections.md) says to take everything back first. The same goes for the pieces of a mod that is gone.

### People

- **Navigation mesh**: written with every doorway open. `tools/navmesh` reads the collision of every state together, with every room open, so it has to leave out the closing panels, or they would cut every passage. Instead `HallRoomsChecks` asks, for each doorway,
  for a box with the same parent and flag as its panels. The box is as wide as the opening plus 60, as deep as the passage plus 40, and 200 high. A follower then never walks into a wall. Not verified in game for a passage this deep.
- **Guests.** The stops of 0.3.0 formed two rings through all the rooms, and a ring cannot skip a stop: no vanilla or SKSE function changes a linked reference (only po3's `SetLinkedRef`, which is optional here).
  So the rings are cut by room. The stops keep their FormIDs, and each links to the next stop **of its room**: one ring for each room that closes, and two through what never does. A ring needs two stops, so Lovecraft and the jars each got a second one (`lovecraft:storm`, `jars:shelf`).
  Not verified: that a save which holds these persistent markers follows their new link. If it does not, the stops of a ring need new FormIDs.
- A visit of three hours becomes three packages of one hour, each for one room, chosen by turns from the guest's room and the hour: nobody sees a room twice in a visit, and two guests never look at the same one. Its condition is the global of the room, beside those of today
  (`PackageCondition.GlobalIs`). Below them, a package over the three hours walks the exhibition, the passage and the court: a guest whose room does not show falls through to it. Then the rest in the court, unchanged.
- The globals start at 1: a hall whose script never ran is open, and its guests go everywhere.
- `GalleryVisits` takes its rooms from `hallrooms.json`. `VisitChecks` asks that a visit to a room waits for the global of that room and of no other, and that the same guest has somewhere else to go at the same hour. `VisitCheck` walks to each stop
  from the bed with the fewest rooms open that lead there, by each way, and a box in every other doorway.

## Weight

From the table of [the works](../CASTLE-WORKS.md), level 0, heaviest theme, every patch. The new pieces are measured on their meshes (vertices, counted as 1.6 triangles each, as the human skull has); the rooms are estimates, from what the main
plugin has in the rooms of today.

| | References | Shapes | Thousands of triangles |
|---|---|---|---|
| The hall today | 2,165 | 7,058 | 3,763 |
| BadGremlins, 78 pieces | 78 | 1,088 | 960 |
| Stolen Goods, 33 pieces | 33 | 179 | 205 |
| Demon Skulls, 100 pieces | 100 | 200 | 112 |
| 78 pedestals and five rooms (estimate) | 800 | 1,700 | 380 |
| **The hall with everything** | **3,180** | **10,200** | **5,400** |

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
All the new rooms are behind a single doorway: one room marker around them and one portal in that doorway take them out of every view that does not look through it. `HallWingWriter` writes them, and [the west wing](hall-wing.md) says what
only the game can prove. If the trial fails, the same doorway takes a loading door and the new rooms a cell of their own, and nothing else of the plan changes.
