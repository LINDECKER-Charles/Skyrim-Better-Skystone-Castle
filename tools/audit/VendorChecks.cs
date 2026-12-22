using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Vendor factions of our plugins: the buy/sell list decides what the merchant trades, its stock included. A list of
/// exclusions only means something with "Buy/Sell Everything Not In List"; and an item of the stock that the list refuses never shows.
/// An entry of the stock that gives nothing the list accepts is of another trade; refused items of an entry that also gives accepted ones are
/// only noted: Skyrim.esm leaves some items of its own merchant lists without the keyword of their trade (scrolls, ingredients).
/// The list says what the merchant may trade, not what fits the room: a list of exclusions lets any goods through. So each entry of the stock
/// must also give something of the trade of the room, told by the container that the sorting chest gives each item.</summary>
static class VendorChecks
{
    /// Trade of each merchant of the crafting wing, by the end of the EditorID of their vendor faction: the containers (BSC_Bin...Ref) of what
    /// they sell, as the Merchant column of docs/CRAFTING-WING.md says. Wider than the containers of their room: like the merchants of the
    /// game, the armorer sells enchanted weapons and armor, the treasurer enchanted jewelry, the apothecary salt.
    static readonly Dictionary<string, string[]> Goods = new()
    {
        ["Enchanting"] = ["SoulGems", "EnchantedClothing", "Clothing", "Staves", "Scrolls",
            "TomesAlteration", "TomesConjuration", "TomesDestruction", "TomesIllusion", "TomesRestoration", "TomesOther"],
        ["Alchemy"] = ["Ingredients", "PotionsHealth", "PotionsMagicka", "PotionsStamina", "PotionsOther", "Poisons", "Recipes", "FoodRaw"],
        ["Smithy"] = ["Ingots", "Ores", "Leather", "AnimalParts", "Building"],
        ["Armory"] = ["OneHanded", "TwoHanded", "Bows", "Ammo", "LightArmor", "HeavyArmor", "Shields", "EnchantedWeapons", "EnchantedArmor"],
        ["Kitchen"] = ["FoodRaw", "FoodMeals", "Drinks"],
        ["Treasury"] = ["Gems", "Jewelry", "EnchantedClothing", "Clothing", "Books", "Tools", "Misc"],
    };

    /// Keywords that only a list of exclusions holds: VendorNoSale, VendorItemKey.
    static readonly HashSet<FormKey> Exclusions = new() { FormKey.Factory("0FF9FB:Skyrim.esm"), FormKey.Factory("0914EF:Skyrim.esm") };

    /// The money of the merchant, not something for sale.
    static readonly FormKey Gold = FormKey.Factory("00000F:Skyrim.esm");

    const int Shown = 8;

    public static void Run(PluginSet plugins, Report report)
    {
        var vendors = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IFactionGetter>()).Select(f => f.FormKey).Distinct()
            .Select(k => plugins.Links.Resolve<IFactionGetter>(k)).Where(f => f.Flags.HasFlag(Faction.FactionFlag.Vendor)).ToList();
        var chests = plugins.Records.Values.OfType<IPlacedObjectGetter>().Select(r => r.Script("BSC_SortChest")).Where(c => c != null).ToList();
        // Without a single sorting chest, the sorting check says so.
        var sorting = chests.Count == 1 ? new SortingRules(chests[0], plugins.Links) : null;
        foreach (var vendor in vendors) Check(plugins, vendor, sorting, report);
        report.Note($"{vendors.Count} vendor factions");
    }

    static void Check(PluginSet plugins, IFactionGetter vendor, SortingRules sorting, Report report)
    {
        string room = Goods.Keys.SingleOrDefault(r => vendor.EditorID == "BSC_Vendor" + r);
        if (room == null) report.Problem($"{vendor}: a vendor of no room of the wing, whose goods cannot be checked against its trade (VendorChecks.Goods)");
        var list = plugins.Links.TryResolve<IFormListGetter>(vendor.VendorBuySellList.FormKey, out var known) ? known : null;
        var listed = list?.Items.Select(i => i.FormKey).ToHashSet() ?? new HashSet<FormKey>();
        bool everythingElse = vendor.VendorValues?.NotSellBuy ?? false;
        string listName = list?.EditorID ?? "no list";
        if (!everythingElse && listed.All(Exclusions.Contains))
            report.Problem($"{vendor}: its buy/sell list {listName} only excludes, and \"Buy/Sell Everything Not In List\" is not set: the merchant trades nothing");

        if (!plugins.Links.TryResolve<IPlacedObjectGetter>(vendor.MerchantContainer.FormKey, out var chest)
            || !plugins.Links.TryResolve<IContainerGetter>(chest.Base.FormKey, out var container))
        {
            report.Problem($"{vendor}: its merchant container is not a placed container");
            return;
        }

        bool Trades(IItemGetter item) => (listed.Contains(item.FormKey) || KeywordsOf(item).Any(listed.Contains)) != everythingElse;
        string rule = listName + (everythingElse ? " (everything not in it)" : "");
        foreach (var entry in container.Items ?? Array.Empty<IContainerEntryGetter>())
        {
            var items = Resolve(plugins, entry.Item.Item.FormKey, new HashSet<FormKey>()).Where(i => i.FormKey != Gold).DistinctBy(i => i.FormKey).ToList();
            string source = plugins.Links.TryResolve<IItemGetter>(entry.Item.Item.FormKey, out var given) ? given.EditorID : entry.Item.Item.FormKey.ToString();
            if (room != null && sorting != null) CheckRoom(plugins, vendor, room, sorting, $"{source} in {container.EditorID}", items, report);
            var refused = items.Where(i => !Trades(i)).Select(i => i.EditorID ?? i.FormKey.ToString()).Order().ToList();
            if (refused.Count == 0) continue;
            string text = $"{vendor}: {source} in {container.EditorID}, {refused.Count} of {items.Count} item(s) fail {rule}: " +
                string.Join(", ", refused.Take(Shown)) + (refused.Count > Shown ? $" and {refused.Count - Shown} more" : "");
            // Part of a list of the game: items that the game itself left without the keyword of their trade, at every merchant of it.
            if (refused.Count == items.Count) report.Problem(text);
            else report.Note("  never shown: " + text);
        }
    }

    /// An entry of which nothing is of the trade of the room belongs to another merchant; a few stray items are only noted.
    static void CheckRoom(PluginSet plugins, IFactionGetter vendor, string room, SortingRules sorting, string entry, IReadOnlyList<IItemGetter> items, Report report)
    {
        var elsewhere = items.Select(i => (Item: i, Bin: BinOf(plugins, sorting, i))).Where(i => !Goods[room].Contains(i.Bin)).ToList();
        if (elsewhere.Count == 0) return;
        string text = $"{vendor}: {entry}, {elsewhere.Count} of {items.Count} item(s) out of the trade of the {room}: " +
            string.Join(", ", elsewhere.Select(i => $"{i.Item.EditorID ?? i.Item.FormKey.ToString()} ({i.Bin})").Order().Take(Shown)) + (elsewhere.Count > Shown ? $" and {elsewhere.Count - Shown} more" : "");
        if (elsewhere.Count == items.Count) report.Problem(text);
        else report.Note("  out of the trade: " + text);
    }

    /// The container that the sorting chest gives the item, without BSC_Bin and Ref.
    static string BinOf(PluginSet plugins, SortingRules sorting, IItemGetter item)
    {
        var bin = sorting.BinOf(item);
        string name = plugins.Records.TryGetValue(bin, out var record) ? record.EditorID : null;
        return name != null && name.StartsWith("BSC_Bin") && name.EndsWith("Ref") ? name["BSC_Bin".Length..^"Ref".Length] : bin.ToString();
    }

    /// <summary>Every item that the entry can give, through its leveled lists, at any level.</summary>
    static IEnumerable<IItemGetter> Resolve(PluginSet plugins, FormKey key, HashSet<FormKey> seen)
    {
        if (!seen.Add(key) || !plugins.Links.TryResolve<IItemGetter>(key, out var item)) yield break;
        if (item is not ILeveledItemGetter leveled)
        {
            yield return item;
            yield break;
        }
        foreach (var entry in leveled.Entries ?? Array.Empty<ILeveledItemEntryGetter>())
            if (entry.Data != null)
                foreach (var found in Resolve(plugins, entry.Data.Reference.FormKey, seen)) yield return found;
    }

    static IEnumerable<FormKey> KeywordsOf(IItemGetter item) =>
        item is IKeywordedGetter<IKeywordGetter> { Keywords: { } keywords } ? keywords.Select(k => k.FormKey) : Enumerable.Empty<FormKey>();
}
