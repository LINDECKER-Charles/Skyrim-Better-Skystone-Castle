# Roadmap

Ranked backlog from [`research/features.md`](research/features.md), grouped in milestones. Approach: **N** native plugin
edit, **R** require and patch an existing mod, **F** SKSE/INI framework. Effort S/M/L. Legal model: a patch that requires
Skystone Castle SE ([`ARCHITECTURE.md`](ARCHITECTURE.md#1-legal-boundary-a-patch-with-skystone-castle-as-master)).

## M0 - Environment (done)

- [x] Repository, standards, CI guard, documentation ([`ARCHITECTURE.md`](ARCHITECTURE.md))
- [x] Toolchain: Creation Kit + CKPE, xEdit, Spriggit, Papyrus compiler ([`SDK.md`](SDK.md))
- [x] Dev loop: MO2 junction, `build`, `sync` ([`WORKFLOW.md`](WORKFLOW.md))
- [ ] Acceptance test run end to end ([`SDK.md`](SDK.md#acceptance-test))
- [ ] Optional: courtesy notice sent to Lazz ([draft](nexus/permission-request-lazz.md))

## Releases

- [x] 0.1.0, on GitHub only: the castle as it stands, with the menu that follows its progress ([changelog](../.github/CHANGELOG.md))
- [x] 0.2.0, on GitHub only: four levels of detail for slower computers
- [x] 0.3.0, on GitHub only: one register that places everything in each museum, a spell that sends one companion to bed, golden Skyshards, levels of prices, something to see while the castle sorts
- [x] 0.4.0, on GitHub only: three more collections in a west wing, rooms that show only with their mod, the shelves beside the Dining Hall filled with spare books, meals served at once, the Deep Armory as a shaft of four storeys, sorted by theme, with a nave for the Daedric Princes
- [x] 0.4.1, on GitHub only: the glass casts of the Deep Armory at their new places in existing saves, and the lecterns of the west wing towards the entrance
- [x] 0.4.2, on GitHub only: the stairs, rails and banners of the Deep Armory made again, two fountains with what their water pours from, and the fires in front of its door
- [x] 1.0.0, on GitHub only: the first full release. Where to find each missing piece, 57 more replicas, followers and hired people sent to their place for good, a bath in the Company Hall, and a last look at every room
- [x] 1.0.1, on GitHub only: the empty places of the jars whatever mod replaces them, and the Bloodskal Blade within reach
- [x] 1.1.0: the crafting wing rebuilt with larger rooms, a fence, a cheese cellar, and the cost of the replicas to choose
- [ ] Later: the decoration themes in the rebuilt crafting wing
- [ ] Later: room markers in the rest of the Collection Hall, once the portal of the west wing has been tried in game
- [ ] Nexus page, with pictures taken in game ([checklist](nexus/go-public-checklist.md))

## M1 - Utility core

| # | Feature | Approach | Effort | Research |
|---|---|---|---|---|
| 1 | (first version done, see below) Complete crafting wing: forge, smelter, tanning rack, grindstone, workbench, arcane enchanter, alchemy lab, cooking, Atronach Forge, staff enchanter | N | M | [features](research/features.md#2-crafting) |
| 2 | (first version done, see below) Storage with auto-sort for the castle | N + SKSE script | M | [decision](ARCHITECTURE.md#7-sorting-our-own-rules-into-physical-containers) |
| 3 | Craft from storage | R | S | [SCIE](research/features.md#2-crafting) |
| 4 | (first version done, see below) Merchants: general, blacksmith, alchemist, spell vendor, books, fence | N | M | [features](research/features.md#1-merchants-trainers-services) |
| 5 | Trainers (all skills, level cap) | N | M | [features](research/features.md#1-merchants-trainers-services) |

The [crafting wing](CRAFTING-WING.md) covers items 1, 2 and 4.

- [x] Eight rooms around a sorting rotunda, door in the armory
- [x] Sorting cart with 40 containers, each one showing what it holds
- [x] One merchant per room, with a register that hands over the materials
- [x] Old workshop of the armory retired and turned into a weapon hall, its chests kept
- [x] Door of the wing set against the wall, alcoves of the old workshop walled up, fires lit, merchants' stock matched to their room, checked by the audit
- [ ] Test in game: sorting, gear enchanted by the player, trade, registers, lighting, doors
- [ ] Look at the models of the Collection Hall, so that `tools/scenery` checks it too
- [x] Fence, for hire
- [ ] Atronach Forge, craft from storage

### Castle works

Brought forward at the owner's request: the castle is [built piece by piece](CASTLE-WORKS.md) instead of being given at once.

- [x] Twelve sections to build, six merchants to hire
- [x] Showroom: one open room that sells the elements of the themes, each shown as glass until it is bought
- [x] Three decoration themes, on a bare castle, bought one by one, switched at will; not tested in game
- [x] Ten more elements per theme, thirty in all: pieces before the walls of the rooms, light and fog, courtyard and towers
- [ ] Test in game: pieces of a theme that appear around the player, the frame rate of a complete theme, the towers seen from Whiterun plain and the road
- [x] Menu of the player: what is built, hired, housed, collected, planted and decorated ([pages](CASTLE-WORKS.md#configuration-menu)); the menu that gives and takes back is for the developer
- [ ] Test in game: every page of that menu, on a new game and on an older save
- [ ] Four levels of detail, for smaller computers
- [x] Loading sign: messages at each quarter, black screen for the large changes around the player; the works only touch what changes
- [ ] Test in game: the loading sign (time of a theme switch, messages over the black screen, save and load behind it, door during it)
- [ ] Test in game: boards, payment, doors, merchants, decorations, menu on a new game and on an existing save
- [x] Rework the sections one by one: every room does something, the others are closed
- [x] Four [levels of prices](CASTLE-WORKS.md#levels-of-prices), the castle itself included, for games without treasure mods or with a harder economy
- [ ] Test in game: the price level of the menu, and the sign at the gate asking for the price of the level
- [x] Tie the inhabitants of the castle to the sections they live in
- [x] Pages, guest keys and meal plates clicked through an invisible activator; the audit refuses a click box without a model
- [x] The player undresses in the bath and is dressed again on leaving it; nobody undresses in the drained pools, with or without Diziet's mod
- [x] The bath of the Company Hall holds water again, for the guests and the player
- [ ] Test in game: [undressing in the bath](HOUSEHOLD.md#undressing-in-the-bath), every way out, and people who stayed undressed
- [ ] Test in game: prompt over each page, key and plate; entering the bath

### Household

Every room has [a use](HOUSEHOLD.md). Covers items 11 (followers), 13 (garden) and 14 (map room) of M2, and part of 5 (trainers) and 7 (travel).

- [x] Company Hall: 30 people for hire at a fixed price, strongbox and accounts
- [x] Ten guest rooms: 30 guests who pay rent, buy food and drink, tip, leave gifts and walk around the castle
- [x] Meals ordered from the chef and served at the table; baths, study, training, harvest, carriage, bounties, expeditions
- [x] War council: the red flag at the war table sits the eight adventurers for four hours
- [x] Guest register: current guest, terms and the three candidates of each room
- [x] Service at the tables: server and a waitress (500 gold) who come over when the player sits down
- [x] VIP Quarters: twenty free beds for the followers of any mod, sent there from anywhere
- [x] [Deep Armory](DEEP-ARMORY.md): four storeys around a shaft under the armory, and the nave of the Daedric Princes, built from pieces of the game and of Skystone Castle, with a place for every unique item of the game
- [x] [Unique items](UNIQUE-ITEMS.md): a place in the Deep Armory for each of the 335 of the base game and its three expansions; *Fill the Deep Armory* previews them all
- [x] [Replicas](REPLICAS.md): a workbench in the Deep Armory copies the 13 unique items that a quest takes back, once it has taken them, and the 57 that are wanted elsewhere too, as soon as the player has them
- [x] [Terraced Gardens](TERRACED-GARDENS.md): two floors and a grotto behind the garden, bought in five parts, 52 bare beds where the player plants any of 40 crops from the inventory
- [x] Navigation meshes of the six rooms of this mod, linked to the castle on both sides of their doors
- [ ] Test in game: followers and merchants on these meshes
- [ ] Test in game: Replica Workbench, with nothing lost, after each quest, and with the replica on display
- [ ] Test in game: Deep Armory, coming from the earlier room (every chest, shelf and rack keeps its content, what lay on the floor is by the rail), its frame rate, above all looking down the shaft, its stairs, a jump over the balustrade, its light on every wall, its followers
- [ ] Test in game: unique items, each kind placed and taken back, a tempered one, one of several levels, one that a quest still needs, a suit at once, the count, the preview, the time the glass takes on entering
- [ ] Test in game: Terraced Gardens, each part bought in turn (scaffolds gone, beds bare), a bed planted, picked a day later, picked again three days later, also after waiting beside it, changed and cleared, the soil that turns over, a whole part planted at once with something that does not grow in the bag, the beds that the version of 2026-12-23 planted (same crop, three real plants), two weeks away with and without the gardener, the gardener on the stairs, the frame rate
- [ ] Test in game: the day of each person, doors and stairs on their way, meals, expeditions while away, accounts after a long absence
- [ ] Test in game: war council, guest register, waitresses (a seated player talking to her, the plate coming back)
- [ ] Test in game: followers of the base game, of Nether's Follower Framework and with a system of their own, sent to the VIP Quarters
- [ ] Balance: prices, rents, sales, tips, chances of the expeditions

## M2 - Services

| # | Feature | Approach | Effort | Research |
|---|---|---|---|---|
| 6 | Auto-sell / vendor sweep | F | S | [SLID](research/features.md#1-merchants-trainers-services) |
| 7 | Portal hub / fast-travel room | R or N | M | [QoL](research/features.md#5-quality-of-life-and-utility) |
| 9 | Combat arena and training dummies | R/N | M | [QoL](research/features.md#5-quality-of-life-and-utility) |
| 10 | Shrine room | R | S | [QoL](research/features.md#5-quality-of-life-and-utility) |
| 11 | Follower housing and assignment: done, see [VIP Quarters](HOUSEHOLD.md#vip-quarters) | R | M | [QoL](research/features.md#5-quality-of-life-and-utility), [skystone](research/skystone-castle.md#3-known-bugs-and-complaints-from-the-posts-tab-page-1-of-10-2025-11-to-2026-12-unverified-beyond-the-quoted-comments) |
| 12 | Bedroom with rested bonus | N | S | research needed |
| 13 | Hearthfire planters / garden room (DLC master) | N | M | [features](research/features.md#2-crafting) |
| 14 | Map/board room | N | M | research needed |

## M3 - Collections and displays

| # | Feature | Approach | Effort | Research |
|---|---|---|---|---|
| 8 | Museum / display integration (LOTD-style) | R | L | [Collection](research/features.md#4-collection-and-display) |
| 17 | Creation Club / DLC collectible racks and patches for collectible mods | R | M | [Collection](research/features.md#4-collection-and-display) |
| 18 | Mannequin, weapon rack and bookshelf fixes | N + BOS | S | research needed |

First delivery, brought forward at the owner's request: the **Collection Hall** ([`mods/collections.md`](mods/collections.md)).

- [x] Room next to the Display Hall, seven collection patches, Skyshard map
- [x] Skyshard Arcanaeum: the Skyshards on the war map of the game
- [x] [Great Library](GREAT-LIBRARY.md) beside the Deep Armory, three storeys around the arcanaeum
- [ ] Test the library in game: door, purchase, light on the shelves, stairs and galleries on foot and with a follower, a save made in the former arcanaeum
- [x] Free journeys from the map to the nine capitals
- [x] Journeys to each found Skyshard, on 108 landings of our own, and a star to come back
- [ ] Test the arcanaeum in game: places on the map, pointing at crystals and flags, marks of the holds, journeys, landings, way back, a save made in the former observatory
- [x] Developer switch in the configuration menu: fill the whole hall, hidden from the player since 0.1.0
- [x] One spot per collectible, placed by hand
- [x] One chapel per collection, glass casts in place of the missing pieces
- [ ] Test in game: menu, placing and taking a piece, register, reading a book, weapon with an enchantment, lighting
- [ ] Owner's pass on the layout in the Creation Kit
- [ ] Builds for the original (non-ESL) Golden Eggs and Skyshards plugins
- [ ] Check Skyrim's Unique Treasures 4.8

Constraint: LOTD requires display-space patches to use its developer kit; reading its rules comes first.

## M4 - Polish

| # | Feature | Approach | Effort | Research |
|---|---|---|---|---|
| 15 | Lighting and clutter fixes (dark interiors, flickering stair textures) | F (Base Object Swapper) + N | S | [frameworks](research/features.md#6-enabling-frameworks), [bugs](research/skystone-castle.md#3-known-bugs-and-complaints-from-the-posts-tab-page-1-of-10-2025-11-to-2026-12-unverified-beyond-the-quoted-comments) |
| 16 | NPC loadout and perks through INI | F (SPID) | S | [frameworks](research/features.md#6-enabling-frameworks) |
| 19 | Pets and stables | N | M | none found |
| 20 | Spell research room | R | M | none found |

Cross-cutting: a decision on ESL flagging, a Lux patch, and a performance pass once content exists.
