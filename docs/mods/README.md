# Integrated mods

One file per mod that Better Skystone Castle requires, patches or draws on: `docs/mods/<slug>.md`. We aggregate rather than
reinvent, and this is where each author is credited. A mod is never bundled unless its permissions explicitly allow it
(see [`../nexus/permissions.md`](../nexus/permissions.md), where each page needs a matching row).

## Index

| Mod | Author | Role | Status |
|---|---|---|---|
| [Skystone Castle SE](skystone-castle.md) | Lazz | Base mod, required master | required |
| [General Stores](general-stores.md) | Harvey2112, Draco1122 | Auto-sorting storage, not used by the crafting wing | candidate |
| [More Colorful Collectibles](more-colorful-collectibles.md) | Mentha | Collection patch `BetterSkystoneCastle-MoreColorfulCollectibles.esp` | integrated |
| [HP Lovecraft Books (SSE)](lovecraft-books.md) | stabtown (uploaded by DanielKelly1978) | Collection patch `BetterSkystoneCastle-LovecraftBooks.esp` | integrated |
| [World of Ducky](world-of-ducky.md) | treboy and dae (uploaded by daedaddy) | Collection patch `BetterSkystoneCastle-WorldOfDucky.esp` | integrated |
| [Golden Egg Treasure Hunt SSE](golden-egg-treasure-hunt.md) | Kahjiit Raj (original), fiskin1 (SSE port) | Collection patch `BetterSkystoneCastle-GoldenEggs.esp` | integrated |
| [Additional Hearthfire Dolls](additional-hearthfire-dolls.md) | Kelretu | Collection patch `BetterSkystoneCastle-HearthfireDolls.esp` | integrated |
| [Skyrim's Unique Treasures](skyrims-unique-treasures.md) | clintmich, Icecreamassassin, SirJesto | Collection patch `BetterSkystoneCastle-UniqueTreasures.esp` | integrated |
| [Skyshards](skyshards.md) | Deadmano | Collection patch `BetterSkystoneCastle-Skyshards.esp` | integrated |
| [BadGremlins Collection](badgremlins-collection.md) | BadGremlin | Collection patch `BetterSkystoneCastle-BadGremlins.esp` | integrated |
| [Immersive Stolen Goods](immersive-stolen-goods.md) | Skyward | Collection patch `BetterSkystoneCastle-StolenGoods.esp` | integrated |
| [100 Demon Skulls](100-demon-skulls.md) | dwelker91 | Collection patch `BetterSkystoneCastle-DemonSkulls.esp` | integrated |
| [Additional Cheese](additional-cheese.md) | LINDECKER Charles | Collection patch `BetterSkystoneCastle-AdditionalCheese.esp`, in the cheese cellar of the crafting wing | integrated |
| [Diziet's Player Home Bath Undressing](diziet-bath-undressing.md) | diziet | Patch `BetterSkystoneCastle-BathUndressing.esp`: nobody undresses in the drained pools, nor twice in the bath of the Company Hall | integrated |
| [SKSE64](skse64.md) | SKSE team | Required by the [crafting wing](../CRAFTING-WING.md), by the [VIP Quarters](../HOUSEHOLD.md#vip-quarters) and by SkyUI | integrated |
| [SkyUI](skyui.md) | SkyUI team | Mod configuration menu, optional | integrated |
| [Nether's Follower Framework](nethers-follower-framework.md) | netherworks | Its followers can be sent to the VIP Quarters, optional | integrated |
| [Dracula's Castle](draculas-castle.md) | ayrasci - thedarkone1047 | Leo Belmont can be sent to the VIP Quarters, optional | integrated |
| [powerofthree's Papyrus Extender](papyrus-extender.md) | powerofthree | Glass of the empty places of the hall, optional | integrated |

The collection patches share one design: [`collections.md`](collections.md).

## Template

```markdown
# <Mod name>

| Field | Value |
|---|---|
| Author | <name> (<uploader account> if different) |
| Nexus | SSE <id> - <URL> |
| Version | <version checked> |
| Permissions | <quoted from the page, with the date checked>; ledger row: <link> |
| Role | required master / required runtime dependency / INI preset only / patch plugin |
| What we use | <features, records, scripts; "nothing of its files is shipped"> |
| Patch strategy | <require only / INI preset / our plugin overrides these records: FormKeys> |
| Compatibility | <game version, SKSE, conflicts, load order> |
| Credit text | <exact line for README and Nexus credits> |
| Status | candidate / decided / integrated / dropped, with the reason |

## Notes
<FormIDs, test results, open questions>
```
