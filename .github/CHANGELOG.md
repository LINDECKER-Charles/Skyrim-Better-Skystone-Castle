# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.2.0] - 2026-12-24

A pre-release, for slower computers. The levels were checked outside the game only: nobody has played with them yet, and no frame rate was measured.

### Added

- **Four levels of detail**, on the page *Settings* of the configuration menu, free and at any time: *High King's Splendor* (everything, as before), *Jarl's Comfort*,
  *Thane's Measure*, *Hearth and Bread*. The lowest draws about a fifth to a third less in most rooms of the castle. Nothing the player owns, displays or stored is ever
  hidden, except the glass of the books not yet found in the Great Library, whose places still take them. See [levels of detail](../docs/CASTLE-WORKS.md#levels-of-detail).
- Advice for slower computers, with the weight of the textures of each large room: see
  [what helps more than the levels](../docs/CASTLE-WORKS.md#what-helps-more-than-the-levels).

### Known limits

- The levels change almost nothing in the Collection Hall, the Great Library and the Deep Armory: their weight is the items on display.

## [0.1.0] - 2026-12-23

First public version, a pre-release. It has been played by its author only, on one computer (Skyrim 1.7.104). Seen in game and judged good: the three themes, the Deep Armory,
the stairs of the Great Library, the last visit to the Display Hall. The rest was only checked outside the game, so far as that can be done.

### Added

- **A castle built piece by piece**: eighteen sections to pay for at their boards, 152,500 gold in all, and six merchants to hire for the crafting wing.
  See [castle works](../docs/CASTLE-WORKS.md).
- **Three decoration themes** on a castle that starts bare: Hall of the Dragon Hunters, Imperial Court, Dwemer Arcanum. Thirty elements each, bought one by one in the showroom,
  each on trial before it is paid. The player switches theme at will.
- **Crafting wing**: six rooms, and a cart that sorts what the player carries into 40 containers, each showing what it holds. See [crafting wing](../docs/CRAFTING-WING.md).
- **Household**: 31 people to hire, 30 guests for ten rooms who pay rent, meals at the table, a bath, study, training, a carriage, an envoy for the bounties, expeditions,
  a war council. See [household](../docs/HOUSEHOLD.md).
- **VIP Quarters**: twenty beds for the followers of any mod, sent there from anywhere.
- **Deep Armory**: a museum on two storeys with a place for each of the 335 unique items of the game and its expansions, and a workbench for the replicas of the 13 that a
  quest takes back. See [unique items](../docs/UNIQUE-ITEMS.md).
- **Great Library**: every book of Skyrim on three storeys, one place to drop them all, and in the middle the war map with free journeys to the nine capitals.
  See [Great Library](../docs/GREAT-LIBRARY.md).
- **Terraced Gardens**: 52 beds in five parts, forty crops to choose from, real plants to pick, and a gardener. See [Terraced Gardens](../docs/TERRACED-GARDENS.md).
- **Collection Hall**: a place for each collectible of six other mods, shown in glass until it is found. One light patch per mod, plus one that stands the 108 Skyshards on the
  map of the library. See [collections](../docs/mods/collections.md).
- **Configuration menu** (SkyUI): what the player owns in the castle, who lives in it, who has a bed in the VIP Quarters, and how far each collection, theme and garden is.
- Navigation meshes for every new room: followers can come along.
- `BetterSkystoneCastle-BathUndressing.esp`, a patch for Diziet's Player Home Bath Undressing: nobody undresses in the pools that are drained.
- An archive with an installer that offers a patch only when the mod it is made for is active.

### Changed in Skystone Castle

- Its people are no longer there from the start: they are hired.
- Its old workshop is a weapon hall: the stations are off, the chests and the merchant stay.
- The Display Hall, the pool behind the armory, the three alcoves of the old workshop and the jail close for good. The Display Hall opens for one last visit on a save that
  knew it. **Take your things out of the other three before you install.**

### Known limits

- The patches for Skyshards and for Golden Egg Treasure Hunt only fit the ESL versions of these two mods.
- The castle is heavy: a complete theme and the Collection Hall with its six mods ask for a good graphics card. Quality levels for smaller computers come in the next version.
- A game saved while the castle is changing its decorations, under the loading sign, may come back with some of them wrong. *Refresh the decorations*, on the page Settings
  of the configuration menu, puts them right.
- Without powerofthree's Papyrus Extender the glass of the empty places is an opaque pale stone.

[Unreleased]: https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/compare/v0.2.0...HEAD
[0.2.0]: https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/releases/tag/v0.1.0
