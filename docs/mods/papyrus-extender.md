# powerofthree's Papyrus Extender

| Field | Value |
|---|---|
| Author | powerofthree (powerof3) |
| Nexus | SSE 22854 - https://www.nexusmods.com/skyrimspecialedition/mods/22854 |
| Version | 6.5.2 (checked 2026-12-21); its source code read at 6.5.3 (commit `14b76e1`) |
| Permissions | ? : the README of the [source repository](https://github.com/powerof3/PapyrusExtenderSSE) says MIT, its LICENSE file is the GPL 3.0 (read on 2026-12-21); Nexus page: ?; [ledger](../nexus/permissions.md) |
| Role | Optional runtime dependency (with SKSE64 and Address Library): only the glass of the empty places needs it |
| What we use | One function, `PO3_SKSEFunctions.SetShaderType`, called by [`BSC_Glass`](../../scripts/Source/BSC_Glass.psc). Nothing of its files is shipped |
| Patch strategy | Require only. `scripts/Stubs/PO3_SKSEFunctions.psc` declares that function; it is written for this repository, imported by the compiler and never compiled itself |
| Compatibility | Without it, the empty places of the [Collection Hall](collections.md) wear an opaque blue-grey gem texture; everything else works the same |
| Credit text | powerofthree: powerofthree's Papyrus Extender |
| Status | integrated, not tested in game yet |

## Notes

- Why a script: a texture set changes the pictures of a mesh, never its opacity, and the meshes of the collectibles are not ours to edit.
- `SetShaderType` copies the whole material of a template reference, opacity included, onto the shapes whose diffuse texture matches
  a path. It skips a shape that already has the shader type of the template, hence two calls: every shape is made plain, then glass.
- It copies from a reference that is loaded. The two templates stand behind the walls of the hall: `BSC_PlainTemplateRef` and `BSC_GlassTemplateRef`.
- The change is not saved: the places ask for it again each time the hall loads.
- The opacity (42 %) is the one of the base game mesh of `BSC_GlassTemplate`, a water surface of the Dawnguard wayshrines; the tint
  is the diffuse texture of `BSC_Glass`. The mesh is animated, but only the scale of its texture, which has a single colour.
  `Clutter\Ingredients\IceWraithTeeth.nif` (one shape, no animation, 60 %) is the replacement if it does not work.
- It skips shapes without vertex normals: 29 of the 1,462 shapes to change, all in More Colorful Collectibles (mostly soil of the jars, fish of the
  carousels), keep the opaque texture.
- To check in game: the look of the glass, the time it takes to appear on entering, meshes with cut-out textures. Black glass: the
  texture of the glass template is not applied. Opaque pale blue: the wrong shape of its mesh is copied.
