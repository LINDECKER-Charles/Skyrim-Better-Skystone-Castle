# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- **Skystone Collection Hall**: a new room reached from the vestibule of the Display Hall.
- **Skystone Crafting Wing**: six rooms behind a new door in the armory, a cart that sorts into 40 containers by kind of item,
  and one merchant per room. Requires SKSE64. Not tested in game yet.
- Collection patches, one light plugin per mod: More Colorful Collectibles, HP Lovecraft Books, World of Ducky, Golden Egg Treasure Hunt,
  Additional Hearthfire Dolls, Skyrim's Unique Treasures (469 pieces), and a Skyshards map whose 108 crystals light up
  as they are absorbed.
- One spot per collectible, marked by a stone cast of the missing piece: the player places each piece by hand.
- Register and chest for each collection: place every carried piece, take everything back, preview the missing ones.
- **Castle works**: ten sections of the castle are boarded up until they are paid for, and the merchants of the wing are hired.
  Every room of the hall and of the wing has a decoration ledger: carpets, banners, plants and statues, chandeliers. A style is tried in
  place before it is bought. Not tested in game yet.
- Every container of the wing shows what it holds: 41 models, put together from models of the base game by `containers.ps1`.
- `scenery.ps1` checks how the pieces of our rooms are placed: floating, leaning, showing their back, out of reach. Part of `test.ps1`.
- Configuration menu: buy the castle itself or put it back on sale, at its gate; take back all the sections, merchants or decorations at once.
- `works.ps1` writes the works into the plugin, and replays them after a merge that changed the rooms.
- `test.ps1`: one command for every check that does not need the game to run. An audit of the plugins (links, doors, script properties,
  collections, sorting rules, purchases), the error check of xEdit, and tests of the tools on made-up plugins, which CI runs too.
- Configuration menu (SkyUI, optional) with a developer switch that fills the whole hall as a preview.
- Beginner's guide to the Creation Kit, in English and French.
- `sync.ps1` handles every plugin; it and `check-repo.ps1` refuse misaligned collection lists and out-of-range FormIDs.
- Development environment: MO2 junction workflow, Spriggit text serialization of the plugin, Papyrus build script.
- Documentation: architecture decisions, SDK setup, workflow, roadmap, research on Skystone Castle and candidate mods.
- Permissions ledger, patch-model decision (publication does not depend on the Skystone Castle author) and an optional courtesy
  notice draft for him.
- `local/` git-ignored working folder for non-publishable material (downloads, BSA extractions).
- CI guard against committed binaries and third-party files.

### Fixed

- The cells of the plugins were ignored by git: a clone rebuilt an empty hall. `check-repo.ps1` now refuses ignored plugin sources.
- Collection chests stayed where an earlier save had seen them, one of them inside a planter: they now return to a marker.
- The sorting chest of the wing could not be reached: the floor piece of the base game used around it is one solid block. Not confirmed in game yet.
- Crafting wing: a staff and carved stones floated, gold ingots were tiny, paintings, trophies, statues and shields faced the wrong way or hung in the
  air. The door in the armory stood in front of its wall, sunk into the floor. Not confirmed in game yet.
- Followers appeared behind the door of the hall and fell: the arrival point is further inside. Not confirmed in game yet.

- An invisible lightning rune killed the player at the back of the hall: the hall now stands far from the traps that other
  plugins seem to keep loaded everywhere. Not confirmed in game yet.
- The round rugs of the hall were a step to climb: they now lie on the floor. Not confirmed in game yet.
- Statuettes, skulls, jars, dolls and plates of the hall showed their back or their side, or lay down: every piece now turns its front
  to the visitor. Checked on renders, not in game yet.
- Pieces with few polygons were shown far too large: a piece is no longer enlarged past the point where its facets show.

### Changed

- The old workshop of the armory is now a weapon hall: its stations are disabled, its chests and its merchant stay.
- The Collection Hall is a nave with one chapel per collection and a treasury at the end. Pieces are larger, on marble plinths.
- Development moves from a separate MO2 instance to the owner's main one.

[Unreleased]: https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/commits/main
