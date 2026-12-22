# Deep Armory

A shaft three storeys deep under the armory. A door with its own blazon, beside the one of the crafting wing, leads out onto the top gallery:
the floor is 2,900 units below, under bridges, landings and eighteen flights of stairs that cross in view.

It is a [section](CASTLE-WORKS.md#sections) to build: 20,000 gold, at the boards across its door.

Not tested in game yet.

## The room

| Level | Height | What is there |
|---|---|---|
| 0, entrance | 0 | The gallery around the void, and the bridge from the entrance to the north side |
| 1, weapons | -976 | Two bridges from west to east. The west and east vaults hold 28 weapon racks each, and shelves |
| 2, armor | -1,952 | A bridge from south to north. The west and east vaults hold shelves of armor |
| 3, treasury | -2,928 | The floor of the shaft, a hoard in its middle, three vaults of treasure |

Between two levels, two landings hang half way on the great piers: three flights each, and a passage from one landing to the other. Over the top
gallery, blind arches carry a ribbed vault, 3,000 units above the entrance.

- **Storage**: the shelves in the side vaults open and keep what is put in them. Weapon Shelves, Armor Shelves and Treasure Shelves each show their
  kind. Those along the galleries are only there to be seen.
- **Racks**: the ones of the game for a player's house.
- **The two old halls stay** as they are, with their mannequins, racks and chests: nothing in them moves.

## Nobody falls

Every edge has a parapet or a railing, and over it a box that nobody sees, 320 units high: it stops the player, the followers and what they
throw, not the camera. The boxes are `CollisionMarker` with the layer *invisible wall*, as in Dawnguard. Along the stairs they go
down in three steps. The player climbs a smooth slope under the steps.

## How it is made

| What | Where |
|---|---|
| Pieces, shelves, racks, hidden walls | `tools/works/layouts/deeparmory.json`, from the origin of the room (8192, 8192, 0) |
| Records | `DeepArmoryWriter` of [`tools/works`](../tools/works/README.md) |
| Flights, bridges, landings, vault, shelves, hoard | Recipes of `assets/meshes/BSC/Deep`, built from textures and models of the game by [`tools/containers`](../tools/containers/README.md) |
| Walls, pillars, floor, railings | The kit of Castle Volkihar, from Dawnguard: nothing is shipped |
| Door in the armory | Room `ArmoryWorkshop` of `tools/works/layouts/rooms.json` |

`BSC_SectionDeepArmoryRef` is `0F0005`. A save keeps the list of sections of `BSC_Works` as it was, so this one is in the list
`BSC_LaterPurchases`, `0F000B`, which scripts look up by FormID: never renumber either.

## Limits

- The room is large: about 1,150 references and 1,300,000 triangles, under the ceiling of 1,450,000 set for this mod. Its frame rate has not been measured.
- The hidden walls also stop arrows and spells across the void.
- The racks and the shelves belong to the player from the first visit. Whatever is left in them goes with the mod if it is removed.
