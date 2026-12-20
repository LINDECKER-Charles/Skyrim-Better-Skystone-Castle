# Research: features and mods catalogue

Date: 2026-12-20. Method: web search snippets and GitHub READMEs. nexusmods.com returned HTTP 403 to every direct fetch,
so Nexus data is limited to search snippets. Anything not seen is `?`. **verified** = seen in a source during the research;
**unverified** = candidate only, check the page. No author or id was guessed. Ranked backlog: [`../ROADMAP.md`](../ROADMAP.md).


Base mod: Skystone Castle SE - Nexus SE 2323 (https://www.nexusmods.com/skyrimspecialedition/mods/2323). Created by Lazz, uploaded by skyrimlazz (verified, snippet). Reported: large fortified castle, underkeep with vampire room and followers (snippet, unverified). Permissions: verified later, restrictive (upload forbidden; modification, asset use and forks need the author's permission): see [skystone-castle.md](skystone-castle.md). Plan = patch-only, never ship its assets/ESP.

Key licensing note: the repo is open source, but most Nexus mods are NOT redistributable. Aggregation = hard master dependency + our own patch plugin (own records only), never bundled third-party files. Frameworks under MIT (SLID, SPID, PapyrusExtender per README) can be depended on or even vendored with notice.

## 1. Merchants, trainers, services

| Name | Author | Nexus | Provides | SKSE / AE | Perms | Status |
|---|---|---|---|---|---|---|
| Hearthfire merchants | ? | SE? URL seen: skyrim/mods/89741 (LE page) | Live-in general goods merchants per Hearthfire home | needs Hearthfire; SE port ? | ? | unverified |
| Lore-friendly Khajiit home | ? | skyrim/mods/35904 (LE) | 4 master trainers + 4 merchants | ? | ? | unverified, LE page |
| Sjel Blad Castle | ? | skyrim/mods/41612 (LE) | Castle w/ armory, forge, vault, 2 vendors | ? | ? | unverified, design reference only |
| Dovahkiin Villa | ? | skyrim/mods/12241 (LE) | Twin vendors (smithing/alchemy) | ? | ? | unverified, reference only |
| Caethspell Caverns | ? | skyrim/mods/31794 (LE) | Merchants + added crafting stations | ? | ? | unverified, reference only |
| SLID auto-sell | Ohfor | SE 172801 | Auto-sells items of a designated container on sleep/wait; vendor visit bonus (needs Investor perk) | see section 3 | MIT (GitHub) | verified |

Finding: I found no SE "steward / fence / bank" framework in snippets. Vanilla-style approach is native: own NPCs with VendorFaction + merchant chests (chest placed in the home, ref'd by faction), trainers via class/AI package. No third-party needed; avoids conflicts. Spell vendor / fence / bank: native ESP (fence = vendor faction w/ stolen-goods flag; "bank" = alias to storage/gold chest + optional SLID auto-sell).

## 2. Crafting

| Name | Author | Nexus | Provides | SKSE / AE | Perms | Status |
|---|---|---|---|---|---|---|
| SCIE - Skyrim Crafting Inventory Extender | Ohfor | SE 170497 (RU translation 170517) | Craft from nearby marked containers, zero-transfer combined inventory, SLID networks as sources, saddlebags; no LOTD Safehouse support without patch | SKSE64 2.2.3+, SE 1.6.1170 (per 170517 snippet) | ? | verified (snippet) |
| Crafting Containers | ? | SE 92825 | Crafting from containers; needs No.esp OR ConsoleUtil | ? | ? | unverified |
| Crafting Pulls Resources from Containers (LOTD config page) | ? | SE 137693 | Container-pull crafting; LOTD config; won't activate recipes needing ingredient in inventory | ? | ? | unverified |
| Quartermaster - A Crafting and Sorting System | ? | SE 180327 | Scripts for mod authors (esp. homes): auto-sort to defined containers, link containers to crafting stations, optional SOS loot script; compat: CC recipes, Complete Alchemy&Cooking, CCOR; incompat Auto-Loot unless disabled | ? | ? | verified (snippet) |
| Skyrim Crafting stations list | UESP wiki Castles:Workstations | https://en.uesp.net/wiki/Castles:Workstations | Reference of workstations across castle homes | n/a | n/a | verified |
| Atronach Forge mods (69458 LE; 117235 enchanting; 106180 fix; 132680 staff enchanter overhaul) | ? | skyrim/69458, SE 117235, SE 106180, SE 132680 | Atronach forge extensions/fixes; staff-enchanting overhaul | ? | ? | unverified |

Native work: forge, smelter, tanning rack, grindstone, workbench, arcane enchanter, alchemy lab, cooking pot/oven, Atronach Forge (needs DLC Dawnguard? - vanilla Atronach Forge is base game furniture `AtronachForge`), staff enchanter (Dragonborn/SE base; verify), Hearthfire planters (Hearthfire DLC activators; hard master on Hearthfire.esm acceptable since AE/SE ships it).

## 3. Storage and sorting

| Name | Author | Nexus | Provides | SKSE / AE | Perms | Status |
|---|---|---|---|---|---|---|
| SLID - Skyrim Linked Item Distribution | Ohfor (OhforTheGamer) | SE 172801; https://github.com/ohfor/slid | Master container routes items by 52 filters/12 families; Whoosh quick-deposit; Restock; auto-sell; LOTD museum filter (needs TCC); NFF/KWF follower storage; Container Lists (bundled LOTD Safehouse + General Stores); INI "Link Presets" (ships Eli's Breezehome preset) -> **we can ship a Skystone preset by INI only**; SCIE integration; 13 languages | SKSE64, SkyUI, Address Library; SE/AE >=1.5.97; 1.6.1170/1.7 not stated in README | MIT | verified |
| Quartermaster | ? | SE 180327 | see section 2 | ? | ? | verified (snippet) |
| Aetherial Link - Cloud and Linked Storage | ? (add-on patches by aragonit) | SE 180174 | Configurable container network linked to "Aetherial Nexus"; OCF 2.0 sorting rules; v2.01 seen | ? | ? | verified (snippet) |
| Arcane Vaults - Linked Storage | ? | SE 187254 | Same storage network accessed from multiple bound containers | requires SKSE | ? | verified (snippet) |
| AK Auto Sort | ? | SE 44235 | Keyword sorting into containers when in same cell | ? | ? | unverified |
| Auto Sorting (skyrim 49523, LE) | ? | skyrim/49523 | Auto-sort; lists SKSE+SkyUI | ? | ? | unverified |
| Hearthfire auto-sort | ? | SE 95040 | Auto-sort script on Hearthfire starter chests only | ? | ? | unverified |
| Legacy of the Dragonborn config for crafting pull | ? | SE 137693 | see section 2 | ? | ? | unverified |

Note: the existing sorting mod considered here is General Stores (Nexus SSE 4322, patches in 95585): see [skystone-castle.md](skystone-castle.md) section 4 and [../mods/general-stores.md](../mods/general-stores.md). Recommendation: pick ONE network system (SLID+SCIE is best documented, MIT, INI-preset based, no ESP edit needed).

## 4. Collection and display

| Name | Author | Nexus | Provides | SKSE / AE | Perms | Status |
|---|---|---|---|---|---|---|
| Legacy of the Dragonborn (LOTD) SSE | ? (team) | SE 11802 | DLC-size museum; 4,500+ possible displays; v5.6.5 older page, UESP lists 6.10.x (UESP snippet) | works with 1.5.x and 1.6.x (patch-page statement) | ? | verified |
| Legacy of the Dragonborn Patches (Official) / Patch Central | LOTD team | SE 30980 | Official patch collection (FOMOD) for display of other mods; official patches work on SE 1.5.x and AE 1.6.x (user statement) | ? | ? | verified |
| Legacy Patches (Official) PTBR | ? | SE 136102 | PT-BR translation of patches | n/a | ? | unverified |
| The Curator's Companion (TCC) | LOTD team now maintains (original curator Ic0nicode per snippet) | SE ? (candidate page 38529, unverified) | Relic tracking; has its own FOMOD; TCC patches 65+ on its patch page; LOTD 6.2.1+ / TCC 7.0.2+ needed for patches (a patch page) | ? | ? | partly verified |
| LOTD dev kit / patch rule | LOTD team | on SE 11802 page | LOTD page states display-space patches must use the LOTD developer's kit, other methods can land a patch on the incompatibility list | n/a | n/a | verified (snippet) |
| Modder Display Compendium | MrDanSG1 | SE 62732 | Display compendium for modders (Elder Scrolls, Black Books, etc. displays) | ? | ? | verified (snippet) |
| (companion file) | MrDanSG1 | SE 82743 | Credits reference the Compendium; purpose unseen | ? | assets author's or free-to-use | unverified |
| Tool to integrate house/display mods into LOTD (skips Black Books) | ? | SE 25236 | Integrates storage/display/house mods with LOTD | ? | ? | verified (snippet) |
| Requiem hall of 100+ displays | ? | SE 36998 | Requires LOTD | ? | ? | verified (snippet) |
| Dragonborn Museum visual overhaul | ? | SE 97237 | Visual retex of museum | ? | ? | verified (snippet) |
| LOTD Safehouse | LOTD feature | (in 11802) | Storage/home inside LOTD; SCIE cannot support it without patch; SLID ships container list | | | verified (SLID/SCIE docs) |
| Unofficial LOTD patches with TCC tracking (e.g. Brhuce Hammar 54802, Lost Wonders of Mzark 45224) | ? | SE 54802, SE 45224 | Examples of third-party display patches | ? | ? | verified (snippet) |

Not found: Skyshards display mod, standalone museum without LOTD (search returned nothing - do not claim existence). Treasure maps, Daedric artifacts, dragon claws, masks, guild collections, CC items: all covered by LOTD core/patches (not itemised here: unverified).

Which makes scripted auto-display easy: LOTD's own display system (dev kit) - no generic framework found. The official route is to write a LOTD patch with its dev kit; otherwise a non-LOTD approach needs our own Papyrus (display refs enabled on pickup) - high effort. BOS/SPID cannot replace display logic.

## 5. Quality of life and utility

| Name | Author | Nexus | Provides | SKSE / AE | Perms | Status |
|---|---|---|---|---|---|---|
| Alternate Fast Travel | ? | SE 21047 | Portal spell, portals connect to one hub | ? | ? | verified (snippet) |
| Multiple Location Player Home | ? | SE 6775 | Home exit-city selection | ? | ? | verified (snippet) |
| Crossroads Cellar | ? | SE 9367 | One cellar linking all player homes | ? | ? | verified (snippet) |
| Alheim | ? | skyrim/99556 (LE) | Home w/ access in all hold capitals | ? | ? | unverified; design ref |
| Northern Cardinal | ? | SE 104371 | Ship home w/ fast travel (Solitude/Dawnstar/Windhelm) | ? | ? | verified (snippet) |
| Combat Dummy + Arena home mod | ? | SE 2692 | XP dummy by right-hand skill, arena w/ spoils chest | ? | ? | verified (snippet) |
| Training dummy / archery target mod | ? | SE 23698 | Script-driven dummies | ? | ? | verified (snippet) |
| Shrines (Daedric Princes + Divines, Sithis, Auriel; craftable "Chest of Shrines") | ? | SE 10024 (mirror 84033 LE) | Placeable shrines | ? | ? | verified (snippet) |
| Altars and shrines (Aedra/Daedra/saints) | ? | skyrim/85392 | Lore-friendly altars | ? | ? | unverified |
| Hearthfire cellar shrines | ? | skyrim/39217 | 4 buildable shrines | needs Hearthfire | ? | unverified |
| My Home Is Your Home SKSE NG | ? | SE 186323 | Persistent follower home/sleep/work/guard assignments | SKSE; tested 1.5.97 per page | ? | verified (snippet) |
| My Home Is Your Home (original) | ? | skyrim/18045 | Assign follower homes (up to 250) | ? | ? | unverified |
| Amazing Follower Tweaks | ? | SE 80675 | Follower manager via dialogue, 32 managed/5 active | SE/AE | ? | verified (snippet) |
| Hearthfire Multiple Adoptions | ? | ? | More adoptions | ? | ? | unverified (id ?) |

Not found by searching: bed rested bonus, bounty boards, map room, spell research, mannequin fixes, pets/stables. Candidates exist but I do not name any without evidence; treat as "to research".

## 6. Enabling frameworks

| Name | Author | Source | Enables | Requirements | License | Status |
|---|---|---|---|---|---|---|
| Base Object Swapper | powerof3 | Nexus SE 60805 (appears as a result; unverified match) / https://github.com/powerof3/BaseObjectSwapper | Runtime base-form swaps by INI: replace furniture/containers/mesh variants without ESP edits; fixes lighting/decor swaps | SKSE, Address Library, "powerofthree's Tweaks" listed (Nexus snippet); AE 1.6.1170+ supported (GGmods listing v3.4.1) | README MIT, sidebar GPL-3.0 (inconsistent) | verified |
| SPID (Spell Perk Item Distributor) | powerof3 | https://github.com/powerof3/Spell-Perk-Item-Distributor ; Nexus id ? | Distribute spells/perks/items/outfits/packages to NPCs by INI - give our NPCs perks/gear/packages without ESP conflicts | Address Library; SSE/AE | MIT | verified |
| KID (Keyword Item Distributor) | powerof3 (repo not confirmed on page; author unverified) | SE 55728 | Add keywords to items by INI (_KID.ini); needed for filters (SLID/OCF) | SKSE64, SE 1.5.39+, Address Library | ? | verified (reference) |
| Papyrus Extender (PapyrusExtenderSSE) | powerof3 | https://github.com/powerof3/PapyrusExtenderSSE ; Nexus ? | 374 functions, 37 events, 4 script objects: Papyrus helpers for scripts | Address Library; SSE/AE/VR | MIT (README) vs GPL-3.0 (sidebar) | verified |
| po3 Tweaks | powerof3 | GitHub repo exists (po3-Tweaks) ; Nexus ? | Bug-fix tweaks; BOS lists it | ? | ? | verified existence only |
| CLibUtil | powerof3 | GitHub repo exists | Dev library | n/a | ? | verified existence only |
| Address Library for SKSE Plugins | meh321 (not seen in snippet; unverified) | SE 32444 | Mandatory for most plugins | n/a | ? | partly verified |
| SKSE64 / SkyUI | ? | ? | Base | n/a | n/a | not researched |
| JContainers, PapyrusUtil, Dynamic Persistent Forms, OCF (Object Categorization Framework), MCM Helper | ? | not found in searches | - | - | - | unverified; OCF 2.0 named by Aetherial Link page |

Also relevant for the repo: Creation Kit / xEdit / Spriggit / mutagen for ESP tooling and LOTD dev kit (not researched; ask SDK agent).

## Feature backlog (ranked)

Effort S/M/L. Approach: N=native ESP edit, R=require+patch, F=SKSE framework (INI-driven).

| # | Feature | Value | Approach | Effort | Candidates | Risks |
|---|---|---|---|---|---|---|
| 1 | Complete crafting wing (forge, smelter, tanning, grindstone, bench, enchanter, alchemy, cooking, Atronach forge, staff enchanter) | High | N | M | vanilla forms; UESP list | needs cell edits only |
| 2 | Linked storage + auto-sort preset for Skystone | High | F (INI preset) | S | SLID (+KID) | SLID AE 1.7 compat unverified; MIT ok |
| 3 | Craft from storage | High | R | S | SCIE (+SLID) | Perms unknown; LOTD Safehouse unsupported |
| 4 | Merchant hall: general, blacksmith, alchemist, spell vendor, books, fence | High | N | M | none needed | vanilla factions; conflicts w/ vendor overhauls |
| 5 | Trainers (all 18 skills, max-level cap) | High | N | M | ref: Khajiit home 35904 | balance |
| 6 | Auto-sell / vendor sweep | Med | F | S | SLID | needs Investor perk |
| 7 | Portal hub / fast-travel room | High | R or N | M | Alternate Fast Travel 21047; Crossroads Cellar 9367 | script load, perms |
| 8 | Museum / display integration | High | R | L | LOTD 11802 + 30980 + TCC | LOTD dev kit rules; cannot easily embed without LOTD |
| 9 | Combat arena + training dummies | Med | R/N | M | SE 2692, 23698 | perms; CTD note on drops |
| 10 | Shrine room (all divines/daedra) | Med | R | S | SE 10024 | ? |
| 11 | Follower housing + assignment | Med | R | M | My Home Is Your Home SKSE NG 186323; AFT 80675 | AE compat unverified |
| 12 | Bedroom with rested bonus | Med | N | S | none | research |
| 13 | Hearthfire planters / garden room | Med | N | M | - | DLC master |
| 14 | Map/board room (quest/bounty) | Low | N | M | none found | research |
| 15 | Lighting + clutter fixes | Med | F (BOS swaps) | S | BOS 60805 | BOS license inconsistent |
| 16 | NPC loadout/perks via INI | Low-Med | F | S | SPID | - |
| 17 | Creation Club / DLC collectible racks | Med | R | M | LOTD patches | version matching |
| 18 | Mannequin/weapon rack/bookshelf fixes | Med | N+BOS | S | - | research |
| 19 | Pets/stables | Low | N | M | none found | research |
| 20 | Spell research room | Low | R | M | none found | research |

## Gaps / next actions
- Open the Nexus pages in a browser (logged in to Nexus) to fill author, permissions and requirements for 2323, 170497, 172801, 60805, 11802, 30980, TCC.
- Confirm 1.7.x compatibility of SLID, SCIE, BOS, SPID, PapyrusExtender (not stated in any source I could read).
- Decide which sorting mod and which Legacy of the Dragonborn setup to target.
