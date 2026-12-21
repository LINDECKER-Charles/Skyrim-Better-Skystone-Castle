using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Decorations: one ledger per room, which leads to every style and starts on the furniture of the room.</summary>
static class RoomChecks
{
    const int LongestScriptArray = 128;

    public static void Run(PluginSet plugins, IEnumerable<string> rooms, Report report)
    {
        var quest = PurchaseChecks.QuestScript(plugins);
        var ledgers = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(r => r.Script("BSC_DecorRegister") != null).ToList();
        if (!rooms.Select(r => $"BSC_{r}DecorRegister").Order().SequenceEqual(ledgers.Select(l => l.EditorID).Order())) report.Problem("some rooms have no ledger, or two of them");

        var slots = quest.Many("Slots");
        var reachable = ledgers.SelectMany(l => l.Script("BSC_DecorRegister").Many("Slots")).ToList();
        if (reachable.Count != slots.Count || !reachable.ToHashSet().SetEquals(slots)) report.Problem("the ledgers do not lead to the slots of the quest");
        if (slots.Count > LongestScriptArray) report.Problem($"{slots.Count} slots: a script array holds {LongestScriptArray}");

        var paid = quest.Many("Decors").ToHashSet();
        var offered = new HashSet<FormKey>();
        foreach (var ledger in ledgers)
        {
            var script = ledger.Script("BSC_DecorRegister");
            CheckMenu(plugins, script, script.Many("Slots").Count, ledger.EditorID, report);
            foreach (var slot in script.Many("Slots")) offered.UnionWith(CheckSlot(plugins, slot, paid, report));
        }
        if (!offered.SetEquals(paid)) report.Problem("a style can be paid for but no room offers it");
        report.Note($"{ledgers.Count} ledgers, {slots.Count} slots, {slots.Sum(s => plugins.OnlyScript(s).Many("Shown").Sum(m => plugins.Followers[m].Count()))} pieces of decoration");
    }

    /// One button per choice, and one to leave.
    static void CheckMenu(PluginSet plugins, IScriptEntryGetter script, int choices, string where, Report report)
    {
        if (((IMessageGetter)plugins.Records[script.One("Menu")]).MenuButtons.Count != choices + 1) report.Problem($"{where}: the buttons do not match the choices");
    }

    /// <returns>Paid styles that the slot offers.</returns>
    static IEnumerable<FormKey> CheckSlot(PluginSet plugins, FormKey slot, HashSet<FormKey> paid, Report report)
    {
        string where = plugins.Records[slot].EditorID;
        var script = plugins.OnlyScript(slot);
        var styles = script.Many("Styles");
        var markers = script.Many("Shown");
        CheckMenu(plugins, script, styles.Count, where, report);
        if (markers.Count != styles.Count || markers.Distinct().Count() != markers.Count)
        {
            report.Problem($"{where}: one marker per style is needed");
            return styles.Where(paid.Contains);
        }
        if (paid.Contains(styles[0])) report.Problem($"{where}: the first style must be free");

        int pieces = plugins.Followers[markers[0]].Count();
        if (pieces == 0) report.Problem($"{where}: nothing is shown at the start");
        for (int i = 0; i < markers.Count; i++)
        {
            var shown = plugins.Followers[markers[i]].ToList();
            if (PurchaseChecks.StartsDisabled(plugins, markers[i]) != (i > 0)) report.Problem($"{where}: style {i} is in the wrong state at the start");
            if (shown.Any(p => p.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))) report.Problem($"{where}: style {i} is shown when it should not");
            if (paid.Contains(styles[i]) ? shown.Count == 0 || shown.Count > pieces : i > 0 && shown.Count != 0) report.Problem($"{where}: style {i} has {shown.Count} pieces for {pieces}");
        }
        return styles.Where(paid.Contains);
    }
}
