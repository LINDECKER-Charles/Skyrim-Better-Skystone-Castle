# Dracula's Castle

| Field | Value |
|---|---|
| Author | ayrasci - thedarkone1047 (as the page names them, read through the Nexus search on 2026-12-27) |
| Nexus | SSE 53976 - https://www.nexusmods.com/skyrimspecialedition/mods/53976 |
| Version | v2b |
| Permissions | ? Not verified, the permissions table was not read; [ledger](../nexus/permissions.md) |
| Role | Optional runtime dependency: nothing changes for a player who does not have it |
| What we use | Its quest `118555`, whose first alias makes Leo Belmont follow, and its global `122853`, that says whether he is recruited. Nothing of its files is shipped |
| Patch strategy | None: no patch plugin. `BSC_VipQuarters` looks both up by FormID when the plugin is installed, and does nothing unless Leo is the one in the alias |
| Compatibility | If either changes in some version, Leo is [held in the VIP Quarters](../HOUSEHOLD.md#how-it-works) like any follower whose mod is not known |
| Credit text | ayrasci - thedarkone1047: Dracula's Castle |
| Status | integrated, not tested in game yet |

## Notes

- Why it matters: Leo is in no slot of the base game nor of Nether's Follower Framework. Dismissed their way, he kept following the player.
- Sent to the VIP Quarters, he is left as his own farewell leaves him: out of the alias, no longer a teammate, and he can be asked along again.
- His quest also brings him back when he is out of sight during a part of its story, unless he waits for the player: the look at him five seconds after the sending covers that.
- Read in the records and scripts of the installed version: check it again after an update of the mod.
