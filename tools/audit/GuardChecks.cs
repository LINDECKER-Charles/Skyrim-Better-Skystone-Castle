using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The lists by which the scripts tell what a quest still needs: without Papyrus Extender, they are all that keeps the item of a quest on the player.</summary>
static class GuardChecks
{
    /// <param name="list">Name of the list: quests, a FormList, then the records that they mark, and so on.</param>
    /// <param name="kept">What the registers and the shelves take.</param>
    public static void Run(PluginSet plugins, string list, IReadOnlyCollection<FormKey> kept, Report report)
    {
        var all = ListOf(plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == list)?.FormKey ?? FormKey.Null);
        foreach (var twice in all.GroupBy(i => i).Where(g => g.Count() > 1)) report.Problem($"{list} lists {twice.Key} twice: only its first group would be found");
        var guarded = new Dictionary<FormKey, IReadOnlyList<FormKey>>();
        IReadOnlyList<FormKey> quests = null;
        foreach (var entry in all)
            if (plugins.Links.TryResolve<IFormListGetter>(entry, out _))
            {
                quests = ListOf(entry);
                foreach (var other in quests.Where(q => !plugins.Links.TryResolve<IQuestGetter>(q, out _))) report.Problem($"{list}: {entry} holds {other}, which is not a quest");
            }
            else if (quests == null) report.Problem($"{list} starts with {entry}: no quest comes before it");
            else guarded[entry] = quests;

        foreach (var quest in plugins.Masters.SelectMany(m => m.Quests))
            foreach (var alias in quest.Aliases.Where(a => a.Flags?.HasFlag(QuestAlias.Flag.QuestObject) == true))
                if (alias.CreateReferenceToObject?.Object.FormKey is { } item && kept.Contains(item) && guarded.GetValueOrDefault(item)?.Contains(quest.FormKey) != true)
                    report.Problem($"{item} belongs to {quest.EditorID} while it runs, and {list} does not say so: the register would take it");

        IReadOnlyList<FormKey> ListOf(FormKey key) => plugins.Links.TryResolve<IFormListGetter>(key, out var found) ? found.Items.Select(i => i.FormKey).ToList() : [];
    }
}
