# Skyshards

| Field | Value |
|---|---|
| Author | Deadmano |
| Nexus | SSE 60748 - https://www.nexusmods.com/skyrimspecialedition/mods/60748 |
| Version | 1.6.0 (2021-12-25) |
| Permissions | Some assets belong to other authors. Upload and conversion not allowed; modification, asset use, forks and AI use require permission; Donation Points require permission; no use in sold mods (checked 2026-12-21); [ledger](../nexus/permissions.md) |
| Role | Required master of `BetterSkystoneCastle-Skyshards.esp` only |
| What we use | The FormKeys of the 108 placed Skyshards and of the list of absorbed ones. Nothing of its files is shipped |
| Patch strategy | [Collection patch](collections.md), prefix `BSC_SKY_` |
| Compatibility | Needs `Skyshards.esp` |
| Credit text | Deadmano: Skyshards |
| Status | integrated, not tested in game yet |

## On display

- The **Skyshard Observatory**, behind the door at the end of the treasury of the Collection Hall: a map of Skyrim 1600 units wide on the
  floor, the same map mirrored on the ceiling, under a starry sky. The room is dark until the player walks in.
- 108 Skyshards, each with a crystal on both maps. A found Skyshard shows a bright crystal; a missing one a dim gem, only once the sky is lit.
- A Dwemer stand at the entrance of the room: *Consult* gives the count of Skyshards found and checks them all again. Its cyan lights are the
  only thing that shows before the room lights up.

## Notes

- **Built against the ESL version of the plugin** from [Skyshards - Tweaks and ESLed](https://www.nexusmods.com/skyrimspecialedition/mods/115820) (WhereDeadAngelsLie). Its FormIDs differ from the original plugin: with the original one, this patch points to the wrong records. A second build is needed to support it.
- The map only reads the list in which Skyshards records the absorbed ones. It uses vanilla crystals and the picture of the vanilla Civil War map, none of the meshes of Skyshards.
- The observatory itself is in `BetterSkystoneCastle.esp`: without this patch it lights up with its maps and sky, and no crystal.
- Each crystal was placed by fitting the world position of its Skyshard on the towns printed on the map (thin-plate spline, leave-one-out error of
  3.1 units on average and 8 at most on the vanilla map, 36 and 94 on the observatory one). One crystal of Haafingar was moved 25 units inward to stay on the picture.
- Not seen in game yet: the glow of the crystals and the timing of the lighting are unchecked.
- The author asks not to extract the BSA of the mod: this patch does not need it.
