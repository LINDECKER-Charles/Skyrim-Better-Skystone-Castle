# Additional Cheese

| Field | Value |
|---|---|
| Author | LINDECKER Charles, the author of Better Skystone Castle |
| Source | GitHub - https://github.com/LINDECKER-Charles/skryim-additionnal-cheese-extension (not on Nexus) |
| Version | 1.0.1 (2026-12-27), GitHub release `v1.0.1` |
| Permissions | Same author: its use here needs no other permission |
| Role | Required master of `BetterSkystoneCastle-AdditionalCheese.esp` only |
| What we use | The FormKeys, names and mesh paths of its 100 whole cheeses, in display records of our own. Nothing of its files is shipped: the meshes are read from the installed mod |
| Patch strategy | [Collection patch](collections.md), prefix `BSC_CHE_`, in the cheese cellar of the crafting wing instead of the Collection Hall |
| Compatibility | Needs `AdditionalCheese.esp` (light). Its USSEP and JK's Skyrim patches change nothing that ours reads |
| Credit text | Additional Cheese, by the same author |
| Status | integrated; the cellar was seen in game on 2027-01-01 |

## On display

- The 100 whole cheeses (`ACE_Cheese_<id>`), each on its own spot of the racks of the cheese cellar, through the kitchen of the
  [crafting wing](../CRAFTING-WING.md). The cut cheeses and the wedges (`_cut`, `_piece`) are food, not collectibles: they have no spot.
- The cheeses are food: one placed on its spot is no longer eaten nor sold, like any collectible. *Take everything back* in the register of the cellar gives them back.
- Measured with `tools/works collectibles ... --only 'ACE_Cheese_[a-z_]+?(?<!_cut)(?<!_piece)'`: the measuring step reads misc items, and food only when
  `--only` names it.

## Notes

- The installer checks the option by itself when `AdditionalCheese.esp` is active, and greys it out without it, as for the other collection patches.
- Without the patch, the cellar keeps its racks and its vanilla cheese wheels: the main plugin does not depend on the mod.
