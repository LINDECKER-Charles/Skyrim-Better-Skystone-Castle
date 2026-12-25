# Plan of the Deep Armory, by sections

The room that is meant to replace the [present one](DEEP-ARMORY.md): a shaft of four storeys that one goes down, where everything of one guild, one people or one war is in one place.
**Nothing of it is built yet.** The data is `tools/works/layouts/armoryplan.json`, read by nothing that writes the plugin; who is where is in [ARMORY-SECTIONS.md](ARMORY-SECTIONS.md).

## The room

| Storey | Floor | Idea | Sections | Sign seen from the stairs |
|---|---|---|---|---|
| 0, the door | 0 | Skyrim of today | Civil War (west), Cities (east, near), Hunters (east, far), Companions (facing the door) | Ysgramor under the banners of Jorrvaskr |
| -1 | -360 | The three guilds | College (west), Thieves and Nightingales (north), Dark Brotherhood (east); the armourer's room stays under the door | Nocturnal, the banner of the Nightingales |
| -2 | -720 | Those who came before | Nords (west), Dwemer (south), Dawnguard and vampires (east) | The great arch, a centurion, the door of the claws |
| -3, the bottom | -1080 | Dragons | Blades, Miraak, Ahzidal; the masks at the west arm | A dragon's skeleton under the shaft |
| -3, beyond the arch | -1202 | The Princes | The present sanctum, moved whole | Meridia's beacon in the apse |

- Footprint 2048 x 2560 (alcoves: 2560 wide), then the sanctum: one bay of 512 longer than the present hall, and two storeys more.
- The void is 1000 wide and 1360 to 2050 long. From the balcony in front of the door one sees the skeleton at the bottom, and a corner of each storey.
- Three straight flights of 360, two of the kit's stairs each, at three quarters: twenty steps of 18. At full size they are 24 high, more than `tools/navmesh` climbs (22): the great stair of the present room has no navigation mesh for that reason, so followers have no path down. Computed, not timed, from the door: storey -1 in 3 s, -2 in 6 s, -3 in 9 s, the end of the
  apse in about 15 s at a run (370 units a second, `NPC_Default_MT`); the present room takes about 9 s.
- Rails on every edge, and an invisible box over each: jumping is no way down. Under the void is the floor of the last storey, never the void of the world.

### Why two more storeys, not one

The 335 items make four ideas that hold together, each of three or four sections. With one storey more, either the guilds share a floor with the ruins, or the dragons with the Dwemer:
sections get smaller and corners come back. And one storey of 360 under the present hall shows 5 metres of shaft; two show 10, for 4 seconds more.

### What was compared

| | Arrangement | For | Against |
|---|---|---|---|
| A | Two storeys, a hall twice as long | Flattest, simplest for a save | A corridor: no descent, about 16 s to its end, the last sections are never seen from the door |
| B | One cell per storey, a door between them | Lightest on screen: a quarter of the room each | No void, no shaft, a loading screen per storey; pieces held in the old cell must follow into another one, and `BSC_Fixture` only runs in a cell that loads (not verified) |
| C | **The shaft** | The feeling asked for; every section has one place; holds under the limit | The whole room may be in view at once: the weight has to be watched |

A and B are drawings, not modelled: their numbers are estimates.

## How it is proven

- `works armoryplan` fills the places with the real packer, each section as if it were a part of the collection: **335 of 335 items placed on 177 places**, each on a kind of support that its family accepts, and none outside its section.
- `ArmoryPlanTests`: no two places overlap, none leaves its section, stands over the void or in a stair, sections never overlap, a stair leads to each storey, each section has one register, each chest has a place.
- The plan was drafted in a copy of the plugin, which nothing ships, and went through the checks of a real room: `tools/scenery.ps1 -Defects` finds no hole in the shell. The walk down is **not proven yet**: on the last draft measured, `tools/navmesh` covers storeys 0 and -1, then stops at the foot of the second flight, on its last step, and reports 0 problems all the same. The cause is not known: the first flight is built alike and passes. The slabs under the stairs were lowered since, without a new measure. It has to be taken storey by storey, and settled before the shell is built.
- The shell is made of pieces of the castle kit of Dawnguard and of one recipe of ours, `VaultOverVoid`: the vault of the kit without its floor (`without`), which `tools/containers` builds today.
- **Not proven:** the look of each section. The draft has 195 remarks of `tools/scenery.ps1`, most of them flags and boards a few units off a wall, and models that nobody has looked at yet: the lanes that dress the room take them to 0. One place, Shiv, was out of reach and was moved since. Followers on the stairs are to be tried in the game.

## The rule

`SectionChecks` (`tools/audit`) refuses an item shown outside its section. It reads the sections of the plan, and where each piece stands in the plugin.
`"built": false` in `armoryplan.json` keeps it off: each audit then prints `OFF: sections of the Deep Armory`, with the number of items it would refuse: 320 of 335 today. It becomes a problem as soon as that number is 0, so that nobody forgets it;
the test `The_present_room_breaks_the_rule` pins today's number and fails the day `built` is true. **To switch it on: `"built": true`, then remove that test.**

## From the present room, in his save

**No item changes container.** Every chest, shelf, rack and mannequin of the present room stays the same reference, with the same base, in the same cell. What moves is the furniture, never its content: a script that never runs or is cut in the middle
leaves a chest full, at worst out of reach until the next visit.

### Where the content of each holder will be

| Holder of the present room | Its content | Where it stands | If no script ran |
|---|---|---|---|
| 6 chests of relics (`BSC_UniqueVault`) | In the same chest | Together by the door, storey 0 | Men, Nords, Elves and Night still stand on a floor. Dragons and Daedra hang in the air, but any register gives their items back: it reads the chest, wherever it is |
| 10 chests of the armourer's room, 3 shelves, the bookshelf | In the same one | **Not moved** | Same |
| 8 chests along the great stair: staves, enchanted weapons, clothing, enchanted clothing, gems, jewelry, soul gems, ingots | In the same chest | One row in the armourer's room, 100 to 460 units away, same storey | Over the void, full but out of reach |
| 14 weapon racks, 4 mannequins | Hung and worn as he left them | **Not moved** | Same |
| The chest by the door, which the move to 0.2 filled | In the same chest | **Not moved** | Same |
| Chests, racks, cases, mannequins retired by 0.2 | In the chest by the door since 0.2; from 0.1 straight to 0.4, `BSC_ArmoryMove` empties them as it does today | Out of sight, still in the plugin | As in 0.2 |
| Things dropped where the floor stays | Untouched | Where they lie | Same |
| Things dropped where the floor goes | In the chest by the door | Storey 0 | They fall to the floor below: under the whole room lies the last storey, never the void of the world |

The ten chests that do move have two ways to get there, each enough alone and both run again at every visit: `BSC_Fixture` as the chest loads (`ReturnToSpot` for the relics), and the list `Kept` of the mover.
A line of the register of the whole armory, *Bring my chests back*, runs the same list by hand: whatever went wrong, nothing stays out of reach.
The check of the holders (branch `test/objets-conserves`) must pass on the first build of the shell, before any section is dressed.

### The rest

A save keeps a persistent reference where it first met it. A move needs a marker *that the save never met*: `BSC_Fixture` then takes the piece there as it loads.

| What | What happens | With |
|---|---|---|
| The 335 pieces on display | They are pictures of the items, not the items. All get a new place; a choice, a count or a replica does not change: they go by the chest | `BSC_Fixture`, new markers for all of them, also for those that moved before |
| The glass casts | Not persistent: they follow the plugin | Not verified after a second move |
| The 26 click targets of the suits | Persistent and without a marker today: they would stay in the old room | `BSC_Fixture` to add |
| The six registers | Out of sight, still in the plugin: a script of the save keeps its number | Retired, as in 0.2 |
| Twelve new registers, one per section | Place, take back, show the missing ones, for the items of one section in whichever chests they are | A new script beside `BSC_UniqueLedger`, on `StoreListed` and `ReturnListed`, which exist |
| The register of the whole armory | Stays on its lectern; its table by part becomes a table by section | `BSC_UniqueMaster`, `BSC_MenuPages` |
| Replica workbench | Does not move, no recipe changes: a recipe names a chest | - |
| A save made inside, followers left there | Taken to the door as the game loads. If the script came late he would fall 360 to 720 units onto a floor | A second mover on the model of `BSC_ArmoryMove`, whose `Done` is already true in his save, called by `BSC_WorksLoader`. It gathers only what lies where a floor goes: the racks are not swept. Not verified: whether he is hurt first |

*Not verified* covers the first run in the game as a whole: only a save of 0.3 loaded on the new room tells.

**The other way, twelve chests, one per section, was refused.** 335 items would change chest through a script, choices would have to be cut out of the saved counts, the replica recipes would name other chests, and a crash in the middle could leave a relic in neither.
It would only give what the twelve registers give already.

## Weight

| | Present room | Plan, as drafted |
|---|---|---|
| Triangles | 1,020,054 | 1,098,497 |
| Limit (`Budget.MostTrianglesInCell`) | 1,450,000 | 1,450,000 |
| Models, and shapes to draw when all is in view | 925, 2,149 | 1,166, 2,968 |
| Lamps, and most on one large piece | 27, 8 | 47, 8 |

Counted alike, on the models, with every item on display. The draft holds the shell, the supports, the signs and the lamps, not the last touches: **about 350,000 triangles are left for them**, so the limit holds.
What costs is the view: from the balcony the camera sees down the whole shaft, where today a floor hides half of the room. If a weak machine suffers, in this order:

1. The levels of detail that the mod has: each section gives up its small dressing at levels 2 and 3. Nothing is lost for the shaft.
2. Room markers per side of a storey with portals at the gallery openings: what is behind the pillars is no longer drawn. The void stays open. To try in the Creation Kit.
3. One cell per storey (B): the shaft is lost. Only if the two others fail.

## Building it, in lanes

| Lane | Files of its own |
|---|---|
| 1. Shell, stairs, light, armourer's room | `layouts/deeparmory.json`, `assets/meshes/BSC/Deep`, `DeepArmoryWriter` |
| 2. Storey 0 | `layouts/deeparmory/today.json` |
| 3. Storey -1 | `layouts/deeparmory/guilds.json` |
| 4. Storey -2 | `layouts/deeparmory/before.json` |
| 5. Storey -3 and the sanctum | `layouts/deeparmory/dragons.json`, `sanctum.json` |
| 6. Save, registers, rule | `UniqueWriter`, `ArmoryMoveWriter`, `scripts/Source`, `tools/audit`, `MenuPages` |

Lanes 2 to 5 start from the bays of `armoryplan.json`, once 1 has laid the floors. The replay of the works, the navigation mesh and the sync are done once, after the last merge.
