# Books of the Great Library

The Great Library has a place for each book of Skyrim and its three expansions: 618 titles on its 34 open bookcases, and 346 papers in six cabinets. Built from the records
and the models of the player's own game: no mod is needed, and none of its files are shipped. The unique books are not here, but in the
[Deep Armory](UNIQUE-ITEMS.md).

Requires [SKSE64](mods/skse64.md). Not tested in game yet.

## In game

- **Book return**, beside the desk: drop everything into it and close it. Each title that is missing goes to its shelf, each paper to its cabinet. Copies in excess and the books of other
  mods go to the **Spare Books**, to take away and sell. What is no book, is shown in the Deep Armory or in the [Collection Hall](mods/collections.md), or is still needed by a quest comes back to the player.
  While it sorts, books rise from it one after another and fade (see [what shows while it sorts](CRAFTING-WING.md#what-shows-while-it-sorts)).
- **An empty place** shows the book in glass. Activate it while carrying the book: *Place*.
- **A book on its shelf** opens when it is activated. Taking it from the reading screen takes it off the shelf.
- **Spell tomes stay closed**: opening one learns its spell and destroys it. They ask *Take it* or *Leave it* instead. So does the last state of *Power of the Elements*, for the same reason.
- **Register**, on the desk:
  - *Place all my books*: every book and paper that I carry, sorted as the book return does. [What stays with me](#what-stays-with-the-player) is told at the end, with the reasons.
  - *Only the missing ones*: one of each missing title that I carry; I keep my duplicates. Never what is worn, marked as a favorite or needed by a quest.
  - *Fetch from the wing*: all of *Books and Notes* and of the recipes of the [crafting wing](CRAFTING-WING.md), and from its bookcases of spell tomes only one of each title that is missing here. What another room shows stays there.
  - *More...*: *Count the titles*, by section. *Show or hide the missing*: the books themselves instead of their glass, a preview that gives nothing. *Take all back*: every book of the shelves.
- **Total**: Mod Configuration, *Overview*, and by section on the page *Collections*; the papers have a line of their own on both.

### What stays with the player

He chooses what he drops in the book return. *Place all my books* goes through his whole bag instead, so it leaves him more:

| Left in the bag | Why |
|---|---|
| What a quest needs, favorites, what is worn | As everywhere in the castle |
| Books of the Deep Armory, and of the [collections](mods/collections.md) that are installed | They have a place there. The book return hands them back too |
| Spell tomes of other mods whose spell he does not know | The spare books are there to be sold, and nothing else would keep this one |
| The deed of the castle | It is no reading, and the spare books are there to be sold. The book return hands it back too |
| Without [Papyrus Extender](mods/papyrus-extender.md): books of other mods | Nothing tells whether a quest marks them. The book return takes them |

Every other copy goes: notes, letters, recipes, maps and journals are filed as in the book return. A spell tome of the game goes to its shelf, closed, read or not, and its duplicates to the spare books: the one of
the shelf can be taken back. Nothing is ever opened, so no spell is learned. A treasure map can go: in the scripts of the game, its chest appears once the player has received the map, and does not ask for it again.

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

## The shelves beside the Dining Hall

The library of the Dining Hall has 80 empty shelves of the castle, with room for 880 books. The **Bookshelf Register**, on the lectern beside the reading desk, fills them with the
**Spare Books** of the Great Library:

- *Fill the shelves*: one copy of each title first, then the second ones, from the bookcase nearest to the lectern. The books that the player put there himself stay where they are.
- *Send them all back*: **every** book of these shelves joins the spare ones, his own too: a shelf does not know who filled it. The menu says so.

The menu tells how many spare books and how many free places there are. Papers stay in the chest, since a sheet has no back to show; so do the deed of the castle and what a quest needs. The shelves
are still those of the game: open one to add or take books, or take a book that stands there.

The player may walk away: the shelf at hand is finished, and the rest waits until he asks again.

**No book is lost** in the simulation. A book leaves its chest in one move and what stands on the shelf is only a copy, made after the move and taken off after the way back. When a job is cut short, a watch takes up the shelf
that was left, and each shelf is checked against what it really holds before it is filled. `StudyShelfScriptTests` runs the scripts with the shelves of the game and with those of the unofficial patch, cuts them at random
moments, opens shelves and takes books meanwhile, and counts every book.

The shelves of the game have one trap: a copy that goes while its shelf still holds that title takes the book with it, to nowhere, unless the triggers of the shelf sleep. The script of the shelf puts them to sleep while the
player has it open, and `BSC_ShelfHand` never touches them: waking them then loses the whole shelf. It asks the shelf itself, not its list, before it takes a copy off, and when he opened a shelf meanwhile it lets that end
before it leaves. One thing is taken for granted: that nobody puts a book on a shelf within a sixth of a second of opening it. The script of the shelf may still be answering for a copy of that title that has just gone.

**Time**: in the simulation, at 60 frames a second, the first books stand after 0.8 seconds.

| Books | Fill | Send back |
|---|---|---|
| 100 | 3 s | 3 s |
| 400 | 6 s | 8 s |
| 880 | 14 s | 15 s |

Eight scripts share the shelves, since the game answers a script about once per frame. That it answers eight of them in the same frame is what these numbers take for granted: with one at a time,
880 books would take a minute and a half.

**Weight**: each book that stands there is one more object that the save keeps, about 100 bytes: some 90 KB for 880 (an estimate, not measured). The room already has 5,831 objects. Sending the books back removes them.

## When something goes wrong

**The register answers at once.** The game runs about a hundred instructions of a script per frame: going through the 618 titles takes seconds. So each chest keeps its own count as books come and
go, the register only adds seven numbers, and what a sorting has done is checked against the chests once the player has his answer. `The_register_opens_at_once` holds it to ten frames.

**A bag of three hundred things** costs one question to the game, then five for each kind of book: is it a favorite, is it worn, how many, one to the shelf, the others to the spare books. What is no book costs none. In the
simulation: half a second without a book, 7 seconds with 60 titles in three copies each, 32 with 300, at 60 frames a second and behind the loading sign (an estimate). `A_full_bag_does_not_take_for_ever` holds it.
When a load cuts it, the rest is still in the bag: press again.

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
| Shelves beside the Dining Hall | `StudyShelvesWriter`. Scripts: `BSC_StudyRegister` (the menu), `BSC_StudyShelves` (which shelf and which book come next), `BSC_ShelfHand` (one shelf at a time) |

The FormIDs of a book come from its `key`: never change it. `"enabled": false` in `books.json` leaves the books out of a replay. **Empty the shelves before**: the chests go with them.

Looked up by FormID, never renumber: `0F0070` quest, `0F0071` chests, `0F0072` preview, `0F0073` where each book goes, `0F0074` spare books, `0F0075` quests that need a book,
`0F0076` book return, `0F0077` quests that look for a book without marking it, `0F0310` second menu of the register. For the shelves beside the Dining Hall, `0F0370` what leads the work,
`0F0371` the shelves in the order that they fill, `0F0372` those who fill them, `0F0373` the books without the papers; `0F0374` to `0F037F` are kept for them. A record that was delivered in a chest never moves to another: `layouts/deliveredbooks.json` says which, chest by
chest, and only grows. The audit rule `books` checks that, holds the lists together, checks that no two books stand in each other, that the register tells the numbers of the shelves, and that its buttons are those that
its script answers to: `BookWriter.MenuButtons` and `MoreButtons`, which the tests press by name.
The rule `shelves of the study` holds the lists of the shelves beside the Dining Hall to what the castle has there.

## Not proven in game

- The look of some 600 pieces of glass side by side, seen through one another, and what they cost to draw. The room and its glass books are 1,027,000 triangles, of the 1,450,000 allowed.
- The time of a sorting, and of filling the shelves beside the Dining Hall.
- That the books stand well on those shelves: the game places them itself, as when the player fills a shelf, and a thick one may touch its neighbour.
- Whether a quest of another mod looks for a book on the player without marking it: only those of the game are known (`0F0077`). Such a book goes to the spare ones, and waits there.
- That a stolen, enchanted or renamed copy keeps its owner, enchantment and name when a script moves it. The scripts do nothing to change them.
- That a skill book teaches once, whichever copy is read: the game is known to mark the record, and nothing here depends on it.
- Whether `GetContainerForms` lists an item whose count fell to zero. The scripts do not depend on it for what they move, but a shelf could show a book that is gone until the next visit.
