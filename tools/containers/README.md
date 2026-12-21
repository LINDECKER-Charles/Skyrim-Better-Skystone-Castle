# containers

Builds the models that the base game does not have: the storage containers of the Crafting Wing and of the castle, and the floor of the hub. A container shows what it holds: swords in a basket, keys on a board, red potions
on a shelf. Called by `tools/containers.ps1`, itself called by `tools/build.ps1`.

Each `assets/containers/<Name>.json` becomes `meshes\BSC\Containers\<Name>.nif`. Only models of the base game are used, read from the archives next to
`Skyrim.esm`: nothing of another mod is copied, and the built models are never versioned.

## Recipe

```json
{
  "parts": [
    { "mesh": "clutter/basket06", "at": [0, 0, 0] },
    { "mesh": "weapons/iron/longsword", "at": [4, 2, 6], "turn": [90, 0, 30], "scale": 1.1 }
  ],
  "collision": [[-20, -20, 0, 20, 20, 60]]
}
```

| Field | Meaning |
|---|---|
| `mesh` | Model of the base game: path under `meshes`, without the extension |
| `at` | Where the middle of its underside goes, once turned: x, y, z. Without z, the piece falls onto the ones before it |
| `turn` | Degrees around x, then y, then z. Seen from above, z turns clockwise, as in the Creation Kit |
| `scale` | 1 when left out |
| `without` | Shapes of the model to leave out, by the start of their name |
| `collision` | Boxes that stop the player and the crosshair: two opposite corners each. One box around everything when left out |
| `material` | `Wood` when left out, or `Stone`: the sound of steps and blows |

The floor is at z = 0, the front faces -Y and the back, for the wall, +Y.

`HubFloor` is not a container. The base game has a floor and ceiling for the middle of a large room, `DIntRCenter01`, but its collision fills the whole
room: nobody can walk there, and no room of the game uses it. The recipe keeps its looks and gives it a floor and a ceiling to collide with.

## What the tool does to the models

- Copies of the same model become one shape: a shelf of forty books costs the game about as much as one book.
- Bows and books, that bend in the hands of the player, are taken at rest.
- Blood on weapons is left out.

A recipe that cannot be built is reported with the others, and the command fails.

After a change, look at the result: `tools/scenery.ps1 -Sheet` draws a model from its six sides. A new container also needs its line in
`tools/scenery/models.json`.
