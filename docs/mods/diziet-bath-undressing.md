# Diziet's Player Home Bath Undressing for SkyrimSE

| Field | Value |
|---|---|
| Author | diziet (uploaded by dizietemblesssma), after the scripts of psychoslaphead |
| Nexus | SSE 30265 - https://www.nexusmods.com/skyrimspecialedition/mods/30265 |
| Version | 7.1.2.7, the installed files (read 2026-12-22) |
| Permissions | No table on the page. May be reused with credit to psychoslaphead (checked 2026-12-24); [ledger](../nexus/permissions.md) |
| Role | Required master of `BetterSkystoneCastle-BathUndressing.esp` only |
| What we use | The FormKeys of four of its triggers. Nothing of its files is shipped |
| Patch strategy | Overrides of `000C02`, `000C03`, `000C05` and `000C06` of `dz_skystone.esp`: each one now follows `BSC_GoneMarker` (`020C32`), which nothing shows |
| Compatibility | Needs `dz_undress_common.esp` and `dz_skystone.esp`; the patch loads after them and after `BetterSkystoneCastle.esp` |
| Credit text | Diziet: Diziet's Player Home Bath Undressing for SkyrimSE |
| Status | integrated, not tested in game yet |

## Why a patch

`dz_skystone.esp` lays a trigger of its own over each bath of the castle, and takes the script out of the ones of Lazz. Better Skystone Castle
drained two of these baths, and took the triggers of Lazz away with the water. It cannot reach the ones of a mod it does not require:
people undressed in the Company Hall and in the training yard, on dry stone.

| Trigger | Where | Water | With the patch |
|---|---|---|---|
| `000C06` | Company Hall | drained | off |
| `000C05` | Training yard of the Guard House | drained | off |
| `000C02`, `000C03` | Pool and shower of the closed end of the armory | there, but nobody can go | off |
| `000C04` | Bath of the Dining Hall | yes | as its author made it |
| `000C00`, `000C01`, `000C07` | Garden, blood bath of the Underkeep, outside | yes | as its author made them |

`tools/audit` (`BathChecks`) refuses a trigger that undresses people where there is no water, whoever placed it.

## Notes

- **The player** is undressed in the bath of the Dining Hall by [`BSC_Bather`](../../scripts/Source/BSC_Bather.psc), with or without this
  mod. When its own option for the player is on, it comes first and ours stays out of it; we only dispel its spell when a door takes the
  player away, which its trigger does not see. To have ours instead, turn that option off in its menu.
- **Its base `000D69`, for everyone but the player, is no way to keep it off the player**: its script (`dz_undress_NPC_only_script`) undresses
  them too when they walk in, and never dresses them again. Read in its source on 2026-12-22, not seen in game.
- **People who stay undressed**: its spell lasts 100,000 seconds and is only taken back when the trigger sees them leave. A follower who goes
  through a door with the player is not seen (found on a guard, in saves of 2026-12-22). [`BSC_BathPeople`](../../scripts/Source/BSC_BathPeople.psc) looks for
  them when a game is loaded, when the player goes in or out of the castle, when someone steps into one of its baths, and as long as someone it
  sees bathes, then for about half a minute more, every five seconds: a follower comes through a door after the player. It reads its list of undressed people
  (`000821`) and dispels its spell (`000801`), which dresses them.
- **Baths that are watched**: the Dining Hall, the garden and the blood bath, by a box of ours over each. From room to room the location stays the
  same, and nothing else would tell. The one outside has no box: every door around it leads to another location, which the script is told.
- **Only in the castle and on its grounds** (`00SkystoneExtLocation`, which holds the location of the rooms), and only on people the game has
  loaded: the other homes have triggers and furniture of the mod that only it knows, so its spell is left alone there. Someone who followed the
  player further out undressed waits for the next visit. The doors of the gatehouse and of its jail open on ground that has no location at all: they count as further out.
- **On the edge of the bath of the Dining Hall, people still undress**: the triggers of the castle and of this mod go up to -242, over the water (-260)
  and a strip of the floor beside it (-256). We leave them so. Four seats stand on the edge (`SitLedgeMarker`, at -245), which a lower trigger would no longer reach (computed from their places, not seen in game), and a
  change to the one of the castle (`6EC954`) in our main plugin, which loads later, would undo what this mod does to it: people would be undressed twice.
- The mod is optional for the main plugin: `BSC_Bather` and `BSC_BathPeople` look its records up by FormID and do without them.
- Its FormIDs are the ones of the ESL version installed on 2026-12-22. Another version may have others: `tools/audit` looks up the ones our scripts use, with their type, in the installed version.
- Masters of the patch: `Skyrim.esm`, `SkystoneCastle.esp`, `dz_undress_common.esp`, `dz_skystone.esp`, `BetterSkystoneCastle.esp`.
- The patch carries the records of the three cells (`00Skystone`, `00SkystoneGuard`, `00SkystoneArmory`), as every override of a reference does. They
  are copies of the ones of `BetterSkystoneCastle.esp`: a change there must be made here too.

### To check in game

Nobody undresses in the Company Hall nor in the training yard, with a follower too. A follower still undresses in the bath of the Dining Hall, and
dresses again after leaving by the door with the player. The same from the garden, to a room and to the courtyard, and from the blood bath. Whoever was undressed in the save is dressed a few seconds after loading it in the castle, or after coming back there.
