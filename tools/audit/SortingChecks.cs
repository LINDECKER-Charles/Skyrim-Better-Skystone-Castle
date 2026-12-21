using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Sorting chest of the crafting wing: every rule can be reached, every container is filled by one, and known items of the
/// game go where the player expects them.</summary>
static class SortingChecks
{
    /// <param name="examples">Items by EditorID, and the container each one belongs to.</param>
    public static void Run(PluginSet plugins, IReadOnlyList<(string Item, string Bin)> examples, Report report)
    {
        var chests = plugins.Records.Values.OfType<IPlacedObjectGetter>().Select(r => r.Script("BSC_SortChest")).Where(s => s != null).ToList();
        if (chests.Count != 1)
        {
            report.Problem($"{chests.Count} sorting chests");
            return;
        }

        var rules = new SortingRules(chests[0], plugins.Links);
        CheckOrder(rules, report);
        CheckBins(plugins, rules, report);
        CheckExamples(plugins, rules, examples, report);
        NoteUnused(plugins, rules, report);
    }

    /// The script stops at the first rule of another type, and the first rule that matches wins.
    static void CheckOrder(SortingRules rules, Report report)
    {
        var types = rules.All.Select(r => r.Type).ToList();
        foreach (int type in types.Distinct())
            if (types.LastIndexOf(type) - types.IndexOf(type) + 1 != types.Count(t => t == type)) report.Problem($"rules of type {type} are not contiguous: the last ones are never read");

        for (int i = 0; i < rules.All.Count; i++)
            for (int first = 0; first < i; first++)
                if (rules.All[first].Covers(rules.All[i]))
                {
                    report.Problem($"rule {i} is never reached: rule {first} takes everything before it");
                    break;
                }
    }

    static void CheckBins(PluginSet plugins, SortingRules rules, Report report)
    {
        var used = rules.All.Select(r => r.Bin).Append(rules.Other).ToHashSet();
        foreach (var bin in used)
            if (!plugins.Records.TryGetValue(bin, out var record) || record is not IPlacedObjectGetter placed || !plugins.Links.TryResolve<IContainerGetter>(placed.Base.FormKey, out var container))
                report.Problem($"a rule sends items to {bin}, which is not a container of the wing");
            else if (container.Flags.HasFlag(Container.Flag.Respawns)) report.Problem($"{placed}: what the player stores there would be lost, the container respawns");

        foreach (var bin in plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(r => IsBin(r.EditorID) && !used.Contains(r.FormKey))) report.Problem($"no rule fills {bin}");
    }

    static bool IsBin(string name) => name != null && name.StartsWith("BSC_Bin") && name.EndsWith("Ref");

    static void CheckExamples(PluginSet plugins, SortingRules rules, IReadOnlyList<(string Item, string Bin)> examples, Report report)
    {
        foreach (var (name, bin) in examples)
        {
            if (!plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(name, out var item)) report.Problem($"sorting example {name} is not an item of the game");
            else if (NameOf(plugins, rules.BinOf(item)) is var given && given != $"BSC_Bin{bin}Ref") report.Problem($"{name} goes to {given}, not to BSC_Bin{bin}Ref");
        }
        report.Note($"{rules.All.Count} sorting rules, {examples.Count} examples");
    }

    static string NameOf(PluginSet plugins, FormKey bin) => plugins.Records.TryGetValue(bin, out var record) ? record.EditorID : bin.ToString();

    /// Not a problem: such a rule can be there for the items of other mods.
    static void NoteUnused(PluginSet plugins, SortingRules rules, Report report)
    {
        var used = plugins.Masters.SelectMany(m => m.EnumerateMajorRecords()).OfType<ISkyrimMajorRecordGetter>().Where(r => SortingRules.TypeOf(r) != 0).Select(rules.RuleOf).ToHashSet();
        var unused = Enumerable.Range(0, rules.All.Count).Where(i => !used.Contains(i)).ToList();
        if (unused.Count > 0) report.Note($"  rules without any item of the masters: {string.Join(", ", unused.Select(i => $"{i} ({NameOf(plugins, rules.All[i].Bin)})"))}");
    }
}
