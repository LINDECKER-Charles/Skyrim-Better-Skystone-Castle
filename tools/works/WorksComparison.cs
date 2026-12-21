using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog.StructuredStrings;

namespace CastleWorks;

/// <summary>Checks that writing the works left the rest of the plugin as it was: some pieces of furniture now follow a marker, and
/// nothing else changed. What the plugin holds is checked by tools/audit.</summary>
sealed class WorksComparison
{
    readonly IReadOnlyList<ISkyrimModGetter> masters;
    readonly SkyrimMod before;
    readonly SkyrimMod after;
    readonly Dictionary<FormKey, IMajorRecordGetter> records;
    readonly List<string> problems = new();

    WorksComparison(IReadOnlyList<ISkyrimModGetter> masters, SkyrimMod before, SkyrimMod after)
    {
        this.masters = masters;
        this.before = before;
        this.after = after;
        records = after.EnumerateMajorRecords().ToDictionary(r => r.FormKey, r => (IMajorRecordGetter)r);
    }

    /// <summary>Problems found, none when only the works changed. Takes the works out of <paramref name="before"/>.</summary>
    public static IReadOnlyList<string> Run(IReadOnlyList<ISkyrimModGetter> masters, SkyrimMod before, SkyrimMod after)
    {
        WorksRemover.Remove(before);
        var comparison = new WorksComparison(masters, before, after);
        comparison.CheckWhatExisted();
        return comparison.problems;
    }

    void Problem(string text) => problems.Add(text);

    static string Text(object record)
    {
        var builder = new StructuredStringBuilder();
        ((IPrintable)record).Print(builder, "");
        return builder.ToString();
    }

    void CheckWhatExisted()
    {
        int following = 0;
        var known = new HashSet<FormKey>();
        foreach (var old in before.EnumerateMajorRecords())
        {
            known.Add(old.FormKey);
            if (!records.TryGetValue(old.FormKey, out var now)) Problem($"lost {old}");
            else if (old is not ICellGetter && Text(old) != Text(now))
            {
                if (now is PlacedObject { EnableParent: not null } placed && Text(old) == Text(WithoutParent(placed))) following++;
                else Problem($"changed {old}");
            }
        }

        var added = records.Values.Where(r => !known.Contains(r.FormKey)).ToList();
        foreach (var record in added.Where(r => r.FormKey.ModKey == after.ModKey && r.FormKey.ID < FormKeyStore.First)) Problem($"{record} has a FormID below {FormKeyStore.First:X6}");
        Console.WriteLine($"{added.Count} new records, {following} existing references now follow a marker");
        foreach (var record in added.Where(r => r.FormKey.ModKey != after.ModKey)) CheckCopy(record);
    }

    static PlacedObject WithoutParent(PlacedObject placed)
    {
        var copy = (PlacedObject)placed.DeepCopy();
        copy.EnableParent = null;
        return copy;
    }

    /// A cell of another plugin is only there to receive references: apart from them, it must be the one of its master.
    void CheckCopy(IMajorRecordGetter record)
    {
        var master = masters.Reverse().Select(m => m.EnumerateMajorRecords().FirstOrDefault(r => r.FormKey == record.FormKey)).First(r => r != null);
        var difference = Bare(record).Zip(Bare(master)).FirstOrDefault(p => p.First != p.Second);
        if (difference != default || Bare(record).Length != Bare(master).Length) Problem($"{record} is not a copy of its master: {difference.First?.Trim()} | {difference.Second?.Trim()}");
        else Console.WriteLine($"  unchanged copy: {record.EditorID ?? record.FormKey.ToString()}");
    }

    static string[] Bare(IMajorRecordGetter record)
    {
        IMajorRecordGetter bare = record is IWorldspaceGetter world
            ? world.DeepCopy(new Worldspace.TranslationMask(true) { TopCell = false, SubCells = false })
            : ((ICellGetter)record).DeepCopy(new Cell.TranslationMask(true) { Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false });
        return Text(bare).Split('\n').Where(l => !l.Contains("Timestamp") && !l.Contains("SubCellsUnknown") && !l.Contains("UnknownGroupData")).ToArray();
    }
}
