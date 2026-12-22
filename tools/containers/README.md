# containers

Builds the models and textures that the base game does not have: the storage containers of the Crafting Wing and of the castle, the floor of the
hub, the seals of the Collection Hall, the map and the sky of the Skyshard Observatory, and plain textures. A container shows what it holds: swords in a basket, keys on a board,
red potions on a shelf. Called by `tools/containers.ps1`, itself called by `tools/build.ps1`.

| Recipe | Becomes |
|---|---|
| `assets/containers/<Name>.json` | `meshes\BSC\Containers\<Name>.nif` |
| `assets/meshes/<Folder>/<Name>.json` | `meshes\<Folder>\<Name>.nif`, e.g. `meshes\BSC\Seals\EndcapSeal.nif` |
| `assets/textures/<Folder>/<Name>.json` | `textures\<Folder>\<Name>.dds`, e.g. `textures\BSC\Clear.dds` |
| `assets/charts/Skyrim.json` | All of `meshes\BSC\Sky` but `MapPlane`, and `textures\BSC\Sky` (see [Charts](#charts)) |

Only models and textures of the base game are used, read from the archives next to `Skyrim.esm`: nothing of another mod is copied, and what is built is
never versioned.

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
| `collision` | Boxes that stop the player and the crosshair: two opposite corners each. One box around the parts when left out, none when the recipe has no part |
| `material` | `Wood` when left out, or `Stone`: the sound of steps and blows |

The floor is at z = 0, the front faces -Y and the back, for the wall, +Y.

A model may also have flat faces and glows, that nothing collides with:

```json
{
  "flats": [
    { "corners": [[90, 0.1, -2], [124, 0.1, -2], [124, 0.1, 60], [90, 0.1, 60]], "texture": "dlc01/architecture/snowelfruins/seruinswall01", "tile": 243.3, "offset": [-0.3721, 0.4949] }
  ],
  "glows": [
    { "texture": "dungeons/imperial/battlemap02", "size": [136.67, 100.48], "uv": [0, 0, 1, 0.7334], "cutout": 248 }
  ]
}
```

| Flat field | Meaning |
|---|---|
| `corners` | x, y, z of each corner of a polygon, counterclockwise seen from its front, all in one plane. It may have notches, not crossing sides |
| `texture` | Colour texture of the base game: path under `textures`, without the extension |
| `normals` | Its normal map, same form. The colour texture followed by `_n` when left out |
| `tile` | Units covered by one repeat of the texture, 256 when left out. The texture stands upright: its top towards +z, or +y on a face that lies flat |
| `offset` | u and v added to the place on the texture, to carry on the texture of a neighbouring face |
| `doubleSided` | Also drawn from behind |

A flat is lit like the walls of the game: specular, casting and receiving shadows, without vertex colours.

| Glow field | Meaning |
|---|---|
| `texture` | Picture of the base game, same form. It is drawn as it is, without light, from both sides |
| `size` | Width along x and depth along y. The glow lies at z = 0, facing up, its middle at the origin, the top of the picture towards +y |
| `uv` | Part of the picture shown: u, v at the corner -x +y, then at the corner +x -y. All of it when left out |
| `cutout` | Alpha, 0 to 255, below which the picture is cut out. Never when left out |
| `brightness` | 1 when left out |

A texture recipe gives a texture of one colour, in DXT5 without mipmaps:

```json
{ "size": [4, 4], "colour": [0, 0, 0, 0] }
```

`size` is in pixels, multiples of 4; `colour` is red, green, blue and alpha, from 0 to 255.

`HubFloor` is not a container. The base game has a floor and ceiling for the middle of a large room, `DIntRCenter01`, but its collision fills the whole
room: nobody can walk there, and no room of the game uses it. The recipe keeps its looks and gives it a floor and a ceiling to collide with.

`EndcapSeal` closes the back of the plinth of `SERuinsRmPartition01Endcap01`: the end of a column of the Collection Hall is made for the plinth of
`SERuinsRmPartition01/02`, and the walls it ends there have none, which left a hole on each side of each column foot. It is placed at the exact place
of each end: a face a tenth of a unit inside the plinth, and a return along the end of each wall, hidden in it, that closes the gap between the two.
`MapPlane` is the map of `CivilWarMap02` on a flat glowing plane, in the same frame, for the sky room. `Clear` is
see-through everywhere.

## Charts

`assets/charts/Skyrim.json` describes the map of the Skyshard Observatory; `Charts/` turns it into its models and pictures. Nothing in it comes from
another map: the borders were drawn over the relief of the game, and the land is read from `Skyrim.esm` when building.

| Field | Meaning |
|---|---|
| `centre`, `scale` | Place of the world in the middle of the map, and units of the world for one of the map |
| `floor` | Width and depth of the map, in its units |
| `sea`, `heights` | Height of the sea in the world, and how much the relief is flattened |
| `sky` | Where the sky chart stands from the map (`at`), its `tilt` in degrees from flat to upright, and its `scale` |
| `lines` | Pieces of border in units of the world, each written once: two holds that share one cannot disagree. They are rounded when drawn |
| `holds` | `name` as in the EditorIDs, `title`, `colour`, `outline` (its lines in turn, whichever way each was drawn: they must close), `titleAt`, `capital`, `shards` |
| `capital` | `name`, `at`, height of its name (`nameAt`), and its `model`: distant models of the base game, turned to face the south |

Its lights use the effect shader of the game with the flags of its own glows (`Sky\SovngardeSky.nif`): added to what is behind (4109), vertex colours, never
written in the depths of the room. The relief, the crystals and the capitals hide what is behind them.

Two kinds of boxes meet the crosshair. A capital stops people like any furniture (layer 1). A crystal and `WayBack`, the star that brings the player back, are on layer 15
(`L_NONCOLLIDABLE`), that of the flowers of the game: the player points at them and walks through. A crystal that would stand inside a landmark floats above its roof.

The pose of the sky chart, the places of the crystals and stars and the size of each model are copied into the records: after a change of the chart, they must be
worked out again. `tools/audit` compares both maps and refuses a star that is not at the place of its crystal.

## What the tool does to the models

- Copies of the same model become one shape: a shelf of forty books costs the game about as much as one book.
- Bows and books, that bend in the hands of the player, are taken at rest.
- Blood on weapons is left out.

A recipe that cannot be built is reported with the others, and the command fails: also when it names a texture the base game does not have.

After a change, look at the result: `tools/scenery.ps1 -Sheet` draws a model from its six sides. A new model also needs its line in
`tools/scenery/models.json`, or in a file of `tools/scenery/models/`.
