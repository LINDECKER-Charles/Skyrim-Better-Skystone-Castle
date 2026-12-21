using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Kinds of decoration: each one has its stand, and a style never leaves a hole that another one fills.</summary>
static class KindChecks
{
    public static void Run(PluginSet plugins, Report report)
    {
        var sold = PurchaseChecks.QuestScript(plugins).Many("Decors");
        var stands = plugins.Records.Values.OfType<IPlacedObjectGetter>().Select(r => r.Script("BSC_DecorStand")).Where(s => s != null).Select(s => s.One("Kind")).ToList();
        if (stands.Distinct().Count() != stands.Count) report.Problem("two stands sell the same decoration");
        if (!stands.ToHashSet().SetEquals(sold)) report.Problem("the stands do not sell the decorations of the quest");

        int pieces = 0;
        foreach (var kind in sold) pieces += CheckKind(plugins, plugins.OnlyScript(kind), report);
        report.Note($"{sold.Count} kinds of decoration, {pieces} pieces");
    }

    /// <returns>Number of pieces, all styles together.</returns>
    static int CheckKind(PluginSet plugins, IScriptEntryGetter script, Report report)
    {
        string title = script.Title();
        var styles = script.Many("Styles");
        var markers = styles.Prepend(script.One("Shown")).ToList();
        if (styles.Count == 0 || markers.Distinct().Count() != markers.Count)
        {
            report.Problem($"{title}: one marker per style is needed, and one for what no style changes");
            return 0;
        }

        // A style per button, then: do without, unless the rooms need it, and leave.
        bool builtIn = script.Properties.OfType<IScriptBoolPropertyGetter>().Any(p => p.Name == "BuiltIn" && p.Data);
        int buttons = ((IMessageGetter)plugins.Records[script.One("Menu")]).MenuButtons.Count;
        if (buttons != styles.Count + (builtIn ? 1 : 2)) report.Problem($"{title}: {buttons} buttons do not match {styles.Count} styles");

        for (int i = 0; i < markers.Count; i++)
            if (PurchaseChecks.StartsDisabled(plugins, markers[i]) != (i > 1 || !builtIn)) report.Problem($"{title}: marker {i} is in the wrong state at the start");

        var shown = markers.Select(m => plugins.Followers[m].ToList()).ToList();
        if (shown.All(s => s.Count == 0)) report.Problem($"{title}: nothing is sold");
        for (int i = 2; i < shown.Count; i++)
            if (shown[i].Count != shown[1].Count) report.Problem($"{title}: style {i - 1} has {shown[i].Count} pieces for {shown[1].Count}");
        foreach (var piece in shown.SelectMany(s => s).Where(p => p.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))) report.Problem($"{title}: {piece} is shown when it should not");
        return shown.Sum(s => s.Count);
    }
}
