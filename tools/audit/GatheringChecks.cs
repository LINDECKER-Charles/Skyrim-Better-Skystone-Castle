using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>People that a global gathers somewhere: a meal on the table, a call to the war table. A script must be able to set the global, and the
/// war council must call the same adventurers as the war table sends away.</summary>
static class GatheringChecks
{
    public static void Run(PluginSet plugins, Report report)
    {
        CheckGlobals(plugins, report);
        CheckCouncils(plugins, report);
    }

    /// A package that waits for a global of ours that no script holds waits forever. Packages of the castle we restrict keep conditions of their own.
    static void CheckGlobals(PluginSet plugins, Report report)
    {
        var ours = plugins.Ours.Select(m => m.ModKey).ToHashSet();
        var held = Scripts(plugins).SelectMany(s => s.Properties).SelectMany(Targets).Concat(plugins.Hall.Shows).ToHashSet(); // the hall holds its own in a list
        foreach (var package in plugins.Records.Values.OfType<IPackageGetter>())
            foreach (var global in package.Conditions.Select(c => c.Data).OfType<IGetGlobalValueConditionDataGetter>().Select(d => d.Global.Link.FormKey))
                if (ours.Contains(global.ModKey) && !held.Contains(global)) report.Problem($"{package} waits for {global}, which no script sets");
    }

    /// <summary>Scripts of the placed references, of the quests and of their aliases in our plugins.</summary>
    static IEnumerable<IScriptEntryGetter> Scripts(PluginSet plugins) => plugins.Ours.SelectMany(m => m.EnumerateMajorRecords()).SelectMany(ScriptsOf);

    static IEnumerable<IScriptEntryGetter> ScriptsOf(IMajorRecordGetter record) => record switch
    {
        IPlacedObjectGetter { VirtualMachineAdapter: { } placed } => placed.Scripts,
        IQuestGetter { VirtualMachineAdapter: { } quest } => quest.Scripts.Concat(quest.Aliases.SelectMany(a => a.Scripts)),
        _ => [],
    };

    static IEnumerable<FormKey> Targets(IScriptPropertyGetter property) => property switch
    {
        IScriptObjectPropertyGetter one => [one.Object.FormKey],
        IScriptObjectListPropertyGetter many => many.Objects.Select(o => o.Object.FormKey),
        _ => [],
    };

    static void CheckCouncils(PluginSet plugins, Report report)
    {
        var scripted = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(p => p.VirtualMachineAdapter != null)
            .SelectMany(p => p.VirtualMachineAdapter.Scripts.Select(s => (Placed: p, Script: s))).ToLookup(s => s.Script.Name);
        var companies = scripted["BSC_WarTable"].Select(t => t.Script.Many("Company").ToHashSet()).ToList();
        foreach (var (placed, council) in scripted["BSC_Council"])
        {
            var company = council.Many("Company");
            if (company.Count == 0 || !companies.Any(c => c.SetEquals(company))) report.Problem($"{placed} does not call the adventurers of the war table");
            if (council.One("Arrival").IsNull) report.Problem($"{placed} does not say where the adventurers arrive");
            if (((IMessageGetter)plugins.Records[council.One("Menu")]).MenuButtons.Count != 2) report.Problem($"{placed}: its menu does not have 2 buttons");
        }
    }
}
