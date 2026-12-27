# scenery

Checks how the pieces of our rooms are placed, from the built plugins and the models themselves. Called by `tools/scenery.ps1`.

| Command | Does |
|---|---|
| `tools/scenery.ps1` | Checks every interior cell that our main plugin touches |
| `tools/scenery.ps1 -Cell BSC_CraftingWing` | Checks one cell |
| `tools/scenery.ps1 -Cell Tamriel` | Checks what stands outside, around the castle (see below) |
| `tools/scenery.ps1 -Skip BSC_CollectionHall` | Checks every cell but one |
| `tools/scenery.ps1 -View theme2.png -State Theme2` | Draws the outside in a state, from the plain, the road, the gate, the courtyard and above (see below) |
| `tools/scenery.ps1 -Levels` | Judges the [levels of detail](#levels-of-detail), and prints what each one shows |
| `tools/scenery.ps1 -Sheet models.txt -Picture models.png` | Draws models from their six sides, to find out which one is the front, and prints their collision layers |
| `tools/scenery.ps1 -Solids` | Writes `tools/works/layouts/solids.json` again: the room that each piece of the theme files takes, from the collision of its model, and `sizes.json`, the bounds of the models named by their path |
| `tools/scenery.ps1 -Textures` | Checks the alternate textures of our records, that the files of our texture sets are there, that glass pieces leave nothing opaque, and that what the themes, the Deep Armory and the showroom place looks like Skyrim (see below) |
| `tools/scenery.ps1 -Defects -Cell BSC_CraftingWing -State Theme2` | Looks for the defects of texture that a player notices (see [Defects of texture](#defects-of-texture)) |
| `tools/scenery.ps1 -Cell BSC_CollectionHall -ThemesOnly` | Judges only the pieces of the decoration themes (see below) |
| `tools/scenery.ps1 -Cell 00Skystone -Dump work/dump -State Theme2` | Writes what a state shows, for the renders (see below) |

Only the pieces that our plugins placed are judged, against everything in the room. What nothing in the plugin brings in and the hidden stocks
of the merchants are left out. Each room is looked at in the states of the decoration themes, which `ThemeStates.cs` works out:

| State | Other purchases | Decoration shown |
|---|---|---|
| `NewGame` | as the plugin starts them | the fixtures (Lazz's chandeliers and lights), showroom set 1 |
| `Bare` | all bought | the same |
| `Theme1`..`Theme3` | all bought | the 30 elements of the theme, the layers they carry, the fixtures they leave, the theme's set |
| `Alone:<n>:<Element>` | all bought | that element on the bare castle |
| `Found` | all bought | the same, with everything that the player finds, collects or hires |
| `Found:<FormID>:<plugin>` | all bought | the same, with only what that reference or marker shows |
| `AsBuilt` | all bought | the fixtures and every layer of Lazz's originals: a reference, never judged |
| `Owned:<n>:<E1>,<E2>` | all bought | those elements of the theme: for the renders only |

A piece is judged once in `NewGame`, `Bare` and the three themes together: two themes may use the same place, two elements of one theme may
not. Then each element that has a piece in the room is judged alone on the bare castle, its own pieces again: a piece that rests on the piece
of another element floats there. Together, the whole themes and the elements alone cover any part of a theme that the player owns. The bare
castle is sorted once per room; each element only adds its pieces and hides the fixtures it replaces. Reach is judged as a new game against the
bare castle, then in each theme.

What only the player's progress shows, a book found, a crystal lit, the contract of someone to hire, is in none of these states. It is judged
in `Found`, that shows it all at once: a meal rests on its tray there. The cast, the mark or the page that gives way follows it with the opposite flag, so that they
never show together. Two things that take turns, two dishes of one table, have no such flag: what is wrong in `Found` is looked at again
with its own marker alone, and refused only when it is wrong there too. What is seen this way is a reference of ours, a patch included, that starts hidden and that a
script or a form list names: what nothing names was given up in some version, and never comes back. What a script never shows where the plugin has it is left
out, told by the name of the property that holds it: the `Goods` that fly in a sorting show, the `Retired` holders of an earlier room and the `TrialSign` of the showroom. Two
things of different markers that run into each other are not told. Reach is not judged in `Found`.

The [spare walls](../works/README.md#walls-of-older-saves) that carry the player while an older save loads show in no state. The second ones that the plugin keeps of a
few of the castle's walls, to know when they stand, are left out.

What takes the place of a piece of the castle, a copy of a style or of a restyle, may hang where that piece hangs in `AsBuilt`, even when
nothing holds it there. The same spot is within half a unit of height: the rugs of the themes lie 0.3 above Lazz's.

A plugin made before the themes (the decoration kinds and their `Styles`) has no state of the themes: it is judged as a new game, then with
everything bought in each of its styles, as before. That reading goes once no plugin has a `BSC_DecorKind` with styles.

### Rooms of the Collection Hall

`~` behind a state, last of all, names the rooms of the hall that show among those that [may close](../../docs/mods/hall-rooms.md): `Theme1~banquet,treasury`, or `Theme1~` for none. Without it, every room shows.
`-Patches` works them out from the patches that the player has, and leaves the plugins of the others out: `-Patches LovecraftBooks`, `-Patches None`. It goes with every other choice of the script.

### Levels of detail

`@1` to `@3` behind a state shows it at a lower [level of detail](../../docs/CASTLE-WORKS.md#levels-of-detail): `Theme1@3`. `-Dump`, `-View` and `-Defects` take it
too, and `-Defects -State Levels` looks at every state below. Without `@`, a state shows everything, and the plain check judges that alone.

`-Levels` judges `Bare@3` and each theme at levels 1 to 3, each against the same state with everything in it:

| Problem | Meaning |
|---|---|
| nothing holds it any more | A piece, ours or the castle's, stood on or touched something that the level took away. What floated already is not told again |
| out of reach, cannot be used | As in the plain check, when it was in reach at level 0 |
| it was not there at level *n* | A level only takes away: a copy must stand where a piece of the level before stood |
| level *n* costs more than level *n - 1* | More references, shapes, triangles or shadows |
| level *n* has *x* lights, and level *n - 1* *y* | A light that casts shadows gives way to one that casts none, never to the dark |

`level <cell> <state>:` lines give the references, shapes, triangles and lights of the four levels. They count what the room holds, not what the game draws from one
place, and say nothing of a frame rate.

### Only the themes

`-ThemesOnly` judges only the pieces that an element shows: its own, and those of the layers it carries. The rest of the room is read, as what
holds them, and only judged for what [reaches over an edge](#over-the-edge) or is run through, which asks nothing of a model: a piece whose model has no line counts as one
that stands. The doors are not sealed. `tools/test.ps1` judges the Collection Hall so, until its own models have their lines.

### The themes are judged at all

A check that finds no piece of a theme would pass in silence. Whatever cells are checked, the run fails with `PROBLEM themes:` when:

| Problem | Meaning |
|---|---|
| has *n* BSC_ThemeElement reference(s) and no BSC_DecorThemes | The controller is missing, or its script was renamed: no state of the themes can be worked out |
| no state shows a theme piece | Nothing follows the marker of an element, nor a layer that one carries |
| theme *n* with all its elements shows the same as the bare castle | Every element of that theme shows nothing |

A renamed `BSC_Theme` or `BSC_ThemeElement` script stops the run: the list of a theme names a reference that is not an element. Each cell
prints `theme pieces judged: n`, the pieces of ours shown by an element that were judged in it.

### Budget

With the themes, every full run prints a table: for each cell of the castle and each theme, the references with a model and the triangles shown
against the castle as built (`AsBuilt`), and the lights added to the bare castle; then, for each showroom set, its references and lights. These
are problems:

| Budget | Limit |
|---|---|
| References shown, with a model | at most 1.8 times the castle as built |
| Triangles of the models shown | at most 2 times the castle as built, and never above 1,450,000 |
| New lights: lights shown in the theme, minus those of the bare castle | at most 8 per cell |
| A light of the theme that casts shadows | none |
| Radius of a light of the theme: its base's, plus its reference's | at most 1,024 |
| One showroom set: everything that follows its marker | at most 600 references and 8 lights |

### Lamps

The game draws a limited number of lights on one piece: past it, a lamp goes out on that wall as the player walks. For each room, in `Bare`, `lamps <cell>:` gives
the lamps, the most that reach one piece at least 200 wide, and how many pieces more than 7 reach, measured from the lamp to the triangles of the model. More than 7 is a
problem in `BSC_DeepArmory`, that was built to this rule (`LampCheck.cs`); in the other rooms the line only tells.

### Dump

`-Dump <folder> -State <state>` writes, instead of checking, one `<cell>.json` per cell: every reference that the state shows with a model,
and every light. `Tamriel.json` has the ground too: `ground` gives the south-west `corner`, the `step` between two heights and the `heights`, by rows
from south to north. Each has its id, base, EditorID of the base, model, position, rotation (radians, as the record holds it) and scale; a light
also its base's colour, radius and flags, and the radius that its reference adds. `skins` lists the shapes that wear another texture than the
model's, with the files they take: without it, a piece in another dress would be drawn as its model is. `-Cell` and `-Skip` choose the cells. The renders are made
from these files.

## The outside

`Tamriel` is the name of the world around the castle, for `-Cell`, `-Skip` and `-Dump`. `Outside.cs` reads the cells (-5, -8) to (-2, -5) as the last
plugin leaves them: the ground, the references, the ways of people. Only what stands near a piece of ours is read with its model. Walls that seal a
room and the reach of the crosshair mean nothing there; these rules take their place (`ExteriorCheck.cs`), for the pieces of the themes only:

| Problem | Meaning |
|---|---|
| its foot hangs over | On a slope, a fifth of the foot of a `Stands` piece has more than 24 units of air under it. Sink it or take a smaller one |
| buried | More than 35 % of it is underground |
| stands in | It fills a place that must stay empty: the perch of a dragon, the post of a guard, where a door or a fast travel drops the player, the buttons of the gate, the sale sign, the camp of Lord's Mail |
| people walk through it | Its collision covers a navigation mesh, and no box of the same marker cuts the way there. The works add these boxes: run `tools/scenery.ps1 -Solids`, which gives them its size, then the works |
| people can no longer stand at the door, or walk from one place to another | The boxes of a theme close the way between two doors, the junction of the road, the ground before the gate, its passage or the wall walks |

| Budget of a theme outside | Limit |
|---|---|
| Pieces not drawn from afar | 190, and 250,000 triangles in all |
| Pieces drawn from afar (`Is Full LOD`) | 20, each at most 6,000 triangles |
| New lights, those of the bare castle left out | 8, radius at most 1,024, no shadows |

The castle's own pieces drawn from afar have up to 11,505 triangles each. No limit here was measured in game.

The places to keep clear and the ends of the ways are named in the code (`Places`, `Ends`): one that the plugins no longer have is a problem too. A `NOTE` lists
the large pieces that rise over the walls without being drawn from afar: right for what is only worth it from near, a mistake on a tower.

`-View` draws what these rules cannot judge: whether the theme is worth seeing. The first frame shows only what is drawn from afar, as from the plain. No sky, fog,
night or glow, and trees as the game's models have them.

## What it refuses

| Problem | Meaning |
|---|---|
| nobody has looked at *model* yet | The model has no line in `models.json`, nor in a file of `models/` |
| leans | Its top does not point up. A piece may lean as the top that it stands on does, to 3 degrees, when that top slopes less than 18 degrees: a relic on its plinth |
| hangs in the air | A wall piece without a wall behind its back, or a hanging one without a ceiling |
| hangs in the air: nothing of its own holds it, and it does not lie on what is below it | A `Hung` piece that touches nothing of its own marker that the ceiling holds, in the end |
| floats | Less than a fifth of its foot rests on something |
| reaches over the edge | A small piece (at most 140 wide and 160 high) that stands or lies on furniture: 8 % of its foot or more is in the void, 3 units or more past the edge, with a drop of more than 12 units there. See [Over the edge](#over-the-edge) |
| run through | More than a fifth of a small piece that stands, seen from its middle, is behind a face of a wall, an arch or a vault: a `Room` piece, or anything longer than 420 units. See [Run through](#run-through) |
| touches nothing | More than 6 units lie between its shapes and the nearest thing, whatever its mount: also a `Room` piece that a theme or a room of ours adds. A `Wall` piece whose line gives a `gap` above 16 may keep that gap. Told with the distance and the name of that thing |
| touches only *n* piece(s) that nothing holds either | Pieces that hold one another and nothing else |
| its end towards *side* touches nothing | A chain or a rib, whose line has `"ends": true`, held by the other end alone. A rib that stands on its foot may rise free; a chain may not |
| shows its back | Its front is against something while its back faces the room. A seat whose back is on the far side is no such thing: someone sits there to read the piece |
| as it sways, goes through | A cloth that its own animation moves meets something other than its rod, at any moment. See [Cloths](#cloths) |
| hangs before, and hides | A cloth, or any other piece of a wall, covers more than a tenth of a suit, a weapon or its cast, for someone who stands before it |
| cut | Seen from the middle of a piece of a suit, more than a fifth of it is behind a wall, a rib or a stand |
| sunk, covers | More than a fifth of it is inside another piece, or of a piece of the castle inside it |
| out of reach | The player, walking from the doors of the room, never gets the piece under the crosshair. A room without a door passes only when nothing in it is to be used |
| cannot be used | The model has no collision, or its collision is only on layers that the crosshair goes through |
| leaves a gap | A door that does not close its opening: looking past its edges, the eye lands more than 12 units behind its back, or on nothing |

Contact is judged with the shapes that show, in each theme, then in each element alone on the bare castle: what an element rests on must come with it. A flame or a glow (`Free`)
holds nothing. What holds the others is the castle and the `Room` pieces that stand in a room of ours in every theme. A piece that is meant to
hang free has a `contact` line in `accepted.json` (see [Defects of texture](#defects-of-texture)), with its measure in units: it is printed as `ACCEPTED`.

The walk uses the collision of the models, not their looks, with the size, the step height and the reach of the player. Doors count as open.
What a new game keeps behind the boards of a section only has to be reached once everything is bought.

"The player cannot come near it" without anything in the way means an invisible wall: draw the floor and the walls with `-Sheet`, the last column is their
collision. `DIntRCenter01` of the base game is such a block.

### Over the edge

"Floats" lets a piece stand as soon as a fifth of its foot rests on something: feet are hollow and floors are rough. Shapes that a level cut of 3 units parts from a bigger rest above them are not its foot: a bottled ship stood on three sails lost under its bottle. A register that hangs a fifth of
its width over its desk passes there. `EdgeCheck.cs` looks at the underside from below, on a grid of 24 points along the longest side:

- the foot is the part of the underside that is at most 3 units, or 6 % of the height, above the lowest point. The arms of a candlestick, the belly of a pot, the back of a
  chair and the raised side of a leaning book are above it: they may reach out;
- a point of the foot is held when something is less than 12 units under it. The book below, a step or the lid of a chest are no void. A piece that is above everything, like the
  flower in a globe whose glass is no body, is not in the void for that: the 12 units are counted from what is nearest under it. How far the foot goes past the edge is then
  measured, not counted in points of the grid;
- it is held too when it lies inside another piece, right under its skin: the earth of a bed goes under the rim. That piece has to go down past the foot: a note on a book
  holds nothing;
- a plant that is nothing but leaves (the game makes them move in the wind) hangs over its pot on every side: only its stem, where its origin is, has to be held;
- a piece that a floor holds is not judged: a `Room` piece, or anything longer than 420 units. A floor ends where the room does.

Weapons (`Flat`) and what hangs are not judged. A copy that stands where a piece of the castle reaches over an edge may do the same. What was
looked at and is right has a line in `accepted.json`, with the rule `edge` and its reach in units, or `through` and the share that is behind. The line names both the piece and
what it reaches over or meets: the same piece anywhere else is still refused.

### Run through

`OverlapCheck.Cut` looks at a small piece from its middle: what is behind a face of a wall, an arch or a vault is cut off by it. Three things cut nothing:

- a floor under the middle of the piece, met from above: a plinth goes down into the paving, a barrel into the slope of a yard, a sack into the earth of a cave. A face that is
  steeper than 45 degrees is a wall. How deep a piece may sink is the business of "sunk";
- a light: a beam of dust, a glow or a flame, whose model has no other part;
- a patch of grass or leaves, however wide.

### Cloths

Most banners of the game are carried by bones that their file animates. The points that such a file keeps are not where the game draws them: `genericbannerred01` is kept
slanting some hundred units into the room, and hangs straight down from its origin, swaying from 26 units before it to 2 behind. `ClothReader` poses these shapes along their
animation, at 41 moments of it. The first moment is the shape that all the checks and `-Sheet` see; `-Sheet` prints the room that the others take, `sways in`.

Only what a model does by itself counts: its idle sequence, or what a node plays. A shape whose bones wait for the player or stay still is drawn as the file keeps it: a suit, a
pelt, a creature, an open book, the soil of a garden.

The check refuses a cloth of ours that a face cuts or hides from the front at any moment, by whatever share: the other checks forgive a fifth of a piece, which is a banner with a
corner in its wall. It may go through the rod or the post it hangs from, a model whose line has `"bears": true`, when that stands within 12 units of its origin. Held by its
wall, that rod holds the cloth too: a vault or a round pillar may draw away from it further down. The check is asked in
every theme, with `-ThemesOnly` too, and the line of the cell says how many cloths it looked at. An animated cloth that cannot be read stops the check.

A cloth may also hang before a suit without touching it: 200 points of each unique item are looked at from 60 units before it, through the cloth at six moments of its sway.
A banner that nothing moves, and any other piece that hangs on a wall, is asked the same. What draws a banner from the points of its file, and not from its bones, shows it before a
suit that it hangs behind in the game.

In the rooms of the game, the origin of a banner is some 13 to 17 units before the wall behind it. Look for the moulding that crosses a wall, which comes out by 27 units.

### The crosshair

The crosshair is a ray on the collision layer `L_ITEMPICKER`: it only meets the layers that the COLL record of that layer lists in Skyrim.esm. The check
reads that list from the plugins; it is not written here. The layer of a model is the one of its rigid bodies, in the model. Today `L_ITEMPICKER` goes
through `L_TRIGGER`, `L_NAVCUT`, `L_WATER` and the other trigger and zone layers, and meets `L_NONCOLLIDABLE`, the layer of the click boxes of the game.
`-Sheet` prints the layers of each model, and tells the ones that the crosshair goes through.

Its reach is 180 units from the eyes, the setting `fActivatePickLength:Interface`. It is not a record of Skyrim.esm: its value is built into
SkyrimSE.exe (the setting object next to its name holds 180.0, and `fActivatePickRadius` 16.0). No master sets it; an INI file may, and the reach
of that player changes with it. In the executable, the pick casts a ray of that length from the camera along the crosshair, then refuses a hit
further than that length. The eyes stand 112 units above the feet, the first-person camera. The radius of 16 is not used here, nor the longer pick
of the game when the player gives an order to a follower.

### Activators that nothing shows

An activator without a model is a box that only the Creation Kit draws. One with an invisible model, such as the click trigger of the weapon plaques
of the player homes (`wrplaqueshieldtrigger01.nif`, L_STATIC), shows nothing either: only its collision counts. The pages of the Company Hall, the
keys of the guest rooms and the plates of the Dining Hall are clicked through such a trigger: the audit refuses a click box without a model, since
the pages showed no prompt in game with one. The check reads both kinds as boxes: a box without a model on the collision layer of its reference
(XTRI; without one, a trigger, that the crosshair goes through), an invisible model on the layers of its own collision. One of ours with a name
must be reached like any other piece; when it has nothing the crosshair could meet (no model and no box, a missing model, an invisible
model without collision), it is reported as "cannot be used" instead of left out. Any box that the crosshair meets hides what is behind it. The player walks through the boxes without a
model, not through an invisible model, whose collision is as solid as any other, whatever its layer: reading which layers stop the player
from the COLL records would not do, since L_TRIGGER meets L_CHARCONTROLLER and is walked through. They have no
front: they are left out of the placement and overlap checks. Spheres and planes are left out. The navmesh tool does not read them.
A box that only a script shows is never judged, as any piece that no purchase shows, except the plates: the room with everything bought also shows
what a meal lays on the table (the `Laid` marker of the kitchen), not the dishes themselves. The boxes of the CollisionMarker statics, that cut the
navigation mesh, are not activators and are not read.

`-Sheet` draws an invisible model from its collision and prints its bounds.

### Doors

Each door of ours is looked at from where the player stands one to three metres away, on either side, facing it rather than grazing it: the eye aims
4 units past its sides and its top. A door that sits in a doorway lands on the frame or the wall right beside it. A door that stands in front of a wall
shows the gap behind it, and the eye lands that far behind its back. The way through a door is the thinnest side of its model.

## Placing a model that is new here

1. Write its path in a text file and draw it with `-Sheet`. Each row shows it from its -Y, +X, +Y, -X, +Z (above) and -Z (below) sides, then its
   collision.
2. Find the side meant for the visitor. The first column shows the -Y side: a piece whose front is in that column has the front `-Y`.
3. Add its line to `models.json`, one line per model, in alphabetical order. The pieces of a theme get theirs in `models/<Theme>.json`
   (`Hunters`, `Imperial`, `Dwemer`), those of the showroom in `models/framework.json` and `models/showroom.json`, the unique items in `models/uniques.json`: each author writes its own file. Every file of
   `models/` is read after `models.json`; one model may have a line in two files only when they are the same.

```json
"meshes\\clutter\\upperclass\\upperwardrobe01.nif": { "mount": "Stands", "front": "-Y" },
```

| Field | Values |
|---|---|
| `mount` | `Stands` (floor, table, shelf), `Wall` (fixed to a wall by its back or lying on it, needs a front), `Flat` (weapon: lies or hangs on either of its flat sides, `front` is one of them), `Ceiling`, `Hung` and `Span` (see below), `Free` (flame, glow, marker), for which nothing is checked, `Worn` (a piece of a suit on its stand, drawn around one body with the others: it may lie in them, and touches the ground or one of them that does), and `Room` (walls, floors), which must only touch something |
| `front` | Axis of the model that faces the visitor: `-Y`, `+X`... Left out when every side will do |
| `up` | Axis that must point up, `+Z` when left out, `null` for what may lie on any side |
| `lean` | Degrees it may lean, 12 when left out |
| `gap` | Room that may be left between a wall piece and its wall, 16 when left out: more for a banner that hangs from a post |
| `hangs` | `true` for a wall piece that may hang from the ceiling instead: moss |
| `stacks` | `true` for a piece that stands on another one of its model, in the same place and turned the same way: a plinth whose foot is wider than the rim below it |
| `ends` | `true` when both of its ends, along its longest side, must touch something: a chain, a rib |
| `bears` | `true` for the rod or the post that a hung cloth goes over: see [Cloths](#cloths). One that stands on its own feet, a spit over a fire, also holds what is `Hung` from it |
| `cloth` | `false` for what sways without being a cloth, a mushroom or game on its hook: any other model that sways is judged as one |
| `skew` | For a wall piece whose back is not square to an axis of the model, degrees around its top, counter-clockwise seen from above it: the shield of Ysgramor is drawn for an arm. Measure it on the rim. Such a piece is refused when its back is more than 4 degrees off its wall |

Never guess a line: the check is only worth what was looked at.

`Hung` is for what hangs from another piece of the same element rather than from the ceiling: a bone on its chain, a chain on its hook, herbs under a wall shelf. Such a
piece is held by a piece of the same enable parent that is either reviewed `Ceiling` or `Wall` and held by it, or a spit on its feet (`bears`), or `Hung` and held itself. Two
pieces hold each other when they touch: sample points of one, cast along the axes, meet the other within 6 units, or lie inside it no deeper
than 24. Held pieces spread from the held `Ceiling` and `Wall` pieces until nothing changes. A `Ceiling` piece too low for the ceiling may hang from another in the
same way: a chandelier under a length of chain. A `Hung` piece left over is reported, unless it lies on what is
below it, taken down: it must touch it over three tenths of its longest side, on both sides of its middle, or it is balanced on a tip. Nothing else is
checked for its side or its lean, so a `Hung` line usually has `"up": null`; it is checked for overlaps like any piece that is not `Free`.

`Span` is for a pipe or a beam that runs from wall to wall. The room holds it when it runs into a wall along its longest side, or lies against one;
a held piece of the same enable parent holds it too, as for `Hung`. A held `Span` holds the `Hung` pieces that touch it: a wheel on its shaft.

## Defects of texture

`-Defects` looks at the shapes themselves, in the textures that their records give them, and prints one `DEFECT` line per defect: the cell, the states that show it,
the rule, the reference, the model with the number and name of the shape, the place and the measure. The worst of each rule comes first.

| Command | Looks at |
|---|---|
| `-Defects` | Every room of ours, in the five states that the rooms are judged in |
| `-Defects -Cell BSC_CraftingWing,BSC_VipQuarters -State Theme2` | Those rooms, in that state |
| `-Defects -Cell 00Skystone -All` | Also what the castle has by itself. Left out otherwise: a line names a piece or a model of ours |
| `-Defects -Cell WhiterunDragonsreach` | A room of the game, by its EditorID, whole: this is how the limits were chosen |

| Rule | Refuses | Limits |
|---|---|---|
| `flicker` | Two faces in one plane, turned the same way, where someone sees them: in different textures, or in one texture whose drawings do not fall on each other. Two shapes of one model in one texture, decals and what is seen through are left out. A wall of the castle that our plugin lays once more on its very spot, while the original shows, counts as the castle's (`Copies.cs`): `-All` tells the same line on the original | At most 0.05 units apart, over 150 square units. The game lays its table cloths 0.08 above their tables |
| `stacked` | A block of architecture (`Room` in `models/`) sunk into another one of the same model, with faces a hair apart, where someone sees both at their joint: slabs piled up to fill a hole. Rocks, snow and rubble are left out | 20 % of its surface; past 6 units, two faces make a step |
| `stretch` | A texture drawn larger, smaller or longer than the game draws it | 1.7 times out of the range that nine shapes of the game in ten keep, or 3 times longer one way; on 900 square units at least. A model of the game in its own textures is only judged by its scale: past 1.6, or under 0.6 when that draws it 3 times too small. A texture of ours needs 1.5 texels per unit. Rocks, bones, earth and plain black are left out |
| `skin` | A file that is nowhere, a shape of ours or a texture set without normal map, a cube map or a glow that the set and the shader do not both have, a shape of ours without normals, without tangents, or that its vertex colours turn black | None |
| `back` | The back of a one-sided face, which the game does not draw | 80 square degrees from one place, seen from 4 places at least |
| `void` | A look that meets nothing, not even the sky, water or a beam | The same |
| `facets` | A round shape that our build draws, lit face by face | Half of its sides that turn by 6 to 32 degrees, 12 at least |

`back`, `void`, `flicker` and `stacked` look from up to 220 places where the player can stand, walking from the doors. When the walk leaks out of the walls, the places
that mostly see backs and void are left out, and the line of the cell says how many. Outside, nobody walks: `back` and `void` say nothing there.

The range of each texture is measured on every model of the archives, in a few seconds, then kept in `work/texture-scale.json` until the archives change.

On eight rooms of the game (Dragonsreach, Jorrvaskr, the Blue Palace, Castle Dour, the hall of Volkihar, the Palace of the Kings, Sky Haven Temple, Mistveil Keep: 8,790 pieces),
these limits leave 68 lines: 55 flickers, 7 stretches, 3 files that the game itself lacks, two backs and one stack. Five of the rooms have three lines or fewer; the hall of Volkihar,
with its rubble and snow laid on the floors, has 37. Nearly half of the flickers are one stone drawn in two places, where two pieces of a kit overlap. Going by their measures, the flickers are
real ones of the game: hay 0.00 units from its platform, rugs under the feet of the furniture.
A line is a place to look at, not a proof: draw it before correcting it.

`accepted.json` holds the defects that someone drew and left as they are. The check prints them as `ACCEPTED`, with their reason, and refuses all the others: it exits with 1
as soon as one `DEFECT` line is left. A line there gives the rule, the EditorIDs of the pieces, all those of the defect, the measure not to go past (times, square units or
square degrees, those of the `DEFECT` line) and the reason. A full run also names the lines that nothing needs any more.

The check does not see what a script shows, a texture that the player replaced, nor a hard seam between two pieces.

## Alternate textures

A record that dresses a model with other textures (the glass casts of the Collection Hall, the templates of their glass) names each shape
and gives its number. The number is what counts: it must be the one the Creation Kit gives, depth first through the scene graph from the
root, children in the order of their node, particle systems counted. It is not the order of the blocks in the file. A child that a node
lists twice is counted once, where it is first met (`worldstone.nif` of Skyrim's Unique Treasures); whether the game counts it twice is
not known.

The model read is the one of the mod that ships the plugin our record needs: its archives, then its loose files, then those of any other
mod with a plugin of the same name (an ESL version installed apart), read only when the first mod has no such file. The check of the
rooms reads the models the same way. A mesh replacer of the player is not read, so a number can be
right here and still land on another shape in game. A model found nowhere is listed as `SKIPPED`, never passed in silence.

| Problem | Meaning |
|---|---|
| shape *n* of *model* is '*a*', not '*b*' | The number points at another shape: renumber the entry from the list printed with it |
| shape *n* of *model* is missing | The model has fewer shapes than that |

### It stays Skyrim

The same command reads every record of ours that a theme, the Deep Armory or the showroom places (`StyleCheck.cs`), and names who places it.

| Problem | Meaning |
|---|---|
| not of Skyrim | A model of ours, or a texture set, names a texture that the archives of the game, its add-ons and Skystone Castle do not have. Use one of theirs, on the shape it was made for. `StyleCheck.Allowed` lists the few that may stay, with the reason |
| a static keeps it still | The model of a record of ours moves by a behaviour graph, a flag for one: give the piece `"moves": true`. One that should stay still gets a line in `StyleCheck.Still` |

A record of the game placed as it is passes. The candles, the torches and the pipe gears of the game are statics whose model holds its own animation:
the game places hundreds of them without a script, so they are taken to move there. That has not been watched in game.

### Glass

The same command reads the models of the pieces that a script turns to glass: the empty places of the collections (`BSC_CollectionSpot`), and the
references with `BSC_GlassPiece`. The script cannot change a shape without vertex normals, nor one with an effect shader, nor particles; it hides those
it is given by name, and a name reaches the first object that has it, in the order above. The names that hide a shape that could be glass are
listed, without failing. By default each model is the one of the game or of the mod that ships it. With `-Played <modlist.txt>`, the list of a Mod Organizer 2 profile, the models
that the mods of that player replace are read instead, in this check as in all the others: a replaced model has other shapes, other names and another collision. The models of the two templates are read too, since every piece copies them. A missing model is skipped when a mod ships it, and is a
problem when it is ours (`meshes\BSC\`): the build lacks it.

| Problem | Meaning |
|---|---|
| *model* is not built | One of ours is missing: run `tools/build.ps1`, without `-WithoutContainers` |
| *template*: *model* is missing, has no lit shape of type *n*, or has an opacity of 1 | Nothing would turn to glass, or the glass would not be see-through |
| *shape* of *model* cannot turn to glass | It would show opaque: hide it by name, or take another model |
| *shape* of *model* looks odd in glass | It is a flat pane that only its texture cuts out, and would show whole; or its points are painted, more than 0.45 away from grey, and the glass would keep the colour. Hide it by name, or take a copy without colours. For a unique item or a piece of the showroom, a note: a claw is its gem |
| hides *name*, which *model* does not have | The name is wrong, or the mod changed its model |
| *n* shapes named *shape* stay opaque, *m* were accepted | The list `Accepted` of `GlassCheck.cs` no longer describes the cast |
