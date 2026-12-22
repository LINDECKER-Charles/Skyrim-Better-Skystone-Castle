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

## Seen full

*Fill the Deep Armory*, on the Developer page of the configuration menu, shows the room as a finished collection: each group of racks holds the seven weapons
of one kind, from elven to dragonbone, every shelf that opens is dressed, fourteen suits of armor stand in the vaults and the galleries, sixteen shields hang
on crossed blades, and gold is heaped on the lowest floor. It is off by default, greyed out until the Deep Armory is built, and applied when the menu closes.

**It is only for show.** The pieces are scenery: nothing can be taken, sold or counted, and nothing of the player is moved, hidden or added to.

- A shelf still opens through its front, and holds what the player put in it. The game never shows the content of a container, with the option on or off.
- A rack still works. The weapon the player hangs there takes the place of the show piece within three seconds, and the show piece comes back when the rack is empty.
- The suits, the heaps and the stands stop nobody: one walks through them.
- Switched off, the room is the one from before. Selling the section back, or *Start over*, switches it off as well.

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
| Show pieces | `tools/works/layouts/deeparmory-demo.json`, placed from the keys of `deeparmory.json` by `ArmoryDemoWriter`: a rack or a shelf that moves takes its show piece along. Recipes of `assets/meshes/BSC/Demo`, without collision: a rack counts what touches it to know whether it is free |
| Door in the armory | Room `ArmoryWorkshop` of `tools/works/layouts/rooms.json` |

`BSC_SectionDeepArmoryRef` is `0F0005`. A save keeps the list of sections of `BSC_Works` as it was, so this one is in the list
`BSC_LaterPurchases`, `0F000B`, which scripts look up by FormID: never renumber either.

The show pieces follow markers that start disabled: `BSC_ArmoryDemoMarkers` (`0F001A`) lists the one of everything but the weapons, then one per rack, in
the order of `BSC_ArmoryDemoRacks` (`0F001B`). `BSC_ArmoryDemo`, on the quest `0F0019`, turns them on and off. A new rack needs nothing but its line in
`deeparmory.json`; a new kind of shelf needs its fronts in `deeparmory-demo.json`, or the works refuse to be written.

## Limits

- The room is large: about 1,270,000 triangles, and 1,445,000 seen full, under the ceiling of 1,450,000 set for this mod. Its frame rate has not been measured.
- The hidden walls also stop arrows and spells across the void.
- The racks and the shelves belong to the player from the first visit. Whatever is left in them goes with the mod if it is removed.
