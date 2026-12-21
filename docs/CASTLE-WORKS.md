# Castle works

Skystone Castle is now **built piece by piece**. At the start the player has the throne room, the armory and the display hall
that lead to the [Collection Hall](mods/collections.md) and to the [Crafting wing](CRAFTING-WING.md). Everything else is
boarded up until it is paid for.

**Walk up to the boards across a door, press the activation key, and pay to have the section built.**

Not tested in game yet.

## Sections

| Section | Price | Boards stand |
|---|---|---|
| Dining Hall | 15,000 | South door of the throne room |
| Private Chambers | 12,000 | North-east and south-east doors of the throne room, garden door on the garden side |
| Underkeep | 10,000 | Trapdoor of the throne room |
| Armory Pool | 10,000 | East door of the armory, upper floor |
| Garden | 8,000 | Outside, and in the corridor of the private chambers |
| Guard House | 8,000 | Outside |
| Baths | 6,000 | Middle door of the east wall of the throne room |
| Stables | 3,000 | Outside |
| Gatehouse | 2,500 | Outside |
| Jail | 2,500 | Outside |

The price of the castle itself (60,000 gold, the sign at its door) is the one of Skystone Castle. It did not change.

## Merchants

The six merchants of the crafting wing no longer come with it. A **contract** lies on each empty counter: activate it to hire.
The stations, the sorting chest and the registers work without a merchant.

| Merchant | Price |
|---|---|
| Enchanter (Ilmarwen) | 3,000 |
| Treasurer (Mirabeth) | 2,500 |
| Smith (Gorzhak), Armorer (Cassida) | 2,000 each |
| Apothecary (Thalorin) | 1,500 |
| Cook (Hrodvar) | 1,000 |

## Decorations

Seventeen rooms have a **Decoration Ledger** on a lectern: the nave, the eight chapels and the treasury of the Collection Hall, the lounge
and the six workshops of the crafting wing. Each ledger only changes its own room.

1. Activate the ledger, choose what to change, then a style.
2. A style that is not owned yet appears in the room **as a trial**, then its price is asked: *Buy*, *Look around first* or *Not now*.
3. After *Look around first*, walk around, then come back to the ledger to answer. Leaving the place or loading a save ends the trial.

A style is paid for **once for the whole castle**: after that, every room can use it, and change back at will. What each room looked like
when it was built stays free.

| Part of the room | For sale | Can be left empty |
|---|---|---|
| Carpets | Red, blue, green: 500 each | Yes |
| Banners | Black, red, blue, green: 750 each | Yes |
| Plants and statues | Glazed ferns 750, candelabras 1,000, statues of Mara 2,000 | Yes |
| Chandeliers | Horn 500, iron ring 750, two iron rings 1,000 | No: they light the room |

A ledger only lists what its room has: no carpet in the enchanting room, the alchemy room, the smithy and the third chapel on the
left, no banner in the nave. The other rooms of Skystone Castle have no ledger yet.

## Configuration menu

Needs [SkyUI](mods/skyui.md). Both pages are development tools: they are not meant for a normal game.

- **Developer**: *Everything is free* sets every price above to 0. *Fill the Collection Hall* is described with the
  [collections](mods/collections.md).
- **Castle Progress**: one box per section, merchant and decoration. Ticking a box gives it, clearing it takes it back.
  *Own everything* and *Start over* do it for the whole castle, *Take all back* for one list.
- **Castle Progress**, *Skystone Castle*: the purchase of the castle itself. Ticking it gives the key and the deed and removes the sign; clearing it takes
  both back from the player and puts the castle on sale again. Only at the gate, where the sign stands: it is greyed out elsewhere.

Changes apply when the menu closes. Gold is never given back.

## How it works

One global variable per purchase (`BSC_Owns...`, 0 or 1) is the only record of what is owned. Everything visible is worked out
from it by `Apply`, so buying, taking back and starting over all do the same two things: write the global, then apply. The style
chosen for a room is kept by its slot, and falls back to the original one when the style is taken back.

| Script | Role |
|---|---|
| [`BSC_Purchase`](../scripts/Source/BSC_Purchase.psc) | Price, offer, payment, and the marker that shows what was bought |
| [`BSC_Section`](../scripts/Source/BSC_Section.psc) | A purchase that also blocks the doors that load the section |
| [`BSC_Merchant`](../scripts/Source/BSC_Merchant.psc) | A purchase that also brings in a merchant |
| [`BSC_Decor`](../scripts/Source/BSC_Decor.psc), [`BSC_DecorSlot`](../scripts/Source/BSC_DecorSlot.psc) | A style, and the part of a room that shows one style at a time, on trial or for good |
| [`BSC_WorksOffer`](../scripts/Source/BSC_WorksOffer.psc), [`BSC_DecorRegister`](../scripts/Source/BSC_DecorRegister.psc) | What the player activates: boards and contracts, ledger of a room |
| [`BSC_Works`](../scripts/Source/BSC_Works.psc), [`BSC_WorksLoader`](../scripts/Source/BSC_WorksLoader.psc) | The quest that lists every purchase, and applies them when a game is loaded |

Boards and contracts have the marker of their purchase as *enable parent*, with the opposite state. They stand without any
script having run, and go when the marker is enabled. The pieces of a style follow its marker the usual way.

## Records

New records start at FormID `020000`. They are written by [`tools/works`](../tools/works/README.md), which can replay them on a
plugin whose rooms have changed.

| Record | Role |
|---|---|
| `BSC_WorksQuest` | Lists of the sections, merchants, styles and slots. `BSC_Works` looks it up by FormID: never renumber it |
| `BSC_Section<Name>Ref`, `BSC_Merchant<Name>Ref`, `BSC_Decor<Style>Ref` | One marker per purchase, holds its script. In the Collection Hall, west of the walls |
| `BSC_<Room><Part>SlotRef`, `BSC_<Room>DecorRegister` | What can be changed in a room, and its ledger |
| `BSC_...Marker` | Enable parent of what the purchase shows or clears away |
| `BSC_Owns...`, `BSC_AllFree` | Global variables |
| `BSC_Offer...`, `BSC_Menu...` | Messages. The price in the text comes from the script |
| `BSC_Boards<Section>`, `BSC_Contract<Merchant>` | Activators |

**Never delete the markers in the Creation Kit** (the rows of X outside the west wall of the Collection Hall and of the wing): they hold
the purchases and the styles of each room. Boards, contracts and decorations can be moved freely.

**To change a price, add a style or give a room its ledger**: edit the catalogue of [`tools/works`](../tools/works/README.md), then run it.

## Limits

- Not tested in game. Checked outside the game: links and script properties of every record, which rooms stay reachable for each
  section left closed, and pictures of the doors, counters, ledgers and styles.
- **Existing save**: every section locks the first time the save is loaded with this version, and the merchants leave. Load it in a room that stays open. The
  configuration menu gives back what the save already had.
- **Planters of the chapels**: as built, they stand almost entirely inside the pier behind them. The styles for sale stand in front of it.
- The people who live in the castle are not tied to the sections: they may stand in front of the boards of a room they want to reach.
- Elyna Geles, the blacksmith of Skystone Castle, already trades in the armory, which is open from the start. She stays there for free.
- The sections entered from outside can be paid for before the castle is bought. The Guard House and the Stables then still
  need the key of the house, which comes with the castle.
- A section is all or nothing for now: its rooms are the finished ones of Skystone Castle.
- The plugin overrides the worldspace record of Skyrim, unchanged, because boards stand outside. A mod that edits this record
  must load after it, as with Skystone Castle itself.
