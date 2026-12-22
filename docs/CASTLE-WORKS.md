# Castle works

Skystone Castle is **built piece by piece**. At the start the player has the throne room, the armory and the display hall that lead
to the [Collection Hall](mods/collections.md) and to the [Crafting wing](CRAFTING-WING.md). Everything else is boarded up until it is paid for.

**Rule of the project: a room exists because it does something.** What was only there to be looked at has a job now, or is closed.
Who works and lives in the castle, and what each room does, is on its own page: [the household](HOUSEHOLD.md).

**Walk up to the boards across a door, press the activation key, and pay to have the section built.**

Not tested in game yet.

## Sections

| Section | Price | What it is for | Boards stand |
|---|---|---|---|
| Company Hall | 4,000 | Hire people, invite guests, keep the accounts | Middle door of the east wall of the throne room |
| Dining Hall | 15,000 | Order meals, take a bath, study in the library | South door of the throne room |
| West Guest Rooms, East Guest Rooms | 4,000 each | Five guests each, who pay rent, eat, drink and leave gifts | Both sides of the baths of the Dining Hall |
| Private Chambers | 12,000 | Beds and storage for the player and the children | North-east and south-east doors of the throne room, garden door on the garden side |
| Underkeep | 10,000 | Send adventurers on expeditions, six beds | Trapdoor of the throne room |
| Garden | 8,000 | A basket of produce every day | In the corridor of the Private Chambers, which is the only way there, and on its terrace |
| Guard House | 8,000 | Training with the captain, beds of the guards | Outside |
| Stables | 3,000 | Carriage to the nine holds | Outside |
| Gatehouse | 2,500 | Settle a bounty in any hold | Outside |
| VIP Quarters | 6,000 | [Beds for twenty followers](HOUSEHOLD.md#vip-quarters), sent there from anywhere | East end of the armory, where the way to the pool was |

Price of all the sections: 76,500 gold. The price of the castle itself (60,000 gold, the sign at its door) is the one of Skystone Castle. It did not change.

**Closed for good**: the pool behind the armory with its cave, the three alcoves of the armory's old workshop, and the jail. Nothing in them was of any use. The door of the VIP
Quarters stands where the way to the pool was, and the door of the jail is a plain one behind a grate. No reference of Skystone Castle is deleted, so this can be undone.

## Merchants of the crafting wing

The six merchants of the crafting wing do not come with it. A **contract** lies on each empty counter: activate it to hire.
The stations, the sorting chest and the registers work without a merchant.

| Merchant | Price |
|---|---|
| Enchanter (Ilmarwen) | 3,000 |
| Treasurer (Mirabeth) | 2,500 |
| Smith (Gorzhak), Armorer (Cassida) | 2,000 each |
| Apothecary (Thalorin) | 1,500 |
| Cook (Hrodvar) | 1,000 |

## Decorations

Decorations are sold in one room, the **showroom**, for the whole castle at once. Its door is in the north alcove of the entrance corridor,
before the throne room. Ten stands show one kind of decoration each, on a real display, with a ledger in front of it.

1. Activate the ledger of a stand and pay for the kind. Its pieces appear in every room of the castle.
2. Activate it again to change the style, as often as wanted, for free.

| Kind | Price | Styles besides *As built* | Can be removed |
|---|---|---|---|
| Banners and shields | 3,000 | Red, blue, green, black | Yes |
| Chandeliers | 2,500 | Snow elf, horn, iron ring, two iron rings | No: they light the rooms, and are there from the start |
| Paintings and trophies | 2,500 | Wilderness, moon and ice, towers and fires | Yes |
| Carpets | 2,000 | Red, blue, green | Yes |
| Plants and ivy | 2,000 | | Yes |
| Books and scrolls | 2,000 | | Yes |
| Tableware and food | 1,500 | Gilded | Yes |
| Bottles and curiosities | 1,500 | | Yes |
| Candles | 1,200 | | Yes |
| Pottery and baskets | 1,200 | | Yes |

Until a kind is paid for, the castle goes without it. Furniture, containers, racks, lamps and crafting stations are never decorations: they stay.
So does the light of the candles, or some corners would be too dark. What grows in a pot comes and goes with it.
Carpets, banners, chandeliers and plants also cover the Collection Hall and the crafting wing.

## Configuration menu

Needs [SkyUI](mods/skyui.md). Its pages are development tools: they are not meant for a normal game.

- **Developer**: *Everything is free* sets every price to 0. *Fill the Collection Hall* is described with the
  [collections](mods/collections.md).
- **Castle Progress**: one box per section, merchant and kind of decoration. Ticking a box gives it, clearing it takes it back.
  *Own everything* and *Start over* do it for the whole castle, *Take all back* for one list.
- **Castle Progress**, *Skystone Castle*: the purchase of the castle itself. Ticking it gives the key and the deed and removes the sign; clearing it takes
  both back from the player and puts the castle on sale again. Only at the gate, where the sign stands: it is greyed out elsewhere.
- **Staff**: one box per person for hire. Someone who needs a section comes once it is built: the box stays clear until then, and a second click cancels.

- **VIP Quarters**: whose bed is whose. Select a bed to end the stay of its owner.

Changes apply when the menu closes. Gold is never given back.

## How it works

One global variable per purchase (`BSC_Owns...`, 0 or 1) is the only record of what is owned. Everything visible is worked out
from it by `Apply`, so buying, taking back and starting over all do the same two things: write the global, then apply. The style
of a kind of decoration is kept by its script.

| Script | Role |
|---|---|
| [`BSC_Purchase`](../scripts/Source/BSC_Purchase.psc) | Price, offer, payment, and the marker that shows what was bought |
| [`BSC_Section`](../scripts/Source/BSC_Section.psc), [`BSC_VipSection`](../scripts/Source/BSC_VipSection.psc) | A purchase that also blocks the doors that load the section. The second one also opens the VIP Quarters to the followers |
| [`BSC_Merchant`](../scripts/Source/BSC_Merchant.psc) | A purchase that also brings in a merchant |
| [`BSC_DecorKind`](../scripts/Source/BSC_DecorKind.psc), [`BSC_DecorStand`](../scripts/Source/BSC_DecorStand.psc) | A kind of decoration with its styles, and its ledger in the showroom |
| [`BSC_WorksOffer`](../scripts/Source/BSC_WorksOffer.psc) | What the player activates: boards and contracts of the wing |
| [`BSC_Works`](../scripts/Source/BSC_Works.psc), [`BSC_WorksLoader`](../scripts/Source/BSC_WorksLoader.psc) | The quest that lists every purchase, and applies them when a game is loaded |

Boards and contracts have the marker of their purchase as *enable parent*, with the opposite state. They stand without any
script having run, and go when the marker is enabled. The pieces of a style follow its marker the usual way.

## Records

New records start at FormID `020000`. They are written by [`tools/works`](../tools/works/README.md), which can replay them on a
plugin whose rooms have changed.

| Record | Role |
|---|---|
| `BSC_WorksQuest` | Lists of the sections, merchants and kinds of decoration. `BSC_Works` looks it up by FormID: never renumber it |
| `BSC_Section<Name>Ref`, `BSC_Merchant<Name>Ref`, `BSC_Decor<Kind>Ref` | One marker per purchase, holds its script. In the Collection Hall, west of the walls |
| `BSC_Showroom`, `BSC_VipQuarters` | Cells of the ten stands and of the beds of the followers |
| `BSC_...Marker` | Enable parent of what the purchase shows or clears away |
| `BSC_Owns...`, `BSC_AllFree` | Global variables |
| `BSC_Offer...`, `BSC_Menu...` | Messages. The price in the text comes from the script |
| `BSC_Boards<Section>`, `BSC_Contract<Merchant>` | Activators |

**Never delete the markers in the Creation Kit** (the rows of X outside the west wall of the Collection Hall and of the wing): they hold
the purchases. **To change a price or add a style**: edit the catalogue of [`tools/works`](../tools/works/README.md), then run it.

## Limits

- Not tested in game. Checked outside the game: links and script properties of every record, which rooms stay reachable for each
  section left closed, how every piece is placed (floating, leaning, showing its back, sunk into another), once per style.
- **Existing save**: every section locks the first time the save is loaded with this version, the merchants and the people of the castle leave, and the
  decorations go. Load it in a room that stays open. The configuration menu gives back what the save already had.
  Take your things out of the Armory Pool, of the jail and of the armory's alcoves (three chests, a strong box, two satchels, three
  soul gems and an iron helmet) before updating: they are closed for good.
- The sections entered from outside can be paid for before the castle is bought. The Guard House and the Stables then still
  need the key of the house, which comes with the castle.
- The plugin overrides the worldspace record of Skyrim, unchanged, because boards stand outside. A mod that edits this record
  must load after it, as with Skystone Castle itself.
- The navigation meshes of the four rooms of this mod (Collection Hall, crafting wing, showroom, VIP Quarters) are written by
  [`tools/navmesh`](../tools/navmesh/README.md), not by the Creation Kit. Checked against the meshes of the game, not seen in game. After a change of
  furniture in one of these rooms, run `tools/navmesh.ps1` again: `tools/test.ps1` fails until it is done.
- A mod that changes the same pieces of Skystone Castle conflicts with ours: its decorations, and the furniture of the rooms that were rebuilt.
