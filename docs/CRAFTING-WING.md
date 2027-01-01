# Crafting wing

![The eight rooms of the crafting wing](images/crafting-wing.jpg)

The **Skystone Crafting Wing** is a new area behind the double door at the back of the Skystone Armory, in the axis of its entrance. A domed
rotunda holds the sorting cart; a second one, to the west, is the enchanting tower; six vaulted rooms of different sizes open off them and
off the halls, each with its stations, its containers and a merchant, and a cheese cellar opens off the kitchen. It replaces the
[old workshop](#the-old-workshop) of the armory.

The **door** is the load door of Castle Volkihar (`CasExFreeLgDoorLoad01`) in the wall made for it, under the arch where a fireplace stood.
A large ruin brazier burns on each side and the castle's red shield hangs above, so that it is seen from the arrival point. Before, a
small door stood on the west wall by the entrance: the bench of the castle is back there. In an older save, `BSC_Fixture` moves the
door to its new place when the armory loads.
The kitchen cooks over an arched hearth of Solitude with a spit; the smithy has its own hearth on the east wall, where log fires burn
(`FXfireWithEmbersLogs01`), as in the hall of Skystone Castle; the braziers of the forge burn inside their bowl. Not tested in game.

**Drop everything into the sorting cart and close it: each item goes to the container that keeps its kind.**

Requires [SKSE64](mods/skse64.md). Seen in game by the author on 2027-01-01, on a save of 1.0.1: the rooms, the merchants at their stalls and the [fence](#how-the-fence-works).

## Rooms

The wing was [rebuilt](#the-rebuild-of-the-wing) after 1.0.1: the hub was large and empty, the rooms small and crowded, and the alchemy lab and the
enchanter stood in the middle of their rooms. Each room now has the shape its trade needs, its stations stand against a wall or in a bay of
their own, and its containers line the walls, facing into the room.

| Room | Shape | Stations | Containers | Merchant |
|---|---|---|---|---|
| Sorting (middle) | Domed rotunda with a balcony ring, the cart in the middle | - | The sorting cart | - |
| Enchanting (blue, west) | Domed rotunda, like the sorting hall, with two dead-end niches | Arcane enchanter, staff enchanter | Soul Gems, Enchanted Weapons, Enchanted Armor, Enchanted Clothing and Jewelry, Staves, Scrolls, one bookcase of spell tomes per school (Alteration, Conjuration, Destruction, Illusion, Restoration), Other Spell Tomes | Ilmarwen, spells and soul gems |
| Alchemy (green, north-west) | Vaulted, 3 bays by 2 | Alchemy lab | Ingredients, Healing, Magicka, Stamina and Other Potions, Poisons, Recipes | Thalorin, apothecary |
| Kitchen (dark red, north) | Vaulted, 2 by 2, the hearth on its south wall | Cooking pot, oven | Cooking Ingredients, Prepared Meals, Drinks | Hrodvar, food and drinks |
| Cheese cellar (north, through the kitchen) | Vaulted, 2 by 2, racks along the walls | - | The 100 cheeses of [Additional Cheese](mods/additional-cheese.md), with its patch | - |
| Treasury and library (blue, north) | Vaulted, 3 by 3 | - | Gems, Jewelry, Clothing, Books and Notes, Keys and Tools, Miscellaneous | Mirabeth, general goods and jewelry |
| Smithy (red, east) | Vaulted, 3 by 3, the hearth on its east wall | Forge, smelter, tanning rack, anvil, wood chopping block | Ingots, Ores and Scrap Metal, Leather and Hides, Bones, Scales and Tusks, Building Materials | Gorzhak, blacksmith |
| Armory (black, north-east) | Vaulted gallery, 4 bays by 2 | Workbench, grindstone | One-Handed Weapons, Two-Handed Weapons, Bows and Crossbows, Arrows and Bolts, Light Armor, Heavy Armor, Shields | Cassida, weapons, armor and arrows |

The walls are the Dawnguard kit of Castle Volkihar, as before. The rooms and their dressing are written by `WingWriter` from
`tools/works/layouts/wing/` (`shell.json` for the walls, `rooms/<room>.json` for each room, `refit.json` for the containers, stations, registers
and merchants that keep their FormIDs): see [`tools/works`](../tools/works/README.md).

## In game

- **Sorting cart**: in the middle of the sorting rotunda, it can be walked around. Sorting starts when it is closed, and a message gives the number of
  items. The cart cannot be opened while it works. While it does, [a few goods rise out of the heap](#what-shows-while-it-sorts).
- **Containers** show what they hold, so that nobody has to read their name: swords in a basket, red potions on a shelf, a rack of
  staves, crates of ore. They are ordinary containers with no respawn flag, and can be filled and emptied by hand. What they show is
  only their look: it does not change with the content.
- **Books and Notes** is the whole library: every bookcase of the corner opens the same storage. One of them is the container, where it always was with what it holds, and the others
  open it for the player. The cart, the register and the Great Library know that one only.
- **Register** on each counter: *Hand me the materials* gives everything the room's crafts need, *Put the materials back* sends
  what is left to its containers. The stations themselves only see what the player carries.
  Every piece of those kinds that the player carries goes back, not only what was lent. Gold is never taken. A stolen material stays stolen in
  both directions: up to 1.0.1, handing it over made it clean.
- **Fence**: Zhan'dari is [hired](CASTLE-WORKS.md#merchants-of-the-crafting-wing) as the merchants are, for 2,000 gold, with the contract beside the
  ledger on the clerk's table of the sorting rotunda, south-east; he is not there before. Then, for 1,000 gold each time, everything in the bins of the sorting
  cart and every stolen piece in the player's packs comes back clean, with its enchantment, temper and count. When the bins are empty and
  nothing on the player is stolen he says so and takes nothing; goods in the bins are paid for even when none was stolen, since the game
  does not say which are. A player who cannot pay keeps everything as it was. He refuses while the cart sorts. A quest item stays stolen
  where it is; on the player, he says how many. See [How the fence works](#how-the-fence-works).
- **Books**: the register of the [Great Library](BOOKS.md) takes the papers and books of *Books and Notes* and of the recipes, with the copies in excess for its spare books. From the bookcases of spell tomes it only takes one of each title that it misses.
- **Merchants** are [hired](CASTLE-WORKS.md#merchants-of-the-crafting-wing) with the contract on their counter. They trade at any hour. Their stock uses the vanilla merchant lists, chosen for the room: ingots, ores and leather at the
  smithy; weapons, armor and arrows at the armory; tomes, scrolls, soul gems, robes and staves at the enchanter; raw and cooked food at the
  kitchen; gems, jewelry and household goods at the treasury. The treasurer buys everything but keys and what is not for sale.
  The audit checks each list against its merchant's buy list and trade (`tools/audit/VendorChecks.cs`): an entry with nothing of either is
  refused. Almost everything passes; a few items of the vanilla lists do not and never show (spell tomes of the blacksmith's special loot,
  scrolls without the scroll keyword, some ingredients of the apothecary list).
  On a save where a merchant was already hired, the stock chest keeps what it held until it restocks (`iDaysToRespawnVendor`, 2 days in
  Skyrim.esm; load-order overrides not checked): judge the goods after that, or from the console `prid` on its `BSC_Stock<Room>Ref`, then
  `resetinventory`. Not tested.

## The old workshop

The workshop of the armory (main hall and three alcoves) becomes a weapon hall, so that there is only one place to craft.

- **Switched off**: forge, anvil, grindstone, smelter, tanning rack, wood chopping block, armor workbench, arcane enchanter,
  alchemy lab, their two lights, and the ingots, crate and sword around them. They are initially disabled, never deleted:
  clearing the flag in the Creation Kit brings a station back, once the decor in its place is moved.
- **In their place**: weapons on display, a weapon barrel and a dagger desk on the west side; a war table and maps on the east side.
- **The three alcoves are walled up** (room `ArmoryWorkshop` of `tools/works/layouts/rooms.json`): closed wall tiles of the same
  kit, the door of the wing in the middle, the one of the [Deep Armory](DEEP-ARMORY.md) in the west alcove, the red banners, posts
  and shields of the Dining Hall's north wall in the east one, and the mage and Talos statues. Always shown, whatever the decorations bought. What stood in the alcoves follows the marker of
  removed pieces, never deleted: the stations, three chests, a strong box, two satchels, soul gems and an iron helmet.
- **Untouched**: the merchant Elyna. The sorting cart does not look into the castle's containers.

In a save where the armory was already visited, the game may keep the old stations visible. Not tested.

## The rebuild of the wing

A save made in the wing of 1.0.1 or before meets new walls. What it keeps:

- **Containers, stations, registers and merchants** keep their FormIDs and what they hold. Each stands on its marker and `BSC_Fixture`
  brings it there, as before.
- **What lay about** (a sword dropped on the floor, a potion left on a table of the old rooms) may now be in a wall or over the void.
  [`BSC_WingMove`](../scripts/Source/BSC_WingMove.psc) carries it, once, to one place by the entrance of the sorting hall, and tells the player.
  A player who saved inside is first moved to that entrance, at the first load only (`Settled`).
  A piece that a script puts into a container leaves its reference in the room, **deleted**, and `Cell.GetNthRef` still gives it: moving that one pulls the piece out of its
  container, onto the floor, stolen. A test build did so on 2026-12-31. `BSC_LastVisit` leaves deleted references alone.
- **People in the wing** go to that entrance too, but the six merchants and the fence: each has a post, a marker at their stall (`BSC_<Merchant>Post`, `0F03C1` to `0F03C7`),
  and one package that keeps them there (`PostWriter`). The next load sends them to it once (`Posted`), wherever the player is. `DefaultStayAtEditorLocation`, which they had, means the
  place where the save first met them: in a save of 1.0.1, the game walked five of the six back to where their stalls used to be. The script looks people and posts up by
  FormID, as a save that already holds it keeps the properties it had; the audit checks numbers, places and packages. **A stall that moves once more needs a new marker.**
- **The decoration themes do not dress the wing yet**: their pieces were drawn for the old rooms and were taken out. An element bought for the
  wing shows nothing there until they are laid again.
- **Empty places of the cheese cellar** copy the glass of two templates of the wing (`BSC_WingPlainTemplateRef`, `BSC_WingGlassTemplateRef`),
  not those of the Collection Hall, which are not loaded here.

Not tested in game.

## How sorting works

[`BSC_SortChest`](../scripts/Source/BSC_SortChest.psc) holds a table of rules in four parallel arrays: form type, trait,
filter and container. Rules of one form type are contiguous and the first match wins. What no rule matches goes to
*Miscellaneous*.

- **Type**: weapon, armor, book, potion, ingredient, misc item and so on.
- **Trait**: what keywords do not say. Enchanted or not, school of a spell tome, kind of potion.
- **Filter**: a vanilla keyword, or one of the `BSC_Sort...` form lists where vanilla has no usable keyword (ores, building
  materials, cooking ingredients, soul gem fragments).

Items of other mods are sorted by the same rules, as far as they carry the vanilla keywords. A new container needs a record
and a rule, not a script change.

**Gear enchanted by the player** shares its base item with plain gear. The script takes out each plain piece to look for an
enchantment, which is slower. The property `InspectGear` turns this off.

A piece that a container drops belongs to that container, and so it was stolen once in its bin: up to 1.0.1 the cart marked plain
weapons and armor this way. Each piece now goes back to nobody before it is stored, unless a person or a faction owns it: stolen gear
stays stolen. The first time the cart is there with a later version, it cleans the gear of its bins once, in the bins where it is. A marked
piece the player has taken out of the wing is cleaned by putting it in the cart once. Not tested in game yet.

## How the fence works

[`BSC_Fence`](../scripts/Source/BSC_Fence.psc) is on the placed NPC; talking to him opens a menu, as with the waitresses. It reads the bins
from the cart's `RuleBins` and `OtherBin` at each visit, so a bin added later is cleaned too, and each bin once.

- **Two sources**: `RemoveAllStolenItems` moves the player's stolen pieces into `BSC_FenceHoldRef`, a chest under the floor; then each bin, and the cart itself,
  is emptied into it at once, but for its quest items. What is in the hold goes back clean before the next source.
- **Gear, soul gems and what is alone of its kind** come out of the hold one at a time, as references: each loses its owner, person or faction, and goes back with what it
  carries, its enchantment, its temper or its soul. A piece the game does not let go of, a quest item, goes back as it was, and he says how many.
- **Heaps of plain goods** carry nothing of their own: as many new ones take their place, given before the old ones are taken away.
- **What the player wore** of the stolen pieces is put on again. With two of the same item, one tempered, it may be the other one. Favorites are lost on those pieces.
- **What the game does not do**, read in two saves made right before and after a paid visit on 2026-12-31: `RemoveAllItems` with `abKeepOwnership` False keeps every
  owner, `RemoveAllStolenItems` finds nothing in a container that is not a person, and of two pieces of two owners let go of together one comes back stolen.
- **Time**: about 45 seconds for bins of 316 kinds and 2,287 pieces, by the count of [`ScriptTime`](../tools/tests/ScriptTime.cs). He says to stay in the wing until he is done.
- **The price** is taken at the end, once, if the bins held anything or a stolen piece of the player came out clean. The log gets one line,
  `BSC_Fence: <kinds> kinds of goods from the bins, <count> stolen pieces from the player, <kept> kept`.

- **The gold is checked first**: nothing moves for a player who cannot pay.
- **A visit cut short** by a loaded game leaves pieces in the hold: the next visit gives them back, stolen, to where they came from.
- **Fee**: the property `Fee` of `BSC_FenceRef`, written from `tools/works/layouts/wing/fence.json`. It does not follow the
  [price level](CASTLE-WORKS.md), as other repeated services.
- **He stays at his post**, as [the merchants do](#the-rebuild-of-the-wing): out of the paths and out of the squares where `BSC_WingMove` lays things.
- **Hire**: `BSC_FenceRef` starts disabled; `BSC_MerchantFenceRef` (`BSC_Merchant`, the contract on his table) enables him once paid for, as for the six
  merchants. `BSC_WorksQuest` does not list him: a save keeps the list of merchants it was made with, so `BSC_LaterMerchants` (`0F000C`) does.
  A test save where he was already there loses him until he is hired: no published version had him.

## What shows while it sorts

A sack, a sword, an ingot, a potion, a pelt and a shield rise from the cart one after another, turn around it in a gleam of golden sparks and fade, each with the noise it makes when it is picked up. When the
last one is gone a crate falls shut: the sorting is over. The registers and the book return close like a book. None of it stops the player: nothing collides, nothing can be taken, no key is locked and no message is covered.

[`BSC_SortShow`](../scripts/Source/BSC_SortShow.psc) runs it, and the other places that sort have theirs: the book return of the Great Library, and the registers at the entrance of the Collection Hall and of the
Deep Armory. The script of the place calls `BSC_SortShow.Play(<place>)` when it begins and `BSC_SortShow.End(<place>)` when it is done; both return at once, and the sorting never waits for the show.

- **Duration**: at least two seconds, and eleven at most if `End` never comes; the last goods then take three more to fade. A long sorting calls `Play` again as it goes, which makes the show last with it.
- **It takes care of itself**: nothing starts unless the player is in the room, and leaving the room puts all the goods away. A show saved halfway goes on and ends once the save is loaded.
- **[Levels of detail](CASTLE-WORKS.md#levels-of-detail)**: half of the goods at level 2, the noises alone at level 3. At rest the goods are disabled and cost nothing.
- **To add a place**: a number in `BSC_SortShow`, and its line in `tools/works/SortShowWriter.cs`: what the goods come out of, how far they swing, which ones, and what closes at the end
  (`Ends`). The audit wants a show over each place that sorts, and a sound at its end.
- **The goods** are recipes in `assets/meshes/BSC/Show`, made of models of the base game, without collision.

## The models of the containers

The base game has no basket of swords and no shelf of red potions. Each container is a recipe in `assets/containers`: models of the base game, each at
its place. [`tools/containers`](../tools/containers/README.md) merges them into one model, so the player points at one thing. No asset of another mod is
used. The built models are never versioned, but the mod needs them: they go into the released archive.

A merged model hides what is wrong inside it: 0.4.2 had a cuirass upside down and helmets that looked at the wall. `assets/fronts.json` says where the front and the top of
each piece of armor are, and [a recipe that turns one the wrong way is refused](../tools/containers/README.md#fronts).

The cooking pot of the game hangs 42 units in front of its own origin, where the cook stands. The hearth and its fire are under the pot, not under the origin, and a spit
(`Spit01`) goes through its hook: move the four together. The hearth is the campfire of the game (`Campfire01Off`) at 0.4, the size of the pot; the flames, at 0.24, end
under the soup.

The recipe `HubFloor` replaces the middle floor piece of the kit, which in the base game is one solid block: an invisible wall that kept the player
away from the sorting chest of the old hub. Two of them remain, in the library and in the smithy.

## Limits

- The show of the sorting was never seen in game: its script was only simulated, and its goods drawn.
- The fence cleaned everything stolen that the author carried and kept there on 2027-01-01; the rest was only simulated (`tools/tests/FenceScriptTests.cs`), on what two saves show of the game. That a piece let go of alone comes back clean was seen in a save, for the
  player's packs and for the gear of the bins. To check in game: heaps, the gear put on again, a stolen quest item. The castle's other chests (library, vaults, patch chests) are not cleaned.
- The look was seen in one visit, and is checked in renders and by [`tools/scenery`](../tools/scenery/README.md), which finds the pieces that float, show their back or cannot be reached, and the rules were only simulated over the 9,197 items (378 keys included) of the game and Skystone Castle. [`tools/test.ps1`](WORKFLOW.md#tests) replays them and checks where 32 known items land.
- The navigation mesh is written by [`tools/navmesh`](../tools/navmesh/README.md): followers can come in, and a merchant who was moved walks back to their counter. Not seen in game yet.
- The sorting cart is separate from [General Stores](mods/general-stores.md), whose home patch may add a chest to the armory. Neither feeds
  the other.
- An ingot of another mod lands in *Ingots*, and so does its ore: both usually carry the same vanilla keyword.
- A potion that restores several attributes is filed under its costliest effect.
- Food that is raw but that no vanilla recipe uses may land in *Prepared Meals*.

## Records

New records start at FormID `010000`; the Collection Hall uses the range below. The wing overrides 28 records of Skystone
Castle, all in the armory: the cell, the bench `B256F7` that stood where the door is, and the 26 references of the old workshop.
The 27 references only gain the *Initially Disabled* flag.

A container stands on an `XMarkerHeading` it is linked to. A save keeps a container where it first met it: `BSC_Fixture` brings it back to its marker.
**In the Creation Kit, move the marker along with the container**, or the container returns to it.

**Keep the wing away from the origin of its cell.** It is drawn around (8192, 8192, 0) for the same reason as the
[Collection Hall](mods/collections.md): traps of another plugin seem to stay loaded near the origin of every cell.

| Record | Role |
|---|---|
| `BSC_CraftingWing` | The cell, with the lighting of the armory |
| `BSC_SortChestRef` | The sorting cart and its rules |
| `BSC_ShowCart`, `BSC_ShowCart_<Good>` | What runs the show over the cart, `0F0340`, and its goods, initially disabled |
| `BSC_ShowCart_Closing`, `BSC_ClosingLid`, `BSC_ClosingCover` | The sound that ends a show, whose number is the one of the place plus `10` (`0F0350` for the cart), and the two that they play |
| `BSC_Bin<Kind>`, `BSC_Bin<Kind>Ref` | A container and its placed reference |
| `BSC_BooksShelf`, `BSC_BooksShelf<N>Ref` | The other bookcases of the library: the model of `BSC_BinBooks`, and `BSC_RegisterStand` that opens `BSC_BinBooksRef` |
| `BSC_HubFloor` | Middle floor and ceiling piece of the kit, without the solid block of the base game |
| `BSC_WingMove` | Carries once what lay about in the wing of 1.0.1 to the entrance of the sorting hall, `0F03C0` |
| `BSC_<Merchant>Post`, `BSC_PackStay<Merchant>` | Where each merchant and the fence stand, `0F03C1` to `0F03C7`, and the package that keeps them there |
| `BSC_WingPlainTemplateRef`, `BSC_WingGlassTemplateRef` | The two templates whose glass the empty places of the cheese cellar copy |
| `BSC_Sort<Kind>` | Form lists used as filters |
| `BSC_Register<Room>Ref`, `BSC_Lent<Room>` | Register, and the list of what it lent (empty in the plugin, filled during play) |
| `BSC_Vendor<Room>`, `BSC_Stock<Room>Ref` | Vendor faction, and its stock chest under the floor |
| `BSC_NpcFence`, `BSC_FenceRef` | The fence and where he stands, by the clerk's table of the sorting rotunda |
| `BSC_FenceHold`, `BSC_FenceHoldRef` | The chest under the floor where the goods wait while he works |
| `BSC_MenuFence`, `BSC_Fence<Message>` | His menu and what he says |

**Never delete a container or the sorting cart in the Creation Kit**: the rules point to them. Move them instead.
