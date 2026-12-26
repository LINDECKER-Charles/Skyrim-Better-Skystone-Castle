# Plan of the Deep Armory, by sections

Why the [Deep Armory](DEEP-ARMORY.md) of 0.4 is as it is: a shaft of four storeys that one goes down, where everything of one guild, one people or one war is in one place.
Its storeys, sections, voids and flights are in `tools/works/layouts/armoryplan.json`, its pieces and bays in the [layouts of the room](DEEP-ARMORY.md#how-it-is-made); who is where is in [ARMORY-SECTIONS.md](ARMORY-SECTIONS.md).
"The present room" below is the one of 0.3.

## The room

| Storey | Floor | Idea | Sections | Sign seen from the stairs |
|---|---|---|---|---|
| 0, the door | 0 | Skyrim of today | Civil War (west), Cities (east, near), Hunters (east, far), Companions (facing the door) | Ysgramor under the banners of Jorrvaskr |
| -1 | -360 | The three guilds | College (west), Thieves and Nightingales (north), Dark Brotherhood (east); the armourer's room stays under the door | Nocturnal, the banner of the Nightingales |
| -2 | -720 | Those who came before | Nords (west), Dwemer (south), Dawnguard and vampires (east) | The great arch, a centurion, the door of the claws |
| -3, the bottom | -1080 | Dragons | Blades, Miraak, Ahzidal; the altar of the masks on the wall beside the arch | A dragon's skeleton under the shaft |
| -3, beyond the arch | -1202 | The Princes | A nave with Meridia at its end, and six chapels | Meridia in the apse, seen from the arch |

- Footprint 2048 x 2560 (alcoves: 2560 wide), then the rooms of the Princes: 3072 x 2300. The hall is one bay of 512 longer than that of 0.3, with two storeys more.
- The void is 1000 wide and 1360 to 2050 long. From the balcony in front of the door one sees the skeleton at the bottom, and a corner of each storey.
- Three straight flights of 360, each one model of ours cut out of the kit's stair, at three quarters: twenty steps of 18. At full size they are 24 high, more than `tools/navmesh` climbs (22): the great stair of the present room has no navigation mesh for that reason, so followers have no path down. Computed, not timed, from the door: storey -1 in 3 s, -2 in 6 s, -3 in 9 s, the farthest chapel
  in about 17 s at a run (370 units a second, `NPC_Default_MT`); the present room takes about 9 s.
- Rails on every edge, and an invisible box over each: jumping is no way down. Under the void is the floor of the last storey, never the void of the world.

### The rooms of the Princes

One apse held 38 pieces, on shelves that nobody could tell apart. Each Prince now has a wall of his own, in a room with two or three neighbours that belong with him:

| Room | West | East |
|---|---|---|
| By the arch | **Hermaeus Mora**: a library of Apocrypha, the Oghma Infinium under his head, seven Black Books in two rows, the Lexicon and the sphere | **Mehrunes Dagon**: the shrine of the Mythic Dawn, the Razor on his altar, the robes between two banners, the four commentaries |
| Middle | What rots, starves and dreams: **Vaermina**, **Peryite**, **Namira** | Who bargains, drinks and laughs: **Clavicus Vile**, **Sanguine**, **Sheogorath** |
| Far | The three that the Dunmer pray to: **Azura**, **Boethiah**, **Mephala** | Who rules, who swears and who hunts: **Molag Bal**, **Malacath**, **Hircine** |

- The nave is 1024 wide and three bays long. Only **Meridia** stands there, in the apse: Dawnbreaker before her, her beacon on a pedestal of its own.
- A chapel is 944 deep and 392 wide between its walls. The three of a side also join at their far ends: one goes round without walking back.
- What a Prince gave stands alone, two metres (140 units) from the next piece of another Prince. Books of one set stand closer, one to a lectern.
- Measured on the meshes of the plan, not timed: the farthest piece is 17 s from the door, and the way to each of them is 160 wide at least, up to a step from it, where two people pass. A person is 44.
- Sanguine and Sheogorath have no statue in the game that fits a room: their piece stands on an altar between two candelabra.
- Nocturnal stays with the Nightingales. The masks of the dragon priests left the arm of the sanctum: they are one altar, as in the sanctum of Bromjunaar.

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

- `works armoryplan` fills the places with the real packer, each section as if it were a part of the collection: **335 of 335 items placed on 178 places**, each on a kind of support that its family accepts, and none outside its section.
- `ArmoryPlanTests`: no two places overlap, none leaves its section, stands over the void or in a stair, sections never overlap, a stair leads to each storey, each section has one register, each chest has a place.
- The walk down holds in one piece, from the door to the feet of Meridia, on the floor that `tools/navmesh` computes. In the draft it stopped at the foot of the second flight: the last step ended 3 units before the slab, whose rim is 5 low, a drop of 22.7
  where the tool climbs 22. Each slab now reaches 8 under the last step, `StoreyCheck` refuses a storey with things to use that nobody can walk to, and slabs under the arch join the apse. Nobody walked there in the game.
- The shell is made of pieces of the castle kit of Dawnguard and of recipes of ours, which `tools/containers` builds: the flights, balustrades and slabs ([how](DEEP-ARMORY.md#stairs-and-balustrades)), `VaultOverVoid`, the vault of the kit without its floor (`without`), and `ChapelWall`, the wall of the snow elves cut inside the slab that it stands on (`within`).
- **Not proven:** the look of each section, and followers on the stairs. Both are to be tried in the game.

## The rule

`SectionChecks` (`tools/audit`) refuses an item shown outside its section. It reads the sections of the plan, and where each piece stands in the plugin.
`SectionRegisterChecks` holds the registers to the chests: each entry of a chest belongs to one section, whose register reaches it.

## From the present room, in his save

**No item changes container.** Every chest, shelf, rack and mannequin of the present room stays the same reference, with the same base, in the same cell. What moves is the furniture, never its content: a script that never runs or is cut in the middle
leaves a chest full, at worst out of reach until the next visit.

### Where the content of each holder will be

| Holder of the present room | Its content | Where it stands | If no script ran |
|---|---|---|---|
| 6 chests of relics (`BSC_UniqueVault`) | In the same chest | In a row on the wall of the door, storey 0 | Men, Nords, Elves and Night still stand on a floor. Dragons and Daedra hang in the air, but any register gives their items back: it reads the chest, wherever it is |
| 10 chests of the armourer's room, 3 shelves, the bookshelf | In the same one | **Not moved** | Same |
| 8 chests along the great stair: staves, enchanted weapons, clothing, enchanted clothing, gems, jewelry, soul gems, ingots | In the same chest | One row in the armourer's room, 100 to 460 units away, same storey | Over the void, full but out of reach |
| 14 weapon racks, 4 mannequins | Hung and worn as he left them | **Not moved** | Same |
| The chest by the door, which the move to 0.2 filled | In the same chest | Beside the head of the stair, against the pillar, 140 units away | At the head of the stair, full and within reach |
| Chests, racks, cases, mannequins retired by 0.2 | In the chest by the door since 0.2; from 0.1 straight to 0.4, `BSC_ArmoryMove` empties them as it does today | Out of sight, still in the plugin | As in 0.2 |
| Things dropped anywhere else in the room, but for what hangs on the racks | Laid by the rail, to the right of the register: nothing goes into anything | Storey 0 | They fall to the floor below: under the whole room lies the last storey, never the void of the world |

The fifteen chests that do move follow a marker that no save has met, each time they load: `BSC_Fixture` for the eight sorted ones and the one by the door, `ReturnToSpot` for the relics. The mover of 0.2, `BSC_ArmoryMove`, does not count: it has finished in his save and never runs again.
The list by hand that this plan first had, *Bring my chests back*, was left out: both run again each time the chest loads, so one visit is enough.

### The rest

A save keeps a persistent reference where it first met it. A move needs a marker *that the save never met*: `BSC_Fixture` then takes the piece there as it loads.

| What | What happens | With |
|---|---|---|
| The 335 pieces on display | They are pictures of the items, not the items. All get a new place; a choice, a count or a replica does not change: they go by the chest | `BSC_Fixture`, new markers for all of them, also for those that moved before |
| The glass casts | Not persistent: they follow the plugin | Not verified after a second move |
| The 26 click targets of the suits | Persistent and without a marker in 0.3: they would stay in the old room | `BSC_Fixture` |
| The six registers | Out of sight, still in the plugin: a script of the save keeps its number | Retired, as in 0.2 |
| Twelve new registers, one per section | Place, take back, show the missing ones, for the items of one section in whichever chests they are | `BSC_SectionRegister` |
| The register of the whole armory | Stays on its lectern; its table by part becomes a table by section | `BSC_UniqueMaster` |
| Replica workbench | Does not move, no recipe changes: a recipe names a chest | - |
| A save made inside, followers left there | Taken to the door as the game loads. If the script came late he would fall 360 to 720 units onto a floor | `BSC_ShaftMove`, a second mover on a new reference, called by `BSC_WorksLoader`. `BSC_ArmoryMove` is not used again: it is done in his save, and one that died midway stays marked as busy. Not verified: whether he is hurt first |

*Not verified* covers the first run in the game as a whole: only a save of 0.3 loaded on the new room tells.

**The other way, twelve chests, one per section, was refused.** 335 items would change chest through a script, choices would have to be cut out of the saved counts, the replica recipes would name other chests, and a crash in the middle could leave a relic in neither.
It would only give what the twelve registers give already.

## Weight

| | Room of 0.3 | Plan, as drafted | As built |
|---|---|---|---|
| Triangles | 1,020,054 | 1,140,393 | 1,328,260 |
| Limit (`Budget.MostTrianglesInCell`) | 1,450,000 | 1,450,000 | 1,450,000 |
| Models, and shapes to draw when all is in view | 925, 2,149 | 1,207, 3,102 | 1,878, 3,983 |
| Worst single view, triangles and shapes | 705,119, 1,506 | not measured | 1,266,499, 3,794 |
| Lamps, and most on one large piece | 27, 8 | 61, 8 | 76, 7 |

Counted alike, on the models, with every item on display. `tools/scenery.ps1`, whose limit it is, counts 1,300,134. The draft held the shell, the supports, the signs and the lamps; the last touches took 188,000 triangles more, and the limit holds.
What costs is the view: from the balcony the camera sees down the whole shaft, where today a floor hides half of the room. If a weak machine suffers, in this order:

1. The levels of detail that the mod has: each section gives up its small dressing at levels 2 and 3. Nothing is lost for the shaft.
2. Room markers, written as those of the wing of the Collection Hall, once they are seen to work in the game: four groups (the shaft, the nave, the chapels of each side) and seven portals (the arch, the six mouths of the chapels). The joints at the far ends need none: they
   stay inside a group. The shaft itself stays one group: its void is open. Estimated from the weights, not seen: from the shaft, 1,030,000 triangles with the nave in view, where all is drawn today (1,140,000); from a chapel that does not look at the arch, 157,000 at most.
3. One cell per storey (B): the shaft is lost. Only if the two others fail.
