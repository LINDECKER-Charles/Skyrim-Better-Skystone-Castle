# scenery

Checks how the pieces of our rooms are placed, from the built plugins and the models themselves. Called by `tools/scenery.ps1`.

| Command | Does |
|---|---|
| `tools/scenery.ps1` | Checks every interior cell that our main plugin touches |
| `tools/scenery.ps1 -Cell BSC_CraftingWing` | Checks one cell |
| `tools/scenery.ps1 -Skip BSC_CollectionHall` | Checks every cell but one |
| `tools/scenery.ps1 -Sheet models.txt -Picture models.png` | Draws models from their six sides, to find out which one is the front |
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
| cannot be used | The model has no collision: the crosshair goes through it |

The walk uses the collision of the models, not their looks, with the size, the step height and the reach of the player. Doors count as open.
What a new game keeps behind the boards of a section only has to be reached once everything is bought.

"The player cannot come near it" without anything in the way means an invisible wall: draw the floor and the walls with `-Sheet`, the last column is their
collision. `DIntRCenter01` of the base game is such a block.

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
mod with a plugin of the same name (an ESL version installed apart). A mesh replacer of the player is not read, so a number can be
right here and still land on another shape in game. A model found nowhere is listed as `SKIPPED`, never passed in silence.

| Problem | Meaning |
|---|---|
| shape *n* of *model* is '*a*', not '*b*' | The number points at another shape: renumber the entry from the list printed with it |
| shape *n* of *model* is missing | The model has fewer shapes than that |
