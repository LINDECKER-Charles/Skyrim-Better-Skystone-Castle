# Deep Armory

A shaft three storeys deep under the armory. A door with its own blazon, beside the one of the crafting wing, leads out onto the top gallery:
the floor is 2,900 units below, under bridges, landings and eighteen flights of stairs that cross in view.

It is a [section](CASTLE-WORKS.md#sections) to build: 20,000 gold, at the boards across its door.

Not tested in game yet.

## The room

| Level | Height | What is there |
|---|---|---|
| 0, entrance | 0 | The gallery around the void, tall bookshelves, and the bridge from the entrance to the north side |
| 1, weapons | -976 | Two bridges from west to east. The west and east vaults hold 28 weapon racks each, nine glass cases and shelves. On the gallery: plaques, boards of arms, and a chest for each kind of weapon |
| 2, armor | -1,952 | A bridge from south to north. 36 mannequins under their plaques, in the vaults and along the gallery, shelves, and a chest for each kind of armor |
| 3, treasury | -2,928 | The floor of the shaft, a hoard in its middle, three vaults of treasure: glass cases on plinths, heaps of gold, chests for gems, jewelry, soul gems and ingots |

Between two levels, two landings hang half way on the great piers: three flights each, and a passage from one landing to the other. Over the top
gallery, blind arches carry a ribbed vault, 3,000 units above the entrance.

- **Storage**: 50 shelves and chests, that keep what is put in them. Weapon, Armor and Treasure Shelves are in the vaults, Bookshelves on the top
  gallery; 18 chests are sorted by kind and show it, on the level of that kind. Whatever looks like a container opens.
- **Racks**: 236 places for a weapon or a shield, all of them the ones of the game for a player's house: 56 racks, 54 plaques (a shield and two
  weapons), 16 large glass cases and 2 for a dagger. Eight flat glass cases keep whatever is laid in them.
- **Mannequins**: 36, as many as the Display Hall and made like them: the mannequin of the game, its marker, and the box that the player activates.
- **Boards of arms** on the free walls are only there to be seen.
- **The two old halls stay** as they are, with their mannequins, racks and chests: nothing in them moves.

## Nobody falls

Every edge has a parapet or a railing, and over it a box that nobody sees, 320 units high: it stops the player, the followers and what they
throw, not the camera. The boxes are `CollisionMarker` with the layer *invisible wall*, as in Dawnguard. Along the stairs they go
down in three steps. The player climbs a smooth slope under the steps.

## How it is made

| What | Where |
|---|---|
| Pieces, shelves, chests, racks, plaques, cases, mannequins, hidden walls | `tools/works/layouts/deeparmory.json`, from the origin of the room (8192, 8192, 0) |
| Records | `DeepArmoryWriter`, and `DisplayWriter` for plaques, cases and mannequins, of [`tools/works`](../tools/works/README.md) |
| Flights, bridges, landings, vault, shelves, boards, plinths, hoard | Recipes of `assets/meshes/BSC/Deep`, built from textures and models of the game by [`tools/containers`](../tools/containers/README.md) |
| Walls, pillars, floor, railings | The kit of Castle Volkihar, from Dawnguard: nothing is shipped |
| Door in the armory | Room `ArmoryWorkshop` of `tools/works/layouts/rooms.json` |

`BSC_SectionDeepArmoryRef` is `0F0005`. A save keeps the list of sections of `BSC_Works` as it was, so this one is in the list
`BSC_LaterPurchases`, `0F000B`, which scripts look up by FormID: never renumber either.

The audit rule `displays` holds every rack and mannequin of this mod to what their scripts expect: links both ways, persistent, a handle off at the
start, no enable parent, at most 36 mannequins and 240 racks in a cell.

## Limits

- The room is large: about 1,800 references and 1,240,000 triangles with bare mannequins, under the ceiling of 1,450,000 set for this mod. Its frame rate has not been measured.
- The hidden walls also stop arrows and spells across the void.
- A mannequin runs its script on every arrival, one after the other: 36 of them take a moment, as in the Display Hall.
- The racks, mannequins and shelves belong to the player from the first visit. Whatever is left in them goes with the mod if it is removed.
