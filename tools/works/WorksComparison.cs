using System.Text.RegularExpressions;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog.StructuredStrings;

namespace CastleWorks;

/// <summary>Checks that writing the works left the rest of the plugin, and the castle, as they were: some references now follow a marker,
/// and nothing else changed. What the plugin holds is checked by tools/audit.</summary>
sealed class WorksComparison
{
    readonly Dictionary<FormKey, IMajorRecordGetter> origins = new();
    readonly SkyrimMod before;
    readonly SkyrimMod after;
    readonly Dictionary<FormKey, IMajorRecordGetter> records;
    readonly List<string> problems = new();
    readonly Dictionary<FormKey, ILightingTemplateGetter> templates = new();

    WorksComparison(IReadOnlyList<ISkyrimModGetter> masters, SkyrimMod before, SkyrimMod after)
    {
        this.before = before;
        this.after = after;
        records = after.EnumerateMajorRecords().ToDictionary(r => r.FormKey, r => (IMajorRecordGetter)r);

        foreach (var template in masters.SelectMany(m => m.LightingTemplates)) templates[template.FormKey] = template;
        // The last master has the last word. Each one is read once: they hold hundreds of thousands of records.
        var borrowed = records.Keys.Where(k => k.ModKey != after.ModKey).ToHashSet();
        foreach (var record in masters.SelectMany(m => m.EnumerateMajorRecords()).Where(r => borrowed.Contains(r.FormKey))) origins[record.FormKey] = record;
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

    /// Reading and writing a plugin may turn -0 into 0.
    static readonly Regex MinusZero = new(@"-0(?![.,]\d)", RegexOptions.Compiled);

    /// The game reads the name of a plugin in any case: a master list may spell it Hearthfires.esm where ours says HearthFires.esm.
    static readonly Regex PluginName = new(@"(?<=\b[0-9A-F]{6}:)[\w .'-]+?\.es[mpl]\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    static string Text(object record)
    {
        var builder = new StructuredStringBuilder();
        ((IPrintable)record).Print(builder, "");
        return PluginName.Replace(MinusZero.Replace(builder.ToString(), "0"), m => m.Value.ToLowerInvariant());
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
                if (old is IPlacedGetter was && now is IPlacedGetter { EnableParent: not null } placed && SameButParent(was, placed)) following++;
                else if (old is INpcGetter idle && now is INpcGetter busy && SameButPost(idle, busy)) Console.WriteLine($"  {busy.EditorID} keeps to a post of the works");
                else Problem($"changed {old}: {Difference(Text(old).Split('\n'), Text(now).Split('\n'))}");
            }
        }

        var added = records.Values.Where(r => !known.Contains(r.FormKey)).ToList();
        foreach (var record in added.Where(r => r.FormKey.ModKey == after.ModKey && r.FormKey.ID < FormKeyStore.First)) Problem($"{record} has a FormID below {FormKeyStore.First:X6}");
        Console.WriteLine($"{added.Count} new records, {following} references of the plugin now follow a marker");
        foreach (var record in added.Where(r => r.FormKey.ModKey != after.ModKey))
            if (record is IPlacedGetter placed) CheckFollower(placed);
            else if (record is IPackageGetter package) CheckPackage(package);
            else CheckCopy(record);
    }

    /// A reference of the castle may only follow one of our markers, or change in the way that its name tells.
    void CheckFollower(IPlacedGetter placed)
    {
        var parent = placed.EnableParent?.Reference.FormKey;
        bool named = CastleReferences.IsNamed(placed);
        if (!named && (parent == null || !WorksRemover.IsWork(parent.Value, after.ModKey))) Problem($"{placed} belongs to the castle and follows no marker of the works");
        else if (named && parent != null && parent != OfMaster(placed).EnableParent?.Reference.FormKey && !WorksRemover.IsWork(parent.Value, after.ModKey)) Problem($"{placed} follows no marker of the works");
        else if (Difference(Text(CastleReferences.WithoutChanges(OfMaster(placed), placed)).Split('\n'), Text(CastleReferences.WithoutChanges(placed, placed)).Split('\n')) is { } difference)
            Problem($"{placed} belongs to the castle and changed: {difference}");
    }

    /// A package of the castle may only wait for a section.
    void CheckPackage(IPackageGetter package)
    {
        if (Difference(Bare(OfMaster(package)), Bare(package)) is { } difference) Problem($"{package} belongs to the castle and changed: {difference}");

        string[] Bare(IPackageGetter full)
        {
            var bare = full.DeepCopy();
            // 16 bits, that a file opened as an overlay gives without their sign.
            bare.InterruptFlags = (Package.InterruptFlag)(ushort)bare.InterruptFlags;
            // Each value has its number: their order means nothing, and changes when the plugin is written.
            var values = bare.Data.OrderBy(d => d.Key).ToList();
            bare.Data.Clear();
            foreach (var (number, value) in values) bare.Data[number] = value;
            foreach (var condition in bare.Conditions.Where(c => WorksRemover.IsOurs(c, after.ModKey)).ToList()) bare.Conditions.Remove(condition);
            return Text(bare).Split('\n');
        }
    }

    T OfMaster<T>(T record) where T : class, IMajorRecordGetter =>
        (T)(origins.GetValueOrDefault(record.FormKey) ?? throw new InvalidOperationException($"{record} is in none of the masters"));

    /// Furniture of the plugin that follows a marker of the works, and is otherwise as it was.
    /// Someone of ours may only be given what to do by the works (<see cref="PostWriter"/>).
    bool SameButPost(INpcGetter one, INpcGetter other)
    {
        return other.Packages.Count > 0 && other.Packages.All(p => WorksRemover.IsWork(p.FormKey, after.ModKey)) && Bare(one) == Bare(other);

        static string Bare(INpcGetter full)
        {
            var bare = full.DeepCopy();
            bare.Packages.Clear();
            return Text(bare);
        }
    }

    static bool SameButParent(IPlacedGetter one, IPlacedGetter other) => Text(CastleReferences.WithoutChanges(one, one)) == Text(CastleReferences.WithoutChanges(other, one));

    /// A cell of another plugin is only there to receive references: apart from them, it must be the one of its master.
    void CheckCopy(IMajorRecordGetter record)
    {
        var master = OfMaster(record);
        // A room whose fog a theme changes takes the one of its template as its own, to the same values.
        if (master is ICellGetter castle && record is ICellGetter ours && AirWriter.HasOwnFog(castle, ours))
        {
            var room = castle.DeepCopy(new Cell.TranslationMask(true) { Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false });
            AirWriter.GiveOwnFog(room, templates.GetValueOrDefault(castle.LightingTemplate.FormKey));
            master = room;
        }
        if (Difference(Bare(master), Bare(record)) is { } difference) Problem($"{record} is not a copy of its master: {difference}");
        else Console.WriteLine($"  unchanged copy: {record.EditorID ?? record.FormKey.ToString()}");
    }

    /// <returns>First line that is not the same in both. Null when there is none.</returns>
    static string Difference(string[] was, string[] now)
    {
        int line = Enumerable.Range(0, Math.Max(was.Length, now.Length)).FirstOrDefault(i => was.ElementAtOrDefault(i) != now.ElementAtOrDefault(i), -1);
        return line < 0 ? null : $"{was.ElementAtOrDefault(line)?.Trim()} | {now.ElementAtOrDefault(line)?.Trim()}";
    }

    static string[] Bare(IMajorRecordGetter record)
    {
        IMajorRecordGetter bare = record is IWorldspaceGetter world
            ? world.DeepCopy(new Worldspace.TranslationMask(true) { TopCell = false, SubCells = false })
            : ((ICellGetter)record).DeepCopy(new Cell.TranslationMask(true) { Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false });
        return Text(bare).Split('\n').Where(l => !l.Contains("Timestamp") && !l.Contains("SubCellsUnknown") && !l.Contains("UnknownGroupData")).ToArray();
    }
}
