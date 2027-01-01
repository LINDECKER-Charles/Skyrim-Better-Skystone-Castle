# Collection patches

![The Collection Hall and the mods it displays, all optional and not included](../images/collection-hall.jpg)

The **Skystone Collection Hall** is the gallery that the guests of the castle visit: an exhibition of arms, then the collections. It takes the place of the Display Hall (the weapon room). The room itself is in
`BetterSkystoneCastle.esp`. Each supported mod has its own light plugin that brings its furniture, its display pieces, a
register and a chest: **a player who has the mod enables the patch, and that part of the hall fills up.**

| Patch | Requires | Pieces |
|---|---|---|
| `BetterSkystoneCastle-MoreColorfulCollectibles.esp` | [More Colorful Collectibles](more-colorful-collectibles.md) | 96 |
| `BetterSkystoneCastle-LovecraftBooks.esp` | [HP Lovecraft Books](lovecraft-books.md) | 73 |
| `BetterSkystoneCastle-WorldOfDucky.esp` | [World of Ducky](world-of-ducky.md) | 47 |
| `BetterSkystoneCastle-GoldenEggs.esp` | [Golden Egg Treasure Hunt](golden-egg-treasure-hunt.md), ESL version | 50 |
| `BetterSkystoneCastle-HearthfireDolls.esp` | [Additional Hearthfire Dolls](additional-hearthfire-dolls.md) | 41 |
| `BetterSkystoneCastle-UniqueTreasures.esp` | [Skyrim's Unique Treasures](skyrims-unique-treasures.md) | 162 |
| `BetterSkystoneCastle-BadGremlins.esp` | [BadGremlins Collection](badgremlins-collection.md), ESL version | 78 |
| `BetterSkystoneCastle-StolenGoods.esp` | [Immersive Stolen Goods](immersive-stolen-goods.md) | 33 |
| `BetterSkystoneCastle-DemonSkulls.esp` | [100 Demon Skulls](100-demon-skulls.md) | 100 |
| `BetterSkystoneCastle-AdditionalCheese.esp` | [Additional Cheese](additional-cheese.md) | 100 cheeses, in the cheese cellar of the [crafting wing](../CRAFTING-WING.md) |
| `BetterSkystoneCastle-Skyshards.esp` | [Skyshards](skyshards.md), ESL version | 108 Skyshards on the war map of the Skyshard Arcanaeum, in the [Great Library](../GREAT-LIBRARY.md) |

## In game

- **Every collectible has its own spot**, marked by a glass cast of the piece itself. Activate it while carrying the piece:
  *Place Bee Snowglobe*. Without the piece, a box says [where to look for it](../HINTS.md). The cast gives way to the real thing. The glass is see-through with
  [powerofthree's Papyrus Extender](papyrus-extender.md), opaque without it.
- **Register of the Whole Hall**, on the lectern in sight of both doors: *Place everything I carry* puts one of each piece on display, whatever its collection, then says how many went where
  and what stayed. It also tells how far each collection is, and shows or hides every missing piece at once. Without any patch it names the mods that this hall is for.
- **Register** of each collection (book on a lectern): place every piece I carry at once, take everything back, show or hide the missing pieces.
- **Nothing is taken that the player uses**: what he wears, marked as a favorite, or needs for a quest stays with him, and both registers say how many. That a quest of another mod needs a
  piece can only be told with [Papyrus Extender](papyrus-extender.md); a piece placed by hand always goes.
- **Chest** next to it: whatever is inside is on display. It can also be filled by hand.
- **A displayed piece**: activate it to take it back, its cast returns. A book opens instead.
- The room starts empty: it shows what the player really collected. "Show the missing pieces" is a preview and gives nothing.
- **Empty the chest of a collection before removing its patch**: *Take everything back* in its register does it. The chest disappears with the patch, and what is still inside is lost.
  What only lies on the floor of the room is safe: at the next visit it is by the chest at the entrance of the hall, and so is a follower who waited there.
- The rooms whose patch is not installed do not show: [how](hall-rooms.md). Those of BadGremlins, Immersive Stolen Goods and 100 Demon Skulls are in [the west wing](hall-wing.md).
- **How far each collection is**: Mod Configuration → Better Skystone Castle → *Collections*. Needs [SkyUI](skyui.md).
- For the developer, *Fill the Collection Hall* previews every collection at once and lights every Skyshard of the arcanaeum, to judge the layout:
  [how to show it](../CASTLE-WORKS.md#for-the-developer).

## How it works

The chest is the only source of truth ([`BSC_CollectionVault`](../../scripts/Source/BSC_CollectionVault.psc)). The real
item is moved into it, so tempering and enchantments are kept. The visible piece is a separate object
([`BSC_CollectionPiece`](../../scripts/Source/BSC_CollectionPiece.psc)) that reuses the item's name and mesh path, placed
in advance and disabled until its item is in the chest.

The cast ([`BSC_CollectionSpot`](../../scripts/Source/BSC_CollectionSpot.psc)) has the piece as its enable parent, with the
opposite state: the game itself shows one or the other, and no script has to keep them in step. It uses the mesh of the item with
other textures (`BSC_CastStone`, `BSC_CastDark`: base game textures; `BSC_CastClear`: `textures\BSC\Clear.dds`, fully transparent,
generated at build time): no file of the original mod is copied. Glass stays glass, leaves and glows are hidden. The additive glows
(lit shapes blended source alpha / one: the water and bubbles of the jars and globes, the glow under the diamonds) wear `BSC_CastClear`, whose
black and zero alpha add nothing: with Papyrus Extender they keep it, and stay hidden. `BSC_CastDark` (black) is no longer used. Each texture names a
shape of the model and gives its number in the order of the Creation Kit, which `tools/scenery.ps1 -Textures` checks.

A texture cannot make a mesh see-through: [`BSC_Glass`](../../scripts/Source/BSC_Glass.psc) copies the material of a glass template,
hidden behind the walls, onto every lit shape of the cast, whatever it wears, and hides the shapes that cannot take it; the shapes that wear `BSC_CastClear` keep that texture and
stay invisible. Without Papyrus Extender the textures of the cast are what the player sees. Details and trade-offs:
[Papyrus Extender](papyrus-extender.md#how-bsc_glass-uses-it).

The switch of the developer's preview is one global variable of the main plugin, `BSC_PreviewAll`, read by every chest and by the map. They sign up
in the form list `BSC_Exhibits` when the player enters the hall, so the main plugin does not depend on any patch.

The register of the whole hall ([`BSC_CollectionMaster`](../../scripts/Source/BSC_CollectionMaster.psc)) finds the chests by the patches that are installed, never by a property. It reads the inventory
once, and hands it to each chest that has a place for something: `StoreAmong` compares it with the two lists of the chest, `Items` and what is inside, instead of asking the game about each piece.
Its menu opens in 3 frames and it takes 10 more to say that there is nothing to place; 300 stacks, 60 of which are collectibles, take about 7 seconds under the loading sign, and up to 11 in the Deep Armory
(`MasterRegisterTests`: the least that the game needs, at 60 frames per second and with no other script at work).
Whatever stops it, each thing is either with the player or in its chest. No item has a place in both this hall and the [Deep Armory](../DEEP-ARMORY.md): the audit rule `registers of a whole room` checks it,
so neither register takes what the other room waits for.

A chest remembers what it last told each piece, until a game is loaded: only the pieces that change are touched, and a refresh reads the chest
item by item instead of asking for every collectible.
The switch, and *Show the missing pieces*, run under the [loading sign](../CASTLE-WORKS.md#loading-sign); entering the hall does not. The sign
counts those pieces only, and every piece of a chest that the player has not been near since the game was loaded: what they show is then unknown.

Records of a patch, `<TAG>` being its prefix (`WOD` for the ducks):

| Record | Role |
|---|---|
| `BSC_<TAG>_Items` | Form list: the collectibles |
| `BSC_<TAG>_Pieces` | Form list: the placed pieces, **in the same order** |
| `BSC_<TAG>_Chest`, `BSC_<TAG>_Register` | Placed chest and register |
| `BSC_<TAG>_ChestSpot` | Marker linked to the chest: the chest moves to it when the player enters |
| `BSC_<TAG>_<item>`, `BSC_<TAG>_<item>Spot` | Two activators per collectible: the piece and its empty spot |

### Patches written from a layout

The first patches were made in the Creation Kit. From 0.4.0 on, a new one is written as a whole by [`tools/works`](../../tools/works/README.md), out of two files that carry its name:

- **`tools/works/layouts/collectibles/<Patch>.json`, what the pieces are**: for each item its name, the path of its model, the size of that model, its shapes and what each one is for the cast, the textures that
  the item puts on them, whether it moves. It holds numbers and paths only, and is measured, never typed:

  ```
  dotnet run --project tools/works -c Release -- collectibles tools/works/layouts/collectibles/<Patch>.json <plugin of the mod> <game Data>\Skyrim.esm <the other masters>... [--versions <another copy of the plugin, whose folder has the archives>] [--detail]
  ```
- **`tools/works/layouts/collections/<Patch>.json`, where they go**, from the origin of the rooms of `gallery.json`:

  ```json
  {
    "patch": "DemonSkulls", "tag": "DSK", "title": "100 Demon Skulls",
    "chest": {"at": [2900, 300, 0], "turn": 180},
    "lectern": {"at": [3000, 300, 0], "turn": 90},
    "supports": [{"key": "pedestal:0", "base": "0F0100:BetterSkystoneCastle.esp", "at": [3200, 300, 0], "turn": [0, 0, 180]}],
    "pieces": [{"item": "000D62", "at": [3200, 300, 60], "turn": 180, "scale": 1.2}]
  }
  ```

`at` is where the middle of the foot of a piece rests, the top of its pedestal: the writer works out the rest from the size of the model. With `"hangs": true`, it is where the middle of its top hangs from.
A shape that the author left under a piece, with nothing in between, does not carry it: `foot` in the measures is the height it stands on, and what is lower goes into the pedestal (the sails under *Ship 1*). `"cast": {"mesh": "BSC\\Casts\\Poisons.nif", "shapes": [...]}` puts a model of ours in the place of the glass of a piece.
Every item of the mod has one place, or the works refuse the file. The FormIDs are kept in `tools/works/formkeys/patches/<Patch>.json`, so the order of the pieces may change. A piece that a published version had elsewhere takes
`"moved": true`: a save would keep it there. Its cast follows the same marker. The `lectern` takes it too, for its register. The chest is always `000800`. `tools/works.ps1 -Replace` writes the patch again, and what was done to it in the Creation Kit is lost.

A cast wears `BSC_CastStone` on its solid shapes and its gems, and `BSC_CastClear` on what goes: plants and insects cut out by their texture, additive glows, and the shapes that no script turns to glass, which it hides by name
too. So does a picture on a flat pane (the logo behind the fish of a bowl), whose whole pane would show, and a detail painted by the points of its model, whose colour would stay (gems, eyes). The wall of a jar, a globe or a bottle, an additive shape with a black diffuse, keeps its own look. Coloured water and bubbles are glows: nothing in a model tells one from the other. A skull wears the textures of its own item, for a hundred of them are one model: the audit rule `collections` refuses a piece that does not look
like its item.

## Layout

One gallery, no loading screen inside: arms and armor first, then the collections, in rooms that open into each other around a court. Guests come in by
the stairs of the castle; the armory has its own door in the west wall of the exhibition room. The walls are those of the Snow Elf ruins, as in the
Forgotten Vale and in the armory next door.

| Room, from the door | Shape | What it shows |
|---|---|---|
| **Exhibition of arms** | A nave with a carpet under a round window, an arcade and an aisle on each side | What the player chooses: 9 mannequins, 16 weapon racks, 6 plaques, 8 glass cases, by sets, a suit with its arms beside it |
| Hall of skulls | Short passage | Unique Treasures: skulls, ships |
| **Court** | Octagon under a round window, a harp on a stepped platform | Unique Treasures: music, jade |
| South-west | Pool of the temple of Kynareth, ferns | Ducks |
| South-east | Hay and nests | Golden eggs |
| West | A child's room | Dolls |
| East | Blue light | Colorful globes, carousel |
| North-west | Walls of Apocrypha, green light | Lovecraft library |
| North-east | Bonsai in the middle | Colorful jars, bonsai, statuettes |
| **Banquet** | North of the court | Unique Treasures: tableware, copper, curiosities |
| **Treasury** | Up the steps, Auriel at the end, gold on the floor | Unique Treasures: arms, plates, figurines, dragons |

The Skyshards are not here any more: their map lies in the middle of the [Great Library](../GREAT-LIBRARY.md). See [Skyshards](skyshards.md).

The rooms around the court also open into one another: a visitor walks a full loop without coming back on his steps. The strolling places of the guests are the
list `strolls` of [`layouts/gallery.json`](../../tools/works/layouts/gallery.json).

The architecture and the exhibition are written by [`GalleryWriter`](../../tools/works/GalleryWriter.cs) from that file: **change the file, not the walls in the
Creation Kit**. The collections stay in their patches. They were carried from the former hall by whole groups, each one as one block, so that a piece keeps the pose and the
size that were tuned by hand: [`layouts/regroup.json`](../../tools/works/layouts/regroup.json) and [`tools/regroup.ps1`](../../tools/works/README.md#carrying-the-collections).

### The former rooms

The Display Hall of the castle (`00SkystoneDisplay`) closes. A new game never sees it. Any other save finds its armory door open for **one last visit**: when
the player walks in, what he left there (containers, racks, mannequins, plaques, cases, what lies on the floor) goes to the entrance of the gallery, into the *chest of the
former rooms* or beside it, and so do the people who waited there. The door gives way to the one of the gallery behind him. The castle's own exhibits stay.

The rule is that **nothing of the player's may be sealed in**:

- the plugin starts with the hall open, and only the script closes it: at once in a new game, otherwise after a visit;
- it closes only when a second count, made at the end with the player still inside, finds nothing of his. Whatever cannot be carried stays there, with the door open;
- a visit takes less than a minute, for the game answers the script once per frame. A message asks the player to wait as he walks in, another tells him when he can go;
- a visit that is cut short proves nothing: the next one starts again, and a message says so, with the other way to the gallery (up the stairs of the main hall);
- without SKSE64 nothing tells what the hall holds: it stays open, and a message says why;
- both doors of the hall lead somewhere as long as the player is inside, however he came in.

What he had laid on the floors of the former Collection Hall goes to the same chest, under the same rules. Scripts:
[`BSC_LastVisit`](../../scripts/Source/BSC_LastVisit.psc), and what each room has of its own in [`BSC_HallMove`](../../scripts/Source/BSC_HallMove.psc) and
[`BSC_GalleryEntrance`](../../scripts/Source/BSC_GalleryEntrance.psc).

The pedestals and plinths are two statics of the main plugin, `BSC_Pedestal01Bare` (`0F0100`) and `BSC_Pedestal02Bare` (`0F0101`): the trophy
pedestals of Hearthfire as the game has them, stone panels in a wooden frame. A patch places these, never the ones of `HearthFires.esm`, so no patch
needs that master and all collections stand on the same stone. A patch needs the main plugin of the same release: with an older one its pedestals
are missing. They are the same in every decoration theme. Until 2026-12-22 each theme had its own copies, on `0F0102` to `0F0107`: these numbers stay
in the plugin, and nothing places them any more. `tools/supports.ps1` takes such copies out of the text of the patches, and `tools/test.ps1` reports any that is left.
Each pedestal keeps `BSC_Shell_CollectionHall` (`021438`) as its enable parent: a save made under a theme holds it as disabled, and only that marker shows it again.
**After adding a pedestal in the Creation Kit, synchronize the patch, then run `tools/supports.ps1`**, which gives it the marker.
The same tool closes up two long pedestals that stand side by side, until their flat tops touch: their edges are bevelled, and the piece in the middle of the pair stood
over the groove. The audit rule `pedestals` finds a pair that is open.

The register of a collection lies on `NobleLectern01`, at the place and turn that [`Lectern.Book`](../../tools/works/Lectern.cs) gives for it: the audit rule
`registers on their lectern` refuses any other lectern under it. A register is persistent: once it moves, it needs a marker and `BSC_Fixture`, as the one of the Lovecraft
library, which 0.3.0 had flat on the pointed top of a lectern of Apocrypha.
Whoever comes into a room sees the book, never the back of the lectern nor its side: the audit rule `rooms of the hall` measures it from the doorway one comes through. In 0.4.0 two lecterns stood the other way round, and one sideways.
Until 1.0.0 the rule took a lectern at 77 degrees for well turned, forgot the one of the whole hall, that is an activator, and did not know the doors of the castle: three lecterns showed their side. The reader who comes in by the main way, the
stairs of the castle for the exhibition and the doorway of the room before for the others, now looks at the book within 45 degrees. Whoever comes by another way may see it from the side, never from behind.

Small pieces are shown larger than life, but only as far as
their mesh allows: a coarse model stays close to its own size, so that its facets do not show. Every piece turns its front to the visitor.

**Keep the hall away from the origin of its cell.** It stands around (24576, 8192, 8192) on purpose. An invisible
lightning rune killed the player in the first hall, built at the origin. The likely cause, not yet confirmed in game: the rune
traps of some plugins stay loaded everywhere, and one of them has the coordinates of that very spot in a cell of its own.

**Move a piece together with its cast**: they are two separate references.

**Move a chest together with its marker**: a save remembers where the chest stood, only the marker can move it afterwards.

**Never delete a placed piece in the Creation Kit**: it leaves its form list, every following pair shifts by one and the
chest shows the wrong objects. Move it out of sight instead. `sync.ps1` and `check-repo.ps1` refuse a plugin whose lists
no longer line up.

## Limits

- The gallery, the last visit to the Display Hall and the glass casts have not been tested in game yet.
- What cannot turn to glass (soil of the jars, fireflies, glows) is hidden, and seven casts (three carousel fish, the Argonian, the dragonfly, the
  torchbug, the love bug) borrow the mesh of another piece: see [Papyrus Extender](papyrus-extender.md#what-cannot-turn-to-glass). Eight small lights in three casts stay: Bonsai 1, the Giant jar, the hookah. So does one in two lanterns of BadGremlins, *Fairy 02* and *Fairy 06*: it shares its name with another shape, and only the first of a name is found.
- How see-through a cast looks depends on each shape of the collectible's mesh: the extender copies the material and the shader flags of
  the glass, never the blending of a shape. Every shape becomes one-sided. Not seen in game yet.
- The glass keeps the colours painted on the points of a shape: the phials of the crate of poisons were red and green. Eleven casts are colourless copies of ours, and eight lose the painted detail.
- The textures of a cast are numbered for the mesh of the collection mod. A mesh replacer in the load order (gems, jars) changes the
  shapes: with Papyrus Extender every shape still turns to glass, but a leaf that should vanish may stay or another shape vanish; without
  it, the original textures of the replaced mesh show.
- The glass casts, beards and glows that a cast meant to keep turn to glass with the rest.
- `worldstone.nif` (Skyrim's Unique Treasures) lists one of its shapes twice. Its stone entry is numbered as if it were listed once; if the
  game counts it twice, the entry misses without Papyrus Extender. Not seen in game.
- A save made inside a previous hall loads outside the gallery: the player is brought back to the entrance. If they do
  not, type `coc BSC_CollectionHall` in the console.
- The navigation mesh of the hall is written by [`tools/navmesh`](../../tools/navmesh/README.md), around the pieces of every patch, in the west wing and its tower too. Guests were seen in its rooms in game.
- Two patches target the ESL version of their mod (Golden Eggs, Skyshards); see their pages.
- The Skyshard Arcanaeum has not been tested in game.
- A Skyshard map holds 128 crystals at most (a Papyrus array).
