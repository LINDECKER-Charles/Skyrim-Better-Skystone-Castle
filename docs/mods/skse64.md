# SKSE64

| Field | Value |
|---|---|
| Author | SKSE team (Ian Patterson, Stephen Abel and others) |
| Nexus | SSE 30379 - https://www.nexusmods.com/skyrimspecialedition/mods/30379 |
| Version | 2.3.1 |
| Permissions | Upload, modification, conversion, asset use, forks and AI use not allowed (checked 2026-12-24); [ledger](../nexus/permissions.md) |
| Role | Required runtime dependency of the [crafting wing](../CRAFTING-WING.md), of the [VIP Quarters](../HOUSEHOLD.md#vip-quarters) and of the registers of the [collections](collections.md), of the [Deep Armory](../DEEP-ARMORY.md) and of the [Great Library](../BOOKS.md); also needed by [SkyUI](skyui.md) |
| What we use | Papyrus functions that read the content of a container and the type, enchantment, school or effects of an item (`BSC_SortChest`, `BSC_StewardRegister`); the ones that find the followers around the player and in the crosshair, and that read and write the name on a plate (`BSC_VipQuarters`, `BSC_VipSending`, `BSC_VipPlaque`). Its script sources are imported from the game folder at build time. Nothing of its files is shipped |
| Patch strategy | Require only |
| Compatibility | Its version must match the game version |
| Credit text | SKSE team: SKSE64 |
| Status | integrated, not tested in game yet |
