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

- A wall map of Skyrim with 108 crystals: each one lights up once its Skyshard is absorbed.
- Place in the hall: north wall, facing the entrance.

## Notes

- **Built against the ESL version of the plugin** from [Skyshards - Tweaks and ESLed](https://www.nexusmods.com/skyrimspecialedition/mods/115820) (WhereDeadAngelsLie). Its FormIDs differ from the original plugin: with the original one, this patch points to the wrong records. A second build is needed to support it.
- The map only reads the list in which Skyshards records the absorbed ones. It uses vanilla crystals and the vanilla Civil War map, none of the meshes of Skyshards.
- The author asks not to extract the BSA of the mod: this patch does not need it.
