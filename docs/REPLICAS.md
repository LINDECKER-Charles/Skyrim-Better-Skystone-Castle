# Replicas

Some unique items never stay with the player: a quest takes them back, uses them up or gives them away. The Skeleton Key is the best known. Once its quest has taken such an item,
the **Replica Workbench** of the [Deep Armory](DEEP-ARMORY.md) makes a copy of it, and the copy fills its place in the [collection](UNIQUE-ITEMS.md).

Not tested in game yet.

## In game

The bench stands under the gallery, at the south end of the lower hall. It opens the crafting menu of the game, with only its own recipes.

- **A recipe shows** once the quest has taken the item, and while neither the original nor a replica is on the player or on display. An empty menu means that nothing is lost yet, or
  that everything lost is replaced. A quest finished before the mod was installed counts: the game remembers its stages.
- **A replica** looks like the original and has none of its powers: the Skeleton Key breaks no rule of lockpicking, the Jagged Crown is a modest helmet. It is worth less than its materials,
  and no quest looks at it.
- **Its place** in the Deep Armory takes the original or the replica, shows the same piece and counts the same. The name of the piece says which one it is.
- **The original goes first.** With both at hand, the original is placed. *Place every piece I carry* puts it in the place of a replica that is already there, and hands the replica back.

| What the player does | What happens |
|---|---|
| Takes the replica back | It comes back as it was; the place is empty again. No new recipe while it is carried |
| Drops, sells or loses it, or stores it in another chest | The recipe shows again: another one can be made |
| Puts the original and the replica in the chest by hand | One piece, one point. Taking it back gives the original first, then the replica |
| Dies, or loads an older save | As for any item: the save says what was made |
| Never does the quest, or keeps the item by leaving the quest unfinished | No recipe. The original can fill the place while no quest needs it |
| Removes the mod | The replicas go with it. Materials are not given back |

## The items

"Lost at" is the stage that the recipe waits for: any one of them, in any of the quests.

| Item | Quest | Lost at | What takes it | Materials |
|---|---|---|---|---|
| Jagged Crown | The Jagged Crown: `CW02A` (Legion) or `CW02B` (Stormcloaks) | 190 or 220 | Stage fragments of both quests: 190 gives it to the leader of that side, 220 to the other one | 3 Sabre Cat Teeth, Steel Ingot, Leather Strips |
| Skeleton Key | Darkness Returns, `TG09` | 45 | `TG09PedestalScript`: sets 45, then removes the key | Corundum Ingot, Charcoal |
| Stone of Barenziah | No Stone Unturned, `TGCrown` | 200 | Fragment of 200, `TGCrownQuestScript.CleanUp()`: the 24 stones | Amethyst, Corundum Ingot |
| Crown of Barenziah | No Stone Unturned, `TGCrown` | 200 | The same `CleanUp()` | Gold Ingot, Amethyst |
| Potema's Skull | The Wolf Queen Awakened, `MS06` | 170 or 250 | Styrr, dialogue `09E008`; the two lines that follow set 170 or 250 | 3 Bone Meal, Charcoal |
| Karstaag's Skull | `DLC2dunKarstaagQST`, which has no name in the journal | 20 | Fragment of 20 | 4 Bone Meal, Horker Tusk |
| Lexicon | Discerning the Transmundane, `DA04` | 35 or 40 | Septimus, dialogue `0E4A32`; the two lines that follow set 35 or 40. The blank one goes into the stand of Blackreach (`DA04LexiconStand`) | 2 Dwarven Metal Ingots |
| Aetherium Crest | Lost to the Ages, `DLC1LD` | 225 | `DLC1LD_AetheriumForge` removes it when the forge is used; 225 is set when one of its three items is made (`DLC1LD_CraftItemManager`) | Dwarven Metal Ingot, Refined Malachite |
| Horn of Jurgen Windcaller | The Way of the Voice, `MQ105` | 240 | Fragment of 240 | 2 Horker Tusks, Leather Strips |
| Dragonstone | Bleak Falls Barrow, `MQ103` | 190 | Fragment of 190 | 2 Iron Ore, Charcoal |
| Meridia's Beacon | The Break of Dawn, `DA09` | 200 | Fragment of 200 | Refined Moonstone, Iron Ingot |
| Torc of Labyrinthian | The Staff of Magnus, `MG07` | 20 or 50 | `MG07LabyrinthianDoorSCRIPT`, on the outer door. 20 is the first stage set past that door, 50 the staff | 2 Iron Ingots |
| Bloodstone Chalice | The Bloodstone Chalice, `DLC1VampireBaseIntro` | 200 | Fragment of 200. The full chalice, `0088EB`, is a record of its own since the spring | Garnet, Iron Ingot |

**Evidence.** The quest records of the masters, for which fragment runs at which stage and what its properties name; the script sources that the Creation Kit ships (`Scripts.zip`); and the compiled
scripts of the game's archives, decompiled, which remove the same items in the same functions. None of it was seen running.

What the records cannot settle, to try in game:

- The menu of the bench with no recipe at all.
- `GetItemCount` on the chest of the collection: the game's own recipes only ask it of the player. If it answers nothing, a second replica could be made while the first is on display. Nothing worse.
- The Lexicon when Septimus dies before he takes it: the quest goes on without 35 nor 40, the player keeps the original, and no recipe shows.
- The Bloodstone Chalice belongs to the vampires' side of Dawnguard: the Dawnguard's side never sees it.

**Not replicated**, though a quest takes them: the Focusing Crystal (`09F7A6`, *Revealing the Unseen*), the Control Cubes of Nchardak and the Weystone Focus have no place in the collection. The Helm of
Winterhold wears the model of a plain steel helmet. Nettlebane, the Eyes of the Falmer, Keening and the White Phial can be kept: their originals have a place.

## How it is made

| What | Where |
|---|---|
| The bench, what lies on it, each item with its quests, stages, materials | `tools/works/layouts/replicas.json` |
| The catalogue with the replicas, the last record of their item | `Replicas.Add` |
| Bench, keyword, replicas, recipes | `ReplicaWriter`. A replica is the record of the game under another name, without script, enchantment nor quest: the model stays a path into the player's own game |
| Original against replica | `BSC_UniqueVault`: `Take` moves the original in, then the replica out. `BSC_ReplicaPiece` names the piece |
| Rules | `ReplicaChecks` of the audit, which has its own list of what the quests take; each rule has a test that breaks it in `ReplicaTests` |

A recipe has no script. Its conditions read `(stage done OR stage done...) AND` no original and no replica on the player `AND` none in the chest of its part of the collection.

FormIDs, never renumber: `0F0200` keyword, `0F0201` bench, `0F0202` the one of the room, `0F0210` + number the replicas, `0F0220` + number the recipes. `0F0200` to `0F023F` are kept for the workshop.

To add one: give the item a place in `uniques.json`, a line with the next number in `replicas.json`, its quest and stages in `ReplicaChecks.Game`, and the evidence above. The material must be a plain one
of the base game: the generator refuses a unique item.
