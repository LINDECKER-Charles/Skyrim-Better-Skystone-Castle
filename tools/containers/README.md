# containers

Builds the models and textures that the base game does not have: the storage containers of the Crafting Wing and of the castle, the floor of the
hub, the seals of the Collection Hall, the map and the sky of the Skyshard Observatory, and plain textures. A container shows what it holds: swords in a basket, keys on a board,
red potions on a shelf. It also turns works of other authors, free of rights, into the materials and models of the decoration themes. Called by `tools/containers.ps1`, itself called by `tools/build.ps1`.

| Recipe | Becomes |
|---|---|
| `assets/containers/<Name>.json` | `meshes\BSC\Containers\<Name>.nif` |
| `assets/meshes/<Folder>/<Name>.json` | `meshes\<Folder>\<Name>.nif`, e.g. `meshes\BSC\Seals\EndcapSeal.nif` |
| `assets/textures/<Folder>/<Name>.json` | `textures\<Folder>\<Name>.dds`, e.g. `textures\BSC\Clear.dds` |
| `assets/materials/<Name>.json` | `textures\BSC\<Name>.dds`, with `_n` (relief), `_m` (reflection), `_g` (glow) and `_i` (inner layer) as the material needs them |
| `assets/charts/Skyrim.json` | All of `meshes\BSC\Sky` but `MapPlane`, and `textures\BSC\Sky` (see [Charts](#charts)) |

Models and textures come from the base game and its three expansions, read from the archives next to `Skyrim.esm`, and from the works listed in
[`assets/sources.json`](../../assets/sources.json) ([below](#works-of-other-authors)). Nothing of another mod is copied, and what is built is never versioned.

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
| `own` | `true`: the origin of the model goes to `at`, not the middle of its underside. For pieces drawn around one body, such as a suit of armour, and for what hangs from a node of another model |
| `mannequin` | `true`: the bare skin of a suit is the wood of the mannequins of the game, with their pictures. Without it, a recipe refuses skin, which the game lights in a way that cannot be turned: leave it out with `without` |
| `detail` | Share of its faces to keep, above 0 and up to 1, for what is only seen from some steps away: `Simplifier.cs` takes out the faces that show least. Its points stay where they are, and the seams of its texture with them, unless its faces are all apart, as on a cut stone. A piece keeps its length, and `Outline.cs` refuses a model that loses more than 12 % of what one sees of it from some side: a handle that comes apart, a hole in a breastplate |
| `without` | Shapes of the model to leave out, by the start of their name |
| `collision` | Boxes that stop the player and the crosshair: two opposite corners each. One box around the parts when left out, none when the recipe has no part |
| `ramps` | Tilted boxes, for stairs: `{ "from": [0, 64, 0], "to": [0, 832, -488], "width": 256, "depth": 75 }`. `from` and `to` are the middles of the two ends of the upper face, `width` is level, `depth` goes under it. The player climbs a slope, whatever the steps look like |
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
| `glass` | See-through with a reflection: `{ "opacity": 0.42, "reflection": "cubemaps/shinyglass_e" }`. `opacity` lies between 0 and 1; `reflection` is a cube map of the base game; `repeat` (1 when left out) is how many times the material repeats its textures |

A flat is lit like the walls of the game: specular, casting and receiving shadows, without vertex colours. The flats of a recipe that share their
textures make one shape.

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

## Materials

A material is a set of PBR pictures turned into what the shaders of the game read. Every material is built, whether a model uses it or not: a texture
set of the plugin can name its files.

```json
{
  "colour": "Marble012/Marble012_2K-JPG_Color.jpg",
  "normal": "Marble012/Marble012_2K-JPG_NormalDX.jpg",
  "roughness": "Marble012/Marble012_2K-JPG_Roughness.jpg",
  "fallback": "dlc01/architecture/snowelfruins/seruinsmarble01",
  "tile": 160,
  "cubemap": "cubemaps/shinycontrastflames_e",
  "reflection": 0.4
}
```

A picture is `"<source>/<file>"` of `assets/sources.json`: PNG, JPEG or TIFF. `"pictures/<file>"` is one that our own scripts drew: it lies in
`assets/pictures`, in git, next to its script, 2 MB at most.

| Field | Meaning |
|---|---|
| `colour` | Colour picture. Without it, the material dresses imported models in their own pictures, and gives no texture by itself |
| `fallback` | Colour texture of the base game that takes its place, with its normal map, when a source is missing. Needed as soon as a picture is named |
| `normal` | Normal map with its green down (DirectX), as in the game. `"normalUp": true` when its green is up (OpenGL) |
| `roughness`, `metalness` | A picture, or a number from 0 to 1. 1 and 0 when left out |
| `occlusion` | Hollows, darkened in the colour and in the highlight |
| `opacity` | White where there is something, black where there are holes |
| `glow`, `glowStrength` | What gives light by itself, and how much: 2 when left out |
| `crop` | Part of the pictures that is taken: x, y, width and height, as shares of them |
| `size` | Width and height of the textures in pixels, a power of two up to 4096. 1024 when left out |
| `tint` | Multiplies the colour: red, green, blue |
| `contrast` | How far the colours are from their mean: less than 1 evens out veins that would betray the repeat. 1 when left out |
| `repeat` | Times the pictures repeat within the texture, 1 when left out: finer boards, stones or cloth on a wall of the game, where `tile` does nothing |
| `upright` | `true` turns the pictures by a quarter: boards that lie in them stand |
| `pattern` | A drawing of ours carved or laid into the material, see below |
| `tile` | Units covered by one repeat, on a piece of ours without its own places on the texture. 128 when left out |
| `cubemap`, `reflection` | What is reflected, a texture of the base game, and how much. `cubemaps/shinycontrastflames_e` at 0.4 for polished stone, `cubemaps/bronze_e` at 1 for brass and gold |
| `shine`, `specular` | Sharpness of the highlight, worked out from the roughness when left out, and its strength |
| `sky` | The pictures are panoramas of the whole sky (longitude across, latitude down) and become the round picture of a [dome](#pieces-of-our-own), that has no seam and no pinch: `reach`, in degrees from the zenith down (104 when left out), `elevation` of the middle of the panorama above +y, `roll` around it (90 stands its equator upright), `fade`, two angles from the zenith between which it goes dark |
| `engraving` | The colour picture is a print: its ink becomes metal of the colour `line`, its paper a plain `ground`. `ink` and `paper` say how dark and how light they are, 0.35 and 0.75 when left out |
| `flames` | What is lighter than `above` (0 to 1) in the colour picture gives light, with the colour `tint`, the one of a candle when left out: the white flames of a chandelier |
| `inner` | A second layer seen through the first, for crystal or ice: `picture`, `depth`, `refraction`, `repeat`, `cover` (share of the surface that hides it), `tint` |


A material without a picture for its relief, its roughness, its metalness and its hollows has the same relief everywhere: its `_n` texture is four pixels wide.

A `pattern` covers the texture once, whatever `repeat` says:

| Field | Meaning |
|---|---|
| `map` | Picture: red is the share of the other material, green the height, blue the light that reaches the place. `assets/pictures/patterns.py` draws ours |
| `skin` | Material that is laid in, with a colour picture and no pattern of its own: `GoldWorn` in marble. Left out: the drawing is only carved |
| `relief` | Pixels of the texture between the lowest and the highest place, 0 when left out |
| `repeat` | Times the material that is laid in repeats |
| `glow` | Light of the part that is laid in: red, green, blue. It needs a shape that already glows, or a piece of ours |

One repeat of a texture covers 256 units on almost every wall, floor and pillar of the game (384 on the Raven Rock bulwark): draw a pattern, and judge a `repeat`, at that size.

**What a texture set can do.** On a wall of the game, a material gives its colour and its relief. It never changes the shader: the wall reflects, glows or
has holes only if its own model already does. Brass and polished marble need such a model, or a piece of ours.

## Pieces of our own

```json
{
  "imports": [
    { "model": "marble_bust_01/marble_bust_01_2k.gltf", "skin": "Own", "height": 60, "at": [0, 0, 70], "triangles": 6000, "fallback": "clutter/statues/statuedibella" }
  ],
  "turned": [
    { "profile": [[0, 0], [26, 0], [26, 8], [18, 14], [18, 60], [24, 70], [0, 70]], "skin": "MarbleBlack" }
  ],
  "hulls": 4,
  "material": "Stone"
}
```

**Imports** are models of other authors, reduced and dressed: glTF 2.0 (`.gltf`, `.glb`) and OBJ.

| Import field | Meaning |
|---|---|
| `model` | `"<source>/<file>"` of `assets/sources.json` |
| `skin` | Material that it wears. One without `colour` keeps the pictures of the model, written next to it: `textures\BSC\Imperial\Bust.dds` for `meshes\BSC\Imperial\Bust.nif` |
| `fallback` | Model of the base game that stands in at the same place, as high, when the source is missing: path under `meshes`, without the extension |
| `skins` | Other materials for some of its own, by the start of their name: `{ "glass": "GlassKnight" }` |
| `only`, `without` | Nodes to take; nodes and materials to leave out. By the start of their name: a file may hold a whole kit |
| `height` | Units from its underside to its top. Left out, `scale`: units per metre, 69.99 when left out too |
| `at`, `turn` | Where the middle of its underside goes, and degrees around x, then y, then z, as for the parts. Before the turn, the front of a glTF is on -Y |
| `triangles` | How many it keeps, 10000 when left out. 8,000 to 12,000 for a centrepiece, 2,000 to 4,000 for the rest |
| `bake` | Paints the material on the model's own places on the texture, with the relief of the full model: `size` in pixels, and `inlay`, another `skin` where the hollows are deeper than `below` (0 to 1) or `under` a height, `soft` wide. `hollows` names the picture of the hollows, in red, when the model does not (the `_arm` file of Poly Haven). Without it, the material repeats along the three axes |

`tools/containers.ps1 -List "<source>/<file>"` shows the nodes, materials and size of a model.

| Turned field | Meaning |
|---|---|
| `profile` | Distance to the axis and height of each point, from the bottom to the top of the outside |
| `skin` | Material |
| `sides`, `flat` | 32 when left out; `"flat": true` for facets with sharp edges, like an octagonal foot |
| `at`, `turn` | Where the point at height 0 of its axis goes, and degrees around x, then y, then z |
| `solid` | It stops the player as one solid without hollows. `false` when nothing collides with it |

| Hanging field | Meaning |
|---|---|
| `hangings` | Cloths in folds before a wall, each showing the picture of its `skin` once: a tapestry. Nothing collides with them |
| `size`, `at` | Width and height; where the middle of the top goes. The folds come forward from there, towards -Y |
| `folds`, `depth` | How many there are, 5 when left out, and how far they come forward at the foot, 4 when left out |

| Dome field | Meaning |
|---|---|
| `domes` | Skies seen from inside, their middle at the origin, that give their own light. The `skin` is a material with a `sky` |
| `radius`, `reach` | Its size, and how far down it goes in degrees from the zenith: the `reach` of the material, 104 when left out |
| `brightness` | 1 shows the picture as it is |

| Other field | Meaning |
|---|---|
| `hulls` | Solids without hollows, at most, that stop the player around the imports: 0 when left out, up to 64. 1 for a bust, 6 to 12 for an arch |
| `material` | `Metal` too, besides `Wood` and `Stone` |
| `skins` of a part | Our materials on a piece of the base game, by its colour texture: `{ "seruinsmarble01": "MarbleBlack" }`. The result is a copy of the model: prefer a texture set of the plugin where its shader is enough |
| `skin` of a flat | A material instead of `texture`. `"fit": true` stretches it once over the whole face: a painting, a tapestry, a window |
| `skin` of a glow | A material instead of `texture`: its colour picture is shown |

Refused, with the reason: compressed glTF, textures moved by an extension, glass (see-through materials, to leave out with `without` or to dress with `skins`), a `bake` on a
model that uses its texture twice, two recipes that write the same file, a file that the manifest does not list. Skeletons, animations and levels of detail are not handled.

## Works of other authors

They are never in git. `assets/sources.json` lists them:

```json
"Marble012": {
  "title": "Marble 012",
  "author": "ambientCG",
  "licence": "CC0-1.0",
  "page": "https://ambientcg.com/a/Marble012",
  "credit": "Created using Marble 012 from ambientCG.com, licensed under the Creative Commons CC0 1.0 Universal License.",
  "archive": "https://ambientcg.com/get?file=Marble012_2K-JPG.zip",
  "files": [{ "path": "Marble012_2K-JPG_Color.jpg", "sha256": "1e1ef2d5..." }]
}
```

| Field | Meaning |
|---|---|
| `licence` | `CC0-1.0`, `CC-PDM-1.0` (public domain) or `CC-BY-4.0`. Nothing else is accepted: the mod changes the works and ships the result |
| `page` | Where a person reads the licence and downloads the work. Read it before adding a source |
| `files` | Each file used, where it goes in the folder of the source, and its SHA-256 once out of the archive |
| `archive`, or `url` of each file | Direct https links |
| `manual` | Why no program may fetch it. Someone downloads it from its page |
| `note` | What to keep in mind: a part to leave out, a credit that has to be shown |

`tools/assets.ps1`, called by `tools/containers.ps1`, gathers the sources that the recipes use into `work/sources`: from `local/assets-online` wherever they lie there, also in a zip (in a worktree, from the main
checkout too), then from their links, under a client name that says nothing of who asks. A file whose hash is wrong is never used. A source that is still
missing is reported on a `MISSING` line with its page, and the build goes on with the `fallback`, on a `FALLBACK` line. **Do not publish a build with a `FALLBACK` line**: it holds copies of files of the base game.
`BSC-DO-NOT-PUBLISH.txt`, in the folder of the build, lists them; the next build that has every source takes it away. `tools/containers.ps1 -WithoutSources` tries all the stand-ins at once.

Every entry of the manifest is in use: take it out with its last recipe, a test compares them.

After a change in what the recipes use, run `tools/containers.ps1 -Credits`: it writes [`docs/CREDITS.md`](../../docs/CREDITS.md) again, and a test compares them.

Built materials are kept in `work/materials` and made again only when their recipe, a picture or the tool changes.

## The models of the rooms

`HubFloor` is not a container. The base game has a floor and ceiling for the middle of a large room, `DIntRCenter01`, but its collision fills the whole
room: nobody can walk there, and no room of the game uses it. The recipe keeps its looks and gives it a floor and a ceiling to collide with.

`EndcapSeal` closes the back of the plinth of `SERuinsRmPartition01Endcap01`: the end of a column of the Collection Hall is made for the plinth of
`SERuinsRmPartition01/02`, and the walls it ends there have none, which left a hole on each side of each column foot. It is placed at the exact place
of each end: a face a tenth of a unit inside the plinth, and a return along the end of each wall, hidden in it, that closes the gap between the two.
`MapPlane` is the map of `CivilWarMap02` on a flat glowing plane, in the same frame, for the sky room. `Clear` is
see-through everywhere. `GlassTemplate` is never looked at: `BSC_Glass` copies its material onto other models (see
[Papyrus Extender](../../docs/mods/papyrus-extender.md#the-glass-template)).

The folders `Imperial`, `Dwemer` and `Hunters` hold the signature pieces of the decoration themes, `Observatory` the charts of the sky, to lay on a floor, and the Milky Way. All are statics: the doors do not open, nobody sits on the chairs.
A standing piece has the middle of its foot at the origin, its front to -Y. A wall piece has its back on y = 0. A hanging one has its top on z = 0.
Their materials without `colour` are `Own` (a little shine) and `OwnMetal`: the pictures of the model itself, with the reflection of the material.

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

- Copies of the same model become one shape: a shelf of forty books costs the game about as much as one book. So do the faces, and the turned pieces, of one
  material. Models that show the pictures of the same source share one set of textures, under the name of the first of them.
- Bows and books, that bend in the hands of the player, are taken at rest.
- Blood on weapons is left out.

A recipe that cannot be built is reported with the others, and the command fails: also when it names a texture the base game does not have.
A `HEAVY` line names an import that keeps more than 1.25 times the triangles its recipe asks for: many small parts, or many seams of the texture, that cannot be simplified further.

The build never removes what earlier recipes made, and makes what no plugin uses yet. `tools/package.ps1` copies only what the mod ships, and refuses a build with stand-ins.

After a change, look at the result: `tools/scenery.ps1 -Sheet` draws a model from its six sides. A new model also needs its line in
`tools/scenery/models.json`, or in one of the files of `tools/scenery/models/`.
