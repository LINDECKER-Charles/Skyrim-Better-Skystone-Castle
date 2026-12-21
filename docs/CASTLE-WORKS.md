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

## Decorations of the Collection Hall

The **Decoration Ledger** is on the lectern left of the entrance. Choose what to change, then a style. A style is paid for
once; after that the player switches back to it at will.

| Part of the hall | Free | For sale |
|---|---|---|
| Carpets | Red (start), none | Blue, green: 500 each |
| Banners | All colors (start), none | Black, red, blue, green: 750 each |
| Between the displays | Planters (start), nothing | Glazed ferns 750, candelabras 1,000, statues of Mara 2,000 |

## Configuration menu

Needs [SkyUI](mods/skyui.md). Both pages are development tools: they are not meant for a normal game.

- **Developer**: *Everything is free* sets every price above to 0. *Fill the Collection Hall* is described with the
  [collections](mods/collections.md).
- **Castle Progress**: one box per section, merchant and decoration. Ticking a box gives it, clearing it takes it back.
  *Own everything* and *Start over* do it for the whole castle.

Changes apply when the menu closes. Gold is never given back.

## How it works

One global variable per purchase (`BSC_Owns...`, 0 or 1) is the only record of what is owned. Everything visible is worked out
from it by `Apply`, so buying, taking back and starting over all do the same two things: write the global, then apply.

| Script | Role |
|---|---|
| [`BSC_Purchase`](../scripts/Source/BSC_Purchase.psc) | Price, offer, payment, and the marker that shows what was bought |
| [`BSC_Section`](../scripts/Source/BSC_Section.psc) | A purchase that also blocks the doors that load the section |
| [`BSC_Merchant`](../scripts/Source/BSC_Merchant.psc) | A purchase that also brings in a merchant |
| [`BSC_Decor`](../scripts/Source/BSC_Decor.psc), [`BSC_DecorSlot`](../scripts/Source/BSC_DecorSlot.psc) | A style, and the part of the hall that shows one style at a time |
| [`BSC_WorksOffer`](../scripts/Source/BSC_WorksOffer.psc), [`BSC_DecorRegister`](../scripts/Source/BSC_DecorRegister.psc) | What the player activates: boards and contracts, ledger |
| [`BSC_Works`](../scripts/Source/BSC_Works.psc), [`BSC_WorksLoader`](../scripts/Source/BSC_WorksLoader.psc) | The quest that lists every purchase, and applies them when a game is loaded |

Boards and contracts have the marker of their purchase as *enable parent*, with the opposite state. They stand without any
script having run, and go when the marker is enabled. The pieces of a style follow its marker the usual way.

## Records

New records start at FormID `020000`.

| Record | Role |
|---|---|
| `BSC_WorksQuest` | Lists of the sections, merchants, styles and slots. `BSC_Works` looks it up by FormID: never renumber it |
| `BSC_Section<Name>Ref`, `BSC_Merchant<Name>Ref`, `BSC_<Style>Ref` | One marker per purchase, holds its script. In the Collection Hall, west of the walls |
| `BSC_...Marker` | Enable parent of what the purchase shows or clears away |
| `BSC_Owns...`, `BSC_Chosen<Slot>`, `BSC_AllFree` | Global variables |
| `BSC_Offer...`, `BSC_Menu...` | Messages. The price in the text comes from the script |
| `BSC_Boards<Section>`, `BSC_Contract<Merchant>` | Activators |

**Never delete the markers of the Collection Hall in the Creation Kit** (the rows of X outside its west wall): they hold the purchases, and
every section, merchant and style depends on them. Boards, contracts and decorations can be moved freely.

**To add a section or a style in the Creation Kit**: duplicate a marker pair, its global and its offer, set the enable parent of the
new pieces, then add the new reference to `BSC_WorksQuest` (and to its slot for a style, with a button in the menu message).

## Limits

- Not tested in game. Checked outside the game: links and script properties of every record, which rooms stay reachable for each
  section left closed, and pictures of every door, counter and style.
- **Existing save**: every section locks the first time the save is loaded with this version, and the merchants leave. Load it in a room that stays open. The
  configuration menu gives back what the save already had.
- The people who live in the castle are not tied to the sections: they may stand in front of the boards of a room they want to reach.
- Elyna Geles, the blacksmith of Skystone Castle, already trades in the armory, which is open from the start. She stays there for free.
- The sections entered from outside can be paid for before the castle is bought. The Guard House and the Stables then still
  need the key of the house, which comes with the castle.
- A section is all or nothing for now: its rooms are the finished ones of Skystone Castle.
- The plugin overrides the worldspace record of Skyrim, unchanged, because boards stand outside. A mod that edits this record
  must load after it, as with Skystone Castle itself.
