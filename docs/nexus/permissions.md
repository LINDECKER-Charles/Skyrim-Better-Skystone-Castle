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

| Mod | Author | Nexus | URL | Permissions quoted | Checked | Status |
|---|---|---|---|---|---|---|
| Skystone Castle SE (v1.6) | Lazz (skyrimlazz) | SSE 2323 | https://www.nexusmods.com/skyrimspecialedition/mods/2323 | Other users' assets: "Some assets in this file belong to other authors. You will need to seek permission from these authors before you can use their assets". Upload: "You are not allowed to upload this file to other sites under any circumstances". Modification: "You must get permission from me before you are allowed to modify my files to improve it". Conversion: "You are not allowed to convert this file to work on other games under any circumstances". Asset use: "You must get permission from me before you are allowed to use any of the assets in this file". Forks: "You must ask me before using my files to create forks/parallel versions". Assets in mods being sold: not allowed. Donation Points: must get permission. AI: must ask. | 2026-12-20 | **not needed**: required master (patch model, 2026-12-20). Nothing of it is shipped; permission does not gate publication. Optional courtesy notice, see the decision above |
| Skystone Castle (LE original) | Lazz | LE 54703 | https://www.nexusmods.com/skyrim/mods/54703 | Same restrictive profile (upload no, modify ask, conversion no, assets from others) | 2026-12-20 | `not needed` (LE, not used) |
| Resources embedded in Skystone Castle | Zairaam, Natterforme (Tribunal Robes and Masks); Artisanix (Paintings and Frames); Blary (Open Books Resource; Ingredients Wall Art and Alchemy Clutter); stoverjm (Open Books Library); Oaristys, Tony67 (Modders Resource Pack); Eldiabs (WeaponRacks-Bookshelves-Plaques-Mannequins); berticus0001 (Berts Bits And Bobs); gutmaw (Snazzy HD Noble Beds); Tamira; Jokerine; Kalilies (KS Hairdos SSE); jpitner (treasure maps); icecreamassassin (Project Havok) | ? | ? | Each has its own permissions: not collected | - | `not needed`: reachable only through the master, never copied |
| More Colorful Collectibles | Mentha | SSE 27873 | https://www.nexusmods.com/skyrimspecialedition/mods/27873 | Upload to other sites and conversion not allowed; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/more-colorful-collectibles.md`](../mods/more-colorful-collectibles.md) |
| HP Lovecraft Books (SSE) | stabtown (uploaded by DanielKelly1978) | SSE 57093 | https://www.nexusmods.com/skyrimspecialedition/mods/57093 | Upload and conversion allowed with credit; modification, asset use, forks and AI use require permission | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/lovecraft-books.md`](../mods/lovecraft-books.md) |
| World of Ducky | treboy and dae (uploaded by daedaddy) | SSE 144138 | https://www.nexusmods.com/skyrimspecialedition/mods/144138 | Upload to other sites not allowed; modification, asset use, forks and AI use require permission | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/world-of-ducky.md`](../mods/world-of-ducky.md) |
| Golden Egg Treasure Hunt SSE | Kahjiit Raj (original), fiskin1 (SSE port) | SSE 19437 | https://www.nexusmods.com/skyrimspecialedition/mods/19437 | Some assets belong to other authors. Upload and conversion allowed with credit; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/golden-egg-treasure-hunt.md`](../mods/golden-egg-treasure-hunt.md) |
| Additional Hearthfire Dolls | Kelretu | SSE 46930 | https://www.nexusmods.com/skyrimspecialedition/mods/46930 | Modification and asset use allowed without permission or credit; upload and conversion allowed with credit; forks and AI use require permission | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/additional-hearthfire-dolls.md`](../mods/additional-hearthfire-dolls.md) |
| Skyrim's Unique Treasures | clintmich, Icecreamassassin, SirJesto | SSE 5261 | https://www.nexusmods.com/skyrimspecialedition/mods/5261 | Some assets belong to other authors. Upload and conversion not allowed; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points | 2026-12-21 | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/skyrims-unique-treasures.md`](../mods/skyrims-unique-treasures.md) |
| Skyshards | Deadmano | SSE 60748 | https://www.nexusmods.com/skyrimspecialedition/mods/60748 | Some assets belong to other authors. Upload and conversion not allowed; modification, asset use, forks and AI use require permission; Donation Points require permission; no use in sold mods | 2026-12-21 | `to ask`: required master of its own patch, nothing of it is shipped. The patch names the path of its crystal model, read from the player's copy of the mod: confirm with the author before publication that this is fine; see [`../mods/skyshards.md`](../mods/skyshards.md) |
| Diziet's Player Home Bath Undressing for SkyrimSE (7.1.2.7) | Diziet (from the name of the mod, page not read) | SSE 30265 | https://www.nexusmods.com/skyrimspecialedition/mods/30265 | ? : the page answers 403 without an account. To read before the patch is published | - (tried 2026-12-22) | `not needed`: required master of its own patch, nothing of it is shipped; see [`../mods/diziet-bath-undressing.md`](../mods/diziet-bath-undressing.md) |
| SKSE64 | SKSE team (Ian Patterson, Stephen Abel and others) | SSE 30379 | https://www.nexusmods.com/skyrimspecialedition/mods/30379 | ? (license text not checked) | - | `not needed`: required, nothing of it is shipped; see [`../mods/skse64.md`](../mods/skse64.md) |
| SkyUI | SkyUI team (schlangster and others) | SSE 12604 | https://www.nexusmods.com/skyrimspecialedition/mods/12604 | "You may not use non-trivial parts of SkyUI in your mod unless given explicit permission" (source repository README, seen through a search); Nexus permissions: ? | 2026-12-21 | `not needed`: optional, nothing of it is shipped; see [`../mods/skyui.md`](../mods/skyui.md) |
| Nether's Follower Framework | netherworks | SSE 55653 | https://www.nexusmods.com/skyrimspecialedition/mods/55653 | ? (page not read) | - | `not needed`: optional, nothing of it is shipped; see [`../mods/nethers-follower-framework.md`](../mods/nethers-follower-framework.md) |
| powerofthree's Papyrus Extender | powerofthree | SSE 22854 | https://www.nexusmods.com/skyrimspecialedition/mods/22854 | ? : MIT in the README, GPL 3.0 in the LICENSE file of the [source repository](https://github.com/powerof3/PapyrusExtenderSSE); Nexus permissions: ? | 2026-12-21 | `not needed`: optional, nothing of it is shipped; see [`../mods/papyrus-extender.md`](../mods/papyrus-extender.md) |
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

The mod also **ships models and textures of its own** for them, under `meshes/BSC` and `textures/BSC`. Two kinds of matter go in them:

- works of other authors, all under CC0 or CC BY 4.0, each with its source and licence in [`assets/sources.json`](../../assets/sources.json)
  and its line in the [credits](../CREDITS.md);
- shapes of the base game and its expansions, combined again or scaled by a recipe of [`assets/meshes`](../../assets/meshes). They are read from
  the game when the models are built, and are not in this repository; the built models carry a copy of them.

**Open question before publishing (`?`)**: whether a copy of game geometry may be shipped in a model of ours is not sourced. The owner settles it before
any release. If it may not, the shapes named under each theme are to be drawn again, or placed by the path of the game's model. The recipes of
the containers that name a `mesh` of the game raise the same question.

No file of another mod goes in, and nothing of Skystone Castle: its art is Lazz's, and stays in his mod.

`tools/package.ps1` ships only the models that a record or a script names, with their textures. A recipe that no theme uses stays in the
repository, and its work in the credits, without going to the players.

The **CC BY 4.0** licence asks for the credit wherever the mod is shared: the lines of the credits go on the mod page as they are. Of the works
that the themes use, one is under CC BY 4.0, in the Hall of the Dragon Hunters. The others are under CC0 and ask for nothing; they are
credited all the same.

A Nexus resource may later enrich a theme only through an optional patch, `BetterSkystoneCastle-Theme<Mod>.esp`, once its permissions are
read and recorded here and on a page of `docs/mods/`. Resources looked at so far, none used: Dragon Cliff Manor SE (SSE 11583; read by the
research of 2026-12-22, permissions not quoted here, re-check before any use), Rustic Dragon Corpse SE (SSE 17639, `?`), banner resources
94919, 62655, 8724, 116289 and 10564 (`?`, not read).

### Hall of the Dragon Hunters

Records used: Skyrim.esm, Dragonborn.esm, SkystoneCastle.esp. Shipped: the models of `BSC/Hunters` that the theme places (the antler
chandelier, the giant's hand, the shield trophy, the bone crowns of the keep and of the towers, the showroom panels) and the textures of its walls.

| Work | Author | Licence | Used for |
|---|---|---|---|
| [Large_Antler_Chandelier_FBX](https://sketchfab.com/3d-models/large-antler-chandelier-fbx-84641f3024424a9983bd14146e5df4cb) | GetDeadEntertainment | **CC BY 4.0**, credit required | the antler chandelier of the company hall, with its textures; converted and reduced |
| Leather 033 B, Metal 046 B, Planks 025 A, Roofing Tiles 013 A | ambientCG | CC0 1.0 | leather, iron, planks, roof slates |
| Dark Paneled Wood | Dimitrios Savva | CC0 1.0 | wood panels |
| Medieval Wood | Rob Tuytel | CC0 1.0 | sooted and riveted wood |
| Wooden Gate | Amal Kumar | CC0 1.0 | gate wood |

The bone, braid, slate and timber textures are drawn by [`assets/pictures/hunters.py`](../../assets/pictures/hunters.py), from formulas alone.
Shapes of the base game copied in the shipped models (`?`, see above): `sovbonehand01` (the hand), `sovbonerib01` (the crowns), `nordherobattleaxe` (the trophy).

### Imperial Court

Records used: Skyrim.esm, SkystoneCastle.esp. Shipped: the models of `BSC/Imperial` that the theme places (columns, painted ceilings, drapes,
tapestries, statues, windows...) and the textures of its walls and floors. All the works are under CC0 1.0.

| Work | Author | Used for |
|---|---|---|
| Carpet 016, Fabric 026, Marble 009, 012, 016 and 021, Metal 048 C, Paving Stones 062 and 063, Tiles 074, 078, 081 and 131, Travertine 009 | ambientCG | carpets, cloth, marbles, gold, floors |
| Seven tapestries of Dido and Aeneas (Cleveland Museum of Art, 1915.79.1 to 1915.79.7) | Giovanni Francesco Romanelli and Michael Wauters | the tapestries |
| Five Muses (Cleveland Museum of Art, 2003.6.1 to 2003.6.5) | Charles Meynier | painted ceilings and paintings |
| Fancy Picture Frame 02 | Rico Cilliers and Rob Tuytel | frames of the paintings |
| Horse Statue 01 | Rico Cilliers | the horse |
| Lion Head | Tina | the lion |
| Marble Mosaic Tiles | Amal Kumar | a floor |
| Marble Tiles | Charlotte Baglioni | a floor |

Shapes of the base game copied in the shipped models (`?`, see above): the shrines of the Divines, `statueofmeridia01`, and plants (ivy, ferns, juniper, mountain
flowers).

### Dwemer Arcanum

Records used: Skyrim.esm, Dawnguard.esm, Dragonborn.esm, SkystoneCastle.esp. Shipped: the models of `BSC/Dwemer` that the theme places (gears,
pipes, columns, lamps, domes...) and the textures of its walls and floors. All the works are under CC0 1.0.

| Work | Author | Used for |
|---|---|---|
| Lava 002, Marble 006, 009, 012 and 016, Metal 035, 042 B, 046 B, 048 C and 058 C, Metal Plates 002 and 010, Paving Stones 079, Travertine 009 | ambientCG | basalt, onyx, brass, copper, iron, embers, floors |
| Crystal | iPoly3D | the crystal clusters |
| Metal Plate 02 | Rob Tuytel | dark plates |
| Modular Industrial Pipes 01 | Jorge Camacho | the pipes |
| Rusty Metal Grid | Amal Kumar | green plates |

**Open question before publishing (`?`)**: five models of this theme (`GearHung`, `GearWall`, `GearVault`, `GearAxle` and `EngineAxle`, recipes in
`assets/meshes/BSC/Dwemer`) hold a copy of the geometry of `dweplatformgear01.nif` (Dragonborn), in our own materials. See the question above.

## Skyshard Arcanaeum (2026-12-23)

**Open question before publishing (`?`)**: three models of this room, recipes in `assets/meshes/BSC/Arcanaeum`, hold a copy of the geometry of the game
or its DLC, in its own textures. See the question [above](#decoration-themes-2026-12-22).

| Model | Shape it is cut from | Used for |
|---|---|---|
| `Entry` | `winterholdtowerintwall10.nif` (Skyrim) | the wall of the tower with an opening to the hall |
| `Sill` | `seruinshallbg1way01.nif` (Dawnguard) | the floor between the hall and the tower |
| `ShardSpot` | `soulgempiece02.nif` (Skyrim) | the dull splinter of a Skyshard still to be found |

The crystal of a found Skyshard is no copy: it is the model of the Skyshards mod, read from the player's own files.

## Nexus settings for a future page

To fill in when the page exists: third-party content (yes, with permission), re-upload not
allowed, conversion not allowed, modification and asset use under our terms with credit, no donation points from assets,
AI "ask me". Credits field: Lazz and every integrated author, with Nexus links. Additional instructions: "This mod needs
Skystone Castle SE and ships none of its files. Records and assets of other mods remain their authors' work."
