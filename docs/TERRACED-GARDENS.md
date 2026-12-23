# Terraced Gardens

A hall of the Snow Elves on two floors behind the [garden of the castle](HOUSEHOLD.md), with a grotto at its end: 52 bare beds where the player plants what they carry, and a
gardener who brings in the harvest every day.

It is bought little by little, in five parts. Each one is a [section](CASTLE-WORKS.md#sections) of its own.

Not tested in game yet.

## The five parts

| Part | Price | Where | Beds |
|---|---|---|---|
| Kitchen Garden | 5,000 | Lower floor, west side and the middle of the nave. Opens the door | 13 |
| Meadow Garden | 6,500 | Lower floor, east side | 9 |
| Herb Gallery | 8,000 | Upper floor, west gallery | 10 |
| Far Lands Gallery | 9,500 | Upper floor, east gallery | 10 |
| Mushroom Grotto | 12,000 | Beyond the upper floor | 10 |

All five: 41,000 gold. The parts can be bought in any order once the Kitchen Garden has opened the door.

- **The door** is an elven one, on the north side of the garden, at the foot of its steps. The way there goes through the Private Chambers and the Garden, which must both be built.
- **A part that is not bought is a building site**: boards on their frames, stone, timber, a drafting table. The floors, the stairs and the light are there from the start, so nothing
  closes the way. Activate the boards, or the planting plan of the part, to buy it.
- **What is shared** stands on the lower floor from the start: a fountain with its benches, and, under the upper landing, the **Harvest Store**, an alchemy workbench and the potting room.

## What grows

Forty crops, in any bed of any part: the 32 that the fertile soil of Hearthfire takes, nirnroot, and seven more of Dawnguard and Dragonborn. Every one gives the item of the game, and is drawn with the plants of the greenhouses of Hearthfire, or with the wild plant when there is no such thing.

| Family | Crops |
|---|---|
| Vegetables and grain | Wheat, potatoes, leeks, cabbages, carrots, gourds |
| Flowers | Mountain flowers in four colours, lavender, dragon's tongue, tundra cotton, thistle, gleamblossom |
| Berries, herbs and poisons | Snowberries, juniper, jazbay, canis root, grass pods, creep cluster, nightshade, deathbell, nirnroot |
| Mushrooms | Fly amanita, bleeding crown, white cap, imp stool, Namira's rot, blisterwort, scaly pholiota, mora tapinella, glowing mushrooms |
| Marsh and Solstheim | Swamp fungal pods, giant lichen, ash yams, scathecraw, trama root, ash creep cluster, ashen grass pods |

A bed gives 3 of a common crop a day, 2 of a rare one, and 1 nirnroot.

1. **Activate a bare bed**: it opens like the fertile soil of Hearthfire. Put in one of what should grow, and close it. The first harvest is for the next day.
2. **Activate a planting plan**, a lectern in each part, to plant all its bare beds at once: each thing that is put in fills one bed. Thirteen beds of wheat take thirteen wheat.
   The plan also harvests the whole part, or clears it.
3. **Activate a planted bed** to plant something else there, or to clear it. What was planted comes back, and what was ripe goes to the Harvest Store: only the day that has begun is lost.

Whatever does not grow, or finds no bare bed, comes back to the player.

## The gardener

| | Without a gardener | With the gardener of the castle hired (600 gold) |
|---|---|---|
| Harvest | By hand: activate a ripe bed, or *Harvest* on a plan | Found in the Harvest Store |
| Days that wait for the player | 1 | 14 |

It is the same gardener as for the basket of the Garden. They spend the day in the terraced gardens from 8 to 18 once these are open.

With everything built and tended, 52 beds of common crops give about 150 ingredients a day.

A gardener who is hired finds what has grown since the last harvest, up to the same 14 days.

## For the developer

| Record or file | Use |
|---|---|
| `BSC_TerracedGardens` | The cell |
| `BSC_Section<part>Ref`: `KitchenGarden`, `MeadowGarden`, `HerbGallery`, `FarLandsGallery`, `MushroomGrotto` | The purchases, listed in `BSC_LaterPurchases`. Script `BSC_GardenPart` |
| `BSC_GardensRef` | What the parts share: store, gardener. Script `BSC_Gardens` |
| `BSC_GardenBagRef` (`0F0090`) | The container that opens when the player plants, under the floor. It holds what grows from what, the lists `BSC_GardenItems` and `BSC_GardenCrops`. Script `BSC_GardenBag` |
| `BSC_Crop<name>Ref` | One crop: its item, its yield, its plant and the size of it. Script `BSC_Crop` |
| `BSC_GardenBed`, `BSC_GardenPlan`, `BSC_GardenStore` | The beds, the plans and the store |
| `tools/works/layouts/gardens.json` | The room, its beds and its building sites |
| `tools/works/GardenCrops.cs` | The crops |

- Nothing runs while the player is away: a bed remembers the day of its last harvest, and the days are counted when someone picks. The six plants of a bed are placed when the bed is first seen.
- The parts, the crops and what they grow from are form lists: a later version can add to them without a new game.
- The bag is looked up by FormID, never given as a property: the beds that a save already holds keep the properties they had. For the same reason `BSC_GardenBed` keeps the names of its
  variables. In a save of the version of 2026-12-23, whose parts were planted when they were bought, the beds go on with what they grew until the player clears them.
- A game cut short while planting leaves things in the bag: they come back the next time it opens. `tools/tests/GardenScriptTests.cs` plays the real scripts, that save included.
- A building site stands on the floor its beds will take. The navigation mesh is cut once for both, so buying a part changes nothing for whoever walks there.
- `tools/audit` (`GardenChecks.cs`) checks the parts, the beds, the bag and the crops against each other, and that every bed and every plan can be reached on foot: a floor that is cut
  off has neither a mesh nor an island, so `tools/navmesh` alone would not tell.
- The two flights of the great stairs meet on a landing of ours (`landing:*`): the model of the game leaves the place between them empty.
- The walls of the Snow Elves have no back. An arch of ours (`cave:arch`) faces the grotto and closes the view over the hall; two piers (`terraces:side:*`) close the sides of the door in the old garden.
