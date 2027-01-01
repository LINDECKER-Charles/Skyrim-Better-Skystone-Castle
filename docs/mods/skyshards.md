# Skyshards

![The Skyshards on the map of the Great Library](../images/skyshards.jpg)

| Field | Value |
|---|---|
| Author | Deadmano |
| Nexus | SSE 60748 - https://www.nexusmods.com/skyrimspecialedition/mods/60748 |
| Version | 1.6.0 (2021-12-25) |
| Permissions | Some assets belong to other authors. Upload and conversion not allowed; modification, asset use, forks and AI use require permission; Donation Points require permission; no use in sold mods (checked 2026-12-21); [ledger](../nexus/permissions.md) |
| Role | Required master of `BetterSkystoneCastle-Skyshards.esp` only |
| What we use | The FormKeys of the 108 placed Skyshards and of the list of absorbed ones, their places, to set them on the map and to choose our own landings, and the model of its crystal, named by its path and read from the player's copy of the mod. Nothing of its files is shipped, no text of it is used |
| Patch strategy | [Collection patch](collections.md), prefix `BSC_SKY_` |
| Compatibility | Needs `Skyshards.esp` |
| Credit text | Deadmano: Skyshards |
| Status | integrated, not tested in game yet |

## On display

- The **Skyshard Arcanaeum**, the middle of the [Great Library](../GREAT-LIBRARY.md), at the bottom of its well.
- On a table, the parchment war map of the game (321 x 236 units). The Skyshards stand on it.
- 108 Skyshards. A missing one is a dull shard, *Look for Skyshard near Secunda's Kiss*; a found one is the lit crystal of the Skyshards mod.
- A hold has three states. *Unknown*, none of its Skyshards found. *Known*, one at least: two silver candlesticks stand on the bookcases
  to the right of the banner of that hold, on the ground floor, clear of the arch that comes down behind it. *Whole*, all of them: its crystals turn to **gold** on the map, and one large golden Skyshard stands between
  the candlesticks. If the map had shown that hold unfinished before, a line on the screen says so, once, the next time the player comes to it.
- **Travel**: the flag of a capital, on the crests of the map, or *Travel to Skyshard near Riverside Shack* on the crystal of a found Skyshard,
  takes the player there, for free, after a question that names the place: crystals stand close together. It is refused in a fight or with too
  heavy a load, with the same code as the carriage of the stables (`BSC_Travel`).
- **Way back**: a star waits beside the place of arrival and brings the player back to the arcanaeum. It stays there until it is used or until the next
  journey; there is only one. It has the same rules. The followers who stand around come back with the player, except those told to wait.
- A lectern: *Consult* gives the count of Skyshards found, explains the map and the journeys, and checks every Skyshard again.

## Notes

- **Built against the ESL version of the plugin** from [Skyshards - Tweaks and ESLed](https://www.nexusmods.com/skyrimspecialedition/mods/115820) (WhereDeadAngelsLie). Its FormIDs differ from the original plugin: with the original one, this patch points to the wrong records. A second build is needed to support it.
- **The crystal is the mod's, the rest is the game's.** The lit crystal is the model of the Skyshards mod itself: our records name its path, the
  game reads it from the player's own copy of the mod, which the patch requires, and nothing of it is shipped. The room and its furniture only use
  models of the base game and its DLC, plus the dull splinter, cut from a game shape at build time
  ([`ShardSpot.json`](../../assets/meshes/BSC/Arcanaeum/ShardSpot.json)), and the golden crystals, drawn by us in the gold of the game.
- **Gold is drawn around the crystal, never on it.** The model of the mod is not changed, retextured nor copied. The build makes one model for each hold
  (`BSC\Arcanaeum\Gold<Hold>.nif`, see [`GoldShards.cs`](../../tools/containers/Shards/GoldShards.cs)) with an opaque golden bunch, a little larger, around each of its crystals. Nothing collides
  with it: the player still points at the crystal inside to travel. No effect shader: nothing outside the game can show that one covers the violet, nor that it is still there after a load.
- `BSC_SkyshardMap` shows the gold of a hold by its place in `BSC_SKY_Golds`, with no enable parent: in a save where the hold was already whole, its marker is on, and what
  follows it now might never show. Such a save gets its gold at the first visit, without the line on the screen.
- After a change of the places on the map, build again: the golden models read the same layout as the plugin.
- The table, the map and the flags are in `BetterSkystoneCastle.esp`; the Skyshards, the marks of the holds and the lectern are in the patch.
  Without this patch the library has its map and its journeys to the capitals, and no Skyshard.
- **Places on the map.** The war map of the game is not to scale: each Skyshard is placed by a smooth deformation (thin-plate spline) fitted on 16
  towns and forts and the 9 capitals drawn on it. The mean error on a landmark left out of the fit is 15 pixels of 1024. Neighbours are then pushed
  apart to 8 units, which moves none by more than 3.6.
- A Skyshard is named after the nearest place that the map of the game names, never by the riddle of the mod, which is its author's text.
- **Landings.** The player never lands on the Skyshard, which is gone once absorbed, nor on the map markers of the mod, which
  start disabled. The patch has 108 markers of its own (`BSC_SKY_Landing...`), in the persistent cell of Tamriel, 94 to 380 units from their
  Skyshard. Most were chosen on the navigation mesh of the base game and its DLC, the others on open ground or on the ledge of the Skyshard, then all checked with rays
  against the land and the collision of what stands there: land or a static that no quest hides under the feet, room for the body and for the star, out of the water, the Skyshard in
  view (all but that near Pinewatch, hidden by a rock). A mod that changes the land there is not taken into account.
- **`tools/test.ps1` does not read the ground of the landings**: it only checks how far each one is from its Skyshard, its height, the way it faces and its
  flags. After moving one by hand, look at it in the Creation Kit: feet on the land or on a static without enable parent; room for the body, and for the
  star 130 units away, 35 degrees to the right; no hole on the way to the star; no drop of more than 250 units within 120, unless there is no other place.
- The place of a missing Skyshard says [where to look for it](../HINTS.md), in our words too, from where the crystal stands in the plugin.
- The capitals lead to the arrival markers of the game, never to its map markers: that of Morthal stands above a house.
- *Fill the Collection Hall*, a [developer's option](../CASTLE-WORKS.md#for-the-developer), lights every crystal and shows every hold in gold; only the Skyshards in the list of absorbed ones travel. Without it, the map shows again what is found.
- The patch repeats the record of Tamriel as `BetterSkystoneCastle.esp` has it, to hold its landings; the audit refuses any difference.
- The map only reads the list in which Skyshards records the absorbed ones. `BSC_SkyshardMap` finds the zones and its text by FormID (`BSC_SKY_Zones`,
  `BSC_SKY_Golds`, `BSC_SKY_Guide`), not by a property: a map that a save already holds would not receive a new one. Each zone (`BSC_SkyZone`) knows its own Skyshards.
- `BSC_SkyshardMap` keeps its crystals in a Papyrus array: a map holds 128 Skyshards at most, and the audit refuses more.
- Masters of the patch: `Skyrim.esm`, `SkystoneCastle.esp`, `BetterSkystoneCastle.esp`, `Skyshards.esp`.
- A save made inside the former Skyshard Observatory, or in the arcanaeum that the Collection Hall held until 2026-12-23, brings the player beside the map of the library when it is loaded.
  The followers left in the observatory come too, even those told to wait. From another place, only a follower of the game's own system (`DialogueFollower`) is found there. What was dropped on its floor stays there, out of reach.
- The patch gives a new FormID to everything that stands on the map: a save would put a piece with a number of the former room back in the Collection Hall. The audit refuses those
  numbers: `D30` to `D42`, `D50` to `E2F`, `EA0` to `EC7`.
- Not seen in game yet. Unchecked: the places of the Skyshards on the map, pointing at a crystal or a flag among its neighbours, the
  marks of the holds, their gold, every journey and landing, the star of the way back, the followers (`Game.FastTravel` brings them on the way out,
  `BSC_Travel.MovePartyTo` on the way back).
- The author asks not to extract the BSA of the mod: this patch does not need it.
