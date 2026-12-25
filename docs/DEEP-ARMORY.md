# Deep Armory

The museum of the castle: a hall of two storeys under the armory, where every [unique item](UNIQUE-ITEMS.md) of Skyrim and its three expansions has a place of its own.
A door with its own blazon, beside the one of the crafting wing, leads out onto the gallery; the hall lies below, and the sanctum behind its great arch.

It is a [section](CASTLE-WORKS.md#sections) to build: 20,000 gold, at the boards across its door.

Not tested in game yet. The room it replaces was a shaft three storeys deep.

## The room

| Part | Height | What is there |
|---|---|---|
| Gallery | 0 | Around three sides of the hall, behind the balustrades of the castle. Eight places, each with its emblem, its light and its suits: Empire and Stormcloaks by the door, Companions, College of Winterhold, heroes without a banner, Thieves Guild with the Nightingales, Blades, Dark Brotherhood |
| Hall | -360 | At the foot of the great stair. Ancient Nords in the west, elves and Dwemer in the east, vampires and Dawnguard at the far end |
| Armorer's room | -360 | Under the gallery, on both sides of the stair: what the player keeps for daily use |
| Sanctum | -482 | Three steps down, through the great arch: the Daedric artifacts, the dragon priests, the Elder Scrolls and the black books |

The collection is cut in six parts, called strata in the code: `men`, `nord`, `elves`, `night`, `dragon`, `daedra`. Each one has its bays and a desk: a register
on a small lectern, and a chest. The **Register of the Whole Armory**, on the larger lectern before the stair, serves the six at once.

- **Storage**: 22 shelves and chests that keep what is put in them; the chests are sorted by kind and show it. Whatever looks like a container opens.
- **Replica Workbench**: in the armorer's room, copies of the items that a quest takes back. See [Replicas](REPLICAS.md).
- **Racks**: 14 places for a weapon, the ones of the game for a player's house.
- **Mannequins**: 4, for the player's own suits. The unique suits stand on plinths and are no mannequins.
- **The two old halls stay** as they are: nothing in them moves.

## Coming from the earlier room

Nothing that was left in the earlier room is lost, even if the player never emptied it. What stands at a new place kept its record, and so its content. The rest,
27 containers and 154 racks, plaques, cases and mannequins, is written again out of sight; on the first visit, `BSC_DeepArmoryMove` moves its content into one
chest by the stair. The audit rule `move of the Deep Armory` refuses a holder that is forgotten.

Architecture and decoration have new records throughout: a reference that once followed a marker keeps its hidden state in the save, and would stay invisible.

## Nobody falls

Every edge of the gallery and of the stair has a balustrade of the castle, solid and as high as in Castle Volkihar. There are no hidden walls any more: whoever jumps
over it lands on the floor of the hall, 360 units below, and walks back up. The stairs are the ones of the kit, with their own collision.

## How it is made

| What | Where |
|---|---|
| Shell, stairs, armorer's room, containers, racks, mannequins | `tools/works/layouts/deeparmory.json`, from the origin of the room (8192, 8192, 0) |
| Lectern and book of the register of the whole room | `register` in `tools/works/layouts/deeparmory.json`, `MasterRegister` |
| Dressing of each part, bays and desks | `tools/works/layouts/deeparmory/gallery.json`, `hall.json`, `sanctum.json` |
| Lecterns of the six parts | `desks` gives where each one stands, `Lectern` how the book lies on it. 0.2.0 had the books on the floor: `BSC_Fixture` lifts those of an older save |
| Records | `DeepArmoryWriter`, `ArmoryMoveWriter`, and `DisplayWriter` for the mannequins, of [`tools/works`](../tools/works/README.md) |
| Architecture and furniture | Pieces of the game and of Skystone Castle, by their record. The room keeps only the shelves of `assets/meshes/BSC/Deep`, which show what they hold |
| Replica Workbench | `tools/works/layouts/replicas.json`, `ReplicaWriter` |
| Door in the armory | Room `ArmoryWorkshop` of `tools/works/layouts/rooms.json` |

A **bay** is a free volume for the slots: `kind` (`wall`, `case`, `shelf`, `niche`, `pedestal`, `stand`), `stratum`, `size` along its own axes, `from` (its lowest
height), what it `holds`, and `spots` when the places are fixed. On a stand with a sloping top, `lean` gives the slope and the piece leans with it; `scale` makes the piece smaller than elsewhere. Its back lies on +Y before it is turned: a slot faces -Y. The dressing never enters that volume.

`moved`, on a bay or on a container, says that an earlier version had it elsewhere: what stands there gets a marker and `BSC_Fixture`, for a save keeps the place of a
persistent reference. Leave it on in every later version. A place that moves a second time needs a new marker too, for a save keeps that of the first one.

`BSC_SectionDeepArmoryRef` is `0F0005`. A save keeps the list of sections of `BSC_Works` as it was, so this one is in the list
`BSC_LaterPurchases`, `0F000B`, which scripts look up by FormID: never renumber either.

The audit rule `displays` holds every rack and mannequin to what their scripts expect. In this room it also refuses a container that follows a marker or is not
persistent. A unit test keeps a lamp within reach of everything the player uses, and a railing along every edge.

## Limits

- Lights: the game draws a limited number of lights on one piece of wall. No piece of this room meets more than 7 of its 26 lamps. To brighten a dark corner, raise
  `fade`, the strength of a lamp, before its radius.
- Triangles: 538,684 for the room, 472,824 for its 335 places, 1,011,508 in all, and at most 1,033,015 with a theme. `tools/scenery.ps1` refuses a room above 1,450,000.
  In one field of view of 100 degrees, as if no wall hid anything, from a point every 100 units of the floor: at worst 993,481, in the south-east corner of
  the gallery looking across the hall, and more than 900,000 from 33 points of 643. No frame rate was measured in the game.
- The racks, mannequins and shelves belong to the player from the first visit. Whatever is left in them goes with the mod if it is removed.
