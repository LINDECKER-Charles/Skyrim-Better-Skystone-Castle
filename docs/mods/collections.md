# Collection patches

The **Skystone Collection Hall** is a new room next to the Display Hall (the weapon room). The room itself is in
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
| `BetterSkystoneCastle-Skyshards.esp` | [Skyshards](skyshards.md), ESL version | 108 crystals on a map |

## In game

- **Every collectible has its own spot**, marked by a small stone medallion that carries its name. Activate it while carrying
  the piece: *Place Bee Snowglobe*.
- **Register** (book on a lectern): place every piece I carry at once, take everything back, show or hide the missing pieces.
- **Chest** next to it: whatever is inside is on display. It can also be filled by hand.
- **A displayed piece**: activate it to take it back, its medallion returns. A book opens instead.
- The room starts empty: it shows what the player really collected. "Show the missing pieces" is a preview and gives nothing.
- **Take everything back before removing a patch**: its chest disappears with it.
- **Fill the whole hall at once** to judge the layout: Mod Configuration → Better Skystone Castle → *Fill the Collection
  Hall*. It previews every collection and lights the whole Skyshard map. Needs [SkyUI](skyui.md).

## How it works

The chest is the only source of truth ([`BSC_CollectionVault`](../../scripts/Source/BSC_CollectionVault.psc)). The real
item is moved into it, so tempering and enchantments are kept. The visible piece is a separate object
([`BSC_CollectionPiece`](../../scripts/Source/BSC_CollectionPiece.psc)) that reuses the item's name and mesh path, placed
in advance and disabled until its item is in the chest.

The medallion ([`BSC_CollectionSpot`](../../scripts/Source/BSC_CollectionSpot.psc)) has the piece as its enable parent, with the
opposite state: the game itself shows one or the other, and no script has to keep them in step.

The menu switch is one global variable of the main plugin, `BSC_PreviewAll`, read by every chest and by the map. They sign up
in the form list `BSC_Exhibits` when the player enters the hall, so the main plugin does not depend on any patch.

Records of a patch, `<TAG>` being its prefix (`WOD` for the ducks):

| Record | Role |
|---|---|
| `BSC_<TAG>_Items` | Form list: the collectibles |
| `BSC_<TAG>_Pieces` | Form list: the placed pieces, **in the same order** |
| `BSC_<TAG>_Chest`, `BSC_<TAG>_Register` | Placed chest and register |
| `BSC_<TAG>_ChestSpot` | Marker linked to the chest: the chest moves to it when the player enters |
| `BSC_<TAG>_<item>`, `BSC_<TAG>_<item>Spot` | Two activators per collectible: the piece and its empty spot |

## Layout

The hall is 3 modules wide and 8 long (512 units each). Pieces stand in a single row per shelf, at least 6 units apart (4 between
two books), and every medallion can be reached from the floor.

| Bays from the door | West | East | Centre |
|---|---|---|---|
| Entrance | Lovecraft reading stands | Statuettes | |
| 1 to 3 | Lovecraft library | Colorful jars and globes (1 to 4) | Bonsai, jars, carousel |
| 4 | Dolls | | Lounge |
| 5 | Ducks | Golden eggs | |
| 6 to 8 | Unique Treasures: music, pottery, plates | Unique Treasures: tableware, skulls, ships | Jade, figurines, dragons |
| Back wall | Unique Treasures: weapons | Unique Treasures: ships | Skyshard map |

**Move a piece together with its medallion**: they are two separate references.

**Move a chest together with its marker**: a save remembers where the chest stood, only the marker can move it afterwards.

**Never delete a placed piece in the Creation Kit**: it leaves its form list, every following pair shifts by one and the
chest shows the wrong objects. Move it out of sight instead. `sync.ps1` and `check-repo.ps1` refuse a plugin whose lists
no longer line up.

## Limits

- Not tested in game yet.
- The hall has no navmesh: followers and other NPCs cannot walk in it until one is made in the Creation Kit.
- Two patches target the ESL version of their mod (Golden Eggs, Skyshards); see their pages.
