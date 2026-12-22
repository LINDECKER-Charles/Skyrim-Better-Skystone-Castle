using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CastleWorks;

/// <summary>Gives the pedestals of the collection patches the dress of each theme, in the text of the patches (<c>plugins/</c>): each pedestal
/// follows the walls of the bare hall, and one copy per theme follows the walls of that theme.</summary>
/// <remarks>The room of a patch is reworked by hand in the Creation Kit: nothing is written again as a whole. A pedestal gets one field, its
/// copies are added at the end, and everything else stays as it is, letter for letter. Run it after the works, which number the markers of the
/// walls; run again, it changes nothing, or gives the copies of a pedestal that moved its new place.</remarks>
static partial class Supports
{
    public const string Hall = "BSC_CollectionHall", MarkerKey = "marker:Shell:CollectionHall";
    const string Bare = "Bare";

    /// <summary>A light plugin holds no FormID past this one.</summary>
    const uint First = 0x800, Last = 0xFFF;

    /// <summary>The pedestals of one dress: the static of each size, and what shows them.</summary>
    /// <param name="Statics">FormKeys, in the order of the sizes.</param>
    /// <param name="Marker">FormKey of the marker of the walls.</param>
    public sealed record Dress(string Name, IReadOnlyList<string> Statics, string Marker);

    /// <summary>The dresses whose walls stand in the plugin, the bare hall first.</summary>
    /// <param name="main">FormIDs of the main file, by key.</param>
    /// <param name="themes">FormIDs of each theme, by theme key then by key.</param>
    public static IReadOnlyList<Dress> Dresses(OwnObjects.Data objects, IReadOnlyDictionary<string, uint> main, IReadOnlyDictionary<string, IReadOnlyDictionary<string, uint>> themes)
    {
        if (!main.TryGetValue(MarkerKey, out uint bare)) throw new InvalidOperationException($"no {MarkerKey}: no theme dresses the walls of the hall yet. Write the works first");
        return themes.OrderBy(t => t.Value.Values.Min()).Where(t => t.Value.ContainsKey($"theme:{t.Key}:{MarkerKey}"))
            .Select(t => (t.Key, Marker: t.Value[$"theme:{t.Key}:{MarkerKey}"])).Prepend((Key: Bare, Marker: bare))
            .Select(d => new Dress(d.Key, Statics(d.Key), Ours(d.Marker.ToString("X6", CultureInfo.InvariantCulture)))).ToList();

        IReadOnlyList<string> Statics(string dress)
        {
            var found = objects.Statics.Where(s => PedestalName().Match(s.Key) is { Success: true } name && name.Groups[1].Value == dress).OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => Ours(s.Id)).ToList();
            return found.Count > 0 ? found : throw new InvalidOperationException($"objects: no pedestal is dressed for {dress}");
        }
    }

    static string Ours(string id) => $"{id}:BetterSkystoneCastle.esp";

    /// <summary>What <see cref="Dressed"/> did.</summary>
    public sealed record Result(string Text, int Pedestals, int Added);

    /// <param name="text">The hall in a patch, as Spriggit writes it.</param>
    /// <param name="plugin">File name of the patch.</param>
    /// <param name="used">Every FormID of the patch, wherever it is.</param>
    public static Result Dressed(string text, string plugin, IEnumerable<uint> used, IReadOnlyList<Dress> dresses)
    {
        const string Start = "- MutagenObjectType:";
        string[] lines = text.TrimEnd('\n').Split('\n');
        var records = new List<List<string>>();
        foreach (string line in lines)
            if (records.Count == 0 || line.StartsWith(Start, StringComparison.Ordinal) || !line.StartsWith(' ')) records.Add([line]);
            else records[^1].Add(line);

        var bare = dresses[0];
        var pedestals = records.Where(r => bare.Statics.Contains(Field(r, "Base"))).ToList();
        if (pedestals.Count == 0) return new(text, 0, 0);
        int temporary = records.FindIndex(r => r[0] == "Temporary:");
        if (temporary < 0 || pedestals.Any(p => records.IndexOf(p) < temporary)) throw new InvalidOperationException($"{plugin}: a pedestal is persistent");
        int end = records.FindIndex(temporary + 1, r => !r[0].StartsWith(Start, StringComparison.Ordinal));
        foreach (var pedestal in pedestals) Follow(pedestal, bare.Marker);

        uint next = Math.Max(First, used.Append(First - 1).Max() + 1);
        var added = new List<List<string>>();
        foreach (var dress in dresses.Skip(1))
        {
            var free = records.Where(r => dress.Statics.Contains(Field(r, "Base"))).ToList();
            var without = new List<List<string>>();
            foreach (var pedestal in pedestals)
                if (free.FirstOrDefault(c => Stands(c) == Stands(pedestal) && SizeOf(c, dress) == SizeOf(pedestal, bare)) is { } copy)
                {
                    free.Remove(copy);
                    Follow(copy, dress.Marker);
                }
                else without.Add(pedestal);
            foreach (var pedestal in without)
            {
                // A pedestal that was moved: its copy keeps its FormID and joins it.
                var copy = free.FirstOrDefault(c => SizeOf(c, dress) == SizeOf(pedestal, bare));
                string id = copy == null ? null : Field(copy, "FormKey");
                if (copy == null)
                {
                    if (next > Last) throw new InvalidOperationException($"{plugin}: no FormID left for the pedestals of {dress.Name}, a light plugin ends at {Last:X}");
                    id = $"{next++:X6}:{plugin}";
                    added.Add(copy = []);
                }
                else free.Remove(copy);
                copy.Clear();
                copy.AddRange(pedestal);
                Set(copy, "FormKey", id);
                Set(copy, "Base", dress.Statics[SizeOf(pedestal, bare)]);
                Follow(copy, dress.Marker);
            }
            if (free.Count > 0) throw new InvalidOperationException($"{plugin}: {free.Count} pedestals of {dress.Name} stand under no collection, from {Field(free[0], "FormKey")}: take them out in the Creation Kit");
        }
        records.InsertRange(end < 0 ? records.Count : end, added);
        return new(string.Join('\n', records.SelectMany(r => r)) + (text.EndsWith('\n') ? "\n" : ""), pedestals.Count, added.Count);

        static int SizeOf(List<string> record, Dress dress) => ((IList<string>)dress.Statics).IndexOf(Field(record, "Base"));

        // Everything but its number, its look and what shows it: a pedestal and its copies are the same there.
        static string Stands(List<string> record)
        {
            var bare = new List<string>(record);
            Cut(bare, "EnableParent");
            return string.Join('\n', bare.Where(l => !l.StartsWith("  FormKey: ", StringComparison.Ordinal) && !l.StartsWith("  Base: ", StringComparison.Ordinal)));
        }
    }

    static string Field(List<string> record, string name) => record.Find(l => l.StartsWith($"  {name}: ", StringComparison.Ordinal))?[(name.Length + 4)..];

    static void Set(List<string> record, string name, string value) => record[record.FindIndex(l => l.StartsWith($"  {name}: ", StringComparison.Ordinal))] = $"  {name}: {value}";

    static void Cut(List<string> record, string name)
    {
        int at = record.IndexOf($"  {name}:");
        if (at < 0) return;
        int after = record.FindIndex(at + 1, l => !l.StartsWith("   ", StringComparison.Ordinal) && !l.StartsWith("  - ", StringComparison.Ordinal));
        record.RemoveRange(at, (after < 0 ? record.Count : after) - at);
    }

    static void Follow(List<string> record, string marker)
    {
        Cut(record, "EnableParent");
        int at = record.IndexOf("  Placement:");
        if (at < 0) throw new InvalidOperationException($"{Field(record, "FormKey")} stands nowhere");
        record.InsertRange(at, ["  EnableParent:", $"    Reference: {marker}", "    Unknown: 0x000000"]);
    }

    /// <summary>Called by <c>tools/supports.ps1</c>.</summary>
    /// <param name="keyFile">Main file of the FormIDs; those of the themes are in the folder next to it.</param>
    /// <param name="plugins">Folder of the text of the plugins.</param>
    public static int Run(string keyFile, string plugins)
    {
        string themes = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(keyFile)), "formkeys");
        var dresses = Dresses(OwnObjects.Read(), Ids(keyFile), Directory.GetFiles(themes, "*.json").ToDictionary(Path.GetFileNameWithoutExtension, Ids));
        Console.WriteLine($"supports: {string.Join(", ", dresses.Select(d => $"{d.Name} follows {d.Marker}"))}");
        foreach (string folder in Directory.GetDirectories(plugins, "BetterSkystoneCastle-*").Order(StringComparer.Ordinal))
        {
            string plugin = Path.GetFileName(folder) + ".esp";
            var files = Directory.GetFiles(folder, "*.yaml", SearchOption.AllDirectories);
            var used = files.SelectMany(f => Regex.Matches(File.ReadAllText(f), $@"\b([0-9A-F]{{6}}):{Regex.Escape(plugin)}").Select(m => uint.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture))).ToHashSet();
            foreach (string file in files.Where(f => Path.GetFileName(Path.GetDirectoryName(f)).StartsWith(Hall + " ", StringComparison.Ordinal)))
            {
                string before = File.ReadAllText(file);
                var result = Dressed(before, plugin, used, dresses);
                if (result.Text != before) File.WriteAllText(file, result.Text, new UTF8Encoding(false));
                Console.WriteLine($"  {plugin}: {result.Pedestals} pedestals, {result.Added} copies added{(result.Text == before ? ", nothing to change" : "")}");
            }
        }
        return 0;
    }

    static IReadOnlyDictionary<string, uint> Ids(string file) =>
        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(file)) ?? throw new InvalidOperationException($"{file} holds no FormID");

    [GeneratedRegex(@"^Pedestal\d\d([A-Za-z]+)$")]
    private static partial Regex PedestalName();
}
