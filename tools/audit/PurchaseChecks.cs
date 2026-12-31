using System.Text.RegularExpressions;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Works of the castle: each purchase is listed once, starts unpaid, can be bought and changes something. The purchases are the sections
/// and the merchants of the quest, the staff, and the elements of the decoration themes.</summary>
static class PurchaseChecks
{
    const int DisabledFlag = 0x800;
    const string ElementScript = CastleScenery.ThemeStates.ElementScript;

    public static IScriptEntryGetter QuestScript(PluginSet plugins) =>
        plugins.Main.Quests.SingleOrDefault(q => q.EditorID == "BSC_WorksQuest")?.Script("BSC_Works") ?? throw new InvalidOperationException("no BSC_WorksQuest");

    /// <summary>Every section for sale: the ones of the quest, and the ones added after the first saves, that BSC_LaterPurchases holds.</summary>
    public static IReadOnlyList<FormKey> Sections(PluginSet plugins) => QuestScript(plugins).Many("Sections").Concat(Later(plugins)).ToList();

    static IEnumerable<FormKey> Later(PluginSet plugins) =>
        plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == DeepArmoryWriter.LaterName)?.Items.Select(i => i.FormKey) ?? [];

    /// <summary>Every merchant for hire: the ones of the quest, and the ones added after the first saves, that BSC_LaterMerchants holds.</summary>
    public static IReadOnlyList<FormKey> Merchants(PluginSet plugins) =>
        QuestScript(plugins).Many("Merchants").Concat(plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == MerchantWriter.LaterName)?.Items.Select(i => i.FormKey) ?? []).ToList();

    public static bool StartsDisabled(PluginSet plugins, FormKey key) => (plugins.Records[key].MajorRecordFlagsRaw & DisabledFlag) != 0;

    public static void Run(PluginSet plugins, Report report)
    {
        var elements = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(r => r.Script(ElementScript) != null).Select(r => r.FormKey);
        var listed = Sections(plugins).Concat(Merchants(plugins)).Concat(HouseholdChecks.Staff(plugins)).Concat(elements).ToList();
        var priced = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(r => r.VirtualMachineAdapter?.Scripts.Any(s => s.Price() > 0) == true).Select(r => r.FormKey).ToHashSet();
        if (plugins.Main.Quests.Single(q => q.EditorID == "BSC_WorksQuest").FormKey.ID != plugins.Sources.LookedUp("BSC_Works")) report.Problem("the quest is not where BSC_Works looks for it");
        if (listed.Distinct().Count() != listed.Count) report.Problem("a purchase is listed twice");
        if (!priced.SetEquals(listed)) report.Problem("the quest does not list every purchase");
        if (listed.Select(k => plugins.OnlyScript(k).One("Owned")).Distinct().Count() != listed.Count) report.Problem("two purchases share their global variable");

        foreach (var key in listed)
        {
            var script = plugins.OnlyScript(key);
            var offer = (IMessageGetter)plugins.Records[script.One("Offer")];
            // An element of a theme can also be tried for a while.
            int buttons = plugins.Sources.Extends(script.Name, ElementScript) ? 3 : 2;
            if (offer.MenuButtons.Count != buttons || Regex.Matches(offer.Description.String, "%.0f").Count != 1) report.Problem($"{offer} does not fit {script.Name}");
            if (((IGlobalShortGetter)plugins.Records[script.One("Owned")]).Data != 0) report.Problem($"{script.Title()} starts paid for");
            if (new[] { "BSC_Section", "BSC_Merchant" }.Any(sold => plugins.Sources.Extends(script.Name, sold))) CheckBarrier(plugins, key, script, report);
        }
        report.Note($"{listed.Count} purchases");
    }

    /// Boards or contract: shown until the purchase, and all of them offer it.
    static void CheckBarrier(PluginSet plugins, FormKey purchase, IScriptEntryGetter script, Report report)
    {
        var marker = script.One("Shown");
        if (!StartsDisabled(plugins, marker)) report.Problem($"{script.Title()} starts built");
        var pieces = plugins.Followers[marker].ToList();
        var beds = GardenChecks.Shown(plugins, script);
        pieces.RemoveAll(p => beds.Contains(p.FormKey));
        if (pieces.All(p => p.VirtualMachineAdapter == null)) report.Problem($"{script.Title()} cannot be bought");
        foreach (var piece in pieces)
        {
            if (!piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) report.Problem($"{piece} would show once paid for");
            if (piece.VirtualMachineAdapter != null && piece.VirtualMachineAdapter.Scripts.Single().One("Purchase") != purchase) report.Problem($"{piece} offers something else");
        }
    }
}
