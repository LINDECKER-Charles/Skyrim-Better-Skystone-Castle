# Where to find what is missing

An empty place of the [Deep Armory](DEEP-ARMORY.md) or of the [Collection Hall](mods/collections.md) tells the player where its piece is, when he activates it without carrying it. So does the dull shard of a
[Skyshard](mods/skyshards.md) that is still to be found.

Not tested in game yet.

## In game

- A box opens, with the name of the piece as its title: *I do not carry it*, then where to look: a place and its hold, a quest, or who to see.
- It also says what may happen to the piece: its level is set when it is taken, a quest gives this one or another one, using it destroys it, or a [replica](REPLICAS.md) can stand for it.
- It never tells how a story ends. A piece that the plugins do not place anywhere has a text that admits it.
- The books of the [Great Library](GREAT-LIBRARY.md) keep the short line of before: see [below](#what-has-no-hint).

## The texts

`tools/works/layouts/hints/Uniques.json` for the 335 unique items, by their key in `uniques.json`, and one file for each patch, by the FormID of the piece in its mod, or by the name of the Skyshard on our map.

| Field | |
|---|---|
| `text` | One or two sentences in English, 220 characters at most, plain ASCII, no percent sign: the game reads a number there |
| `from` | Where that was read: the record, the script, or the page of UESP. Nothing is there without it |
| `unknown` | The plugins do not say where the piece is, and neither does the text |
| `number` | In a patch: gives the message its FormID. **Never changes once delivered**; a new piece takes the next one |

The texts are ours. None is copied from a wiki, a book or the page of a mod.

**To add a piece**: give it a line in the file of its collection. The works stop at a piece without a hint, and `HintTests` compares each file with the pieces of its collection.

### Reading the plugins

`works whereabouts <output> <file that names the items> <plugins>...` follows every record that names an item: the references in the world with their cell, their hold and the nearest places of the map, the containers, the
people, the leveled lists, the aliases of the quests, the properties of the scripts. It writes facts, never sentences: the texts are written from them. Give it the master files in load order, then the plugin of the mod.

## How it is made

A save keeps, for ever, the message that a place was first given. So no place has a new property:

1. The marker of the chest (`..._ChestSpot`) leads to a new marker, `..._HintList`, by a link with a keyword of its own, `BSC_HintLink` (`0F04A0`). Its plain link belongs to `BSC_HiddenShapes`.
2. That marker holds the list of the messages, **in the order of the `Items` of the chest** (`BSC_HintList`).
3. An empty place asks `BSC_Hints`, only once it knows that the player does not carry the piece. Without an answer, as with a patch older than the plugin, it says what it always said.

The map of the Skyshards has no chest: `BSC_Hints` looks up two lists of the patch by their numbers, `000900` the places of the missing shards and `000901` their hints.

`Hints.cs` writes the records. In a patch, the FormIDs start at `first`: the list, the marker, then the messages by their `number`. The works write them again at each replay, into the patches made by hand too, and an unchanged text
changes nothing. The audit rule `hints of the empty places` compares each list with its chest.

## What has no hint

The Great Library has 618 books and 346 notes. Most of them lie on many shelves, or in one drawer of one quest: 964 more texts to write, to source and to read again. Its empty places still say that the book is not carried.
