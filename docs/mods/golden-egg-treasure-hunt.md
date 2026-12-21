# Golden Egg Treasure Hunt SSE

| Field | Value |
|---|---|
| Author | Kahjiit Raj (original), fiskin1 (SSE port) |
| Nexus | SSE 19437 - https://www.nexusmods.com/skyrimspecialedition/mods/19437 |
| Version | page 1.0 (2018-08-21), content 1.2.2 |
| Permissions | Some assets belong to other authors. Upload and conversion allowed with credit; modification, asset use, forks and AI use require permission; no use in sold mods or for Donation Points (checked 2026-12-21); [ledger](../nexus/permissions.md) |
| Role | Required master of `BetterSkystoneCastle-GoldenEggs.esp` only |
| What we use | The FormKeys, names and mesh paths of its collectibles, in display records of our own. Nothing of its files is shipped: the meshes are read from the installed mod |
| Patch strategy | [Collection patch](collections.md), prefix `BSC_EGG_` |
| Compatibility | Needs `Golden Egg Treasure Hunt.esp` |
| Credit text | Kahjiit Raj and fiskin1: Golden Egg Treasure Hunt SSE (textures: Wyeko, struckdumb, super_chicken, bigsteve7743, Enchantedgal, Wandering Soul, kuschelirmel, Wisdoms_Pe, ttainted_sharben, Elder Scrolls Wiki) |
| Status | integrated, not tested in game yet |

## On display

- 50 kinds of eggs (230 are hidden in the world).
- Place in the hall: east side, bay 5: tiered benches.

## Notes

- **Built against the ESL version of the plugin** ("Golden Egg Treasure Hunt SSE - ESL"). Its FormIDs differ from the original plugin: with the original one, this patch points to the wrong records. A second build is needed to support it.
- The eggs are food: eating one removes it.
