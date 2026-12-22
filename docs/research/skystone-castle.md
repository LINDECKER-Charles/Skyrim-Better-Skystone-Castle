# Research: Skystone Castle ecosystem and permissions

Date: 2026-12-20. Method: Nexus pages read through a browser session. Rows marked **verified** were read on the Nexus
page itself; **unverified** or `?` means not seen: check before relying on it. Permissions are the author's stated terms,
not legal advice; the ledger that tracks them is [`../nexus/permissions.md`](../nexus/permissions.md).


## 1. Skystone Castle SE (verified)

- Page: https://www.nexusmods.com/skyrimspecialedition/mods/2323 (SSE id 2323)
- Author (Created by): Lazz. Uploader account: skyrimlazz.
- Version 1.6. Last updated 2018-06-13. Original upload 2016-11-02.
- Stats: 4,689 endorsements, 77,605 unique DLs. 3 files. Virus scan: safe.
- Original LE mod: "Skystone Castle", Nexus Skyrim LE id 54703, https://www.nexusmods.com/skyrim/mods/54703, by Lazz (LE last updated 2018-03-02, original upload 2014-06-08). Verified.
- Location: outside Whiterun at the foot of the hills, near Secunda's Kiss giant camp. Must be purchased for 60,000 gold (sign in the doorway).
- Hearthfire: needs "Hearthfire multiple adoptions" and the "Bless Home" spell to move children in.
- Features (author): Throne Room (bedrooms, private pool, kids room 6 beds), Armory (crafting stations, display room, pool), Dining Hall (bar, large pool, library, 10 guest beds), Underkeep (war room, Talos shrine, vampire room 6 beds), Guardhouse (10 beds, pool), stable, gatehouse, jail, teleport spell, 27 NPCs, auto-undressing NPCs at pools (toggle buttons in the master bedroom). Displays: dragon claws, dragon priest and DB masks, bug jars, black books, Elder Scrolls, daedric artifacts, paragons, unique items. v1.6 added a separate display room, hold displays for armors/shields/thane weapons, spider crafting and staff enchanting in the guardhouse.
- Recommended mods (author): Amazing Follower Tweaks SE (6656), My Home is Your Home (7096), Hearthfire multiple adoptions (3862), Decorator Helper (11708), RUGNAROK SE (5436). The page lists no hard requirements besides Hearthfire/adoptions.
- Languages on Nexus: FR 168582, DE 37431 and 7490, RU 142158, ZH 39145 and 181925, ES 44352.

### PERMISSIONS (verbatim from the Nexus "Permissions and credits" section, SSE 2323)
- Other authors' assets: "Some assets in this file belong to other authors. You will need to seek permission from these authors before you can use their assets"
- Upload permission: "You are not allowed to upload this file to other sites under any circumstances"
- Modification permission: "You must get permission from me before you are allowed to modify my files to improve it"
- Conversion permission: "You are not allowed to convert this file to work on other games under any circumstances"
- Asset use permission: "You must get permission from me before you are allowed to use any of the assets in this file"
- Assets in mods being sold: not allowed. Donation Points: must get permission.
- AI modification and training: must ask. Forks/parallel versions: "You must ask me before using my files to create forks/parallel versions" (explicitly includes unofficial versions, upgrades, updates, alternative versions).
- Author notes: "Please do not upload to other sites." The mod itself is opted in to Donation Points.
- LE page (54703) has the same restrictive profile (upload no, modify ask, conversion no, assets from others).
- File credits (third-party assets embedded, each with its own permissions): Tribunal Robes and Masks (Zairaam, Natterforme), Paintings and Frames (Artisanix), Open Books Resource (Blary), Open Books Library (stoverjm), Ingredients Wall Art and Alchemy Clutter (Blary), Modders Resource Pack (Oaristys, Tony67), WeaponRacks-Bookshelves-Plaques-Mannequins (Eldiabs), Berts Bits And Bobs (berticus0001), Snazzy HD Noble Beds (gutmaw), Resources by Tamira, Resources by Jokerine, KS Hairdos SSE (Kalilies), jpitner (treasure maps), Project Havok (icecreamassassin).

### Consequence for the repo (analysis)
- Ask-first on modify, asset use and forks. The only defensible default is a separate plugin that lists SkystoneCastle.esp as a master and ships none of its meshes, textures, scripts, BSA contents or the ESP itself. This is the model used by existing addons.
- Do not redistribute SkystoneCastle.esp/.bsa; the repo must tell users to install from Nexus.
- An overhaul that moves or replaces cells and objects in the original ESP is a "modification" and a "fork"; get Lazz's written OK (Nexus PM or comment on the page) before releasing. Keep the permission request and the answer in the repo (docs/permissions). No reply means treat it as "no" for anything beyond a master-dependent plugin.
- Editing the ESP in the CK locally for personal use is not distribution, but do not publish the result.
- Embedded third-party assets add a second layer; we can only rely on them via the master, not copy them.
- Open-sourcing is fine for our own plugin sources and scripts. Permission to use Lazz's assets is not transferable through an open-source licence, so keep him out of the licence scope.
- Note: the SSE page itself has a stray statement on LE conversion: conversion to other games not allowed, which is irrelevant for LE to SE here.

## 2. Addons and patches referencing Skystone Castle

| Name | Author | Nexus id | URL | What | Version | Permissions | Status |
|---|---|---|---|---|---|---|---|
| Skald's Mail for Skystone Castle | Henrikof501 | 158840 | https://www.nexusmods.com/skyrimspecialedition/mods/158840 | Adds a mailbox (updated 2025-09-10) | SSE | no modify (even fixes), no asset use, no conversion, no upload | verified |
| Skystone Castle SE - Botox Patch - NPC Overhaul | TigerV2 | 115842 | https://www.nexusmods.com/skyrimspecialedition/mods/115842 | NPC face/body "botox" patch (updated 2024-04-04) | SSE | modify ask, asset use ask, no upload/conversion | verified |
| General Stores Collection of Home Addons | Draco1122 | 95585 | https://www.nexusmods.com/skyrimspecialedition/mods/95585 | Auto-sort (General Stores) patches for many homes, Skystone Castle included (updated 2023-07-25) | SSE | modify ask, asset use ask, no upload/conversion | verified (page lists Skystone; file contents not inspected) |
| Skystone Castle Vampire Underkeep | Saint Grimm Productions (uploader saintgrimm92) | 100075 (Skyrim LE) | https://www.nexusmods.com/skyrim/mods/100075 | Turns the Underkeep into a vampire hideout (blood chalice, cattle). Needs Hassildor, Sicarius' Refuge, Sanctuary Reborn | LE (2019-11-01) | modify ask, asset use ask | verified |
| Skystone Castle SE - CHS - With Light | GUNDAMmk2 | 181925 | https://www.nexusmods.com/skyrimspecialedition/mods/181925 | Simplified Chinese translation (2026-06-07). Name suggests lighting but unverified | SSE | modify allowed with credit, asset use allowed with credit, no upload | verified (page); lighting content unverified |
| Translations | see Nexus list | 168582 FR (Yoneda Kin, from Lazz), 37431 DE (BruderTolpatsch), 7490 DE (skyrimlazz), 142158 RU (CREAT0R34), 39145 ZH (SoulTraitor), 44352 ES (Rubenoky) | https://www.nexusmods.com/skyrimspecialedition/mods/<id> | Translations | SSE | ? | author names verified from the SSE 2323 page, permissions unverified |
| Vampiric edition (user file) | nibiros13 | ? (Google Drive link in a comment) | n/a | Personal edit of the mod, off-Nexus | SSE | ? | unverified; do not use |
| Interior Vs Exterior Brightness Settings SSE | Dylbill | 34760 | https://www.nexusmods.com/skyrimspecialedition/mods/34760 | Recommended by a commenter for the dark castle; generic, not Skystone-specific. Assets usable with credit | SSE | asset use allowed with credit | verified (generic tool) |

Not found: Nexus "Mods using this mod (12)" list could not be expanded (the 12 entries did not render); a Lux/lighting patch for Skystone, followers or navmesh addons were not found by search. A commenter asked for a Lux patch in 2026-05, so none likely exists. The Nexus search for "Skystone" returned only the rows above plus the translations, so the list is probably complete on Nexus by name. Patches that do not carry "Skystone" in their title would be missed.

Compatibility notes: other Whiterun-area castles list Skystone Castle as incompatible (same location); one Nexus page mentions a conflict with Castle Valdmire. Exact ids unverified. A SSE page comment reports a landscape seam near the castle (visible mountain seam, no confirmed fix).

## 3. Known bugs and complaints (from the Posts tab, page 1 of 10, 2025-11 to 2026-12, unverified beyond the quoted comments)
- Dark interiors, user asked for lighting mods (2026-08). Suggested workarounds: Vivid Weathers, Enhanced Lights and FX, Interior vs Exterior Brightness.
- No Lux patch (2026-05).
- Flickering stair textures in the garden room (2026-03).
- Beds do not work with SexLab as of 2026 (2026-12).
- Enchanting tables other than the armory one destroy items when disenchanting with the Vokriinator "Preserver" perk (2018 style script issue, 2026-11).
- Cannot remove NPCs (answered: buttons in the master bedroom).
- Children's room: 6 kids unwanted, wish for a follower bedroom (2026-06).
- Commenter on utility: after paying 60k, no storage (no food, alchemy, smithing, soul gem storage), no private area, must buy gear from own NPCs, no income/upkeep economy (2025-12). That matches the gap this project targets.
- Positive/neutral: stable, no crashes, many beds; stable path hard to reach, NPCs ugly (recommend an overhaul), editable via console.
- Perf: commenters report an FPS drop risk with many items; the 298 MB BSA size was not independently verified.
- Posts pages 2-10 not read. Reddit/other sources not checked.

## 4. General Stores auto-sort mod
- Original: General Stores - storage resource for packrats, Harvey2112, Skyrim LE id 18340, https://www.nexusmods.com/skyrim/mods/18340 (last update 2013-01-19). Verified. Permissions: upload no, modification allowed with credit (bug fixes/improvements OK), conversion no, asset use ask, forks ask. Author stated v2.3 is end of development.
- SE convert (candidate sorting mod): "General Stores - Auto Sorting Cloud Storage Resource for packrats SE Convert", Created by Harvey2112 and Draco1122 (uploader draco1122), SSE id 4322, https://www.nexusmods.com/skyrimspecialedition/mods/4322 (last updated 2023-07-15, original 2016-11-15). Verified.
  - Permissions: "Permission are the same as they are on original mod" (so modify with credit, asset use ask, no upload, no conversion).
  - Credits: Harvey2112, JustinOther (Bag of Holding), Sollar, Blary, Oaristys, tyco1709, sexray catt, Brumbek (SMIM), Ethatron, Kevkas.
- Skystone integration: yes. The description of 4322 lists Skystone Castle among its player-home addons (link to 2323). The patch is in Draco1122's "General Stores Collection of Home Addons" (id 95585), which lists Skystone Castle. The collection file content was not inspected, so master chest placement is unknown.
- Related: Hearthfire Automated Storage (25154, LE) requires GS v2.3; Auto Sorting for Skyrim 49523 and Quartermaster 180327 are separate, alternative sorting mods (unverified, from search snippets).

## 5. How aggregators handle credit and permissions (general practice, not verified on specific pages)
- Ship only your own work; require masters instead of redistributing assets. Link to original Nexus pages in the README, a CREDITS file, and in the Nexus description.
- Keep a permissions ledger per dependency: mod, author, id, link, permission snapshot and date. Re-check before each release. Where the author says "ask", ask by Nexus PM and archive the answer; no answer means do not use.
- Patches for another mod are normally plugins mastered on it (as LOTD patch hubs, Wabbajack lists and "patch collections" do), with the patch author's own permissions stated.
- Do not upload or bundle someone else's files if their upload permission says no, even in "open source" form. Avoid putting third-party BSA content in git; use build scripts that read the contributor's installed copy.
- Credit authors of embedded resources (here the 14 resources listed above) in the Nexus-style credit block as well.
- Legal reminder: Nexus permissions are the author's stated terms; an MIT/GPL licence on our repo covers only our files.

## 6. Other Skystone-related plugins (added after the first pass)

These two Skystone-specific plugins from other mods are **excluded from the former dev MO2 profile** (minimal:
DLC, Creation Club, Skystone Castle SE, our dev folder) and are integration candidates only.

| Plugin | From | Author | Nexus id | What | Permissions | Status |
|---|---|---|---|---|---|---|
| `GSSkystoneCastlePatch.esp` | General Stores Collection of Home Addons | Draco1122 | 95585 (SSE) | Auto-sort (General Stores) patch for Skystone Castle | modify ask, asset use ask, no upload/conversion (page 95585, section 2) | plugin name only; file contents not inspected |
| `dz_skystone.esp` | "Diziet's Player Home Bath Undressing for SkyrimSE" | ? (name suggests Diziet) | 30265 (SSE) | Pool/bath undressing for Skystone Castle: its own trigger over each bath | ? (page not readable without an account) | patched, see [its page](../mods/diziet-bath-undressing.md) |
