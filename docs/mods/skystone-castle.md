# Skystone Castle SE

| Field | Value |
|---|---|
| Author | Lazz (uploader account skyrimlazz) |
| Nexus | SSE 2323 - https://www.nexusmods.com/skyrimspecialedition/mods/2323 (LE original: 54703) |
| Version | 1.6 (BSA and ESP: `SkystoneCastle.esp`, `SkystoneCastle.bsa`), last updated 2018-06-13 |
| Permissions | Upload forbidden; modification, asset use and forks require the author's permission (full quotes in [`../nexus/permissions.md`](../nexus/permissions.md), checked 2026-12-20) |
| Role | Required master of `BetterSkystoneCastle.esp` |
| What we use | Its cells, objects and NPCs as the base we override. Nothing of its files is shipped |
| Patch strategy | Our plugin overrides selected records (moves, additions, replacements); never edit or save into `SkystoneCastle.esp`. Rooms to be built are closed by boards of ours, its doors are not edited ([castle works](../CASTLE-WORKS.md)). Its people are shown or hidden, and get their day from our quest; their NPC records are not edited ([household](../HOUSEHOLD.md)) |
| Compatibility | Located outside Whiterun near Secunda's Kiss; other Whiterun-area castles list it as incompatible. Needs Hearthfire multiple adoptions and the Bless Home spell to move children in. Known issues: dark interiors, no Lux patch, flickering garden-room stairs, SexLab beds ([research](../research/skystone-castle.md)) |
| Credit text | Lazz: Skystone Castle SE (nexusmods.com/skyrimspecialedition/mods/2323), the home this mod builds on |
| Status | Required master (patch model) |

## Notes

- Embedded third-party assets (Zairaam, Natterforme, Artisanix, Blary, stoverjm, Oaristys, Tony67, Eldiabs, berticus0001,
  gutmaw, Tamira, Jokerine, Kalilies, jpitner, icecreamassassin) are reachable only through the master and must be credited
  in the README.
- Skystone-specific plugins from other mods, integration candidates (neither changes the Display Hall, checked 2026-12-21): `GSSkystoneCastlePatch.esp`
  (General Stores Collection of Home Addons, Draco1122, SSE 95585) and `dz_skystone.esp` (author and id unverified).
