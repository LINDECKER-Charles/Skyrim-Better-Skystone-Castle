# Great Library

![The Great Library around its war map](images/great-library.jpg)

A round library of three storeys under one vault, for every book of Skyrim. In the middle, at the bottom of its well, lies the war map with the Skyshards.
Its door, under a green banner of the castle, is in the back wall of the armory, on the right of the door of the crafting wing; the Deep Armory is on the left.

It is a [section](CASTLE-WORKS.md#sections) to build: 15,000 gold, at the boards across its door. One cell, without a loading door between the storeys.

Not tested in game yet. 1,027,000 triangles with its books, of the 1,450,000 allowed.

## The room

The walls are those of the Hall of the Elements of the College of Winterhold: eleven bays with two windows each, and the bay of the entrance. The galleries, the
stairs and the balcony are ours, in the same stone; their railings are those of the castle's platforms, let 14 into the floor so that one looks over them down to the map. The player climbs the curved stairs on one floor without a lip (`flights` in [their recipes](../tools/containers/README.md)), and
every storey must stay within reach of someone 140 high, the tallest race of the game: `tools/audit` refuses a library where a ceiling cuts the way up.

| Part | Height | What is there |
|---|---|---|
| Reception | 0 | Behind the door: the desk with the register, which takes all the books that the player carries, the book return, the bookcase of what is left over, the archives in the walls |
| Well | -48 | The Skyshard Arcanaeum: the war map on its table, the lectern, an astrolabe, four reading tables under the great chandelier |
| Hall | 0 | Nine bays around the well. Seven are a wall of four bookcases: a pair for the books, between two of the College with their glass doors shut. In the two others a desk takes the place of the pair: a scribe's, a map maker's. Against each pillar, a seat with a lamp beside it. Under the gallery, the banner of a hold |
| Gallery | 352 | Two stairs beside the entrance lead up to it. Nine more bays, with the desks of an anatomist and of a scholar of the Dwemer; bookcases beside the head of the stairs, and a corner to talk over the entrance |
| Top gallery | 744 | Two flights rise from the balcony of the north, along the wall of the well. Six bookcases for the spell tomes between glazed ones, a lectern under each round window, a seat at both ends |

- **34 open bookcases, 136 boards**, all for books. The 50 with glass doors are part of the room: they never open. `layouts/library.json` gives every board: where it is, how it is turned, its free height and depth.
- **Seven lamps** light the whole room, in a warm light of their own (`0F01A0` in `layouts/objects.json`), none with a shadow: no piece can be reached by more, whatever its size, and the game drops the lamps past the seventh.
- **Everything can be walked**: one navigation mesh goes from the door to the four floors, and the audit fails when a floor is missing from it. Every edge has a railing; whoever jumps over it lands in the hall or in the well.

What the shelves show and how books are sorted: [Books](BOOKS.md).

## The Skyshard Arcanaeum

It was a room at the north end of the Collection Hall until 2026-12-23. The map, the flags of the capitals, the journeys, the lectern and the marks of the holds are
the same, see [Skyshards](mods/skyshards.md). Once all the Skyshards of a hold are found, its crystals turn to gold on the map. In the library, the marks of a hold stand on the bookcases of the bay that has its banner.

The star of the way back brings the player beside the map, even if the library was never built: the door leads out to the armory.

## Coming from an earlier version

- A save made in the arcanaeum of the Collection Hall, or with a star waiting out in the world, brings the player beside the map of the library.
- What was stored in the bookcases of that room is not lost. They stay in the plugin, out of sight, and `BSC_ArcanaeumMove` brings what they hold to one bookcase
  beside the entrance, *From the Former Arcanaeum*. It takes the books that the game had put there too: nothing tells them apart from those of the player.
  In a new game that bookcase never shows.
- What lay on the floor or on the tables of that room is out of reach. A follower told to wait there is not fetched.

## For contributors

| File | What |
|---|---|
| `tools/works/LibraryWriter.cs`, `layouts/library.json` | The cell, its light, its doors, its pieces, its boards and the places of its containers |
| `tools/works/ArcanaeumWriter.cs`, `layouts/arcanaeum.json` | The entrance beside the map, the map, the flags, and the bookcases of the former room |
| `tools/works/ShardMapWriter.cs`, `layouts/skyshards.json` | The Skyshards, in their patch. Every reference has a new FormID: a save remembers where the former ones stood |
| `assets/meshes/BSC/Library/` | Recipes of the galleries, the ring, the balcony, the stairs and the back of the recesses |

FormIDs that scripts look up, never to be renumbered: `0F0060` the entrance, `0F0063` the section, `0F0064` the bookcase of the former room; `0F0061` is the map.
