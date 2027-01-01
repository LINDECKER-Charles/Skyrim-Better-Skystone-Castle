# Unique items

![Places of the Deep Armory for claws, masks, armor and Daedric artifacts](images/unique-items.jpg)

The [Deep Armory](DEEP-ARMORY.md) has a place of its own for each unique item of Skyrim and its three expansions: 335 places in twelve sections, 26 suits among them.
Built from the records and the models of the player's own game: no mod is needed, and none of its files are shipped. The items of other mods stay in the
[Collection Hall](mods/collections.md).

Not tested in game yet. [Which item goes where](ARMORY-SECTIONS.md), [the plan of the room](ARMORY-PLAN.md).

## In game

- **An empty place** shows a glass cast of what is missing. Activate it while carrying the item: *Place Dawnbreaker*. Activate the piece to take it back; a book opens instead.
  Without the item, a box says [where to look for it](HINTS.md).
- **What was placed is what comes back**, tempered and enchanted as it was. An item that exists in several levels has one place, and any level fills it.
- **Register of the Whole Armory**, on the lectern between the door and the stair: *Place everything I carry* fills the places of all the sections at once, then says how many went where and what stayed.
  It also tells how far each section is, and shows or hides every missing piece.
- **Register** of each section: place everything I carry for it, take everything back, how far it is. *Place everything* leaves what is worn,
  marked as a favorite or needed by a quest.
- **Suits** stand whole. Each piece can be placed by itself, and pointed at by itself; the foot of the suit places or takes back all of them.
- **Total**: Mod Configuration, *Overview*, and by part on the page *Collections*.

## What counts

| Case | Place | Total |
|---|---|---|
| Item | One | One |
| A choice that a quest gives, such as the Ring of the Beast or that of the Erudite | One each | One for the choice, once either side is complete |
| Wanted elsewhere too, such as the Falmer eyes, a mask or a claw: 57 items | One, for the original or its [replica](REPLICAS.md) | One: the workbench makes the replica as soon as the player has the original |
| Taken back by its quest, such as the Skeleton Key: 13 items | One, for the original or its [replica](REPLICAS.md) | One: the workbench of the room makes the replica once the quest took the original |

The total is 320. The Oghma Infinium and Jarrin Root are destroyed by using them: their empty places warn the player.

## What a quest still needs

`RemoveItem` takes a quest item without a word, so the scripts ask first. With [Papyrus Extender](mods/papyrus-extender.md), they read the mark that the inventory of
the game goes by. Without it, an item is needed while one of the quests that can mark it runs: `tools/works` reads those quests from the masters (`QuestMarks`).
By hand, the item of a completed quest may go: some quests, as the one of the Attunement Sphere, never take their mark off. The register always leaves it.

## The chests

Six chests hold the pieces, by the people that the items come from: `stratum` in the layout, `men`, `nord`, `elves`, `night`, `dragon`, `daedra`. **An item never changes chest**: a save holds it there.
The section (`theme`) only says where its piece stands and which register serves it, so it may change from one version to the next.

## How it is made

| What | Where |
|---|---|
| The items: records, part, suit, choice, how each one is held up | `tools/works/layouts/uniques.json` |
| Places | The bays of the [room](DEEP-ARMORY.md#how-it-is-made). `UniquePacker` shares them out, and the replay stops with a list when something has none |
| Records | `UniqueWriter` |
| Models without blood nor scabbard, and the suits as they are worn: wood of the game's mannequins where they leave skin bare, one collision box per piece | `assets/meshes/BSC/Uniques`: recipes that copy the models of the game at build time |
| Scripts | `BSC_SectionRegister` (a section, whatever chests hold its pieces), `BSC_UniqueVault` (a chest, the only source of truth), `BSC_UniqueSpot`, `BSC_UniqueLedger`, `BSC_UniqueMaster` (the whole room), `BSC_UniqueSuit`, `BSC_ReplicaPiece`, `BSC_Uniques`, `BSC_QuestItems` |

`"optional": true` leaves an item out of the total; nothing uses it since the replicas exist. `"enabled": false` in `uniques.json` leaves the whole collection out of a replay. **Empty every chest before**: they go with it.

`BSC_UniqueEveryRecord` lists every record that has a place, all parts together: the register of the whole room asks it whether the player carries any. The audit rule
`registers of a whole room` compares it with the chests.

Looked up by FormID, never renumber: `0F0050` quest, `0F0051` chests, `0F0052` preview, `0F03B0` registers of the sections, `0F0053` quests that need an item, `0F0054` and `0F0055` templates of the glass.
The audit rule `unique items` holds the lists together, and `tools/scenery.ps1` checks that each cast can be glass.

To look at the collection without a replay: `works poses` (every item as it is held), `works bays` (what each bay holds) and `works armoryplan` (what breaks the plan of the room), described in
[`Program.cs`](../tools/works/Program.cs).
