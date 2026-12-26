# Nether's Follower Framework

| Field | Value |
|---|---|
| Author | netherworks (account seen on the posts tab of the page through a search on 2026-12-21, page not opened) |
| Nexus | SSE 55653 - https://www.nexusmods.com/skyrimspecialedition/mods/55653 |
| Version | 2.8.6b |
| Permissions | Upload and conversion not allowed; modification, asset use, forks and AI use require permission. Add-ons that require the main mod are allowed (checked 2026-12-24); [ledger](../nexus/permissions.md) |
| Role | Optional runtime dependency: nothing changes for a player who does not have it |
| What we use | Its quest `nwsFollowerController` (`00434F`): the VIP Quarters put a follower into its alias `followerSpeaker` before they ask the game to dismiss them. Its faction `nwsFF_ImportFac` (`016EB1`) tells which followers it only borrowed from another mod: these are never dismissed. Nothing of its files is shipped |
| Patch strategy | None: no patch plugin. `BSC_VipQuarters` looks the quest up by FormID when the plugin is installed, and checks the name of the alias before it is used |
| Compatibility | Without it, or if the alias has another name in some version, the player dismisses the follower and they go to their bed by themselves |
| Credit text | netherworks: Nether's Follower Framework |
| Status | integrated, not tested in game yet |

## Notes

- Why it matters: the framework replaces `DialogueFollowerScript`. Its `DismissFollower` lets go of whoever is in `followerSpeaker`, not of the follower that the
  base game knows. Asked the usual way, it would dismiss the last follower the player talked to, or nobody.
- **Who leaves** (checked again on 2026-12-24, version 2.8.6b): the one put in `followerSpeaker`, whichever slot they are in, and at once, since the VIP Quarters ask for no spoken line.
  The framework looks for that person among its slots; it never takes the first one instead. Someone who is in none of them, such as Serana when she was not imported, stays with the
  player, and so does everyone else.
- Without the framework, the VIP Quarters only ask the game to dismiss its follower, or its animal, when that is the one they were asked to send.
- Read in the scripts of the installed version, not in its documentation: check it again after an update of the framework.
- A home given to a follower by the framework itself runs on a quest of a higher priority (98) than the VIP Quarters (55): that home wins.
