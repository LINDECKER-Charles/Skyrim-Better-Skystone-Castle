using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Vendor factions of our plugins: the buy/sell list decides what the merchant trades, its stock included. A list of
/// exclusions only means something with "Buy/Sell Everything Not In List"; and an item of the stock that the list refuses never shows.
/// An entry of the stock that gives nothing the list accepts is of another trade; refused items of an entry that also gives accepted ones are
/// only noted: Skyrim.esm leaves some items of its own merchant lists without the keyword of their trade (scrolls, ingredients).</summary>
static class VendorChecks
{
    /// Keywords that only a list of exclusions holds: VendorNoSale, VendorItemKey.
    static readonly HashSet<FormKey> Exclusions = new() { FormKey.Factory("0FF9FB:Skyrim.esm"), FormKey.Factory("0914EF:Skyrim.esm") };

    /// The money of the merchant, not something for sale.
    static readonly FormKey Gold = FormKey.Factory("00000F:Skyrim.esm");

    const int Shown = 8;

    public static void Run(PluginSet plugins, Report report)
    {
        var vendors = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IFactionGetter>()).Select(f => f.FormKey).Distinct()
            .Select(k => plugins.Links.Resolve<IFactionGetter>(k)).Where(f => f.Flags.HasFlag(Faction.FactionFlag.Vendor)).ToList();
        foreach (var vendor in vendors) Check(plugins, vendor, report);
        report.Note($"{vendors.Count} vendor factions");
    }

    static void Check(PluginSet plugins, IFactionGetter vendor, Report report)
    {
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
            var refused = items.Where(i => !Trades(i)).Select(i => i.EditorID ?? i.FormKey.ToString()).Order().ToList();
            if (refused.Count == 0) continue;
            string source = plugins.Links.TryResolve<IItemGetter>(entry.Item.Item.FormKey, out var given) ? given.EditorID : entry.Item.Item.FormKey.ToString();
            string text = $"{vendor}: {source} in {container.EditorID}, {refused.Count} of {items.Count} item(s) fail {rule}: " +
                string.Join(", ", refused.Take(Shown)) + (refused.Count > Shown ? $" and {refused.Count - Shown} more" : "");
            // Part of a list of the game: items that the game itself left without the keyword of their trade, at every merchant of it.
            if (refused.Count == items.Count) report.Problem(text);
            else report.Note("  never shown: " + text);
        }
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
