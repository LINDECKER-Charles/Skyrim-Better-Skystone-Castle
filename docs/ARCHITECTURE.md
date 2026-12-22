# Architecture

Decisions taken at the start of the project, with their justification, trade-offs and the alternatives considered.
Each one can be revisited by a pull request that updates this file.

## 1. Legal boundary: a patch with Skystone Castle as master

**Decision.** The repository never contains `SkystoneCastle.esp`, `SkystoneCastle.bsa` or any third-party asset or
extracted file. `BetterSkystoneCastle.esp` lists `SkystoneCastle.esp` as a master (plus `Skyrim.esm`, `Update.esm`,
`Dawnguard.esm`, `HearthFires.esm`, `Dragonborn.esm`) and carries only our own records, scripts and assets. Every
integrated third-party mod is required or patched, never bundled, unless its permissions explicitly allow it.

**Owner decision (2026-12-20).** Better Skystone Castle is a **patch** on Skystone Castle SE: a separate plugin that
requires `SkystoneCastle.esp` (and its BSA) as a master. Lazz's permissions (verified on Nexus 2323, see
[`docs/research/skystone-castle.md`](research/skystone-castle.md)) forbid upload and require his permission for
modification, asset use and "forks / parallel versions", meaning a duplicate or alternate copy of his mod. A patch is none of
these: it contains no file of his mod. Therefore his written permission does **not** gate publishing the repository or a
Nexus patch page. A message to him is an optional courtesy notice
([`docs/nexus/permission-request-lazz.md`](nexus/permission-request-lazz.md)); the ledger is
[`docs/nexus/permissions.md`](nexus/permissions.md). The hard rule is unchanged: no file or asset of Skystone Castle, and
no third-party file whose permissions forbid it, is ever committed or shipped. The GPL covers only our files; it cannot
transfer rights over Lazz's or the embedded authors' assets.

**Trade-offs.** Users must install Skystone Castle themselves; we cannot fix its meshes or textures in place, only
override or replace references. Embedded third-party assets are reachable only through the master. Like any Nexus patch,
override records in our plugin carry copies of the overridden record data (positions, for example); this is standard
practice for master-dependent patches. If Lazz objects, the project complies.

**Alternatives.** A full fork or duplicate of the ESP (rejected: it is exactly what his permissions forbid, and it would
need his permission); a convert-and-merge approach (rejected: same); waiting for his written permission before publishing
(rejected by the owner: not required for a patch).

## 2. Plugin source of truth: Spriggit text serialization

**Decision.** The plugin is versioned as Spriggit YAML under `plugins/<plugin name>/`. Binary `.esp`, `.esl`,
`.bsa` and `.pex` are build products and git-ignored; CI rejects them.

**Why.** A binary plugin gives opaque diffs, unreviewable pull requests and unmergeable conflicts. Spriggit
(Mutagen-based) produces one YAML file per record, grouped by record type, which supports review, blame and merge.
`spriggit-meta.json` pins the serialization package and version, so a plugin can always be rebuilt.

**Trade-offs.**
- **The round trip is not byte-stable.** Measured on Skystone Castle itself: esp -> yaml -> esp -> yaml is
  content-equivalent but not textually idempotent: 27 of 983 files differ, only by float `-0` versus `0` and by the order
  of some list entries (for instance package data). The rebuilt `.esp` is not byte-identical (+4.7 KB). Expect
  re-serialization noise in diffs; review per record; never treat the YAML as byte-stable.
- Spriggit's serialization package version must be pinned (`spriggitPackageVersion`, currently 0.41.0).
- The CLI needs network access the first time it downloads its serialization package.

**Alternatives considered.**
- *Commit the binary `.esp`*: simplest, and what `mod-skyshard-marker` does for its generated patch. Rejected here: the
  plugin is hand-edited in the Creation Kit, not generated, so no code regenerates it and diffs would carry no information.
- *xEdit scripts (`.pas`) that rebuild the plugin*: reviewable, but every edit made in the CK would need a script
  written by hand; no round trip.
- *A Mutagen patcher in C#* (as `mod-skyshard-marker` does): ideal for generated patches (rules over records). Kept as a
  later option for rule-based work such as per-mod patches; it does not suit placing hundreds of objects by hand.

**ESL flag (2026-12-21).** The main plugin is a full plugin: it holds a new cell that other plugins fill, it will keep growing, and
un-flagging a plugin in use is not possible. The collection patches are light plugins (FormIDs 800 to FFF): they cost no
load-order slot. `sync.ps1` and `check-repo.ps1` refuse a light plugin with a FormID out of range.

## 3. Dev loop: an MO2 directory junction into the repository

**Decision.** The mod folder `<mods>\Better Skystone Castle [dev]`, in the MO2 instance the owner plays with, is a directory
**junction** to the repository's `work/Data` (git-ignored). The Creation Kit, launched through MO2 (CKPE loader), therefore
saves our plugins in place inside the repository workspace, and `tools/sync.ps1` serializes them to `plugins/`.

**Why the main instance (owner decision, 2026-12-21, replaces the separate dev instance).** The room is built around mods that
are installed there, and a change can be looked at in the owner's own game at once. Trade-off: a broken plugin shows up in
a real load order. Mitigation: the scripts never edit a profile, load order or ini, and unticking one mod undoes everything.

**Why not the copy-based deploy of `mod-skyshard-marker`.** That repository only *produces* a plugin and copies it into
MO2: data flows one way. Here the CK must **write back**: a copied folder would lose every edit as soon as it is
redeployed, and a manual copy-back step is error-prone. A junction makes MO2's virtual file system and the repository
the same bytes.

**Trade-offs.**
- The junction is created once (`tools/setup-dev.ps1`), by a script that refuses to touch an existing folder and never
  deletes anything.
- Never point MO2's *overwrite* folder at the repository, and never delete `work/Data` through the junction from the
  MO2 side without checking: files appear in both places.
- Windows only (NTFS junction), which matches the toolchain (CK, MO2).
- A brand-new plugin's first save lands in MO2's overwrite; move it once into `work/Data`.

**Alternatives.** Symlink (needs elevation or developer mode; the junction does not); a file-watcher copy (race
conditions, still two copies); saving into the real Data folder (pollutes the game install).

## 4. Papyrus and assets layout

Papyrus sources live in `scripts/Source/*.psc`; `tools/build.ps1` compiles them with the Creation Kit's
`PapyrusCompiler.exe`, flags file `TESV_Papyrus_Flags.flg`, imports = the repository sources, our declarations of other mods' scripts (`scripts/Stubs`, never compiled), the SKSE sources (`<game>\Data\Scripts\Source`) and the vanilla sources
(extracted once from `<game>\Data\Scripts.zip` into `work/vanilla-scripts`). Compiled `.pex` go to `work/Data/Scripts` and
are never committed. Our own meshes and textures are not committed either: `assets/` holds their recipes (JSON), and
[`tools/containers`](../tools/containers/README.md) builds them into `work/Data/meshes` and `work/Data/textures` at build time: models of the
base game put together, flat faces and glows that name textures of the base game by path, plain textures, and textures and models converted
from works of other authors under CC0, CC BY or in the public domain. `tools/check-repo.ps1` refuses any `.nif` or `.dds` in git, and anything
but recipes in `assets/`.

**Works of other authors** are not in git either. [`assets/sources.json`](../assets/sources.json) gives the page, the direct link, the SHA-256, the licence, the
author and the credit of each one; `tools/assets.ps1` finds or fetches them and checks the hashes, and [`CREDITS.md`](CREDITS.md) is generated from
the same file for those that a recipe uses. A source that is missing does not stop the build: the recipe names a texture or a model of
the base game that stands in.

**Trade-off.** A build with a stand-in holds a copy of a file of the base game. It is meant for work on something else, and is not to be published:
the build names each one on a `FALLBACK` line, and `tools/test.ps1` reports it as skipped.

**Trade-off.** The Bethesda compiler is not deterministic, so `.pex` are not reproducible; they are therefore not
versioned and will be built locally at packaging time. Caprica is installed as an alternative
compiler but is not wired in.

## 5. No plugin build in CI

**Decision.** `.github/workflows/ci.yml` runs two jobs. `repo-guard`: no tracked `*.esp *.esm *.esl *.bsa *.ba2 *.pex
*.nif *.dds` (and other binaries) outside `.github/binary-allowlist.txt`, no tracked `local.settings.json`, JSON files
parse. `tools-tests`: `tools/test.ps1 -WithoutGame`, the tools tested on made-up plugins (`tools/tests`). Actions are pinned by
commit SHA, `permissions: contents: read`, Dependabot tracks the actions.

**Why.** Rebuilding the plugin needs Spriggit's downloaded package, the game masters and Bethesda's script sources, none of
which can legally sit on a CI runner. The guard enforces decision 1 mechanically instead.

**Trade-off.** The plugins themselves are only checked locally, by `tools/test.ps1`: a broken serialization, a link to nothing or an
item in the wrong container does not turn CI red. The tests make up for part of it: each check of the audit (`tools/audit`) is shown
a defect it must report, so that the local run can be trusted.

## 6. Collections: one light patch per mod, the chest as source of truth

**Decision (2026-12-21).** The Collection Hall (cell, walls, lights, doors, shared records, scripts) is in
`BetterSkystoneCastle.esp` and depends on no collectible mod. Each supported mod has its own light plugin with its furniture,
its display pieces, its register and its chest. A piece is shown while its item is in the chest. Design and records:
[`mods/collections.md`](mods/collections.md).

**Why.** A player installs only the patches of the mods they own. Furniture and pieces that belong together sit in one
plugin, so they can be moved together in the Creation Kit with a single active file. Moving the real item (instead of
destroying and re-creating it) keeps tempering and enchantments, and one state cannot contradict another.

**Trade-offs.**
- One activator per collectible repeats the name and mesh path of the item: nothing is copied from the mod, but a rename or
  a new item in the mod needs an update of the patch.
- Two parallel form lists: simple and without the 128-entry limit of Papyrus arrays, but they must stay aligned (checked).
- Every patch carries the cell record, so the last one loaded decides the cell's lighting.

**Alternatives.** Placing the real items (they fall, can be stolen by a script or a follower, and give the collection for
free); one plugin with every mod as a master (nobody could load it without owning them all); a FOMOD with merged variants
(one variant per combination).

The plugins come from a local Mutagen script and a computed layout, neither of them versioned. `plugins/` is the source of
truth, and the script refuses to overwrite a plugin edited since: the first save in the Creation Kit retires it.

## 7. Sorting: our own rules into physical containers

**Decision (2026-12-21).** The [crafting wing](CRAFTING-WING.md) has its own sorting cart. A script reads a table of rules held by the
plugin and moves each item to the container of its kind. SKSE64 becomes a requirement of the main plugin.

**Why.** The owner wants one container per kind of item, in the room that uses it, with one bookcase per school of magic. Vanilla
Papyrus can neither list the content of a container nor read the school of a tome. Rules as data mean that a new container
never needs a new script.

**Trade-offs.**
- SKSE64 is required: the crafting wing, and later the VIP Quarters, do not work without it. The Collection Hall still does.
- Vanilla keywords have gaps (ores and ingots share one, building materials have none): four form lists fill them, and they
  only know the items of the game.
- The rules hold references to placed containers: deleting one in the Creation Kit breaks its rule.
- Sorting is a script loop: a very full cart takes a moment.
- The wing replaces the workshop of the armory: 27 references of Skystone Castle are initially disabled. A mod that edits the same
  references conflicts with ours. Disabling them, instead of deleting them, keeps the change reversible and other plugins safe.

**Alternatives.** General Stores (its author's permission is needed to use its assets, see [its page](mods/general-stores.md)); SLID with an INI
preset ([research](research/features.md#3-storage-and-sorting); it adds SLID, SkyUI and Address Library to the requirements); a FormList per kind of item (every mod item missing until
someone lists it).

The wing comes from a local script that adds its records to the main plugin from FormID `010000`, a range the Collection Hall does not use.
As for the hall, `plugins/` is the source of truth.

**Containers that show their content (2026-12-21).** Every container has a model of its own, merged at build time from models of the base game
([`tools/containers`](../tools/containers/README.md)). A placed basket with loose swords around it would be simpler, but only the basket would open, and the
swords could be knocked over. Resources from Nexus would have added a permission and a credit per kind of item. The price is a build step, and models that
must be in the released archive.

## 8. Castle works: one global per purchase, everything else derived

**Decision (2026-12-21).** The castle is built piece by piece: sections, merchants and decorations are bought
([`CASTLE-WORKS.md`](CASTLE-WORKS.md)). A global variable per purchase says whether it is owned, and an idempotent `Apply` works out the rest: enable
parents, blocked doors, merchants. New records start at FormID `020000`; the Collection Hall is below `010000`, the wing between the two.

**Why.** The owner wants progress that can be edited and undone from the configuration menu. With a single record per purchase,
undoing is the same operation as buying, and a state half applied is repaired by applying it again, which also happens when a game is loaded.

**Trade-offs.**
- No door of Skystone Castle is edited. Doors that load a cell are blocked by script. Inner doors are not persistent, so no script can
  hold them: the boards alone close them.
- Boards outside need an override of the Tamriel worldspace record, copied unchanged from the master.
- Every decorative piece of Skystone Castle, of the hall and of the wing has an enable parent: thousands of references of the castle are overridden. A mod
  that moves the same pieces conflicts with ours.
- Decorations are sold for the whole castle, not by room, in one room that sells them instead of a lectern everywhere. Since 2026-12-22 they
  come as the elements of three themes (decision 10), not as ten kinds with styles: sixty globals instead of ten, for a castle that the player
  dresses a piece at a time. The price is still that two rooms cannot follow different themes.
- The merchants of the wing are enabled in the plugin and removed by the script, so that the wing stays independent of the works.

**Alternatives.** Stages of a quest (they only go forward: no undoing); one script per door with its own state (nothing to list in the
menu, and states that can contradict each other); locks on the doors (the player can pick them, and the key of the house opens some).

**Replay instead of merging.** `plugins/` is the source of truth, as for the hall and the wing. But the works touch every room, and
the rooms are still being rebuilt on other branches. So, unlike the scripts of the hall and of the wing, the one that writes the works
is versioned ([`tools/works`](../tools/works/README.md)): it finds the carpets, banners, plants and chandeliers by what they are, and
places everything from them. After a merge that changed the rooms, it takes the works out and writes them again with the same FormIDs.

## 9. Household: aliases, objects to activate, accounts settled on demand

**Decision (2026-12-21).** Every room does something for the player ([`HOUSEHOLD.md`](HOUSEHOLD.md)). People are hired with the
mechanism of decision 8. Their day comes from packages on the aliases of one quest. The player talks to objects, not to people.

**Why.**
- *Aliases*: the NPC records of Skystone Castle stay untouched, so a mod that changes faces or outfits does not conflict. Packages on
  an alias win over the ones of the NPC, and go away with the quest.
- *Objects and message boxes*: new dialogue would have no voice. The base game itself uses boards, books and ledgers this way.
- *Accounts settled on demand*: no script runs while the player is away. The days gone by are counted when it matters, so a long absence
  costs nothing and cannot be missed. The kitchen and the expeditions do set a timer, and catch up when it was missed.

**Trade-offs.**
- 58 placed references of people and guests are persistent, on or off.
- A message box holds ten buttons: no list is longer than nine choices.
- A message record only takes numbers. Where names have to be shown, as in the guest register, the text is put together in Papyrus and
  shown with `Debug.MessageBox`, which has a single button: a long list goes on in a second box. Its names come from the layouts,
  written as string properties on a new reference, so that a new list never depends on a property already saved with the game.
- New people only live in the rooms of Skystone Castle. Ours have navigation meshes too, written by [`tools/navmesh`](../tools/navmesh/README.md) so that they follow
  the furniture: only the merchants and the followers of the player use them. Three meshes of the castle are overridden, to know the doors to our rooms.
- Vanilla followers: the housecarl and the adventurers use the faction and the words of the base game. The mod never disables someone who follows the player.
- VIP Quarters: one alias per bed on a quest of their own (priority 55), because an alias is the only way to give a home to a follower of any mod without a change to
  their record. The mod dismisses a follower only when it knows for sure who the game, or Nether's Follower Framework, would dismiss.
- The placed references of the people of the castle are overridden: their enable parent is dropped, because a contract decides instead.
- Gatherings (a meal on the table, the war council) are a global that a package waits for, set by the object the player uses and cleared by a timer
  that catches up when it was missed. A package only re-reads its conditions from time to time: the script asks each person to, at both ends.
- The player undressed in the bath is remembered by a quest, not by the water: a trigger is unloaded when they leave by a door, and tells nobody.
  For people, a box over each bath inside starts a watch on the same quest, which goes on for a while after the last one was seen in the water.
- Saves keep the properties of a script instance as they were, and the aliases of a running quest by their number. What is new goes on a new reference
  (the flag of the war council), a new package at the head of an alias, or a new alias at the end of the list, never in between.
- Saves remember the aliases of `BSC_HouseholdQuest` and `BSC_TableServiceQuest` by their number, and the value of every script property they already hold.
  So the aliases are append only (the audit keeps the list of each quest), and what a new version adds to a list goes into a new quest or a new reference
  instead of a changed property: `BSC_Household.Staff` of an older save does not list the waitress, `BSC_TableService` does, and `BSC_Works` and the
  configuration menu read both.
- Beds: people for hire who sleep near one marker at the same hour never outnumber the places to lie down there that they or their factions own (the audit
  counts them hour by hour, a double bed for two). A new sleeper goes where a reserved bed is free, or comes with a new bed.
- No check covers the spot where the war council makes the adventurers arrive: the scenery check leaves markers out, and the audit only knows the
  bounds of a record, an axis-aligned box that the floors, walls and rugs of every room also fill. The spot was drawn by hand on the navigation mesh, and
  a check of its own, which would have to tell those apart as `tools/works/FreeSpace` does, is left for later.
- Service at the tables: a quest of its own (priority 35, over the household), because its aliases carry scripts. `BSC_Works` finds it by a FormID chosen in
  the code, from `0F0000` up, a range that `tools/works` keeps for the records that scripts look up. The waitresses block their activation, as some
  people of the base game do: talking to them opens a menu, and ordering goes through the order book, so the kitchen keeps one set of rules.

**Alternatives.** A quest per person (thirty quests to keep in step); a daily update that collects the rents (runs forever, drifts, and has to be
repaired after a missed day); an existing framework for followers or for taxes (one more requirement, and rooms that would still do nothing without it).

## 10. Decoration themes: markers that a controller alone applies

**Decision (2026-12-22).** The castle starts bare and is dressed through three themes of thirty elements each, bought one by one; the
player switches theme at will ([`CASTLE-WORKS.md`](CASTLE-WORKS.md#themes)). Every piece of decoration has one enable parent, a marker: a
**layer** for Lazz's pieces of one kind, style and zone, a **fixture** for the chandeliers and lights a room needs, the **marker of an element**
for what it adds, the **set** of a theme for its showroom. A controller (`BSC_DecorThemes`, FormID `0F0001`) works out the wanted state of
every marker from the theme followed and the elements owned, and alone turns them on and off. Elements share layers: two elements, or two
themes, that show the same carpets of the same room carry one layer between them. Everything that may grow is a FormList, never an array
property. Each theme takes its FormIDs from a block of its own (`030000 + (n - 1) × 8000`), with a key file of its own.

**Why.**
- *One parent per piece, one controller*: an enable parent is the engine's own way of showing a group, it costs no script per piece, and
  it holds in a save that was never applied. Elements that turned their markers on themselves would fight over shared layers: buying one
  element and taking back another would hide what the first still shows.
- *Shared layers rather than copies*: Lazz's own pieces show the castle as he built it, in every theme that wants them, and a theme
  adds or restyles only what makes it its own.
- *FormLists*: a save keeps the value of a script property as it was, so an array that grows in a later version would stay short in old
  saves. A save keeps the property that points to a FormList, never the list: the list grows with the plugin.
- *Blocks*: three themes written by three people, or a fourth theme later, never renumber the records of another, and a record made in
  the Creation Kit inside a block is caught by the audit.

**Trade-offs.**
- About 3,400 references of the castle and of our rooms, and every wall that a theme dresses again, are overridden only to get an enable parent. A mod that moves them conflicts with ours.
- Swapping a theme changes 100 to 300 markers. The controller keeps in the save what it applied last and only touches what changes, but
  the speed of those calls in the engine is not measured.
- Lights only swap the castle's own for others at the same place, and the imagespace of a cell stays.
- The themes do not rewrite the navigation meshes of the castle: a piece that stands in the way brings a box of layer `L_NAVCUT` that people walk
  around, and keeps 160 units from doors, beds, workbenches and posts. In the rooms of this mod, the meshes are written again around every theme.
- What may change is fixed for later versions in [`tools/works`](../tools/works/README.md#rules-for-every-later-version): no key is ever
  renamed, and a version that moves pieces between markers raises `BSC_DecorThemes.Version` so that every save cycles its markers once.

**The walls (2026-12-22).** Ten of the thirty elements change what the first twenty could not: walls, floors and ceilings, fog and light, the
courtyard and the horizon.
- *Copies rather than texture swaps by script*: nothing in the game or in SKSE changes the texture of a placed wall for good, and a save would
  forget it. A theme shows copies of the castle's own models, at the same places, with alternate textures; the originals of a zone follow a
  fixture, `Shell`. The navigation meshes, the collisions and the hiding by rooms stay those of the castle. Price: a reference per wall and per
  theme (about 1,900 walls in all the zones), and as many overrides of the castle to give the originals an enable parent.
- *The walls change the other way round*: everything else goes off first, then on. A floor cannot: the controller shows the new walls, waits
  until a few persistent pieces of each room have their model (`BSC_ThemeShells`), then hides the former ones. If they do not come, both stand
  and it tries again. `BSC_ShellWhenAway` at 1 puts the change off until the player has left the rooms that change. Around the player, the
  first try asks for the black screen whatever the number of markers: few change, but the walls stand one in the other for 1 to 13 seconds. A later
  try does not, or the screen would go dark every five seconds.
- *A refresh leaves the walls around the player alone*, and does not come back to them: if a save made before the walls had a marker keeps a wrong
  state for some of them, it stays until their next change, or until *Refresh the decorations* is asked from another room.
- *One marker per thing hidden*: an element may also hide a fire or an emblem of the bare castle. The marker belongs to the thing, not to the
  theme: a reference has a single enable parent, and two themes may hide the same one.
- *Outside, one purchase changes every wall* (`facade`, element `Skyline`): towers, keep, curtain walls, terraces and the floor of the courtyard, 186
  walls per theme. Copies stay persistent and drawn from afar where the originals are. The parent cell of a persistent piece of the world tells
  nothing of what is loaded, so the controller compares: a new wall is missed only where the former one, on the same spot, has its model. A player
  farther than 32,000 units, or in a room, has no wall under his feet: the change is made at once. After a change that timed out, more than one look
  stands: the comparison is with every one that goes, since only some of them carry the player.
- *A switch that takes everything out*: `Exterior.DressesWalls` at `false` leaves neither copies, nor markers, nor changes to the castle's walls. Keeping the
  markers would keep the doubt it is there for, a wall drawn from afar that follows a marker. Price: a save in which a theme has hidden the grey walls
  may keep them hidden, with nothing left to show them. Take the themes back and save before such a build, or load a save from before the change.
- *The fog belongs to a cell, not to a marker*: a script gives it (`BSC_Atmosphere`), each time the room is built around the player, and gives
  the room's own back when no theme wants another. A room that took its fog from its lighting template takes the same values as its own, or a
  script could not change them. The lighting template needs powerofthree's Papyrus Extender; without it only the fog changes.
- *Budgets*: 1.8 times the references of the castle as built, 2 times its triangles and never above 1,450,000 in a cell, 8 new lights a cell,
  600 references and 8 lights a showroom set. They were 1.2, 1.3, 4, 300 and 4. The castle's heaviest cell, `00SkystoneDining`, already draws
  1,318,000 triangles: the ceiling keeps the others below what the game is known to draw there. Nothing of this was measured in game.

**Alternatives.** A style per kind for the whole castle, as before (one choice per kind, no theme that reads as one); the elements toggling
their own markers (no shared layer without one element hiding another's pieces); copies of every piece per theme (thousands of records more,
and Lazz's own art no longer shown as he placed it); the Creation Kit for the content (no replay, no check of three themes written in parallel).

## 11. Loading sign: one quest that counts, and watches itself

**Decision (2026-12-22).** What takes long says how far it is ([`CASTLE-WORKS.md`](CASTLE-WORKS.md#loading-sign)). One quest, `BSC_Progress` (FormID
`0F0002`), holds the sign. Whoever works opens it with the number of changes to come, reports them, and closes it; nested calls share one sign.
Messages come at each quarter; a large change around the player goes on behind the black screen of the game's own carriages.

**Why.**
- *Real counts*: a bar on a timer would lie on a slow machine. The callers count what differs, so a load that changes nothing says nothing.
- *The quest watches itself*: a black screen that stays is worse than no sign. An update every second gives the picture back when the caller is
  silent, when the player moves on or is attacked, or after about 45 seconds. Its time is counted in updates, which stop in a menu, not in seconds of the machine.
- *Every wait checks its turn*: a script that waited may wake up after its sign was given up, or after a load. It then leaves the screen alone.
- *Less work first*: each purchase says whether it is up to date (`IsUpToDate`), and only the others are applied. It reads the castle, and exactly what its
  `Apply` decides from: an adventurer waits in the Company Hall without being hired, so the purchase alone tells neither. Nothing is remembered between two
  passes, because boards and contracts also apply a purchase, without the quest. A load still applies everything: that is the repair.

**Trade-offs.**
- The screen takes two seconds to darken before the work starts, and the player can still move behind it: taking the controls away would add a state
  that can be left behind.
- Refreshing all the decorations is too long for a black screen: messages only.

**Alternatives.** The loading screen of the game (moving the player to another cell and back: followers, horse and position to restore); a
bar on the HUD (an interface file and its tools, for one line of text); a message box (it pauses the game, and the work with it).

## Known limitations

- Spriggit round trip noise (decision 2). `tools/sync.ps1` does not normalize `-0`; a normalization is only worth adding
  if it proves trivially safe in numeric fields.
- Header version: the CKPE configuration saves plugins with header 1.71 (`bSupportFormat171=true`), which requires game
  1.6.1130 or later. Fine on 1.7.104; revisit if 1.5.97 support is wanted.
- Skystone Castle is a large, interior-heavy mod with dark interiors and no navmesh addons: lighting and performance work
  are expected (see the roadmap).
