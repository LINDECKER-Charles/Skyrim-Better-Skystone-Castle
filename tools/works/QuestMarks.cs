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

    static readonly FormKey Player = FormKey.Factory("000014:Skyrim.esm"), PlayerBase = FormKey.Factory("000007:Skyrim.esm");

    /// <summary>Which quests look for an item on the player without marking it: a line that is only said to who carries it, an objective that goes by it. Nothing in the game keeps such an
    /// item on him, and a quest that no longer finds it stops there.</summary>
    public static ILookup<FormKey, FormKey> Counted(IReadOnlyList<ISkyrimModGetter> masters, IReadOnlySet<FormKey> items)
    {
        var quests = masters.SelectMany(m => m.Quests).GroupBy(q => q.FormKey).ToDictionary(g => g.Key, g => g.Last());
        var found = new HashSet<(FormKey Item, FormKey Quest)>();
        foreach (var topic in masters.SelectMany(m => m.DialogTopics)) Look(topic.Quest.FormKey, topic.Responses.SelectMany(r => r.Conditions), Asks);
        foreach (var scene in masters.SelectMany(m => m.Scenes)) Look(scene.Quest.FormKey, scene.Conditions.Concat(scene.Phases.SelectMany(p => p.StartConditions.Concat(p.CompletionConditions))), Asks);
        foreach (var quest in quests.Values)
        {
            var targets = quest.Objectives.SelectMany(o => o.Targets).SelectMany(t => t.Conditions).ToList();
            Look(quest.FormKey, targets.Concat(quest.DialogConditions).Concat(quest.EventConditions).Concat(quest.Aliases.SelectMany(a => a.Conditions)).Concat(quest.Stages.SelectMany(s => s.LogEntries).SelectMany(l => l.Conditions)), Asks);
        }
        // An objective that goes once he has it says the same, unless a line of another quest already does.
        var told = found.Select(f => f.Item).ToHashSet();
        foreach (var quest in quests.Values)
            Look(quest.FormKey, quest.Objectives.SelectMany(o => o.Targets).SelectMany(t => t.Conditions).Where(c => c.Data is IGetItemCountConditionDataGetter data && !told.Contains(data.ItemOrList.Link.FormKey)), c => !Asks(c));
        return found.ToLookup(f => f.Item, f => f.Quest);

        void Look(FormKey quest, IEnumerable<IConditionGetter> conditions, Func<IConditionFloatGetter, bool> says)
        {
            if (!quests.TryGetValue(quest, out var asking)) return;
            foreach (var condition in conditions.OfType<IConditionFloatGetter>())
                if (condition.Data is IGetItemCountConditionDataGetter data && items.Contains(data.ItemOrList.Link.FormKey) && IsPlayer(asking, data) && says(condition)) found.Add((data.ItemOrList.Link.FormKey, quest));
        }

        static bool Asks(IConditionFloatGetter condition) => condition.CompareOperator switch
        {
            CompareOperator.EqualTo or CompareOperator.GreaterThanOrEqualTo => condition.ComparisonValue >= 1,
            CompareOperator.GreaterThan => condition.ComparisonValue >= 0,
            CompareOperator.NotEqualTo => condition.ComparisonValue == 0,
            _ => false,
        };

        // Whoever speaks to someone speaks to the player.
        static bool IsPlayer(IQuestGetter quest, IConditionDataGetter data) => data.RunOnType switch
        {
            Condition.RunOnType.Reference => data.Reference.FormKey == Player,
            Condition.RunOnType.Target => true,
            Condition.RunOnType.QuestAlias => quest.Aliases.FirstOrDefault(a => a.ID == data.RunOnTypeIndex) is { } alias && (alias.ForcedReference.FormKey == Player || alias.UniqueActor.FormKey == PlayerBase),
            _ => false,
        };
    }

    /// <summary>For each item that a quest marks, that quest: how the scripts tell without Papyrus Extender (<c>BSC_QuestItems</c>). No list twice: items of the same quests share theirs.</summary>
    /// <param name="list">The list that the scripts look up.</param>
    /// <param name="name">Whose items: Unique, Library.</param>
    /// <param name="marks">As <see cref="Of"/>.</param>
    public static void WriteGuards(PluginBuilder plugin, FormKey list, string name, IEnumerable<FormKey> items, Func<FormKey, IReadOnlyList<FormKey>> marks)
    {
        var marked = items.Select(f => (Record: f, Quests: marks(f))).Where(m => m.Quests != null)
            .GroupBy(m => string.Join("+", m.Quests.Select(q => q.ToString()).Order(StringComparer.Ordinal))).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        plugin.FormList(list, $"BSC_{name}QuestItems", marked.SelectMany((g, i) =>
            g.Select(m => m.Record).Prepend(plugin.FormList($"{name}Guard:" + (g.Key == "" ? "unknown" : g.Key), $"BSC_{name}Guard_{i}", g.First().Quests))));
    }
}
