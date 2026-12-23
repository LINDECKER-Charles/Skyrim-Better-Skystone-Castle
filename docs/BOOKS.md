# Books of the Great Library

The Great Library has a place for each book of Skyrim and its three expansions: 618 titles on its 34 open bookcases, and 346 papers in six cabinets. Built from the records
and the models of the player's own game: no mod is needed, and none of its files are shipped. The unique books are not here, but in the
[Deep Armory](UNIQUE-ITEMS.md).

Requires [SKSE64](mods/skse64.md). Not tested in game yet.

## In game

- **Book return**, beside the desk: drop everything into it and close it. Each title that is missing goes to its shelf, each paper to its cabinet. Copies in excess and the books of other
  mods go to the **Spare Books**, to take away and sell. What is no book, belongs in the Deep Armory or is still needed by a quest comes back to the player.
- **An empty place** shows the book in glass. Activate it while carrying the book: *Place*.
- **A book on its shelf** opens when it is activated. Taking it from the reading screen takes it off the shelf.
- **Spell tomes stay closed**: opening one learns its spell and destroys it. They ask *Take it* or *Leave it* instead. So does the last state of *Power of the Elements*, for the same reason.
- **Register**, on the desk:
  - *Place my books*: one of each missing title that I carry, never what is worn, marked as a favorite or needed by a quest.
  - *Fetch from the wing*: all of *Books and Notes* and of the recipes of the [crafting wing](CRAFTING-WING.md), and from its bookcases of spell tomes only one of each title that is missing here.
  - *Count*: how many of each section. *Show or hide the missing*: their glass. *Take all back*: every book of the shelves.
- **Total**: Mod Configuration, *Castle Progress*. *Fill the Great Library*, under *Developer*, previews every shelf and gives nothing.

## What counts

| Section | Titles | In the total |
|---|---|---|
| Histories and Chronicles | 81 | 78 |
| Lands, Peoples and Beasts | 53 | 53 |
| Dwemer, Scrolls and Learning | 36 | 26 |
| Gods and Daedra | 57 | 57 |
| Songs, Theatre and Riddles | 24 | 22 |
| Tales and Novels | 85 | 84 |
| The Eighteen Skills | 61 | 61 |
| Journals and Diaries | 112 | 108 |
| Spell Tomes: Alteration, Conjuration, Destruction, Illusion, Restoration | 17, 28, 25, 16, 23 | 15, 24, 24, 15, 22 |
| **All** | **618** | **589** |

- **One place per title and text.** Six titles have several records with the same use: any of them fills the place, and the one that was put there is what comes back.
  Books that share a name and not a text have a place each, told apart by where they lie: *Journal (Harmugstahl)*.
- **29 titles have a place and do not count.** A quest takes 20 of them back; *Fire Storm* and *Bane of the Undead* are not known to be sold or found as tomes; and the game has a single copy of
  seven tomes, which is gone once read: *Dragonhide*, *Equilibrium*, *Hysteria*, *Flaming Familiar*, *Conjure Boneman*, *Conjure Mistman*, *Conjure Wrathman*. The total stays within reach of a save
  that has learned them.
- **Left out**: what no container, list, person or place of the game gives.
- **Papers** are filed and not shown: 93 notes, 85 recipes, 82 letters, 43 orders and contracts, 30 deeds and papers, 13 treasure maps.

## Reading from a shelf

The book on the shelf only has the look of the book: the real one is in a chest, out of sight. Reading opens a copy of it, which is deleted afterwards. Whoever takes
that copy keeps it, and the one of the chest is deleted instead: nothing leaves the bag of the player.

- **Skill books** teach their skill the first time that they are read, as anywhere else. The game keeps that on the record: neither the copy nor a second reading gives more.
- **13 books start something when read**, by a script of their quest: *Lost Legends*, *Boethiah's Proving*, *The Aetherium Wars* and others. They do so from the shelf too, as they would from the bag.

## When something goes wrong

**The register answers at once.** The game runs about a hundred instructions of a script per frame: going through the 618 titles takes seconds. So each chest keeps its own count as books come and
go, the register only adds seven numbers, and what a sorting has done is checked against the chests once the player has his answer. `The_register_opens_at_once` holds it to ten frames.

An item only ever moves from one container to another; only the copy opened by a reading is made, and one of the two deleted. A sorting that the player cuts short by saving, loading or closing the game leaves the rest in the
book return, and the next load finishes it. The simulation of `LibraryScriptTests` runs the scripts themselves on random contents, stops them at random calls, and counts every item.

Only what was in the container when the sorting began is moved. A sorting that was cut short waits until the container is closed.

**What a quest needs stays with the player**, in two lists. `0F0075`: what a quest marks as its own. `0F0077`: what a quest only looks for on him, in a line that is said to who carries it or in
an objective, without marking it; Papyrus Extender does not tell of these. Both hold for as long as the quest runs.

Measured in the simulation: 411 calls to the game for 300 different books, 1,011 for 300 books in three copies each. At one call a frame and 60 frames a second, 7 and 17 seconds, behind the
loading sign (an estimate).

## How it is made

| What | Where |
|---|---|
| The titles, their records, sections, series, and the papers | `tools/works/layouts/books.json`, read by `Books` |
| Places | The boards of the room. `BookPacker` gives each section its bookcases, and mixes on a board covers that lean, runs of spines and small piles; a trinket of the game (`keepsakes`) stands where a gap must stay. On the boards above the eyes, covers stand at the front and nothing is piled, so that each book can be pointed at from the floor. The replay stops when a section does not fit |
| Records | `BookWriter` |
| Books that stay where they are put, and their glass | `assets/meshes/BSC/Books`: recipes that copy the models of the game at build time. The glass keeps the relief of its book, with outlines stronger than its faces, and is see-through by itself: no script, no Papyrus Extender |
| Cabinets, book return, spare books | `assets/containers/Library*.json` |
| Scripts | `BSC_LibraryVault` (about a hundred titles each, the only source of truth), `BSC_LibraryBook`, `BSC_LibraryPlace`, `BSC_LibraryDrop`, `BSC_LibraryRegister`, `BSC_LibraryChest`, `BSC_Library` |

The FormIDs of a book come from its `key`: never change it. `"enabled": false` in `books.json` leaves the books out of a replay. **Empty the shelves before**: the chests go with them.

Looked up by FormID, never renumber: `0F0070` quest, `0F0071` chests, `0F0072` preview, `0F0073` where each book goes, `0F0074` spare books, `0F0075` quests that need a book,
`0F0076` book return, `0F0077` quests that look for a book without marking it. A record that was delivered in a chest never moves to another: `layouts/deliveredbooks.json` says which, chest by
chest, and only grows. The audit rule `books` checks that, holds the lists together, checks that no two books stand in each other, and that the register tells the numbers of the shelves.

## Not proven in game

- The look of some 600 pieces of glass side by side, seen through one another, and what they cost to draw. The room and its glass books are 1,027,000 triangles, of the 1,450,000 allowed.
- The time of a sorting.
- That a stolen, enchanted or renamed copy keeps its owner, enchantment and name when a script moves it. The scripts do nothing to change them.
- That a skill book teaches once, whichever copy is read: the game is known to mark the record, and nothing here depends on it.
- Whether `GetContainerForms` lists an item whose count fell to zero. The scripts do not depend on it for what they move, but a shelf could show a book that is gone until the next visit.
