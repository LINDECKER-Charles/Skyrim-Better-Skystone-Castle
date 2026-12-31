# Replicas

Some unique items never stay with the player: a quest takes them back, uses them up or gives them away. The Skeleton Key is the best known. Others may stay, but something else in the game wants them too: the
Falmer eyes in the Thieves Guild, a dragon priest mask on its bust, a claw in its door. For both, the **Replica Workbench** of the [Deep Armory](DEEP-ARMORY.md) makes a copy, and the copy fills the place in the
[collection](UNIQUE-ITEMS.md).

Not tested in game yet.

## In game

The bench stands under the gallery, at the south end of the lower hall. It opens the crafting menu of the game, with only its own recipes.

- **A recipe shows**, for one of the 13 items that a quest takes for good, once it has taken it, and while neither the original nor a replica is on the player or on display.
- **For one of the 57 items that are wanted elsewhere too**, it shows as soon as the player has the original, on him or on display, and while he has no replica. So the copy is ready before the original goes to its
  other place. Where a quest tells that he once had it, the recipe also shows once the original is gone.
- A quest finished before the mod was installed counts: the game remembers its stages. An empty menu means that there is nothing to copy yet, or that everything has its copy.
- **A replica** looks like the original and has none of its powers: the Skeleton Key breaks no rule of lockpicking, the Jagged Crown is a modest helmet. It is worth less than its materials,
  and no quest looks at it.
- **Its place** in the Deep Armory takes the original or the replica, shows the same piece and counts the same. The name of the piece says which one it is.
- **With both at hand, an empty place asks which one it is for**: the original, the replica, or nothing for now.
- **Otherwise the original goes first.** *Place every piece I carry* puts it in the place of a replica that is already there, and hands the replica back. Take it out again to use it: the replica then goes back in its place.

| What the player does | What happens |
|---|---|
| Takes the replica back | It comes back as it was; the place is empty again. No new recipe while it is carried |
| Drops, sells or loses it, or stores it in another chest | The recipe shows again: another one can be made |
| Puts the original and the replica in the chest by hand | One piece, one point. Taking it back gives the original first, then the replica |
| Dies, or loads an older save | As for any item: the save says what was made |
| Never does the quest, or keeps the item by leaving the quest unfinished | No recipe. The original can fill the place while no quest needs it |
| Removes the mod | The replicas go with it. Materials are not given back |

## What a replica costs

*Replicas cost*, on the page *Settings* of the configuration menu, under *Prices*. Each click goes to the next choice, and the bench follows at once: there is nothing to wait for, and nothing to do when a
game is loaded. A new game and an older save start on *Materials*.

| Choice | The recipe asks for |
|---|---|
| *Materials*, by default | The materials of the tables below |
| *Free* | Nothing |
| *Gold* | As much gold as those materials are worth: the base value of each, times how many. 3 Sabre Cat Teeth, a Steel Ingot and Leather Strips make 29 gold for the Jagged Crown; from 5 gold for Arvak's Skull to 220 for the Crown of Barenziah |

- **Only what the bench asks for changes.** When a recipe shows, what the replica is and where it goes stay the same whatever the choice.
- **Gold is not the [level of prices](CASTLE-WORKS.md#levels-of-prices).** That level is for what is bought once. A replica is made again each time it is lost, and its materials have the price that the game gives them.
- **Gold makes no money.** A replica is worth less than its materials, and a merchant pays less than its worth.
- ***Free* does make some money**: make a replica, sell it, make it again. It brings 4 to 90 gold before the merchant's cut, one replica at a time, since the recipe only shows while the player has none.
  That is the player's choice.
- The gold is an ingredient of the recipe, as an ingot is, and the bench takes it from the player in the same way.

## What a quest takes for good: 13 items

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
- *Gold*: a recipe whose only ingredient is gold, that the bench takes it, and refuses when the player has too little. *Free*: a recipe with no ingredient at all, that it shows and can be made.
- `GetItemCount` on the chest of the collection: the game's own recipes only ask it of the player. If it answers nothing, a second replica could be made while the first is on display. Nothing worse.
- The Lexicon when Septimus dies before he takes it: the quest goes on without 35 nor 40, the player keeps the original, and no recipe shows.
- The Bloodstone Chalice belongs to the vampires' side of Dawnguard: the Dawnguard's side never sees it.

## What is wanted elsewhere too: 57 items

The 335 unique items were read one by one again for 1.0.0. An item has a replica when the records or the scripts of the game **name this very item** for a stand, a lock, a door, a fire, a buyer or a giver. Then the player
can put the original there, and the replica on display.

"Also told by" is what opens the recipe besides having the original: stages that say it was in the hands of the player. Without one, the original opens the recipe, and it must be on the player or on display at that moment.
**A mask that already stands on its bust**: take it back once, craft the replica, put the mask back.

| Item | Where the game wants it | Also told by | Materials |
|---|---|---|---|
| Left Eye of the Falmer | The display of the Cistern of the Thieves Guild, through Delvin Mallory (QF_TGLarceny_0004C6C2) | `TGLarceny` 80 or 85 | Amethyst, Leather Strips |
| Right Eye of the Falmer | The same guild that shows the other eye of the pair, which takes the left one only (QF_TGLarceny_0004C6C2) | - | Amethyst, Leather Strips |
| Queen Bee Statue | The display of the Cistern of the Thieves Guild, through Delvin Mallory (QF_TGLarceny_0004C6C2) | `TGLarceny` 20 or 25 | Gold Ingot |
| Honningbrew Decanter | The display of the Cistern of the Thieves Guild, through Delvin Mallory (QF_TGLarceny_0004C6C2) | `TGLarceny` 30 or 35 | Gold Ingot |
| East Empire Shipping Map | The display of the Cistern of the Thieves Guild, through Delvin Mallory (QF_TGLarceny_0004C6C2) | `TGLarceny` 40 or 45 | 2 Rolls of Paper, Inkwell |
| Model Ship | The display of the Cistern of the Thieves Guild, through Delvin Mallory (QF_TGLarceny_0004C6C2) | `TGLarceny` 50 or 55 | 3 Firewood, Leather Strips |
| Dwemer Puzzle Cube | The display of the Cistern of the Thieves Guild, through Delvin Mallory (QF_TGLarceny_0004C6C2) | `TGLarceny` 60 or 65 | Dwarven Metal Ingot, Dwemer Scrap Metal |
| Bust of the Gray Fox | The display of the Cistern of the Thieves Guild, through Delvin Mallory (QF_TGLarceny_0004C6C2) | `TGLarceny` 70 or 75 | 5 Iron Ore, Charcoal |
| Krosis | Its bust in the Bromjunaar Sanctuary (dunLabyrinthianMaskBustSCRIPT) | - | Corundum Ingot, Leather Strips |
| Volsung | Its bust in the Bromjunaar Sanctuary (dunLabyrinthianMaskBustSCRIPT) | - | Corundum Ingot, Leather Strips |
| Nahkriin | Its bust in the Bromjunaar Sanctuary (dunLabyrinthianMaskBustSCRIPT) | - | Ebony Ingot, Leather Strips |
| Hevnoraak | Its bust in the Bromjunaar Sanctuary (dunLabyrinthianMaskBustSCRIPT) | - | 2 Iron Ingots, Leather Strips |
| Otar | Its bust in the Bromjunaar Sanctuary (dunLabyrinthianMaskBustSCRIPT) | - | Quicksilver Ingot, Charcoal |
| Rahgot | Its bust in the Bromjunaar Sanctuary (dunLabyrinthianMaskBustSCRIPT) | - | Orichalcum Ingot, Leather Strips |
| Vokun | Its bust in the Bromjunaar Sanctuary (dunLabyrinthianMaskBustSCRIPT) | - | Steel Ingot, Leather Strips |
| Morokei | Its bust in the Bromjunaar Sanctuary (dunLabyrinthianMaskBustSCRIPT) | - | Refined Moonstone, Leather Strips |
| Konahrik | The ninth bust of the Bromjunaar Sanctuary (dunLabyrinthianUltraMaskBustSCRIPT) | - | Gold Ingot, Leather Strips |
| Wooden Mask | The way into the Bromjunaar Sanctuary of the past, where the busts are (dunLabyrinthian, 0F8466) | - | 2 Firewood, Leather Strips |
| Amethyst Paragon | The portal of the Forgotten Vale (PortalGemSocket01SCRIPT) | - | Amethyst |
| Diamond Paragon | The portal of the Forgotten Vale (PortalGemSocket01SCRIPT) | - | Refined Moonstone |
| Emerald Paragon | The portal of the Forgotten Vale (PortalGemSocket01SCRIPT) | - | Refined Malachite |
| Ruby Paragon | The portal of the Forgotten Vale (PortalGemSocket01SCRIPT) | - | Garnet |
| Sapphire Paragon | The portal of the Forgotten Vale (PortalGemSocket01SCRIPT) | - | Quicksilver Ingot |
| Saerek's Skull Key | The sarcophagus of Otar in Ragnvald (SarcophagusSkullLock01SCRIPT) | - | Bone Meal |
| Torsten's Skull Key | The sarcophagus of Otar in Ragnvald (SarcophagusSkullLock01SCRIPT) | - | Bone Meal |
| Amethyst Claw, Left Half | The two halves of the keyhole of Vahlok's Tomb (DLC2SV01HalfClawKeyholeSCRIPT) | - | Amethyst |
| Amethyst Claw, Right Half | The two halves of the keyhole of Vahlok's Tomb (DLC2SV01HalfClawKeyholeSCRIPT) | - | Amethyst |
| Coral Dragon Claw | The keyhole of the door of Yngol Barrow (HallofStoriesKeyholeScript) | - | Corundum Ingot |
| Ebony Claw | The keyhole of the door of Korvanjund (HallofStoriesKeyholeScript) | - | Ebony Ingot |
| Emerald Dragon Claw | The keyhole of the door of Reachwater Rock (HallofStoriesKeyholeScript) | - | Refined Malachite |
| Glass Claw | The keyhole of the door of Forelhost (HallofStoriesKeyholeScript) | - | Refined Malachite |
| Golden Claw | The counter of Lucan Valerius in Riverwood (QF_MS13_00039645), and the keyhole of the door of Bleak Falls Barrow (HallofStoriesKeyholeScript) | `MS13` 100 or 110 | Gold Ingot |
| Iron Claw | The keyhole of the door of Valthume (HallofStoriesKeyholeScript) | - | 2 Iron Ingots |
| Ivory Dragon Claw | The keyholes of Folgunthur, then of Reachwater Rock (HallofStoriesKeyholeScript) | - | 2 Horker Tusks |
| Ruby Dragon Claw | The keyhole of the door of Dead Men's Respite (HallofStoriesKeyholeScript) | - | Garnet |
| Sapphire Dragon Claw | The keyhole of the door of Shroud Hearth Barrow (HallofStoriesKeyholeScript) | - | Quicksilver Ingot |
| Red Eagle's Bane | The stone of Rebel's Cairn (dunRebelsCairnSwordInStoneManager) | `dunRebelsCairnQST` 21 or 30 | Steel Ingot, Leather Strips |
| Pale Blade | The altar of Frostmere Crypt (dunFrostmereCryptSwordHolderManager) | - | Steel Ingot, Leather Strips |
| Wuuthrad | The statue of Ysgramor in his tomb (C06YsgramorStatueScript) | `C06` 200 | 3 Steel Ingots, 2 Leather Strips |
| Okin | The door of Kvenel in Volunruud, which keeps it (dunVolunruudDoorSCRIPT) | `dunVolunruudQST` 20 or 30 | Steel Ingot, Leather Strips |
| Eduj | The door of Kvenel in Volunruud, which keeps it (dunVolunruudDoorSCRIPT) | `dunVolunruudQST` 20 or 30 | Steel Ingot, Leather Strips |
| Initiate's Ewer | The altar of the Inner Sanctum, which keeps it (DLC1dunPitcherPuzzleScript) | `DLC1VQ07` 100 | Refined Moonstone |
| Keening | The experiment of Arniel Gane, who takes it for a time (QF_MGRArniel04_0006A119) | `MGRArniel04` 40 | Dwarven Metal Ingot |
| Jarrin Root | The pot of the Emperor's dinner (TIF__0004BCAF) | `DB09` 10 | Nightshade |
| Glenmoril Witch Head | The fire of Ysgramor's Tomb, for Kodlak, the Companions and the player (C06EternalFlameScript, CR13SconceScript, PlayerWerewolfCureSconceScript) | `C04` 30 | Hagraven Feathers, Charcoal |
| Elder Scroll (Dragon) | Urag gro-Shub, who buys it, and the reading of Dexion Evicus (TIF__000DA18A, DLC1VQElder) | `DA04` 30 | 2 Dwarven Metal Ingots, Roll of Paper |
| Elder Scroll (Sun) | Dexion Evicus, who reads it, then buys it (DLC1_TIF__02012F4F, DLC1_TIF__02012F50) | `DLC1VQElder` 200 | 2 Dwarven Metal Ingots, Roll of Paper |
| Elder Scroll (Blood) | Dexion Evicus, who reads it, then buys it (DLC1_TIF__02012F4F, DLC1_TIF__02012F50) | `DLC1VQElder` 30 | 2 Dwarven Metal Ingots, Roll of Paper |
| Auriel's Bow | Lord Harkon, who asks for it before the last fight (DLC1_TIF__02012F5C) | `DLC1VQ07` 200 | Refined Moonstone, Leather Strips |
| Rueful Axe | Clavicus Vile, who takes it back for his Masque (QF_DA03_0001BFC4) | `DA03` 150 | 2 Steel Ingots, Leather Strips |
| Necromancer Amulet | Calixto Corrium, who buys it (TIF__00025E60, TIF__0005B492) | - | Corundum Ingot, Leather Strips |
| Attunement Sphere | The Dwarven mechanisms that open Blackreach (BlackreachLockScript) | `DA04` 20 | Dwarven Metal Ingot, Dwemer Scrap Metal |
| Grimsever | Mjoll the Lioness, who keeps it (QF_FreeformRiften09_0005331C) | `FreeformRiften09` 30 or 200 | Refined Malachite, Leather Strips |
| Haelga's Statue of Dibella | Haelga, who takes it back when she pays (QF_TG01_0001F326) | - | Corundum Ingot |
| Enchanted Ring | Arniel Gane, who gathers the finds of Saarthal (TIF__00108CF4) | - | Steel Ingot |
| Arvak's Skull | The soul who lost his horse in the Soul Cairn (DLC01SoulCairnHorseQuest2, objective 150) | `DLC01SoulCairnHorseQuest2` 150 or 200 | Bone Meal |
| Staff of Arcane Authority | Malur Seloth of Winterhold, who has it stolen (UESP, seen through a web search) | - | 2 Firewood, Iron Ingot |

Two are there for another reason than the records:

- **The Right Eye of the Falmer.** The guild shows one eye only: `TGLarceny` has an alias for the left one (`01994F`), and nothing names the right one (`1092B8`) but its own place in Irkngthand. The pair gets two replicas so that both
  eyes may go to any other display.
- **The Staff of Arcane Authority.** Its record is `FavorNelacarStaffFear` and lies disabled in the Frozen Hearth until a favor asks for it. That Malur Seloth is the one who wants it was seen through a web search only.

## Read again, and left without a replica

| Item | Why |
|---|---|
| Diamond Claw | Its door is inside Skuldafn, where nobody goes back |
| Staff of Magnus, Nahkriin's staff, Nettlebane, Kahvozein's Fang, Blade of Sacrifice, Bloodskal Blade | Used on the spot, then kept. In `Nettlebane`'s fragment the line that removes it is commented out |
| Azura's Star and the Black Star | The broken star is handed in, the repaired one comes back. The place takes either one |
| Four books in Falmer | Urag takes the untranslated one and gives the translation: the place takes both |
| White Phial, Spider Control Rod, Aetherial Crown, Ring of Hircine, Thieves Guild armor | A script changes one record for another of the same item: the place takes all of them |
| Wabbajack | A quest changes one record for another of the same staff: the place takes both |
| Mace of Molag Bal | The rusty mace that goes away is another record |
| Volendrung | Shagrol's Hammer, on its pedestal, is another record |
| Epistolary Acumen | The quest removes it from Storn, never from the player |
| Oghma Infinium | Reading destroys it, and nothing else wants it. Its hint says so: display it instead of reading it |
| Heavy Dawnguard armor, wolf helmet | What removes them takes them from other people, never from the player |
| Crimson Nirnroot, Sunhallowed and Bloodcursed arrows, lunar weapon, shiv | Several exist: a second one is easier to find than to copy |
| Saarthal Amulet, Deathbrand treasure map | Worn or read by a quest, then kept |
| Masque of Clavicus Vile and the other exclusive choices | Either side completes the place, and what was never owned is not copied |
| All the others | No record nor script names them for anything but finding them |

**The collections of other mods.** The skulls of Demon Skulls have a gallery of their own, the Demon Skull Temple, where each one has its trigger (`defaultdisplayuniqueitemscript`, `Skull_###_TRIGGER`). A skull
can only be in one of the two, and has no replica yet: the chests of the collections (`BSC_CollectionVault`) take one record for each piece, without a replica, and it would add 200 records to that patch. In the other mods, no record was seen that
gives a piece another place.

**Not in the collection**, though a quest takes them: the Focusing Crystal (`09F7A6`, *Revealing the Unseen*), the Control Cubes of Nchardak and the Weystone Focus. The Helm of Winterhold wears the model of a plain steel helmet.

## How it is made

| What | Where |
|---|---|
| The bench, what lies on it, each item with its quests, stages, materials | `tools/works/layouts/replicas.json` |
| The catalogue with the replicas, the last record of their item | `Replicas.Add` |
| Bench, keyword, replicas, recipes | `ReplicaWriter`. A replica is the record of the game under another name, without script, enchantment nor quest: the model stays a path into the player's own game |
| Original against replica | `BSC_UniqueVault`: `Take` moves the original in, then the replica out. `BSC_ReplicaPiece` names the piece |
| Rules | `ReplicaChecks` of the audit, which has its own list of what the quests take and of what is wanted elsewhere; each rule has a test that breaks it in `ReplicaTests` |

A recipe has no script. Each replica has three, one for each choice of *Replicas cost*, which differ in what they ask for and in their last condition, `BSC_ReplicaCost == 0`, `1` or `2`. Whatever they cost, the conditions before it read the same.
For an item that a quest takes, they read `(stage done OR stage done...) AND` no original and no replica on the player `AND` none in the chest of its part of the collection.
For an item with `elsewhere`: `(stage done... OR` an original on the player `OR` one in the chest`) AND` no replica on the player `AND` none in the chest.

FormIDs, never renumber: `0F0200` keyword, `0F0201` bench, `0F0202` the one of the room, `0F0203` the global `BSC_ReplicaCost`. Up to number 15, `0F0210` + number the replicas and `0F0220` + number the recipes for their materials; from 16 on, `0F0600` and `0F0680` + number, up to 127.
The recipes for nothing are `0F0700` + number, those for gold `0F0780` + number, whatever the number.
`0F04A1` is the question that an empty place asks.

To add one: give the item a place in `uniques.json`, a line with the next number in `replicas.json`, its quest and stages in `ReplicaChecks.Game`, and the evidence above. A weapon needs `damage`, what is worn needs `armor`. The material must be a plain one
of the base game: the generator refuses a unique item.
