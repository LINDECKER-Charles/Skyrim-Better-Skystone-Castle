# Better Skystone Castle

**English** | [Français](README.fr.md)

![Status](https://img.shields.io/badge/status-1.1.0-brightgreen) ![Game](https://img.shields.io/badge/Skyrim-SE%20%2F%20AE-blue) [![License](https://img.shields.io/badge/license-GPL--3.0--or--later-green)](LICENSE)

![Better Skystone Castle: a home that lives, a castle you shape](docs/images/cover.jpg)

An overhaul layer for **Skystone Castle SE** by Lazz: make it the most *useful* player home in Skyrim, not only a
beautiful one. Merchants and services, a full crafting wing, linked storage with auto-sorting, collection and display
rooms, and a curated aggregation of existing mods (each one required or patched, never bundled, always credited).

> **[Download version 1.1.0](https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/releases)**. In it: the [Collection Hall](docs/mods/collections.md), a new room that displays
> what you collected from nine mods, the [Great Library](docs/GREAT-LIBRARY.md), three storeys of books around the war map where your Skyshards stand, and the [Crafting wing](docs/CRAFTING-WING.md), rebuilt in this version: eight rooms, a cart that
> sorts everything into their containers, six merchants, and a fence who cleans what you stole. The rest of the castle is [built piece by piece](docs/CASTLE-WORKS.md), for gold, and
> [lived in](docs/HOUSEHOLD.md): people to hire, guests who pay rent, quarters for twenty followers, and a use for every room. Most of it has been played by its author only, some of it not at all: keep a save from before. See the [changelog](.github/CHANGELOG.md) and the [roadmap](docs/ROADMAP.md).

## In pictures

Cinematic renders of the rooms of the mod, not screenshots ([about them](docs/images/README.md)).

|  |  |
|---|---|
| [![Three decoration themes, bought piece by piece](docs/images/three-themes.jpg)](docs/CASTLE-WORKS.md#themes)<br>Three decoration themes, bought piece by piece | [![A crafting wing, and a cart that sorts everything](docs/images/crafting-wing.jpg)](docs/CRAFTING-WING.md)<br>A crafting wing, and a cart that sorts everything |
| [![31 people to hire](docs/images/people.jpg)](docs/HOUSEHOLD.md)<br>31 people to hire | [![335 places for the unique items of the game](docs/images/deep-armory.jpg)](docs/DEEP-ARMORY.md)<br>335 places for the unique items of the game |
| [![A library for 618 books](docs/images/great-library.jpg)](docs/GREAT-LIBRARY.md)<br>A library for 618 books | [![52 beds to plant](docs/images/terraced-gardens.jpg)](docs/TERRACED-GARDENS.md)<br>52 beds to plant |
| [![Nine collectible mods, all optional and not included](docs/images/supported-mods.jpg)](docs/mods/collections.md)<br>Nine collectible mods, all optional and not included | [![Beds for twenty followers](docs/images/vip-quarters.jpg)](docs/HOUSEHOLD.md#vip-quarters)<br>Beds for twenty followers |

## Permissions notice

Better Skystone Castle is a **patch** on Skystone Castle SE: a separate plugin that **requires** `SkystoneCastle.esp`
(and its BSA) as a master and ships only its own records, scripts and assets. It contains **no file of Skystone Castle**
and none of any other mod; players install Skystone Castle SE from its author's page. The author's permissions
(upload forbidden; modification and forks require permission) are recorded in
[`docs/nexus/permissions.md`](docs/nexus/permissions.md); a patch is neither an upload nor a fork or parallel version.
A courtesy notice to the author is drafted in [`docs/nexus/permission-request-lazz.md`](docs/nexus/permission-request-lazz.md).
If he objects, the project complies.

## Goals

- **Merchants and services**: general goods, blacksmith, alchemist, spell vendor, books, fence, trainers.
- **Crafting**: every station in one [wing](docs/CRAFTING-WING.md), with its materials next to it.
- **Progress**: a castle that starts small. The player pays for each section, hires the merchants and buys the [decorations](docs/CASTLE-WORKS.md).
- **Decoration themes**: the castle starts bare and is [dressed](docs/CASTLE-WORKS.md#themes) as the Hall of the Dragon Hunters, the Imperial Court or the Dwemer Arcanum, thirty elements each, bought one by one, down to the light, the fog and the towers outside, on the walls that Lazz built; switch theme at will.
- **A castle that works**: no room is only there to be looked at. A [household](docs/HOUSEHOLD.md) of 31 people to hire, guests in ten rooms, beds for twenty followers, meals served at
  the table, training, study, expeditions, [terraced gardens](docs/TERRACED-GARDENS.md) that are harvested every day, a carriage and an envoy for the bounties.
- **Storage**: one cart that sorts everything into the containers of each room. Each container shows what it holds.
- **Collections**: museum-style displays and patches for collectible mods.
- **Aggregation**: reuse existing mods instead of reinventing them; one page per mod in [`docs/mods/`](docs/mods/README.md).
- **Quality of life**: lighting and decoration fixes, portal hub, arena, shrines.

## Requirements

- Skyrim Special Edition / Anniversary Edition (developed and played on 1.7.104, no other version tried).
- **Skystone Castle SE** ([Nexus 2323](https://www.nexusmods.com/skyrimspecialedition/mods/2323)), installed from Nexus.
- Dawnguard, Hearthfire, Dragonborn.
- Optional: the mods shown in the Collection Hall, each with [its own patch](docs/mods/collections.md).
- [SKSE64](docs/mods/skse64.md), for the sorting cart of the crafting wing, for the VIP Quarters, for the registers of the museums and of the library, and to empty the Display Hall of a save that knew it.
- Optional: [SkyUI](docs/mods/skyui.md), for the configuration menu, which tells how far the castle and its collections are.
- Optional: [powerofthree's Papyrus Extender](docs/mods/papyrus-extender.md), for see-through glass on the empty places of the Collection Hall.
- Each integrated mod is listed in its [`docs/mods/`](docs/mods/README.md) page and the changelog when it is added.

## Install

1. Install [Skystone Castle SE](https://www.nexusmods.com/skyrimspecialedition/mods/2323) and [SKSE64](docs/mods/skse64.md).
2. Download `BetterSkystoneCastle-<version>.zip` from the [releases](https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/releases) and install it with your mod
   manager. Its installer offers a patch only when the mod it is made for is active.
3. On a save that knows the castle, first read [what closes for good](docs/CASTLE-WORKS.md#sections) and take your things out.

### Slower computers

The castle is large. In this order, what helps most ([figures](docs/CASTLE-WORKS.md#what-helps-more-than-the-levels)):

1. Install only the collection patches you want: the full Collection Hall is the heaviest room by far.
2. Avoid 4K texture packs, or bring your textures down to 1K.
3. Choose one of the four [levels of detail](docs/CASTLE-WORKS.md#levels-of-detail), on the page *Settings* of the configuration menu. Needs SkyUI.

## Development quick start

Windows, Mod Organizer 2, Creation Kit, Spriggit. Full guide: [`docs/SDK.md`](docs/SDK.md).

```powershell
Copy-Item local.settings.example.json local.settings.json   # fill in your paths
.\tools\setup-dev.ps1     # once: work/Data + junction into your MO2 mods folder
.\tools\build.ps1         # plugins/ (Spriggit text) -> work/Data/*.esp, scripts -> work/Data/Scripts
# edit in the Creation Kit through MO2, save, then:
.\tools\sync.ps1          # work/Data/*.esp -> plugins/ (Spriggit text), review the diff
.\tools\test.ps1          # every check that does not need the game to run, then commit
```

| Path | Content |
|---|---|
| `plugins/` | Our plugins as Spriggit text (source of truth) |
| `scripts/Source/` | Papyrus sources |
| `assets/` | Recipes of our own meshes and textures, built by `tools/containers` (never the built files) |
| `tools/` | PowerShell: `setup-dev`, `build`, `sync`, `works`, `navmesh`, `scenery`, `test`, `check-repo`. .NET: `works` (generator), `navmesh`, `audit`, `scenery`, `tests` |
| `docs/` | Architecture, SDK, workflow, roadmap, research, mods, permissions |
| `work/` | Git-ignored workspace (MO2 junction target) |

## Documentation

[Architecture](docs/ARCHITECTURE.md) · [Crafting wing](docs/CRAFTING-WING.md) · [Castle works](docs/CASTLE-WORKS.md) · [Household](docs/HOUSEHOLD.md) · [SDK](docs/SDK.md) · [Workflow](docs/WORKFLOW.md) · [Creation Kit guide](docs/CREATION-KIT-GUIDE.md) · [Roadmap](docs/ROADMAP.md) ·
[Research: Skystone Castle](docs/research/skystone-castle.md) · [Research: features](docs/research/features.md) ·
[Contributing](.github/CONTRIBUTING.md)

## Credits and license

- **Lazz**: [Skystone Castle SE](https://www.nexusmods.com/skyrimspecialedition/mods/2323), the home this project builds on
  ([LE original](https://www.nexusmods.com/skyrim/mods/54703)).
- Authors of the resources embedded in Skystone Castle, credited on its page: Zairaam and Natterforme (Tribunal Robes and
  Masks), Artisanix (Paintings and Frames), Blary (Open Books Resource, Ingredients Wall Art and Alchemy Clutter),
  stoverjm (Open Books Library), Oaristys and Tony67 (Modders Resource Pack), Eldiabs (WeaponRacks-Bookshelves-Plaques-Mannequins),
  berticus0001 (Berts Bits And Bobs), gutmaw (Snazzy HD Noble Beds), Tamira, Jokerine, Kalilies (KS Hairdos SSE), jpitner
  (treasure maps), icecreamassassin (Project Havok).
- **More Colorful Collectibles** ([Nexus 27873](https://www.nexusmods.com/skyrimspecialedition/mods/27873)): Mentha (with Tamira, Strotli, CDante, Skinnytecboy, credited on its page).
- **HP Lovecraft Books (SSE)** ([Nexus 57093](https://www.nexusmods.com/skyrimspecialedition/mods/57093)): stabtown and DanielKelly1978 (stories by H.P. Lovecraft, text from hplovecraft.com).
- **World of Ducky** ([Nexus 144138](https://www.nexusmods.com/skyrimspecialedition/mods/144138)): treboy and dae (full credits in the `Permissions.txt` shipped with the mod).
- **Golden Egg Treasure Hunt SSE** ([Nexus 19437](https://www.nexusmods.com/skyrimspecialedition/mods/19437)): Kahjiit Raj and fiskin1 (textures: Wyeko, struckdumb, super_chicken, bigsteve7743, Enchantedgal, Wandering Soul, kuschelirmel, Wisdoms_Pe, ttainted_sharben, Elder Scrolls Wiki); ESL version ([Nexus 103161](https://www.nexusmods.com/skyrimspecialedition/mods/103161)) uploaded by quasart.
- **Additional Hearthfire Dolls** ([Nexus 46930](https://www.nexusmods.com/skyrimspecialedition/mods/46930)): Kelretu (with Ic0nic0de, sirjesto).
- **Skyrim's Unique Treasures** ([Nexus 5261](https://www.nexusmods.com/skyrimspecialedition/mods/5261)): clintmich, Icecreamassassin and SirJesto (with Kettlewitch, RonnieMagnum, richardphat, clintster74, Bond123).
- **BadGremlins Collection** ([Nexus 15092](https://www.nexusmods.com/skyrimspecialedition/mods/15092)): BadGremlin.
- **Immersive Stolen Goods** ([Nexus 28431](https://www.nexusmods.com/skyrimspecialedition/mods/28431)): Skyward (with Oaristys, Tony67, CD PROJEKT RED, Elianora, Jokerine, mathy79, Stroti and Tamira, credited on its page).
- **100 Demon Skulls** ([Nexus 159426](https://www.nexusmods.com/skyrimspecialedition/mods/159426)): dwelker91.
- **Skyshards** ([Nexus 60748](https://www.nexusmods.com/skyrimspecialedition/mods/60748)): Deadmano; ESL version ([Nexus 115820](https://www.nexusmods.com/skyrimspecialedition/mods/115820)): WhereDeadAngelsLie.
- **Diziet's Player Home Bath Undressing for SkyrimSE** ([Nexus 30265](https://www.nexusmods.com/skyrimspecialedition/mods/30265)): diziet, after the scripts of psychoslaphead.
- **Nether's Follower Framework** ([Nexus 55653](https://www.nexusmods.com/skyrimspecialedition/mods/55653)): netherworks. **Dracula's Castle** ([Nexus 53976](https://www.nexusmods.com/skyrimspecialedition/mods/53976)): ayrasci - thedarkone1047. Optional: their followers can be sent to the VIP Quarters.
- Works in the public domain, under CC0 or CC BY 4.0, that some of our models and textures come from: [credits](docs/CREDITS.md).
- Every mod integrated later is credited here and in [`docs/mods/`](docs/mods/README.md).

Report a security issue privately: see [SECURITY.md](SECURITY.md).

**NOTICE.** Better Skystone Castle is free software under the [GNU GPL v3.0 or later](LICENSE). The license covers
**only the files of this repository**. It does not cover Skystone Castle, the embedded resources listed above, nor any
other third-party mod, which remain their authors' work under their own permissions.

<sub>Unofficial fan project, not affiliated with or endorsed by Bethesda Softworks or ZeniMax Media. The Elder Scrolls and
Skyrim are trademarks of their owners.</sub>

<sub>THIS MATERIAL IS NOT MADE, GUARANTEED OR SUPPORTED BY ZENIMAX OR ITS AFFILIATES.</sub>
