# powerofthree's Papyrus Extender

| Field | Value |
|---|---|
| Author | powerofthree (powerof3) |
| Nexus | SSE 22854 - https://www.nexusmods.com/skyrimspecialedition/mods/22854 |
| Version | 6.5.2 (checked 2026-12-21); `SetShaderType` read in its source at tags 6.5.2 (`81e4c6b`) and 6.5.3 (`14b76e1`), the same code (2026-12-22) |
| Permissions | ? : the README of the [source repository](https://github.com/powerof3/PapyrusExtenderSSE) says MIT, its LICENSE file is the GPL 3.0 (read on 2026-12-21); Nexus page: ?; [ledger](../nexus/permissions.md) |
| Role | Optional runtime dependency (with SKSE64 and Address Library): only the glass of the empty places needs it |
| What we use | Two functions, `PO3_SKSEFunctions.SetShaderType` and `ToggleChildNode`, called by [`BSC_Glass`](../../scripts/Source/BSC_Glass.psc). Nothing of its files is shipped |
| Patch strategy | Require only. `scripts/Stubs/PO3_SKSEFunctions.psc` declares both; it is written for this repository, imported by the compiler and never compiled itself |
| Compatibility | Without it, the empty places of the [Collection Hall](collections.md) wear the texture of `BSC_CastStone`, `effects\icespellbacklight.dds`: opaque pale blue, and nothing is hidden; everything else works the same |
| Credit text | powerofthree: powerofthree's Papyrus Extender |
| Status | integrated, not tested in game yet |

## Notes

- Why a script: a texture set changes the pictures of a mesh, never its opacity, and the meshes of the collectibles are not ours to edit.
- It copies from a reference that is loaded. The two templates stand behind the walls of the hall: `BSC_PlainTemplateRef` and `BSC_GlassTemplateRef`.
- The change is not saved: the places ask for it again each time the hall loads.

### What `SetShaderType` does

Read in its source (`src/Papyrus/Util/Graphics/ActorGraphics.cpp`, `SetShaderTypeImpl`), not observed in game.

- It walks every shape of the reference and leaves alone: a shape without vertex normals, a shape with an effect shader (only
  `BSLightingShaderProperty` is changed), a shape whose diffuse does not contain the filter path, and a shape that already has the shader
  type of the template. **An empty filter matches every shape** (`!sourcePath.empty() && ...`).
- On the others it copies, from the first shape of the template that has the asked shader type: the material (its alpha, 42 % for
  `BSC_GlassTemplate`, included) and the shader flags. Of the textures, only the slot given by `aiTextureType` stays the shape's own; the
  others come from the template. The `Skinned` flag is set back from the shape itself.
- Its `CopyMembers` (CommonLibSSE of the same author, `dev` branch, read 2026-12-22) also copies the strength of the emissive light, and its colour
  when the template has the flag `Own_Emit`. It stops no animation: a controller of the shape goes on writing its own colour or strength.
- **It never copies the alpha property** (`NiAlphaProperty`): each shape keeps its own blending and alpha test. The blending of the
  template (additive, for the wayshrine water) never reaches a cast. How see-through a cast looks therefore depends on each shape: most
  have no alpha property at all, some are alpha-tested with a threshold above 42 % (every golden egg), a few are blended. Whether material
  alpha alone makes a shape without alpha property see-through is not known: to check in game.
- The shader flags of the template replace those of the shape: its two sides, its depth writing; model-space normals are dropped. A
  one-sided template would take the back from 695 double-sided shapes in 245 casts (counted 2026-12-22).

### The glass template

`BSC_GlassTemplate` (`000F02`) shows a triangle of our own, `BSC\Glass\GlassTemplate.nif`, built by
[tools/containers](../../tools/containers/README.md). It has the opacity (42 %) and the flags of the wayshrine water used before it, but:

- it is **double-sided**: a thin part keeps its back;
- its emissive light is **black and multiplied by zero**, with `Own_Emit` left on. A shape that animates only the colour of its light, or only its
  strength, gives none: that takes the coloured pulse from 7 of the 8 casts that had one. The eighth, the skull of
  `BSC_WOD_DAEDuckyBladesSpot`, animates both, and may keep a dark blue glow. `Own_Emit` is not removed: a shape would keep the colour it came with.

Both are read in the code, not seen in game. **To go back to the wayshrine water**, change that one record: model
`DLC01\Furniture\WayshrineWaterScoopMarker\WayshrineScoopMarker.nif`, alternate texture `WaterRipple:0`, index 1. If thin parts look wrong
one behind another, the next thing to try is a template that does not write depth.

### How `BSC_Glass` uses it

Four calls, in this order, because a shape that already has the shader type of the template is skipped:

1. plain template, filter `BSC_CastClear`'s diffuse, keep the diffuse: the cleared shapes (leaves, symbols) become plain;
2. plain template, empty filter: every other shape becomes plain;
3. glass template, filter `BSC_CastClear`'s diffuse, keep the diffuse: the cleared shapes become glass and stay see-through;
4. glass template, empty filter: everything else becomes glass, whatever it wears.

Then `ToggleChildNode` hides what cannot turn to glass (next section).

The order holds only if two glazings never overlap on one place: `SetShaderType` waits for the next frame, and a second run whose step 2
comes after the first run's step 3 turns a cleared shape back to plain, which then ends as visible glass. `OnLoad` and `OnCellAttach` both
ask for it, so `BSC_CollectionSpot` runs one pass at a time: a request during a pass is taken by that pass, which glazes again only for a 3D
it has not glazed yet.

The empty filter makes the glass independent of the alternate textures: neither a mesh replacer, nor another order of the shapes, nor a
retexture of the soul gem can leave an original texture showing. Trade-offs:

- shapes that the casts meant to keep as they were (glass globes, beards, blended gem tops) turn to glass as well. The additive glows
  wear `BSC_CastClear` (17 entries in 7 casts of More Colorful Collectibles, each a lit shape blended source alpha / one, read from the
  mod's archive on 2026-12-22): steps 1 and 3 keep that diffuse, which adds nothing, so they stay hidden;
- shapes with an effect shader and shapes without vertex normals are not changed: they are hidden, or their cast has another mesh.

### What cannot turn to glass

91 shapes in 42 casts: 62 with an effect shader (fireflies, glows, scratches of a jar) and 29 without vertex normals (soil of the jars, three
carousel fish, the body of the Argonian).

- **Hidden by name**, 80 shapes. `ToggleChildNode(ref, name, True)` hides the first object of that name, with all that it holds; nothing happens
  when there is none. It is lost with the 3D, as the glass is. The names are in one list per patch, `BSC_<tag>_HiddenShapes`
  ([`BSC_HiddenShapes`](../../scripts/Source/BSC_HiddenShapes.psc)): two arrays, entry N with entry N. A cast finds it from its chest: the
  marker linked to the chest is linked to the list. It is not a property of the cast, since a save made before it would not fill it. A save keeps the
  arrays it first met: **to change a list once released, place a new reference and link the marker to it**.
- **Mesh of a sibling**, 3 casts: Carousel Clown Fish 1, Fish 1 and Yellow Tang show the fish of another carousel of the same mod, whose mesh has
  normals. The audit accepts these three by name.
- **Left as they are**, 8 small lights that no name reaches: two glows of Bonsai 1, five fireflies of the Giant jar, the embers of the hookah.

Hidden with the rest: the hair and eyes of the Argonian, whose armour stands alone; the wings of the torchbug.

`tools/scenery.ps1 -Textures` reads the meshes and refuses a cast with a visible shape that cannot turn to glass, a name that the mesh does not
have, and another number of lights than the accepted one ([scenery](../../tools/scenery/README.md#glass)).

### Glass in another room

[`BSC_GlassPiece`](../../scripts/Source/BSC_GlassPiece.psc), on a reference, does the same with the two templates it is given. They must stand in
the same room, always shown.

### Texture replacers and mesh replacers

- `BSC_CastStone` wears the picture of the glass, `effects\icespellbacklight.dds`. It was `clutter\soulgem\soulgemcommon.dds`, that soul gem
  retextures replace: brown with MultiLayer Parallax Soul Gems SSE. This is what shows without the extender. A retexture of the new one would
  show as well; none was found in the load order it was checked with.
- The alternate textures of a cast name the shapes of the model that the collection mod ships, numbered as the Creation Kit numbers them
  (`tools/scenery.ps1 -Textures` checks it, see [scenery](../../tools/scenery/README.md#alternate-textures)). A mesh replacer in the
  load order has other shapes, or the same ones in another order: the entries then miss their shape, and a `BSC_CastClear` entry can hide
  the wrong one. Found in the files of these mods by a diagnosis on 2026-12-22 (?: not rechecked): Immersive Jewelry SSE (loose gems), TMD Jars of Skyrim (five jars of
  Skyrim's Unique Treasures), Legacy of the Dragonborn (gem meshes in its archive). With the extender only the cleared shapes are
  concerned; without it, the original textures of the replaced meshes show.

### To check in game

The look of the glass and the time it takes to appear on entering; a cast whose shapes have no alpha property (a Lovecraft book), an
alpha-tested one (a golden egg), a blended one (a gem); what is hidden (soil of a jar, a firefly) and what is left (Bonsai 1, the Giant jar); leaves and symbols (a guard doll, a snow globe) must be invisible. Black glass:
the texture of the glass template is not applied. Opaque pale blue: the wrong shape of its mesh is copied.
