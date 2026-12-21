# Crafting wing

The **Skystone Crafting Wing** is a new area behind a door on the west wall of the Skystone Armory entrance. A central hall
holds one sorting chest; six rooms around it each have their stations, their containers and a merchant.

**Drop everything into the sorting chest and close it: each item goes to the container that keeps its kind.**

Requires [SKSE64](mods/skse64.md). Not tested in game yet.

## Rooms

| Room | Stations | Containers | Merchant |
|---|---|---|---|
| Enchanting (blue banners, west) | Arcane enchanter, staff enchanter | Soul Gems, Enchanted Weapons, Enchanted Armor, Enchanted Clothing and Jewelry, Staves, Scrolls, one bookcase of spell tomes per school (Alteration, Conjuration, Destruction, Illusion, Restoration), Other Spell Tomes | Ilmarwen, spells and soul gems |
| Alchemy (green, west) | Alchemy lab | Ingredients, Healing, Magicka, Stamina and Other Potions, Poisons, Recipes | Thalorin, apothecary |
| Smithy (red, east) | Forge, smelter, tanning rack, anvil | Ingots, Ores and Scrap Metal, Leather and Hides, Bones, Scales and Tusks, Building Materials | Gorzhak, blacksmith |
| Armory (black, east) | Workbench, grindstone | One-Handed Weapons, Two-Handed Weapons, Bows and Crossbows, Arrows and Bolts, Light Armor, Heavy Armor, Shields | Cassida, weapons, armor and arrows |
| Kitchen (dark red, north) | Cooking pot, oven | Cooking Ingredients, Prepared Meals, Drinks | Hrodvar, food and drinks |
| Treasury and library (blue, north) | - | Gems, Jewelry, Clothing, Books and Notes, Keys and Tools, Miscellaneous | Mirabeth, general goods and jewelry |

## In game

- **Sorting chest**: sorting starts when the chest is closed, and a message gives the number of items. The chest cannot be opened
  while it works.
- **Containers** are ordinary containers with no respawn flag. They can be filled and emptied by hand.
- **Register** on each counter: *Hand me the materials* gives everything the room's crafts need, *Put the materials back* sends
  what is left to its containers. The stations themselves only see what the player carries.
  Every piece of those kinds that the player carries goes back, not only what was lent. Gold is never taken.
- **Merchants** are [hired](CASTLE-WORKS.md#merchants) with the contract on their counter. They trade at any hour. Their stock uses the vanilla merchant lists.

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

## Limits

- Not tested in game: the rules were only simulated over the 9,197 items (378 keys included) of the game and Skystone Castle.
- **No navmesh**: merchants stand behind their counter, and followers cannot walk in the wing until one is made in the Creation Kit.
- The sorting chest is separate from [General Stores](mods/general-stores.md), whose home patch may add a chest to the armory. Neither feeds
  the other.
- An ingot of another mod lands in *Ingots*, and so does its ore: both usually carry the same vanilla keyword.
- A potion that restores several attributes is filed under its costliest effect.
- Food that is raw but that no vanilla recipe uses may land in *Prepared Meals*.

## Records

New records start at FormID `010000`; the Collection Hall uses the range below. The wing overrides two records of Skystone
Castle: the armory cell, and the bench `B256F7` that stood where the door is (initially disabled).

| Record | Role |
|---|---|
| `BSC_CraftingWing` | The cell, with the lighting of the armory |
| `BSC_SortChestRef` | The sorting chest and its rules |
| `BSC_Bin<Kind>`, `BSC_Bin<Kind>Ref` | A container and its placed reference |
| `BSC_Sort<Kind>` | Form lists used as filters |
| `BSC_Register<Room>Ref`, `BSC_Lent<Room>` | Register, and the list of what it lent (empty in the plugin, filled during play) |
| `BSC_Vendor<Room>`, `BSC_Stock<Room>Ref` | Vendor faction, and its stock chest under the floor |

**Never delete a container or the sorting chest in the Creation Kit**: the rules point to them. Move them instead.
