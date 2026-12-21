using System.Text.RegularExpressions;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Works of the castle: each purchase is listed once, starts unpaid, can be bought and changes something.</summary>
static class PurchaseChecks
{
    const int DisabledFlag = 0x800;

    /// BSC_Works looks its quest up by this FormID.
    const uint QuestId = CastleWorks.FormKeyStore.First;

    public static IScriptEntryGetter QuestScript(PluginSet plugins) =>
        plugins.Main.Quests.SingleOrDefault(q => q.EditorID == "BSC_WorksQuest")?.Script("BSC_Works") ?? throw new InvalidOperationException("no BSC_WorksQuest");

    public static bool StartsDisabled(PluginSet plugins, FormKey key) => (plugins.Records[key].MajorRecordFlagsRaw & DisabledFlag) != 0;

    public static void Run(PluginSet plugins, Report report)
    {
        var quest = QuestScript(plugins);
        if (plugins.Main.Quests.Single(q => q.EditorID == "BSC_WorksQuest").FormKey.ID != QuestId) report.Problem("the quest is not where BSC_Works looks for it");

        var listed = new[] { "Sections", "Merchants", "Decors" }.SelectMany(quest.Many).ToList();
        var priced = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(r => r.VirtualMachineAdapter?.Scripts.Any(s => s.Price() > 0) == true).Select(r => r.FormKey).ToHashSet();
        if (listed.Distinct().Count() != listed.Count) report.Problem("a purchase is listed twice");
        if (!priced.SetEquals(listed)) report.Problem("the quest does not list every purchase");
        if (listed.Select(k => plugins.OnlyScript(k).One("Owned")).Distinct().Count() != listed.Count) report.Problem("two purchases share their global variable");

        foreach (var key in listed)
        {
            var script = plugins.OnlyScript(key);
            bool decor = script.Name == "BSC_Decor";
            var offer = (IMessageGetter)plugins.Records[script.One("Offer")];
            if (offer.MenuButtons.Count != (decor ? 3 : 2) || Regex.Matches(offer.Description.String, "%.0f").Count != 1) report.Problem($"{offer} does not fit {script.Name}");
            if (((IGlobalShortGetter)plugins.Records[script.One("Owned")]).Data != 0) report.Problem($"{script.Title()} starts paid for");
            if (!decor) CheckBarrier(plugins, key, script, report);
        }
        report.Note($"{listed.Count} purchases");
    }

    /// Boards or contract: shown until the purchase, and all of them offer it.
    static void CheckBarrier(PluginSet plugins, FormKey purchase, IScriptEntryGetter script, Report report)
    {
        var marker = script.One("Shown");
        if (!StartsDisabled(plugins, marker)) report.Problem($"{script.Title()} starts built");
        var pieces = plugins.Followers[marker].ToList();
        if (pieces.All(p => p.VirtualMachineAdapter == null)) report.Problem($"{script.Title()} cannot be bought");
        foreach (var piece in pieces)
        {
            if (!piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) report.Problem($"{piece} would show once paid for");
            if (piece.VirtualMachineAdapter != null && piece.VirtualMachineAdapter.Scripts.Single().One("Purchase") != purchase) report.Problem($"{piece} offers something else");
        }
    }
}
