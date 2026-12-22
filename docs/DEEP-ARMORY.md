# Deep Armory

A shaft three storeys deep under the armory. A door with its own blazon, beside the one of the crafting wing, leads out onto the top gallery:
the floor is 2,900 units below, under bridges, landings and eighteen flights of stairs that cross in view.

It is a [section](CASTLE-WORKS.md#sections) to build: 20,000 gold, at the boards across its door.

Not tested in game yet.

## The room

| Level | Height | What is there |
|---|---|---|
| 0, entrance | 0 | The gallery around the void, tall bookshelves, and the bridge from the entrance to three crimson hangings, each under a great shield and two crossed swords |
| 1, weapons | -976 | Two bridges from west to east. The west and east vaults hold 28 weapon racks each, nine glass cases and shelves. On the gallery: plaques, boards of arms, and a chest for each kind of weapon |
| 2, armor | -1,952 | A bridge from south to north. 36 mannequins under their plaques, in the vaults and along the gallery, shelves, and a chest for each kind of armor |
| 3, treasury | -2,928 | The floor of the shaft, a hoard in its middle, three vaults of treasure: glass cases on plinths, heaps of gold, chests for gems, jewelry, soul gems and ingots |

Between two levels, two landings hang half way on the great piers: three flights each, and a passage from one landing to the other. Over the top
gallery, blind arches carry a ribbed vault, 3,000 units above the entrance.

- **Storage**: 49 shelves and chests, that keep what is put in them. Weapon, Armor and Treasure Shelves are in the vaults, Bookshelves on the top
  gallery; 18 chests are sorted by kind and show it, on the level of that kind. Whatever looks like a container opens.
- **Racks**: 236 places for a weapon or a shield, all of them the ones of the game for a player's house: 56 racks, 54 plaques (a shield and two
  weapons), 16 large glass cases and 2 for a dagger. Eight flat glass cases keep whatever is laid in them.
- **Mannequins**: 36, as many as the Display Hall and made like them: the mannequin of the game, its marker, and the box that the player activates.
- **Boards of arms** on the free walls, and the great arms at the end of the entrance bridge, are only there to be seen.
- **The two old halls stay** as they are, with their mannequins, racks and chests: nothing in them moves.

## Seen full

*Fill the Deep Armory*, on the Developer page of the configuration menu, shows the room as a finished collection. It is off by default, greyed out until the Deep
Armory is built, and applied when the menu closes.

- **Racks**: each group holds the seven weapons of one kind, from elven to dragonbone.
- **Mannequins**: the 36 wear 18 complete sets, two of each, plainest first and dragonbone last. Over each one, its plaque holds the shield and the weapons of its set.
- **Glass cases**: 18 weapons with a name of their own, from Chillrend to Wuuthrad, then crowns, amulets, rings, stones, claws, books and masks in the flat ones.
- **Shelves** of the vaults are dressed, four suits stand by the entrance, six shields hang on crossed blades, and gold is heaped on the lowest floor.

**It is only for show.** The pieces are scenery: nothing can be taken, sold or counted, and nothing of the player is moved, hidden or added to.

- A shelf still opens through its front, and holds what the player put in it. The game never shows the content of a container, with the option on or off.
- A rack, a plaque, a case with a rack and a mannequin still work. What the player puts there takes the place of the show piece within a few seconds, and the show
  piece comes back once it is empty. The mannequin itself turns invisible under the armor shown in its place: it is never dressed, moved or disabled.
- What the player lays in one of the eight flat cases stays there, among the show pieces: the game does not tell a script what lies in a case.
- The 18 chests and the 8 bookshelves have no show piece: their own models already look full.
- The suits, the heaps and the stands stop nobody: one walks through them.
- Switched off, the room is the one from before. Selling the section back, or *Start over*, switches it off as well.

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
| Show pieces | `tools/works/layouts/deeparmory-demo.json`, placed from the keys of `deeparmory.json` by `ArmoryDemoWriter`: a place that moves takes its show piece along. Recipes of `assets/meshes/BSC/Demo`, without collision: a rack counts what touches it to know whether it is free |
| Door in the armory | Room `ArmoryWorkshop` of `tools/works/layouts/rooms.json` |

`BSC_SectionDeepArmoryRef` is `0F0005`. A save keeps the list of sections of `BSC_Works` as it was, so this one is in the list
`BSC_LaterPurchases`, `0F000B`, which scripts look up by FormID: never renumber either.

The audit rule `displays` holds every rack and mannequin of this mod to what their scripts expect: links both ways, persistent, a handle off at the
start, no enable parent, at most 36 mannequins and 240 racks in a cell. In this room it also refuses a container or a glass case that follows a marker,
and a container that is not persistent. A unit test keeps a lamp within reach of everything the player uses.

The show pieces follow markers that start disabled: `BSC_ArmoryDemoMarkers` (`0F001A`) lists the one of everything that stays, then one for each of the 272 places
that the player fills. `BSC_ArmoryDemoAreas` (`0F001C`) holds a list for each part of the room, with each place followed by its marker: `BSC_ArmoryDemo`, on the
quest `0F0019`, only looks at the parts around the player. A new rack or mannequin needs nothing but its line in `deeparmory.json`; a
new kind of shelf or case needs its entry in `deeparmory-demo.json`, or the works refuse to be written.

The audit rule `show pieces of the Deep Armory` reads the places from the room itself: every rack, mannequin, flat case and container has exactly one show piece, except
the kinds of chests listed in `ArmoryDemoChecks.LookFull`. A new kind of chest fails until it is listed there or filled.

## Limits

- The room is large: about 1,800 references, 1,205,000 triangles with bare mannequins, 1,392,000 seen full, 1,412,000 with the heaviest theme on top. The ceiling set for this mod is 1,450,000. Its frame rate has not been measured.
- That count takes **empty racks and bare mannequins**. A weapon of the game has about 1,150 triangles: 236 of them add some 270,000, and pass the ceiling, before
  any armor that the mannequins wear. The scenery check holds this room to the ceiling in each theme, show pieces included, without the mannequins (166,000).
- The hidden walls also stop arrows and spells across the void.
- A mannequin runs its script on every arrival, one after the other: 36 of them take a moment, as in the Display Hall.
- The racks, mannequins and shelves belong to the player from the first visit. Whatever is left in them goes with the mod if it is removed.
