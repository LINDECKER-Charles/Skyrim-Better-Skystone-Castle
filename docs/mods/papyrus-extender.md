# powerofthree's Papyrus Extender

| Field | Value |
|---|---|
| Author | powerofthree (powerof3) |
| Nexus | SSE 22854 - https://www.nexusmods.com/skyrimspecialedition/mods/22854 |
| Version | 6.5.2 (checked 2026-12-21); `SetShaderType` read in its source at tags 6.5.2 (`81e4c6b`) and 6.5.3 (`14b76e1`), the same code (2026-12-22) |
| Permissions | ? : the README of the [source repository](https://github.com/powerof3/PapyrusExtenderSSE) says MIT, its LICENSE file is the GPL 3.0 (read on 2026-12-21); Nexus page: ?; [ledger](../nexus/permissions.md) |
| Role | Optional runtime dependency (with SKSE64 and Address Library): only the glass of the empty places needs it |
| What we use | One function, `PO3_SKSEFunctions.SetShaderType`, called by [`BSC_Glass`](../../scripts/Source/BSC_Glass.psc). Nothing of its files is shipped |
| Patch strategy | Require only. `scripts/Stubs/PO3_SKSEFunctions.psc` declares that function; it is written for this repository, imported by the compiler and never compiled itself |
| Compatibility | Without it, the empty places of the [Collection Hall](collections.md) wear the texture of `BSC_CastStone`, `clutter\soulgem\soulgemcommon.dds`: opaque blue-grey in the base game, but a soul gem retexture changes it (see the notes); everything else works the same |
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
- **It never copies the alpha property** (`NiAlphaProperty`): each shape keeps its own blending and alpha test. The blending of the
  template (additive, for the wayshrine water) never reaches a cast. How see-through a cast looks therefore depends on each shape: most
  have no alpha property at all, some are alpha-tested with a threshold above 42 % (every golden egg), a few are blended. Whether material
  alpha alone makes a shape without alpha property see-through is not known: to check in game.
- The shader flags of the template replace those of the shape: a double-sided shape becomes single-sided, depth writing is turned on,
  model-space normals are dropped. Among the shapes that the former stone filter turned to glass, a diagnosis counted 370 double-sided in
  222 casts and 29 with model-space normals (2026-12-22, not recounted); the empty filter adds more.
  A template of our own (double-sided, no depth writing) would fix it; it waits for an in-game look.
- `Clutter\Ingredients\IceWraithTeeth.nif` (one shape, no animation, 60 %), the replacement template if the wayshrine water does not
  work, would only change the material alpha, not the blending.

### How `BSC_Glass` uses it

Four calls, in this order, because a shape that already has the shader type of the template is skipped:

1. plain template, filter `BSC_CastClear`'s diffuse, keep the diffuse: the cleared shapes (leaves, symbols) become plain;
2. plain template, empty filter: every other shape becomes plain;
3. glass template, filter `BSC_CastClear`'s diffuse, keep the diffuse: the cleared shapes become glass and stay see-through;
4. glass template, empty filter: everything else becomes glass, whatever it wears.

The order holds only if two glazings never overlap on one place: `SetShaderType` waits for the next frame, and a second run whose step 2
comes after the first run's step 3 turns a cleared shape back to plain, which then ends as visible glass. `OnLoad` and `OnCellAttach` both
ask for it, so `BSC_CollectionSpot` runs one pass at a time: a request during a pass is taken by that pass, which glazes again only for a 3D
it has not glazed yet.

The empty filter makes the glass independent of the alternate textures: neither a mesh replacer, nor another order of the shapes, nor a
retexture of the soul gem can leave an original texture showing. Trade-offs:

- shapes that the casts meant to keep as they were (glass globes, beards, blended gem tops) turn to glass as well. The additive glows
  wear `BSC_CastClear` (17 entries in 7 casts of More Colorful Collectibles, each a lit shape blended source alpha / one, read from the
  mod's archive on 2026-12-22): steps 1 and 3 keep that diffuse, which adds nothing, so they stay hidden;
- shapes with an effect shader (embers, glows of some daggers and pipes) stay as they are;
- 28 shapes without vertex normals (count of the same diagnosis), all in More Colorful Collectibles (soil of the jars, fish of the carousels), keep the texture of
  `BSC_CastStone`.

### Texture replacers and mesh replacers

- `BSC_CastStone` wears a base game texture, `clutter\soulgem\soulgemcommon.dds`. A soul gem retexture replaces it: with
  MultiLayer Parallax Soul Gems SSE it is brown with see-through patches (its file read by a diagnosis on 2026-12-22: DXT5 with an
  alpha channel; ?: not rechecked).
  This is what shows without the extender, and on the shapes without normals.
- The alternate textures of a cast name the shapes of the model that the collection mod ships, numbered as the Creation Kit numbers them
  (`tools/scenery.ps1 -Textures` checks it, see [scenery](../../tools/scenery/README.md#alternate-textures)). A mesh replacer in the
  load order has other shapes, or the same ones in another order: the entries then miss their shape, and a `BSC_CastClear` entry can hide
  the wrong one. Found in the files of these mods by a diagnosis on 2026-12-22 (?: not rechecked): Immersive Jewelry SSE (loose gems), TMD Jars of Skyrim (five jars of
  Skyrim's Unique Treasures), Legacy of the Dragonborn (gem meshes in its archive). With the extender only the cleared shapes are
  concerned; without it, the original textures of the replaced meshes show.

### To check in game

The look of the glass and the time it takes to appear on entering; a cast whose shapes have no alpha property (a Lovecraft book), an
alpha-tested one (a golden egg), a blended one (a gem); leaves and symbols (a guard doll, a snow globe) must be invisible. Black glass:
the texture of the glass template is not applied. Opaque pale blue: the wrong shape of its mesh is copied.
