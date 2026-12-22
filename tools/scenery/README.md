# scenery

Checks how the pieces of our rooms are placed, from the built plugins and the models themselves. Called by `tools/scenery.ps1`.

| Command | Does |
|---|---|
| `tools/scenery.ps1` | Checks every interior cell that our main plugin touches |
| `tools/scenery.ps1 -Cell BSC_CraftingWing` | Checks one cell |
| `tools/scenery.ps1 -Skip BSC_CollectionHall` | Checks every cell but one |
| `tools/scenery.ps1 -Sheet models.txt -Picture models.png` | Draws models from their six sides, to find out which one is the front, and prints their collision layers |
| `tools/scenery.ps1 -Textures` | Checks the alternate textures of our records (see below) |

Only the pieces that our plugins placed are judged, against everything in the room. Each room is looked at as a new game shows it, then with
everything bought, once per style of decoration. What nothing in the plugin brings in and the hidden stocks of the merchants are left out.
A style that takes the place of a piece of the castle may hang where that piece hangs, even when nothing holds it there.

## What it refuses

| Problem | Meaning |
|---|---|
| nobody has looked at *model* yet | The model has no line in `models.json` |
| leans | Its top does not point up |
| hangs in the air | A wall piece without a wall behind its back, or a hanging one without a ceiling |
| floats | Less than a fifth of its foot rests on something |
| shows its back | Its front is against something while its back faces the room |
| sunk, covers | More than a fifth of it is inside another piece, or of a piece of the castle inside it |
| out of reach | The player, walking from the doors of the room, never gets the piece under the crosshair |
| cannot be used | The model has no collision, or its collision is only on layers that the crosshair goes through |
| leaves a gap | A door that does not close its opening: looking past its edges, the eye lands more than 12 units behind its back, or on nothing |

The walk uses the collision of the models, not their looks, with the size, the step height and the reach of the player. Doors count as open.
What a new game keeps behind the boards of a section only has to be reached once everything is bought.

"The player cannot come near it" without anything in the way means an invisible wall: draw the floor and the walls with `-Sheet`, the last column is their
collision. `DIntRCenter01` of the base game is such a block.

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
3. Add its line to `models.json`, one line per model, in alphabetical order.

```json
"meshes\\clutter\\upperclass\\upperwardrobe01.nif": { "mount": "Stands", "front": "-Y" },
```

| Field | Values |
|---|---|
| `mount` | `Stands` (floor, table, shelf), `Wall` (fixed to a wall by its back or lying on it, needs a front), `Flat` (weapon: lies or hangs on either of its flat sides, `front` is one of them), `Ceiling`, `Free` (flame, glow, marker) and `Room` (walls, floors): nothing is checked for these two |
| `front` | Axis of the model that faces the visitor: `-Y`, `+X`... Left out when every side will do |
| `up` | Axis that must point up, `+Z` when left out, `null` for what may lie on any side |
| `lean` | Degrees it may lean, 12 when left out |
| `gap` | Room that may be left between a wall piece and its wall, 16 when left out: more for a banner that hangs from a post |

Never guess a line: the check is only worth what was looked at.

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
