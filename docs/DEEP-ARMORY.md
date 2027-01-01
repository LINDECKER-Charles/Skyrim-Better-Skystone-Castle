# Deep Armory

![The Deep Armory: glass until the piece is found](images/deep-armory.jpg)

The museum of the castle: a shaft of four storeys that goes down under the armory, where every [unique item](UNIQUE-ITEMS.md) of Skyrim and its three expansions has a place of its own.
A door with its own blazon, beside the one of the crafting wing, leads out onto a balcony: from there one sees the bones of a dragon at the bottom, and a corner of each storey.

It is a [section](CASTLE-WORKS.md#sections) to build: 20,000 gold, at the boards across its door.

Not tested in game yet. The room of 0.3 had two storeys, and sorted the items by the people that they come from.

## The room

| Storey | Height | What is there |
|---|---|---|
| The door | 0 | Skyrim of today: the Civil War, the Companions, the cities, the hunters. The six chests of the collection, by the door |
| First below | -360 | The guilds: the College of Winterhold, the Thieves Guild with the Nightingales, the Dark Brotherhood. The **armorer's room**, under the door: what the player keeps for daily use |
| Second below | -720 | Those who came before: the ancient Nords, the Dwemer, vampires and Dawnguard |
| Bottom | -1080 | Dragons, Blades, dragon priests |
| Beyond the great arch | -1202 | The Princes of Oblivion: a nave with Meridia at its end, and six chapels |

Why it is so, and which item goes where: [the plan](ARMORY-PLAN.md) and [the sections](ARMORY-SECTIONS.md).

Each of the twelve sections has a register, on a small lectern: it places, takes back and counts the pieces of that section. The **Register of the Whole Armory**, on the larger lectern by the
door, serves them all at once, and tells how far each one is.

- **Storage**: 22 shelves and chests that keep what is put in them; the chests are sorted by kind and show it. Whatever looks like a container opens.
- **Replica Workbench**: in the armorer's room, copies of the items that a quest takes back, or that have a use elsewhere too. See [Replicas](REPLICAS.md).
- **Racks**: 14 places for a weapon, the ones of the game for a player's house.
- **Mannequins**: 4, for the player's own suits. The unique suits stand on plinths and are no mannequins.
- **The two old halls stay** as they are: nothing in them moves.

## Coming from an earlier room

**No item changes container.** Each chest, shelf, rack and mannequin keeps its record, in the same cell: what is in it stays in it, whether or not any script runs. What stands elsewhere now follows
a marker, by `BSC_Fixture`, or by its own script for the six chests of the collection. The chest *From the Former Armory*, which 0.2 filled, was at the head of the stair: it stands against the pillar on its left.

| Coming from | What happens |
|---|---|
| 0.3 | The chests that stood along the great stair join the armorer's room, and the six chests of the collection the wall of the door. The registers of the six parts are put away out of sight. On the first visit, `BSC_DeepArmoryShaftMove` lays what lay about on the floors by the rail, to the right of the register, and brings whoever was left there to the door. What hangs on the racks stays there |
| 0.1 | As since 0.2: 27 containers and 154 racks, plaques, cases and mannequins of that room are written again out of sight, and `BSC_DeepArmoryMove` moves what they hold into one chest by the door. The other move waits for it |

The audit rules `move into the new Deep Armory`, `move around the shaft` and `things of the player since the published versions` refuse a holder that is forgotten.

Architecture and decoration have new records throughout: a reference that once followed a marker keeps its hidden state in the save, and would stay invisible.

## Nobody falls

Every edge of the shaft and of the slabs over it has a balustrade of the castle, and an invisible wall over it: at the door, the floor is 1,080 units below. Both sides of a flight have a raking
balustrade, and four invisible walls that climb with it. Under the whole void lies the last storey, never the void of the world.

## How it is made

| What | Where |
|---|---|
| Shell, stairs, rails, armorer's room, containers, racks, mannequins | `tools/works/layouts/deeparmory.json`, from the origin of the room (8192, 8192, 0) |
| Lectern and book of the register of the whole room | `register` in that file, `MasterRegister` |
| Dressing, bays and registers of the sections | `tools/works/layouts/deeparmory/`: `today.json`, `guilds.json`, `before.json`, `dragons.json`, `princes.json`, one file per storey. **They alone say where a bay is** |
| Storeys, sections, voids and flights, for the checks | `tools/works/layouts/armoryplan.json`, `ArmoryPlan` |
| The chests of the collection | `coffers` in `deeparmory.json`; each people has its model, `assets/containers/Coffer<People>.json`: a chest of the game under the arms and helmets of its own |
| Registers of the sections | `SectionRegisterWriter`, `BSC_SectionRegister`, `Lectern` for how the book lies |
| Records | `DeepArmoryWriter`, `ArmoryMoveWriter`, `ShaftMoveWriter`, and `DisplayWriter` for the mannequins, of [`tools/works`](../tools/works/README.md) |
| Architecture and furniture | Pieces of the game and of Skystone Castle, by their record. Ours, in `assets/meshes/BSC/Deep`: the shelves, which show what they hold, the vault of the kit without its floor, over the shaft, the wall of the snow elves cut under its floor, for it would hang from the ceiling of the dragons, and the flights, balustrades and slabs below; the wall behind a gate that weapons hang on (`GrilleWall`), the back that holds the keys over the tool chest (`KeyBack`), the board behind the hung weapons, closed at its ends, for that of the game is hollow and shows it from the side; and the stained glass of the Brotherhood with its stone carried on to the floor and the ceiling |
| Flights, balustrades, posts, slabs | See [Stairs and balustrades](#stairs-and-balustrades) |
| Replica Workbench | `tools/works/layouts/replicas.json`, `ReplicaWriter` |
| Door in the armory | Room `ArmoryWorkshop` of `tools/works/layouts/rooms.json` |

### Stairs and balustrades

The kit has no stair of this height, no raking balustrade and no slab of these sizes, so recipes of `assets/meshes/BSC/Deep` cut them out of its pieces, stretched by little enough that the stone keeps
its grain. The rule for all: pieces meet edge to edge, none is sunk into another, and no two faces share a plane.

| Model | What it is |
|---|---|
| `Flight` | A whole flight, foot at the origin, climbing towards +Y: 19 treads over 375 units, 20 risers of 18, a string on each side and a slab of the kit, sloped, that closes it below. The last riser is the edge of the slab it leads to |
| `FlightRail` | The balustrade of one side of a flight: six bays, sloped, with two upright posts. It goes at the same height as its flight, 132 units to the side |
| `Newel` | The taller post at the foot and at the head of a flight, 12 units beyond it, which the level balustrades meet too |
| `Rail66` to `Rail447` | Level bays between two posts, from the middle of the one to the middle of the other, as long as their name says. The post `CasPlatRailPost01` is a piece of its own, one per junction |
| `BalconySlab`, `BridgeSlab`, `BalconyEndW`, `BalconyEndE`, `BridgeEnd`, `LandingSlab` | Cut out of the large slab of the kit, `casplatfree01`: the small one draws its stones half as large as the floors beside it. In a row, they are cut square where the next one goes on, and only the ends keep their rim. The drawing repeats every 204.8 units: a tile takes one repeat, and its two halves leave one out between them, so it goes on over every joint |

A new length of balustrade is a new recipe: whole bays, between 0.95 and 1.1 times their length, but for the shortest ones. The flight collides as one slope, from the floor to the edge of the slab, in the stairs
stone of the game: its steps are only drawn, for the player stopped at each one. A balustrade collides as one low wall. A slab must collide 200 wide both ways at least, or `tools/navmesh` takes it for a thing that stands in the way: those of the balcony go on under the floor behind them.

A **bay** is a free volume for the slots: `kind` (`wall`, `case`, `shelf`, `niche`, `pedestal`, `stand`), `section`, `size` along its own axes, `from` (its lowest
height), what it `holds`, and `spots` when the places are fixed. On a stand with a sloping top, `lean` gives the slope and the piece leans with it; `scale` makes the piece smaller than elsewhere. Its back lies on +Y before it is turned: a slot faces -Y. The dressing never enters that volume.

`moved`, on a bay or on a container, counts how many times it changed place since a version was published: what stands there gets a marker and `BSC_Fixture`, for a save keeps the place of a
persistent reference, and of the glass cast of a piece, which its script holds still. The cast is linked to the marker of its piece and goes there by itself (`BSC_CollectionSpot`). A save keeps a marker, too, where it first met it: **raise the number each time a version moves it again**, so that it follows a marker that no save knows.

`BSC_SectionDeepArmoryRef` is `0F0005`. A save keeps the list of sections of `BSC_Works` as it was, so this one is in the list
`BSC_LaterPurchases`, `0F000B`, which scripts look up by FormID: never renumber either.

The audit rule `displays` holds every rack and mannequin to what their scripts expect. In this room it also refuses a container that follows a marker or is not
persistent. A unit test keeps a lamp within reach of everything the player uses, and a railing along every edge.

## Limits

- Lights: the game draws a limited number of lights on one piece of wall, and this room has 78 lamps. **7 at most reach any piece wider than 200 units**, measured from each lamp to the triangles of the models; `tools/scenery.ps1` refuses an eighth. Six
  pieces are at that limit: the walls `upper:e:0`, `upper:w:3`, `lower:w:1` and `lower:w:3`, the slab `gallery2:w:3`, and the arch of the Princes `arch:hall`. No lamp may be added around them, nor reach further.
  `light:stairs:second` and `light:stairs:third` light the two lower flights. The first stops just short of `upper:w:3`: 30 units more would make it the eighth lamp there.
  To brighten a dark corner, raise `fade`, the strength of a lamp, before its radius.
- Triangles: 1,300,042 with every item on display. `tools/scenery.ps1` refuses a room above 1,450,000. The game hides nothing that stands behind a wall here, so a view costs what it points
  at: 756,000 triangles from the entrance, 182,000 over the rail straight down the shaft, and 1,266,000 in 3,794 shapes at worst, from the far end of the nave towards the dragon. The room of
  0.3 cost 705,000 in 1,506 shapes at worst, the Great Library 954,000 in 2,016. No frame rate was measured in the game.
- The racks, mannequins and shelves belong to the player from the first visit. Whatever is left in them goes with the mod if it is removed.
