using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>What an empty place says of the piece that it waits for: each piece of each collection has its own text, in the order of the items of the chest, and the chest leads to them by a
/// link that no other script follows. The places of the Skyshards have no chest: two lists with chosen numbers.</summary>
static class HintChecks
{
    /// Looked up by BSC_Hints.
    const uint Link = 0x0F04A0, ShardPlaces = 0x900, ShardHints = 0x901;

    /// A limit of ours, not of the game: past a few lines, nobody reads a box that answers a click.
    const int Longest = 512;

    public static void Run(PluginSet plugins, Report report)
    {
        var link = new FormKey(plugins.Main.ModKey, Link);
        var chests = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Select(p => (Chest: p, Script: p.Script(UniqueChecks.VaultScript) ?? p.Script("BSC_CollectionVault"))).Where(p => p.Script != null).ToList();
        if (chests.Count > 0 && !plugins.Records.ContainsKey(link)) report.Problem($"nothing leads from a chest to its hints: the plugin has no keyword {Link:X6}");
        int told = 0;
        foreach (var (chest, script) in chests)
        {
            var marker = chest.LinkedReferences.Where(l => l.KeywordOrReference.IsNull).Select(l => Placed(l.Reference.FormKey)).FirstOrDefault(p => p != null);
            var ways = marker?.LinkedReferences.Where(l => l.KeywordOrReference.FormKey == link).Select(l => Placed(l.Reference.FormKey)).ToList();
            if (ways is not [{ } holder] || holder.Script("BSC_HintList") is not { } says)
            {
                report.Problem($"{chest.EditorID} does not lead to its hints: its empty places cannot say where to look");
                continue;
            }
            if ((holder.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0) report.Problem($"{holder.EditorID} is not persistent: it is only there while its cell is");
            told += Compare(chest.EditorID, ListOf(script.One("Items")), ListOf(says.One("Hints")));
        }
        foreach (var mod in plugins.Ours)
        {
            var places = mod.Activators.Where(a => a.Script("BSC_MissingShard") != null).Select(a => a.FormKey).ToList();
            if (places.Count == 0) continue;
            var listed = ListOf(new(mod.ModKey, ShardPlaces));
            foreach (var silent in places.Except(listed)) report.Problem($"{Name(silent)} does not say where its Skyshard is: it is not in the list {ShardPlaces:X6}");
            told += Compare(mod.ModKey.Name, listed, ListOf(new(mod.ModKey, ShardHints)));
        }
        if (told > 0) report.Note($"  {told} hints");

        int Compare(string where, IReadOnlyList<FormKey> items, IReadOnlyList<FormKey> hints)
        {
            if (items.Count != hints.Count) report.Problem($"{where} has {items.Count} pieces and {hints.Count} hints: each place would tell of another piece");
            foreach (var twice in hints.GroupBy(h => h).Where(g => g.Count() > 1)) report.Problem($"{where}: {Name(twice.Key)} tells of {twice.Count()} pieces");
            foreach (var key in hints.Distinct())
            {
                if (!plugins.Links.TryResolve<IMessageGetter>(key, out var hint)) report.Problem($"{where}: the hint {Name(key)} is no message");
                else if (hint.Description?.String is not { Length: > 0 and <= Longest } text) report.Problem($"{hint.EditorID} has {hint.Description?.String?.Length ?? 0} characters: a box shows {Longest} at most");
                else
                {
                    if (text.Contains('%')) report.Problem($"{hint.EditorID} has a percent sign: the game reads a number there");
                    if (!hint.Flags.HasFlag(Message.Flag.MessageBox)) report.Problem($"{hint.EditorID} is a line in the corner of the screen, gone before it is read");
                }
            }
            return hints.Count;
        }

        IPlacedObjectGetter Placed(FormKey key) => plugins.Links.TryResolve<IPlacedObjectGetter>(key, out var one) ? one : null;
        IReadOnlyList<FormKey> ListOf(FormKey key) => plugins.Links.TryResolve<IFormListGetter>(key, out var list) ? list.Items.Select(i => i.FormKey).ToList() : [];
        string Name(FormKey key) => plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(key, out var record) && record.EditorID != null ? record.EditorID : key.ToString();
    }
}
