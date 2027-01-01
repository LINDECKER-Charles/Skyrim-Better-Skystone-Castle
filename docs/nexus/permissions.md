# Permissions ledger

This is a working record, not legal advice. **One row per upstream mod**: author, Nexus id, URL, permissions
(quoted from the page), date checked, status. Re-check a row before each release. Where a permission says "ask", ask and
archive the answer here; no answer means do not use.

## Decision (2026-12-20)

- Better Skystone Castle ships **its own plugins, scripts, models and textures**, with `SkystoneCastle.esp` as a master. No Skystone
  Castle file, and no file of another mod, is committed or shipped (CI enforces the file types).
- Its models and textures are built from the recipes of [`assets/`](../../assets), out of models and textures of the base game and its expansions, and
  of works in the public domain, under CC0 or under CC BY 4.0. Each of these works has its source, author and licence in
  [`assets/sources.json`](../../assets/sources.json), and its line in the [credits](../CREDITS.md), which go on the mod page as they are.
- Better Skystone Castle is a **patch** on Skystone Castle SE (owner's call, 2026-12-20). In Lazz's terms a "fork /
  parallel version" is a duplicate or alternate copy of his mod; a master-dependent patch is not one. His written
  permission therefore does **not** gate publishing the repository or a Nexus patch page. The hard rule is unchanged: no
  file or asset of Skystone Castle, and no third-party file whose permissions forbid it, is ever committed or shipped.
- A message to Lazz is an optional courtesy notice ([`permission-request-lazz.md`](permission-request-lazz.md)), not a
  gate. If he objects, the project complies. The steps to go public are in [`go-public-checklist.md`](go-public-checklist.md).
- The GPL-3.0-or-later of this repository covers its own files only. It cannot transfer rights over Lazz's work or over the
  assets he embeds.

## Ledger

Status values: `to ask`, `asked (date)`, `granted`, `denied`, `not needed` (we only require it, nothing of it is used or
shipped), `candidate` (not decided).

For 1.1.0, the permission tables of the mods that it requires, recommends or has a patch for were read again on 2027-01-01: none is stricter than what is quoted below. Two pages have no table, those of Diziet's Player Home Bath
Undressing and of Dracula's Castle.

| Mod | Author | Nexus | URL | Permissions quoted | Checked | Status |
|---|---|---|---|---|---|---|
| Skystone Castle SE (v1.6) | Lazz (skyrimlazz) | SSE 2323 | https://www.nexusmods.com/skyrimspecialedition/mods/2323 | Other users' assets: "Some assets in this file belong to other authors. You will need to seek permission from these authors before you can use their assets". Upload: "You are not allowed to upload this file to other sites under any circumstances". Modification: "You must get permission from me before you are allowed to modify my files to improve it". Conversion: "You are not allowed to convert this file to work on other games under any circumstances". Asset use: "You must get permission from me before you are allowed to use any of the assets in this file". Forks: "You must ask me before using my files to create forks/parallel versions". Assets in mods being sold: not allowed. Donation Points: must get permission. AI: must ask. | 2026-12-20 | **not needed**: required master (patch model, 2026-12-20). Nothing of it is shipped; permission does not gate publication. Optional courtesy notice, see the decision above |
| Skystone Castle (LE original) | Lazz | LE 54703 | https://www.nexusmods.com/skyrim/mods/54703 | Same restrictive profile (upload no, modify ask, conversion no, assets from others) | 2026-12-20 | `not needed` (LE, not used) |
| Resources embedded in Skystone Castle | Zairaam, Natterforme (Tribunal Robes and Masks); Artisanix (Paintings and Frames); Blary (Open Books Resource; Ingredients Wall Art and Alchemy Clutter); stoverjm (Open Books Library); Oaristys, Tony67 (Modders Resource Pack); Eldiabs (WeaponRacks-Bookshelves-Plaques-Mannequins); berticus0001 (Berts Bits And Bobs); gutmaw (Snazzy HD Noble Beds); Tamira; Jokerine; Kalilies (KS Hairdos SSE); jpitner (treasure maps); icecreamassassin (Project Havok) | ? | ? | Each has its own permissions: not collected | - | `not needed`: reachable only through the master, never copied |
| More Colorful Collectibles | Mentha | SSE 27873 | https://www.nexusmods.com/skyrimspecialedition/mods/27873 | Upload to other sites and conversion not allowed; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/more-colorful-collectibles.md`](../mods/more-colorful-collectibles.md) |
| HP Lovecraft Books (SSE) | stabtown (uploaded by DanielKelly1978) | SSE 57093 | https://www.nexusmods.com/skyrimspecialedition/mods/57093 | Some assets belong to other authors. Upload and conversion allowed with credit; modification, asset use, forks and AI use require permission | 2027-01-01 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/lovecraft-books.md`](../mods/lovecraft-books.md) |
| World of Ducky | treboy and dae (uploaded by daedaddy) | SSE 144138 | https://www.nexusmods.com/skyrimspecialedition/mods/144138 | Upload to other sites not allowed; modification, asset use, forks and AI use require permission | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/world-of-ducky.md`](../mods/world-of-ducky.md) |
| Golden Egg Treasure Hunt SSE | Kahjiit Raj (original), fiskin1 (SSE port) | SSE 19437 | https://www.nexusmods.com/skyrimspecialedition/mods/19437 | Some assets belong to other authors. Upload and conversion allowed with credit; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/golden-egg-treasure-hunt.md`](../mods/golden-egg-treasure-hunt.md) |
| Golden Egg Treasure Hunt SSE - ESL FLAGGED | Kahjiit Raj (uploaded by quasart) | SSE 103161 | https://www.nexusmods.com/skyrimspecialedition/mods/103161 | Upload and conversion not allowed; modification and asset use allowed without permission or credit; forks and AI use require permission; no use in sold mods | 2026-12-24 | `not needed`: the version of the mod that our patch is built for, installed by the player; nothing of it is shipped; see [`../mods/golden-egg-treasure-hunt.md`](../mods/golden-egg-treasure-hunt.md) |
| Additional Hearthfire Dolls | Kelretu | SSE 46930 | https://www.nexusmods.com/skyrimspecialedition/mods/46930 | Modification and asset use allowed without permission or credit; upload and conversion allowed with credit; forks and AI use require permission | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/additional-hearthfire-dolls.md`](../mods/additional-hearthfire-dolls.md) |
| Skyrim's Unique Treasures | clintmich, Icecreamassassin, SirJesto | SSE 5261 | https://www.nexusmods.com/skyrimspecialedition/mods/5261 | Some assets belong to other authors. Upload and conversion not allowed; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/skyrims-unique-treasures.md`](../mods/skyrims-unique-treasures.md) |
| Skyshards | Deadmano | SSE 60748 | https://www.nexusmods.com/skyrimspecialedition/mods/60748 | Some assets belong to other authors. Upload and conversion not allowed; modification, asset use, forks and AI use require permission; Donation Points require permission; no use in sold mods | 2026-12-21 | `not needed` (owner's call, 2026-12-23): required master of its own patch, nothing of it is shipped. The patch names the path of its crystal model, read from the player's copy of the mod. The author was not asked: if he objects, the patch is withdrawn; see [`../mods/skyshards.md`](../mods/skyshards.md) |
| BadGremlins Collection | BadGremlin | SSE 15092 | https://www.nexusmods.com/skyrimspecialedition/mods/15092 | Some assets belong to other authors. Upload and conversion not allowed; modification, asset use, forks and AI use require permission; Donation Points require permission; no use in sold mods. No author's note, no file credit | 2026-12-25 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/badgremlins-collection.md`](../mods/badgremlins-collection.md) |
| Immersive Stolen Goods | Skyward | SSE 28431 | https://www.nexusmods.com/skyrimspecialedition/mods/28431 | Upload, modification and conversion allowed with credit; asset use allowed without permission or credit, Donation Points included; forks and AI use require permission; no use in sold mods. Its file credits name Oaristys, Tony67, CD PROJEKT RED, Elianora, Jokerine, mathy79, Stroti and Tamira | 2026-12-25 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/immersive-stolen-goods.md`](../mods/immersive-stolen-goods.md) |
| 100 Demon Skulls | dwelker91 | SSE 159426 | https://www.nexusmods.com/skyrimspecialedition/mods/159426 | Upload not allowed; conversion allowed with credit; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points. No author's note, no file credit | 2026-12-25 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/100-demon-skulls.md`](../mods/100-demon-skulls.md) |
| Additional Cheese (1.0.1) | LINDECKER Charles | not on Nexus | https://github.com/LINDECKER-Charles/skryim-additionnal-cheese-extension | Same author as Better Skystone Castle: no permission needed. No file of it is shipped; the patch reads its FormKeys and mesh paths | 2026-12-30 | integrated, patch `BetterSkystoneCastle-AdditionalCheese.esp` |
| Skyshards - Tweaks and ESLed | WhereDeadAngelsLie | SSE 115820 | https://www.nexusmods.com/skyrimspecialedition/mods/115820 | Upload and conversion not allowed; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points | 2026-12-24 | `not needed`: the version of the plugin that our patch is built for, installed by the player; nothing of it is shipped; see [`../mods/skyshards.md`](../mods/skyshards.md) |
| Diziet's Player Home Bath Undressing for SkyrimSE (7.1.2.7) | diziet (uploaded by dizietemblesssma) | SSE 30265 | https://www.nexusmods.com/skyrimspecialedition/mods/30265 | No table of permissions on the page. Author's instructions: psychoslaphead says of his work "Offered freely, but please credit my work if uploaded elsewhere." "Since my patches are based on his scripts it follows that you may reuse them if you also credit psychoslaphead." | 2026-12-24 | `not needed` (owner's call, 2026-12-23): required master of its own patch, nothing of it is shipped. If the author objects, the patch is withdrawn; see [`../mods/diziet-bath-undressing.md`](../mods/diziet-bath-undressing.md) |
| SKSE64 | SKSE team (Ian Patterson, Stephen Abel and others) | SSE 30379 | https://www.nexusmods.com/skyrimspecialedition/mods/30379 | Some assets belong to other authors. Upload, modification, conversion, asset use, forks and AI use not allowed | 2026-12-24 | `not needed`: required, nothing of it is shipped; see [`../mods/skse64.md`](../mods/skse64.md) |
| SkyUI | SkyUI team (schlangster and others) | SSE 12604 | https://www.nexusmods.com/skyrimspecialedition/mods/12604 | Some assets belong to other authors. Upload not allowed; modification, conversion and asset use allowed with credit; forks and AI use require permission; no use in sold mods. "You may release any patches that require the original file." | 2026-12-24 | `not needed`: optional, nothing of it is shipped; see [`../mods/skyui.md`](../mods/skyui.md) |
| Nether's Follower Framework | netherworks | SSE 55653 | https://www.nexusmods.com/skyrimspecialedition/mods/55653 | Upload and conversion not allowed; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points. "You have my permission to create add-ons for this mod as long as the main mod is required and you are providing a patch." | 2026-12-24 | `not needed`: optional, nothing of it is shipped; see [`../mods/nethers-follower-framework.md`](../mods/nethers-follower-framework.md) |
| Dracula's Castle | ayrasci - thedarkone1047 | SSE 53976 | https://www.nexusmods.com/skyrimspecialedition/mods/53976 | ? The start of the description was read through the Nexus search and says nothing of them; the permissions table was not read | 2026-12-27 | `not needed`: optional, nothing of it is shipped; see [`../mods/draculas-castle.md`](../mods/draculas-castle.md) |
| powerofthree's Papyrus Extender | powerofthree | SSE 22854 | https://www.nexusmods.com/skyrimspecialedition/mods/22854 | Upload, modification and conversion allowed with credit; asset use allowed without permission or credit; forks and AI use require permission; no use in sold mods. "Please do not bundle Papyrus Extender with your own mods". The [source repository](https://github.com/powerof3/PapyrusExtenderSSE) says MIT in its README and GPL 3.0 in its LICENSE file | 2026-12-24 | `not needed`: optional, nothing of it is shipped; see [`../mods/papyrus-extender.md`](../mods/papyrus-extender.md) |
| General Stores - Auto Sorting Cloud Storage Resource for packrats SE Convert | Harvey2112, Draco1122 | SSE 4322 | https://www.nexusmods.com/skyrimspecialedition/mods/4322 | "Permission are the same as they are on original mod": modify with credit, asset use ask, no upload, no conversion | 2026-12-20 | `candidate`; see [`../mods/general-stores.md`](../mods/general-stores.md) |
| General Stores - original (LE) | Harvey2112 | LE 18340 | https://www.nexusmods.com/skyrim/mods/18340 | Upload no; modification allowed with credit (bug fixes and improvements OK); conversion no; asset use ask; forks ask | 2026-12-20 | reference for the SE convert |
| General Stores Collection of Home Addons (`GSSkystoneCastlePatch.esp`) | Draco1122 | SSE 95585 | https://www.nexusmods.com/skyrimspecialedition/mods/95585 | Modify ask, asset use ask, no upload, no conversion | 2026-12-20 | `candidate`; lists Skystone Castle; file contents not inspected |
| Skald's Mail for Skystone Castle | Henrikof501 | SSE 158840 | https://www.nexusmods.com/skyrimspecialedition/mods/158840 | No modify (even fixes), no asset use, no conversion, no upload | 2026-12-20 | `candidate` (require only) |
| Skystone Castle SE - Botox Patch - NPC Overhaul | TigerV2 | SSE 115842 | https://www.nexusmods.com/skyrimspecialedition/mods/115842 | Modify ask, asset use ask, no upload, no conversion | 2026-12-20 | `candidate` (require only) |
| Skystone Castle SE - CHS - With Light | GUNDAMmk2 | SSE 181925 | https://www.nexusmods.com/skyrimspecialedition/mods/181925 | Modify allowed with credit, asset use allowed with credit, no upload | 2026-12-20 | `candidate`; Chinese translation, lighting content unverified |
| Skystone Castle Vampire Underkeep | Saint Grimm Productions | LE 100075 | https://www.nexusmods.com/skyrim/mods/100075 | Modify ask, asset use ask | 2026-12-20 | `candidate`, LE only |
| Interior Vs Exterior Brightness Settings SSE | Dylbill | SSE 34760 | https://www.nexusmods.com/skyrimspecialedition/mods/34760 | Asset use allowed with credit | 2026-12-20 | `candidate` (lighting) |
| SLID - Skyrim Linked Item Distribution | Ohfor | SSE 172801 | https://www.nexusmods.com/skyrimspecialedition/mods/172801 | MIT (GitHub https://github.com/ohfor/slid) | 2026-12-20 | `candidate`; INI preset for Skystone |
| SCIE - Skyrim Crafting Inventory Extender | Ohfor | SSE 170497 | https://www.nexusmods.com/skyrimspecialedition/mods/170497 | ? | - | `candidate` |
| Base Object Swapper, SPID | powerof3 | SSE 60805 (BOS) | https://github.com/powerof3 | README MIT, sidebar GPL-3.0 on some (inconsistent): verify per repo | 2026-12-20 | `candidate` |
| Legacy of the Dragonborn and patches | LOTD team | SSE 11802, 30980 | https://www.nexusmods.com/skyrimspecialedition/mods/11802 | ? (patches must use the LOTD developer kit) | - | `candidate` |

Other candidates from the research (Quartermaster 180327, Aetherial Link 180174, Alternate Fast Travel 21047,
Crossroads Cellar 9367, shrines 10024, My Home Is Your Home SKSE NG 186323, Amazing Follower Tweaks 80675, ...) are listed
in [`../research/features.md`](../research/features.md) with `?` permissions: add a row here when one is chosen.

## Decoration themes (2026-12-22)

The three [decoration themes](../CASTLE-WORKS.md#themes) place records of the game, of its DLC and of Skystone Castle, reached through the
plugin's masters (Skyrim, Update, Dawnguard, HearthFires, Dragonborn, SkystoneCastle): nothing of those is shipped.

They ship **no model and no texture of their own**, and no work of another author. The records of ours that they place are lights copied from
the game's own, and the turning wheels, which name a model of the game by its path, read from the player's own game.

A Nexus resource may later enrich a theme only through an optional patch, `BetterSkystoneCastle-Theme<Mod>.esp`, once its permissions are
read and recorded here and on a page of `docs/mods/`. Resources looked at so far, none used: Dragon Cliff Manor SE (SSE 11583; read by the
research of 2026-12-22, permissions not quoted here, re-check before any use), Rustic Dragon Corpse SE (SSE 17639, `?`), banner resources
94919, 62655, 8724, 116289 and 10564 (`?`, not read).

### Hall of the Dragon Hunters

Records used: Skyrim.esm, HearthFires.esm, Dragonborn.esm, SkystoneCastle.esp. Shipped: nothing of its own.

### Imperial Court

Records used: Skyrim.esm, SkystoneCastle.esp. Shipped: nothing of its own.

### Dwemer Arcanum

Records used: Skyrim.esm, Dawnguard.esm, Dragonborn.esm, SkystoneCastle.esp. Shipped: nothing of its own. The turning wheels are records of ours that
name the game's own model (`dlc02\dungeons\dwemer\clutter\dweplatformgear01.nif`, Dragonborn, needed by the game's archives).

## Copies of game geometry

Some recipes of [`assets/`](../../assets) name a `mesh` of the base game or its expansions: the containers, the unique items, the shelves, stairs, rails and weapon boards of the
Deep Armory, the rack of the showroom, the models of the Great Library and the goods that rise while the castle sorts
([`assets/meshes/BSC/Show`](../../assets/meshes/BSC/Show)). The shapes are read from the game when the models are built and are not
in this repository; the built models carry a copy of them.

**Decision (owner, 2026-12-23): these models are published.** What the decision rests on, and what it does not:

- The mod is made for the game it copies from, needs a copy of that game to run, and is free, which the
  [Creation Kit licence](https://en.uesp.net/wiki/Skyrim_Mod:EULA) (read 2026-12-23) asks of every mod made with it.
- That licence neither allows nor forbids a copy of the game's shapes in a model of a mod, in so many words (`?`). If Bethesda or a site that hosts the
  mod objects, those shapes are drawn again, or placed by the path of the game's model.
- The same licence asks for a notice, which goes in the [README](../../README.md), in the archive and in the text of each release:
  *THIS MATERIAL IS NOT MADE, GUARANTEED OR SUPPORTED BY ZENIMAX OR ITS AFFILIATES.*

No file of another mod goes in, and nothing of Skystone Castle: its art is Lazz's, and stays in his mod.

`tools/package.ps1` ships only the models that a record or a script names, with their textures. The lines of the [credits](../CREDITS.md) go on the
mod page as they are.

## Great Library and Skyshard Arcanaeum (2026-12-23)

The room is the kit of the College of Winterhold, named by the paths of its models. These models of ours, recipes in `assets/meshes/BSC/Library` and `assets/meshes/BSC/Arcanaeum`,
hold a copy of a part of the game's geometry, in its own textures: see [the open question](#copies-of-game-geometry).

| Model | Shape it is cut from | Used for |
|---|---|---|
| `Gallery...`, `Ring...`, `Balcony` | `winterholdtowerintwall01.nif` (Skyrim) | paving, arches and ribs of the galleries; the rest is drawn by us |
| `ShardSpot` | `soulgempiece02.nif` (Skyrim) | the dull splinter of a Skyshard still to be found |

`Stairs...`, `Flight...` and `Recess` are drawn by us alone, in the textures of the kit, and the golden Skyshards (`GoldShard`, `Gold<Hold>`) in the gold of the game: no part of the model of the Skyshards mod is in them. The crystal of a found Skyshard is no copy: it is the model of the Skyshards mod, read from the
player's own files.

## Nexus settings of the page

The values to enter, field by field, are in [`page.md`](page.md#permissions-and-credits).
