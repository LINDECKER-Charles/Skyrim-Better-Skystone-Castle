# Deep Armory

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
- **Replica Workbench**: in the armorer's room, copies of the items that a quest takes back. See [Replicas](REPLICAS.md).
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

Every edge of the shaft has a balustrade of the castle, and an invisible wall over it: at the door, the floor is 1,080 units below. The flights have the rails of the kit. Under the whole
void lies the last storey, never the void of the world.

## How it is made

| What | Where |
|---|---|
| Shell, stairs, rails, armorer's room, containers, racks, mannequins | `tools/works/layouts/deeparmory.json`, from the origin of the room (8192, 8192, 0) |
| Lectern and book of the register of the whole room | `register` in that file, `MasterRegister` |
| Dressing, bays and registers of the sections | `tools/works/layouts/deeparmory/`: `today.json`, `guilds.json`, `before.json`, `dragons.json`, `princes.json`, one file per storey. **They alone say where a bay is** |
| Storeys, sections, voids and flights, for the checks | `tools/works/layouts/armoryplan.json`, `ArmoryPlan` |
| The chests of the collection | `coffers` in `deeparmory.json` |
| Registers of the sections | `SectionRegisterWriter`, `BSC_SectionRegister`, `Lectern` for how the book lies |
| Records | `DeepArmoryWriter`, `ArmoryMoveWriter`, `ShaftMoveWriter`, and `DisplayWriter` for the mannequins, of [`tools/works`](../tools/works/README.md) |
| Architecture and furniture | Pieces of the game and of Skystone Castle, by their record. Ours, in `assets/meshes/BSC/Deep`: the shelves, which show what they hold, the vault of the kit without its floor, over the shaft, and the wall of the snow elves cut under its floor, for it would hang from the ceiling of the dragons; the board behind the hung weapons, closed at its ends, for that of the game is hollow and shows it from the side; and the stained glass of the Brotherhood with its stone carried on to the floor and the ceiling |
| Replica Workbench | `tools/works/layouts/replicas.json`, `ReplicaWriter` |
| Door in the armory | Room `ArmoryWorkshop` of `tools/works/layouts/rooms.json` |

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
- Triangles: 1,314,599 with every item on display. `tools/scenery.ps1` refuses a room above 1,450,000. The game hides nothing that stands behind a wall here, so a view costs what it points
  at: 756,000 triangles from the entrance, 182,000 over the rail straight down the shaft, and 1,266,000 in 3,794 shapes at worst, from the far end of the nave towards the dragon. The room of
  0.3 cost 705,000 in 1,506 shapes at worst, the Great Library 954,000 in 2,016. No frame rate was measured in the game.
- The racks, mannequins and shelves belong to the player from the first visit. Whatever is left in them goes with the mod if it is removed.
