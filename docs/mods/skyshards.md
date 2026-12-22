# Skyshards

| Field | Value |
|---|---|
| Author | Deadmano |
| Nexus | SSE 60748 - https://www.nexusmods.com/skyrimspecialedition/mods/60748 |
| Version | 1.6.0 (2021-12-25) |
| Permissions | Some assets belong to other authors. Upload and conversion not allowed; modification, asset use, forks and AI use require permission; Donation Points require permission; no use in sold mods (checked 2026-12-21); [ledger](../nexus/permissions.md) |
| Role | Required master of `BetterSkystoneCastle-Skyshards.esp` only |
| What we use | The FormKeys of the 108 placed Skyshards and of the list of absorbed ones, and their places, to draw the map and to choose our own landings. Nothing of its files is shipped, no model, texture or text of it is used |
| Patch strategy | [Collection patch](collections.md), prefix `BSC_SKY_` |
| Compatibility | Needs `Skyshards.esp` |
| Credit text | Deadmano: Skyshards |
| Status | integrated, not tested in game yet |

## On display

- The **Skyshard Observatory**, behind the door at the end of the treasury of the Collection Hall. On its floor, a glowing relief map of Skyrim
  2520 units wide: hills from the land of the game, coast, borders and names of the nine holds, and a small landmark for each capital. Above
  it, a deep sky with the same map standing upright, seen from the door: each hold is a constellation whose stars are its Skyshards.
- The room is dark until the player walks past the porch, then stays lit until they leave it by the door; it is dark again on the next visit.
  Once lit, a small light shows the porch and the way out.
- 108 Skyshards, each with a crystal over the map and a star in the sky. A missing one is a dull splinter and a faint star. A found one shines
  in the colour of its hold.
- A hold has three states. *Unknown*, none of its Skyshards found: its outline and constellation are faint. *Known*, one at least: its zone,
  its constellation and the ring of its capital light up in its colour, and a beam joins the capital to its place in the sky. *Whole*, all of
  them: a second outline on the map, a wider beam, bright lines and a halo around every star.
- **Travel**: *Travel to* a capital, or *Travel to Skyshard near Riverside Shack* on the crystal of a found Skyshard, takes the player there, for
  free, after a question that names the place: crystals stand close together. It is refused in a fight or with too heavy a load, with the same code as the carriage of the stables (`BSC_Travel`).
- **Way back**: a star waits beside the place of arrival, *Return to Skyshard Observatory*. It stays there until it is used or until the next
  journey; there is only one. It has the same rules. The followers who stand around come back with the player, except those told to wait.
- A Dwemer stand at the entrance of the room: *Consult* gives the count of Skyshards found, explains the map, the constellations and the journeys, and
  checks every Skyshard again. Its cyan lights are the only thing that shows before the room lights up.

## Notes

- **Built against the ESL version of the plugin** from [Skyshards - Tweaks and ESLed](https://www.nexusmods.com/skyrimspecialedition/mods/115820) (WhereDeadAngelsLie). Its FormIDs differ from the original plugin: with the original one, this patch points to the wrong records. A second build is needed to support it.
- **Everything shown is ours or vanilla.** `assets/charts/Skyrim.json` holds the borders, drawn by hand over the relief of the game, the names, colours and
  places. `tools/containers` makes 69 models and 6 pictures of it at build time, reading the land from `Skyrim.esm`; the landmarks are
  the distant models of the base game with their own textures. See [tools/containers](../../tools/containers/README.md#charts).
- The map, the sky chart, the dome of stars and the capitals are in `BetterSkystoneCastle.esp`; the constellations are in the patch. Without this
  patch the room lights up with its map, its sky and its journeys, and no Skyshard.
- Each crystal stands where its Skyshard is in the world, at the scale of the map (1 unit for 210), at one of three heights so that neighbours stay
  apart. One that would stand inside the landmark of a capital floats above its roof.
- The crystals are on the collision layer of the flowers of the game (`L_NONCOLLIDABLE`): the crosshair meets them, people walk through them.
- A Skyshard is named after the nearest place that the map of the game names, never by the riddle of the mod, which is its author's text.
- **Landings.** The player never lands on the Skyshard, which is gone once absorbed, nor on the map markers of the mod, which
  start disabled. The patch has 108 markers of its own (`BSC_SKY_Landing...`), in the persistent cell of Tamriel, 94 to 380 units from their
  Skyshard. Most were chosen on the navigation mesh of the base game and its DLC, the others on open ground or on the ledge of the Skyshard, then all checked with rays
  against the land and the collision of what stands there: land or a static that no quest hides under the feet, room for the body and for the star, out of the water, the Skyshard in
  view (all but that near Pinewatch, hidden by a rock). A mod that changes the land there is not taken into account.
- **`tools/test.ps1` does not read the ground of the landings**: it only checks how far each one is from its Skyshard, its height, the way it faces and its
  flags. After moving one by hand, look at it in the Creation Kit: feet on the land or on a static without enable parent; room for the body, and for the
  star 130 units away, 35 degrees to the right; no hole on the way to the star; no drop of more than 250 units within 120, unless there is no other place.
- The capitals lead to the arrival markers of the game, never to its map markers: that of Morthal stands above a house.
- The preview of the Collection Hall lights every crystal; only those in the list of absorbed Skyshards travel.
- The patch repeats the record of Tamriel as `BetterSkystoneCastle.esp` has it, to hold its landings; the audit refuses any difference.
- The map only reads the list in which Skyshards records the absorbed ones. `BSC_SkyshardMap` finds the zones and its text by FormID (`BSC_SKY_Zones`,
  `BSC_SKY_Guide`), not by a property: a map that a save already holds would not receive a new one. Each zone (`BSC_SkyZone`) knows its own Skyshards.
- The map, the sky and the faint stars come on at once, then the holds, then the crystals of the found Skyshards, found ones
  first, at about one per frame: about 2 seconds for all 108 at 60 fps. The first visit on a save also reads both lists first, about 108
  calls plus two per found Skyshard. Estimates from the number of script calls, not measured.
- Every pass over the crystals sets each one from the state wanted at that moment, and stops when a newer one starts: walking in and out
  quickly, consulting the stand or switching the preview cannot leave a crystal lit in the dark room. Leaving the room hides them all.
- `BSC_SkyshardMap` keeps its crystals in a Papyrus array: a map holds 128 Skyshards at most, and the audit refuses more.
- The relief stops nobody: the player wades through the hills. The capitals are solid, so that the crosshair meets them; an invisible box around each
  keeps followers from walking into it.
- Masters of the patch: `Skyrim.esm`, `SkystoneCastle.esp`, `BetterSkystoneCastle.esp`, `Skyshards.esp`.
- The room keeps what the player asked for in the save: a save made in the lit room, porch included, loads lit.
- Not seen in game yet: only drawn by our own renderer. Unchecked: the brightness of the lights with the image space of the room, pointing at the crystals,
  every journey and landing, the star of the way back, the followers (`Game.FastTravel` brings them on the way out, `BSC_Travel.MovePartyTo` on the way back),
  the porch light and the timing of the lighting. Also to check: a map refreshed right after the room lights up reads the state of its marker, which the game may
  not have switched yet.
- The author asks not to extract the BSA of the mod: this patch does not need it.
