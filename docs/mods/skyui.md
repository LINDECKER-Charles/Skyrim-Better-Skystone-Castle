# SkyUI

| Field | Value |
|---|---|
| Author | SkyUI team (schlangster and others) |
| Nexus | SSE 12604 - https://www.nexusmods.com/skyrimspecialedition/mods/12604 |
| Version | 6.11.0 |
| Permissions | "You may not use non-trivial parts of SkyUI in your mod unless given explicit permission" ([source repository](https://github.com/schlangster/skyui), found through a search on 2026-12-21, page not opened); Nexus page: ?; [ledger](../nexus/permissions.md) |
| Role | Optional runtime dependency (with SKSE64): only the mod configuration menu needs it |
| What we use | Our menu script extends `SKI_ConfigBase`, and its quest alias runs `SKI_PlayerLoadGameAlias`. Nothing of its files is shipped. The [menu](../CASTLE-WORKS.md#configuration-menu) follows the progress of the player; its list of pages is written again in `OnConfigOpen`, which SkyUI calls before it reads the list |
| Patch strategy | Require only. `scripts/Stubs/SKI_ConfigBase.psc` declares the few members we call; it is written for this repository, imported by the compiler and never compiled itself |
| Compatibility | Without SkyUI the menu script does not load; the hall, its patches and the [castle works](../CASTLE-WORKS.md) work the same |
| Credit text | SkyUI team: SkyUI |
| Status | integrated, not tested in game yet |
