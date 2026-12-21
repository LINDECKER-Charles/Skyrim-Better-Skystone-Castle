# General Stores (auto-sorting storage)

| Field | Value |
|---|---|
| Author | Harvey2112 (original), Draco1122 (SE convert) |
| Nexus | SSE 4322 (SE convert) - https://www.nexusmods.com/skyrimspecialedition/mods/4322; original LE 18340; home patches: General Stores Collection of Home Addons, SSE 95585 |
| Version | SE convert last updated 2023-07-15; home addons 2023-07-25 |
| Permissions | SE convert: "Permission are the same as they are on original mod". Original: upload no, modification allowed with credit (bug fixes and improvements OK), conversion no, asset use ask, forks ask. Home addons (95585): modify ask, asset use ask, no upload, no conversion. Checked 2026-12-20; ledger rows in [`../nexus/permissions.md`](../nexus/permissions.md) |
| Role | Candidate runtime dependency for storage sorting. Commonly installed alongside player homes |
| What we use | The auto-sort container system. The Skystone Castle patch is `GSSkystoneCastlePatch.esp` (from 95585); its master-chest placement is unknown (file not inspected) |
| Patch strategy | Open question. Options: (a) require General Stores and the 95585 patch, no change; (b) a master-dependent patch plugin of our own placing General Stores containers in our new rooms (needs the author's permission for asset use); (c) replace with SLID (MIT) and an INI preset, see [research](../research/features.md#3-storage-and-sorting) |
| Compatibility | Recommendation from the research: choose **one** storage network (SLID + SCIE is the best documented). Alternatives seen: Quartermaster 180327, Aetherial Link 180174, Arcane Vaults 187254 |
| Credit text | Harvey2112: General Stores (nexusmods.com/skyrim/mods/18340). Draco1122: SE convert (4322) and Home Addons (95585) |
| Status | Candidate. Credits of the SE convert (Harvey2112, JustinOther, Sollar, Blary, Oaristys, tyco1709, sexray catt, Brumbek, Ethatron, Kevkas) apply if used |

## Notes

- The [crafting wing](../CRAFTING-WING.md) sorts with its own rules into containers of its own: it neither uses nor changes the
  General Stores chest that a patch may add to the armory.
- Inspect `GSSkystoneCastlePatch.esp` in xEdit (read-only) to learn which containers it adds before deciding.
- Hearthfire Automated Storage (LE 25154) requires General Stores v2.3: not relevant unless we port Hearthfire logic.
