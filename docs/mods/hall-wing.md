# The west wing of the Collection Hall

Four rooms and a gallery behind the west wall of the exhibition, for BadGremlins, Immersive Stolen Goods and 100 Demon Skulls. Which rooms show is for [the plan of the hall](hall-rooms.md); this page says how the wing is made.
*Not verified* marks what only the game can tell.

| File | What it holds |
|---|---|
| `tools/works/layouts/hallwing.json` | Walls, floors, dressing and lamps, the boxes of the room markers, the portal. A key starts with the room or the doorway that the piece shows with |
| `tools/works/layouts/collections/*.json` | The pieces of the three collections and what holds them: [their format](collections.md#patches-written-from-a-layout) |
| `assets/meshes/BSC/Tower`, `HallWing` | Floors, flights and vault of the tower; a narrow panel of the kit for the bay of 100 |
| `tools/scenery/models/hallwing.json` | What was seen of each model: how it stands, and its front |
| `HallWingWriter`, `ZoneChecks` | What writes it, and the audit rule `room markers` |

## The rooms

| Room | In the spirit of | What holds the pieces |
|---|---|---|
| `connecting` | the Forgotten Vale, as the rest of the hall | nothing: a statue of Dibella across from the first doorway, benches under the windows, sideboards |
| `gremlinsJars` | a cabinet of wonders around a glade of Blackreach | 28 places on two rows of plinths at 80, 21 on one at 40 |
| `gremlinsFish` | a fisherman's hall: two basins, nets, a boat under the ceiling | 28 places at 80, and the table of the map |
| `stolenGoods` | the Ragged Flagon, under Nocturnal | crates of the East Empire Company, barrels and a table; three plinths in the middle for the horse, the deer and the raven |
| `skullTower` | Castle Volkihar | 25 ledges on four floors, four skulls on each |

The look is the same with the three themes of decoration. The crates, the barrels and the ledges are the room's own: without its patch, the room does not show.
Nothing in the wing opens: a barrel, the safe and the strongbox are mere scenery, for [no container may stand in a room that closes](hall-rooms.md#nobody-and-nothing-of-the-players-stays-behind-a-wall). The suit of honour is in the exhibition, which never does.

**A room without its patch.** Its doorway is a wall like the one beside it: a sideboard under two candles for the jars and the Stolen Goods, a bench under a window for the fish, with two planters for the tower. With none of the three patches, the gallery is gone too
and the wall of honour is back in the exhibition. The wall in place of the tower is 528 wide for a side of 420, and the last tile of the ceiling and the first two of the floor go on under it: its niche and those of the gallery are 46 deep, and one saw through the corners. At the other end, the first tile of the ceiling goes on into the doorway of the exhibition, with a column on each side of it.

**The tower.** Its middle is (-4232, -2245), its walls at 700, the edge of the well at 460. The ground is one middle and one side laid eight times, so that no piece counts more than seven lamps. Each floor above is one ring sector laid eight times, with its railing and its bracket; `TowerRingGap` leaves 204 for a flight. The sector goes on to 778, under the wall above, and has an outer face: over the doorway, one looks at it from the gallery. The railings and the flights are those of the
[Deep Armory](../DEEP-ARMORY.md): the balustrade `casplatrail512` with its posts, 70 high, moulded strings and steps with a nose, and a slab of the kit under each flight. Until 0.4.2 they were bare blocks. A flight has 20 steps of 17 by 46 and is one slope for whoever walks, from the
edge of a floor to the edge of the next, in the stairs stone of the game. Under the first half of the lowest one the stone is full: nobody can crawl in and stay there. The vault is a crop of the one of the castle.

**Nothing hangs loose.** The bones in the four cages of the tower are models that never move. In 0.4.0 they were objects one can push: a skull fell out of its cage, down to the ground floor.

**Room for the corners.** A column of a corner stands on an octagonal foot that leaves 236 of a side along the wall. Crates, barrels, chests and lecterns go there, or in front of the foot, 430 from the middle at most. What hangs in a bay hangs on the back of its niche, or on the flat of its jambs, 150 from its middle.

**What differs from the plan.** The pedestal of the hall is 145 long and 87 deep at 0.9, not 210 by 50: its rows are placed by the measured size. The vault of the tower starts at 1300 and ends near 1518, so that its ribs clear the heads on
the top floor. The hall gets room markers too, see below. *Katariah in a Bottle* is 42 by 80 by 51 on the shapes that show, at the 0.01 of its mod: it stands on a crate at 0.0125.

## Room markers and the portal

Without them, the game draws whatever stands before the camera, behind walls too. A room marker is a box: the game knows that what it holds is only seen from inside, or through a portal. Boxes that are linked count as one room.

- **Two groups, not one marker.** The game has no portal between a room and nothing that one could walk through: the 806 groups of its cells were read. So the hall that stood before gets a group too, three boxes, and the wing gets four.
- **One portal**, in the doorway of the exhibition, on the face that both groups share.
- **Every piece of the cell must stand in a group**, those of the nine patches too: outside of all, it would not be drawn. `ZoneChecks` looks at each reference of each plugin of ours.

Written field by field as in the Tower of Mzark (`10FCEC` and `0F095E`, two linked rooms; `0F095F`, a portal):

| Field | The game | Ours |
|---|---|---|
| Room: base, flags | `00001F`, persistent | the same |
| Primitive | a box, half of its size, colour (0, 0, 0.5), 0.2 | the same |
| Half of the size again (`XMBO`) | equal to the primitive | the same |
| Links (`XRMR`, `XLRM`) | how many, both ways; one room of the group carries a mark | the same |
| Portal: base, flags | `000020`, temporary | the same |
| Primitive | type 3, half of its size, 1 deep, no colour, 0.25 | the same |
| The two rooms (`XPOD`) | one of each side | the same |

What cannot be proved outside the game is that it then draws less, and nothing else. If it were wrong, the player would see one of these: the gallery black or empty through the doorway; the hall gone as he looks back from the wing; a strip of floor
that blinks as he crosses the doorway; a lamp that goes out there. Lights with the flag *Portal strict* (`088249`, the cold ones of the windows and vaults) only light their own group.

**If the trial fails**: a cell of its own.

1. Drop `zones` and `portals` from `hallwing.json`. The hall is then drawn as in 0.3.0.
2. The doorway takes a loading door on each side, as the one of the armory (`GalleryWriter.Join`), and `HallWingWriter` receives the new cell instead of the hall.
3. Each file of `collections` takes a `room` and, if the wing moves, an `origin`. The pieces are not published yet, so nothing moves in a save.
4. The markers of the rooms and the script stay in the hall: an enable parent works from another cell, as it does for the castle. The sweep of a closed room and the guests do not cross a loading door as they are.
5. It costs one loading screen, and the view through the doorway.

## The suit of honour

The mannequin of the bay moved to the middle of the exhibition, to make room for the doorway. `02394A`, its marker `023948`, its box `023949` and its base `023947` keep their FormIDs: what it wears stays on it. A save keeps persistent references where they
were, so the mannequin and its box are linked to markers that no save knows (`movedStands` in `gallery.json`) and `BSC_FixtureBody` and `BSC_Fixture` bring them there. The box has no model and never loads: the script also listens to its cell.
What hung in the bay follows the doorway, the other way round (`walls` of `exhibitionWest` in `hallrooms.json`): it shows while the doorway is a wall.
