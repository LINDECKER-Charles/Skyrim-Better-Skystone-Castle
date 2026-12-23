using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Which quests mark an item as theirs, so that the player cannot drop it: read in the plugins of the game. A quest marks what one of its aliases holds. The alias
/// says so by itself when it creates the item, or when it names the one that lies somewhere; one that is only found once the quest runs cannot be told.</summary>
sealed class QuestMarks
{
    readonly ILookup<FormKey, FormKey> quests;
    readonly ILookup<FormKey, FormKey> named;

    /// <param name="masters">In load order.</param>
    public QuestMarks(IReadOnlyList<ISkyrimModGetter> masters, IReadOnlySet<FormKey> items)
    {
        var all = masters.SelectMany(m => m.Quests).GroupBy(q => q.FormKey).Select(g => g.Last()).ToList();
        var marking = all.SelectMany(q => q.Aliases.Where(a => a.Flags?.HasFlag(QuestAlias.Flag.QuestObject) == true).Select(a => (Quest: q.FormKey, Alias: a))).ToList();
        var wanted = marking.Where(m => !m.Alias.ForcedReference.IsNull).Select(m => m.Alias.ForcedReference.FormKey).ToHashSet();
        var placed = new Dictionary<FormKey, FormKey>();
        foreach (var reference in masters.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()))
            if (wanted.Contains(reference.FormKey) && items.Contains(reference.Base.FormKey)) placed[reference.FormKey] = reference.Base.FormKey;
        quests = marking.SelectMany(m => new[] { m.Alias.CreateReferenceToObject?.Object.FormKey, placed.TryGetValue(m.Alias.ForcedReference.FormKey, out var item) ? item : null }
            .Where(i => i is { } found && items.Contains(found)).Select(i => (Item: i.Value, m.Quest))).Distinct().ToLookup(m => m.Item, m => m.Quest);
        named = all.SelectMany(q => q.EnumerateFormLinks().Select(l => l.FormKey).Where(items.Contains).Distinct().Select(i => (Item: i, Quest: q.FormKey))).ToLookup(m => m.Item, m => m.Quest);
    }

    /// <param name="known">The catalogue says that a quest holds the item: when no alias tells which one, every quest that names it does.</param>
    /// <returns>Null for an item that no quest marks; no quest for one that is marked by nobody knows which.</returns>
    public IReadOnlyList<FormKey> Of(FormKey item, bool known) =>
        quests[item].Any() ? quests[item].ToList() : known ? named[item].ToList() : null;
}
