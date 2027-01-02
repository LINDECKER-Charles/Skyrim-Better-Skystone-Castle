# The Nexus page, field by field

What the page holds, for version 1.1.0. The texts to paste are in [`description.bbcode`](description.bbcode), [`summary.txt`](summary.txt) and
[`file-description.txt`](file-description.txt).

**State on 2027-01-02**: the draft exists, not published: https://www.nexusmods.com/skyrimspecialedition/mods/204950. Its file is still the archive of 0.2.0: that of 1.1.0 has to be there before the page goes public. Still to enter: the
description, the order of the pictures, three of them made again (`03`, `04`, `07`), and the video.

The pictures, the thumbnail, the video and the archive are not in this repository: they are in `local/nexus/`, which git ignores. Smaller copies of most pictures are in [`docs/images`](../images/README.md).

## Mod details

| Field | Value |
|---|---|
| Name | Better Skystone Castle |
| Category | Player homes, as Skystone Castle SE |
| Version | 1.1.0 |
| Author | The name of the account that uploads |
| Language | English |
| Summary | [`summary.txt`](summary.txt), 350 characters at most |
| Tags | Locations - Player-Owned, Locations - Buildings, Quality of Life, Compatibility Patch. The form has no tag for the expansions |
| Content disclosure | *AI Assisted*, chosen by the owner. Mandatory for new mods, see the [rules](https://help.nexusmods.com/article/180-ai-policy-changes-2026) |

## Description

Paste `description.bbcode` as it is. Its pictures are those of [`docs/images`](../images/README.md), read from the `main` branch: a picture changed there changes on the page, and none may be renamed or removed while the page shows it.
`python -m release.nexus preview --version 1.1.0` draws the page before it is pasted.

The video goes under the first paragraph, on a line `[youtube]<identifier>[/youtube]`, once everyone can see it.

## Requirements

| Mod | Nexus | Note to write |
|---|---|---|
| Skystone Castle SE | 2323 | Required. Install it first |
| Skyrim Script Extender (SKSE64) | 30379 | Required, for your version of the game |
| SkyUI | 12604 | Optional: configuration menu |
| powerofthree's Papyrus Extender | 22854 | Optional: see-through glass on the empty places |

Entered as "Mod requirements". The list of official DLC of the form does not name Dawnguard, Hearthfire and Dragonborn: the description does. The mods on display are named in the description only: a player must not believe that they are needed.

## File

| Field | Value |
|---|---|
| Archive | `BetterSkystoneCastle-1.1.0.zip`, the one of the [GitHub release](https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/releases/tag/v1.1.0), not a new build |
| SHA-256 | On the page of the GitHub release |
| Name | Better Skystone Castle |
| Kind | Main file |
| Description | [`file-description.txt`](file-description.txt), 255 characters at most |

## Pictures

In this order: what the mod does, then its themes room by room. The first one is the thumbnail of the page. Every picture says that it is a cinematic render.

| File | Title |
|---|---|
| `01_cover` | A home that lives. A castle you shape. |
| `02_three_themes` | One castle, three themes |
| `03_crafting_wing` | The Crafting Wing |
| `04_workshops` | Six merchants and a fence |
| `05_deep_armory` | The Deep Armory: 335 places |
| `06_unique_items` | A place for each unique item |
| `07_collection_hall` | The Collection Hall (mods optional, not included) |
| `08_supported_mods` | Nine collections on display (mods optional, not included) |
| `09_great_library` | The Great Library |
| `10_skyshards` | Skyshards, by Deadmano (optional, not included) |
| `11_people` | 31 people to hire |
| `12_dining_hall` | A castle that earns its keep |
| `13_guests` | Paying guests |
| `14_every_room` | Every room has a use |
| `15_vip_quarters` | VIP Quarters: twenty beds for your followers |
| `16_terraced_gardens` | Terraced Gardens |
| `17_books_crops_visitors` | Books, crops and visitors |
| `18_sanctum` | The sanctum of the Deep Armory |
| `19_piece_by_piece` | Bought piece by piece |
| `20_dragon_hunters` | Hall of the Dragon Hunters |
| `21_imperial_court` | Imperial Court |
| `22_dwemer_arcanum` | Dwemer Arcanum |
| `23_panorama_dusk` | The castle at dusk |
| `24_panorama_court` | The keep |
| `25_panorama_walls` | The walls |

Still to add: screenshots taken in the game.

## Permissions and credits

Accepted by the owner on 2026-12-24: the choices are those of Skyshards Quest Markers, by the same author.

| Field | Value |
|---|---|
| Assets of other authors | Yes: some textures and models are made from CC0 works, and some models copy shapes of the game ([ledger](permissions.md#copies-of-game-geometry)) |
| Upload to other sites | Not allowed |
| Modification | Allowed with credit |
| Conversion to other games | Not allowed |
| Use of the assets | Allowed with credit |
| Assets in sold mods | Not allowed |
| Assets in mods that earn Donation Points | Not allowed |
| AI modification and training | Ask me |
| Forks and parallel versions | Allowed with credit |
| Donation Points | Not opted in |

**Author's instructions**

> This mod needs Skystone Castle SE by Lazz and ships none of its files. Records and assets of other mods remain their authors' work: the permissions above cover the work of this mod only. The scripts, the recipes and the tools are
> under GPL-3.0-or-later: github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle. If you build on this mod, keep the credits and the licence of the files you reuse. If you are the author of a mod named here and want something changed or
> removed, contact me.

**File credits**

> Lazz: Skystone Castle SE (nexusmods.com/skyrimspecialedition/mods/2323), the castle this mod is built on.
> Mods on display, all optional and not included: Skyrim's Unique Treasures (clintmich, Icecreamassassin, SirJesto), More Colorful Collectibles (Mentha), HP Lovecraft Books (stabtown, DanielKelly1978), Golden Egg Treasure Hunt SSE
> (Kahjiit Raj, fiskin1), World of Ducky (treboy, dae), Additional Hearthfire Dolls (Kelretu), Skyshards (Deadmano), Skyshards - Tweaks and ESLed (WhereDeadAngelsLie), Golden Egg Treasure Hunt SSE - ESL FLAGGED (uploaded by quasart),
> Legacy of the Dragonborn BadGremlins Collection (BadGremlin), Immersive Stolen Goods (Skyward), 100 Demon Skulls (dwelker91).
> diziet: Player Home Bath Undressing, for which a patch is made, after the scripts of psychoslaphead.
> SKSE team, SkyUI team, powerofthree.
> Created using Lava 002, Leather 033 B, Marble 012, Metal 048 A and Metal 048 C from ambientCG.com, licensed under the Creative Commons CC0 1.0 Universal License.

The GPL of the repository lets anyone share its files again, whatever the page says: "not allowed" there covers the archive, whose models hold copies of shapes of the game.

## Video

YouTube, private until the page is public: its last screen invites to download the mod on Nexus.

| Field | Value |
|---|---|
| Address | https://youtu.be/a7gKfRH4v9w, uploaded as private on 2026-12-24 |
| File | `trailer_v8.mp4`, 2 min 34 s. It shows the castle of 0.2.0: `trailer_1.1.0.mp4`, of the same length, replaces it |
| Title | Better Skystone Castle - Skyrim SE Mod Trailer |
| Thumbnail | `youtube_thumbnail.jpg` |
| Made for kids | No |
| Category | Gaming |
| Tags | skyrim, skyrim mods, skyrim special edition, skystone castle, player home, skyrim player home, castle, nexus mods |

**Description**

> A home that lives. A castle you shape.
>
> Better Skystone Castle turns Skystone Castle SE into a home you rebuild and run: eighteen sections to build, three decoration themes bought piece by piece, people to hire, guests who pay rent, a crafting wing that sorts your loot, a museum, a library and
> gardens.
>
> Cinematic renders of the rooms, the people and the animations of the mod. This is not gameplay.
>
> Required: Skystone Castle SE, by Lazz - https://www.nexusmods.com/skyrimspecialedition/mods/2323
> Source code and changelog: https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle
>
> Mods on display, all optional and not included: Skyrim's Unique Treasures (clintmich, Icecreamassassin, SirJesto), More Colorful Collectibles (Mentha), HP Lovecraft Books (stabtown, DanielKelly1978), Golden Egg Treasure Hunt SSE (Kahjiit Raj, fiskin1),
> World of Ducky (treboy, dae), Additional Hearthfire Dolls (Kelretu), Skyshards (Deadmano).
>
> Music and sounds: The Elder Scrolls V: Skyrim, Bethesda Softworks.
>
> Unofficial fan project, not affiliated with or endorsed by Bethesda Softworks or ZeniMax Media.
> THIS MATERIAL IS NOT MADE, GUARANTEED OR SUPPORTED BY ZENIMAX OR ITS AFFILIATES.

Add the address of the Nexus page as the third line once it exists.

**Copyright check of YouTube, 2026-12-24**: one claim on the sound, from 2:01 to 2:21, by WMG for Cloud 9 Recordings: "Dragonborn (Original Mix)", Headhunterz. The film plays the main theme of the game there (`mus_maintheme.xwm`).
The video is blocked in Russia and Belarus only, without a strike on the channel. The claim was not disputed.

**To be answered by the owner**: the question of YouTube on altered content, left empty.

## Before the page goes public

1. Check that the virus scan of the archive is over.
2. Open the page as a draft and read it whole: pictures, links, marks left in the text.
3. Answer the question of YouTube on altered content, make the video public, or unlisted, and put it on the page.
4. Check that the main file is the one of the version: the Manage files page names its version and its size.
5. Publish, then link the page from the README and from the GitHub release.
6. Turn the sending of the next versions on: [`WORKFLOW.md`](../WORKFLOW.md#sending-a-version-to-nexus).
