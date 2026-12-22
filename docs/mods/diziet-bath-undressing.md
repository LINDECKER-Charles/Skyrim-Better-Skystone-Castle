# Diziet's Player Home Bath Undressing for SkyrimSE

| Field | Value |
|---|---|
| Author | Diziet, from the name of the mod (?: the page could not be read) |
| Nexus | SSE 30265 - https://www.nexusmods.com/skyrimspecialedition/mods/30265 |
| Version | 7.1.2.7, the installed files (read 2026-12-22) |
| Permissions | ? : the page answers 403 without an account (tried 2026-12-22); [ledger](../nexus/permissions.md) |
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
  them when a game is loaded, when the player enters or leaves the castle, when they are dressed again after the bath of the Dining Hall, and as
  long as someone it sees bathes. It reads its list of undressed people (`000821`) and dispels its spell (`000801`), which dresses them.
- **Only in the castle**, and only on people the game has loaded: the other homes have triggers and furniture of the mod that only it knows, so its
  spell is left alone there. Someone who followed the player out undressed waits for the next visit. The rooms of the castle are one
  location: someone who leaves the garden or the blood bath by a door waits for the next load, bath or visit.
- The mod is optional for the main plugin: `BSC_Bather` and `BSC_BathPeople` look its records up by FormID and do without them.
- Its FormIDs are the ones of the ESL version installed on 2026-12-22. Another version may have others: check them before a release.
- Masters of the patch: `Skyrim.esm`, `SkystoneCastle.esp`, `dz_undress_common.esp`, `dz_skystone.esp`, `BetterSkystoneCastle.esp`.
- The patch carries the records of the three cells (`00Skystone`, `00SkystoneGuard`, `00SkystoneArmory`), as every override of a reference does. They
  are copies of the ones of `BetterSkystoneCastle.esp`: a change there must be made here too.

### To check in game

Nobody undresses in the Company Hall nor in the training yard, with a follower too. A follower still undresses in the bath of the Dining Hall, and
dresses again after leaving by the door with the player. Whoever was undressed in the save is dressed a few seconds after loading it in the castle, or after coming back there.
