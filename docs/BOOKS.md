# Books of the Great Library

The Great Library has a place for each book of Skyrim and its three expansions: 618 titles on 46 bookcases, and 346 papers in six cabinets. Built from the records
and the models of the player's own game: no mod is needed, and none of its files are shipped. The unique books are not here, but in the
[Deep Armory](UNIQUE-ITEMS.md).

Requires [SKSE64](mods/skse64.md). Not tested in game yet.

## In game

- **Book return**, beside the desk: drop everything into it and close it. Each title that is missing goes to its shelf, each paper to its cabinet. Copies in excess and the books of other
  mods go to the **Spare Books**, to take away and sell. What is no book, belongs in the Deep Armory or is still needed by a quest comes back to the player.
- **An empty place** shows the book in glass. Activate it while carrying the book: *Place*.
- **A book on its shelf** opens when it is activated. Taking it from the reading screen takes it off the shelf.
- **Spell tomes stay closed**: opening one learns its spell and destroys it. They ask *Take it* or *Leave it* instead. So does the last state of *Power of the Elements*, for the same reason.
- **Register**, on the desk: place what I carry (one of each missing title, never what is worn, marked as a favorite or needed by a quest), bring the books of the
  [crafting wing](CRAFTING-WING.md), how many of each section, show or hide the missing ones, take every book back.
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
| Spell Tomes: Alteration, Conjuration, Destruction, Illusion, Restoration | 17, 28, 25, 16, 23 | 17, 28, 24, 16, 22 |
| **All** | **618** | **596** |

- **One place per title and text.** Six titles have several records with the same use: any of them fills the place, and the one that was put there is what comes back.
  Books that share a name and not a text have a place each, told apart by where they lie: *Journal (Harmugstahl)*.
- **22 titles have a place and do not count.** A quest takes 20 of them back; *Fire Storm* and *Bane of the Undead* are not known to be sold or found as tomes.
- **Left out**: what no container, list, person or place of the game gives.
- **Papers** are filed and not shown: 93 notes, 85 recipes, 82 letters, 43 orders and contracts, 30 deeds and papers, 13 treasure maps.

## Reading from a shelf

The book on the shelf only has the look of the book: the real one is in a chest, out of sight. Reading opens a copy of it, which is deleted afterwards.

- **Skill books** teach their skill the first time that they are read, as anywhere else. The game keeps that on the record: neither the copy nor a second reading gives more.
- **13 books start something when read**, by a script of their quest: *Lost Legends*, *Boethiah's Proving*, *The Aetherium Wars* and others. They do so from the shelf too, as they would from the bag.

## When something goes wrong

An item only ever moves from one container to another: none is made or destroyed. A sorting that the player cuts short by saving, loading or closing the game leaves the rest in the
book return, and the next load finishes it. The simulation of `LibraryScriptTests` runs the scripts themselves on random contents, stops them at random calls, and counts every item.

Sorting costs one call to the game per book, and fewer than 200 for the rest: about ten seconds for 300 books, behind the loading sign (an estimate, at 60 frames a second).

## How it is made

| What | Where |
|---|---|
| The titles, their records, sections, series, and the papers | `tools/works/layouts/books.json`, read by `Books` |
| Places | The boards of the room. `BookPacker` gives each section its bookcases: covers out and leaning, long series spine to spine, a pile now and then. The replay stops when a section does not fit |
| Records | `BookWriter` |
| Books that stay where they are put, and their glass | `assets/meshes/BSC/Books`: recipes that copy the models of the game at build time. The glass is see-through by itself: no script, no Papyrus Extender |
| Cabinets, book return, spare books | `assets/containers/Library*.json` |
| Scripts | `BSC_LibraryVault` (about a hundred titles each, the only source of truth), `BSC_LibraryBook`, `BSC_LibraryPlace`, `BSC_LibraryDrop`, `BSC_LibraryRegister`, `BSC_LibraryChest`, `BSC_Library` |

The FormIDs of a book come from its `key`: never change it. `"enabled": false` in `books.json` leaves the books out of a replay. **Empty the shelves before**: the chests go with them.

Looked up by FormID, never renumber: `0F0070` quest, `0F0071` chests, `0F0072` preview, `0F0073` where each book goes, `0F0074` spare books, `0F0075` quests that need a book,
`0F0076` book return. The audit rule `books` holds the lists together, checks that no two books stand in each other, and that the register tells the numbers of the shelves.

## Not proven in game

- The look of some 600 pieces of glass side by side, seen through one another, and what they cost to draw. The room and its books are 722,000 triangles.
- The time of a sorting.
- That a skill book teaches once, whichever copy is read: the game is known to mark the record, and nothing here depends on it.
- Whether `GetContainerForms` lists an item whose count fell to zero. The scripts do not depend on it for what they move, but a shelf could show a book that is gone until the next visit.
