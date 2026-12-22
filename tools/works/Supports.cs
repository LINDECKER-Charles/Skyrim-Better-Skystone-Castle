using System.Text;
using System.Text.RegularExpressions;

namespace CastleWorks;

/// <summary>Gives the collections one pedestal under each piece, the same whatever theme is on, in the text of the patches (<c>plugins/</c>).</summary>
/// <remarks>Until 2026-12-22, a pedestal followed the walls of the bare hall and had one copy per theme, in the dress of that theme. The copies go, and the
/// pedestal keeps following <see cref="Marker"/>. The room of a patch is reworked by hand in the Creation Kit, so everything else stays as it is, letter
/// for letter; run again, it changes nothing.</remarks>
static partial class Supports
{
    const string Hall = "BSC_CollectionHall", Main = "BetterSkystoneCastle";

    /// <summary>EditorID and FormKey of the marker that the pedestals follow, that of the walls of the hall. It must stay on them: a save made while a theme
    /// dressed these walls holds each pedestal as disabled, and only its enable parent turns it on again.</summary>
    public const string MarkerName = "BSC_Shell_CollectionHall", Marker = "021438:" + Main + ".esp";

    /// <summary>What <see cref="Alone"/> did.</summary>
    /// <param name="Text">With LF, whatever the text given had.</param>
    /// <param name="Removed">Copies taken out.</param>
    public sealed record Result(string Text, int Pedestals, int Removed);

    /// <summary>The statics of the pedestals, as the patches name them: those that stand, and those of the dresses, whose numbers stay.</summary>
    public static (IReadOnlySet<string> Standing, IReadOnlySet<string> Dressed) Statics(OwnObjects.Data objects)
    {
        var all = objects.Statics.Select(s => (Name: PedestalName().Match(s.Key), Key: $"{s.Id}:{Main}.esp")).Where(s => s.Name.Success).ToLookup(s => s.Name.Groups[1].Value == "Bare", s => s.Key);
        return (all[true].ToHashSet(), all[false].ToHashSet());
    }

    /// <param name="text">The hall in a patch, as Spriggit writes it.</param>
    /// <param name="plugin">File name of the patch.</param>
    public static Result Alone(OwnObjects.Data objects, string text, string plugin)
    {
        const string Start = "- MutagenObjectType:";
        var (standing, dressed) = Statics(objects);
        // Spriggit writes CRLF, a checkout gives LF.
        text = text.Replace("\r\n", "\n");
        var records = new List<List<string>>();
        foreach (string line in text.Split('\n'))
            if (records.Count == 0 || line.StartsWith(Start, StringComparison.Ordinal) || !line.StartsWith(' ')) records.Add([line]);
            else records[^1].Add(line);

        var pedestals = Of(standing);
        var copies = Of(dressed);
        records.RemoveAll(copies.Contains);
        foreach (var pedestal in pedestals) Follow(pedestal, plugin);
        return new(string.Join('\n', records.SelectMany(r => r)), pedestals.Count, copies.Count);

        List<List<string>> Of(IReadOnlySet<string> statics)
        {
            var found = records.Where(r => statics.Contains(BaseOf(r))).ToList();
            int named = statics.Sum(s => text.Split(s).Length - 1);
            return named == found.Count ? found : throw new InvalidOperationException($"{plugin}: the text of the hall names {named} pedestals, {found.Count} were understood");
        }
    }

    static string BaseOf(List<string> record) => record.Find(l => l.StartsWith("  Base: ", StringComparison.Ordinal))?["  Base: ".Length..];

    /// <summary>Gives a pedestal <see cref="Marker"/> as its enable parent, whatever it had.</summary>
    static void Follow(List<string> record, string plugin)
    {
        int old = record.IndexOf("  EnableParent:");
        if (old >= 0)
        {
            int after = record.FindIndex(old + 1, l => !l.StartsWith("   ", StringComparison.Ordinal));
            record.RemoveRange(old, (after < 0 ? record.Count : after) - old);
        }
        int at = record.IndexOf("  Placement:");
        if (at < 0) throw new InvalidOperationException($"{plugin}: a pedestal stands nowhere: {string.Join(' ', record.Select(l => l.Trim()))}");
        record.InsertRange(at, ["  EnableParent:", $"    Reference: {Marker}", "    Unknown: 0x000000"]);
    }

    /// <summary>Called by <c>tools/supports.ps1</c>.</summary>
    /// <param name="plugins">Folder of the text of the plugins.</param>
    public static int Run(string plugins)
    {
        var objects = OwnObjects.Read();
        int pedestals = 0;
        foreach (string folder in Directory.GetDirectories(plugins, Main + "-*").Order(StringComparer.Ordinal))
        {
            string plugin = Path.GetFileName(folder) + ".esp";
            foreach (string file in Directory.GetFiles(folder, "*.yaml", SearchOption.AllDirectories).Where(f => Path.GetFileName(Path.GetDirectoryName(f)).StartsWith(Hall + " ", StringComparison.Ordinal)))
            {
                string before = File.ReadAllText(file);
                var result = Alone(objects, before, plugin);
                bool same = result.Text == before.Replace("\r\n", "\n");
                if (!same) File.WriteAllText(file, result.Text, new UTF8Encoding(false));
                Console.WriteLine($"  {plugin}: {result.Pedestals} pedestals, {result.Removed} copies taken out{(same ? ", nothing to change" : "")}");
                pedestals += result.Pedestals;
            }
        }
        if (pedestals == 0) throw new InvalidOperationException($"no pedestal in the collection patches of {plugins}");
        Console.WriteLine($"supports: {pedestals} pedestals, 0 copies stand");
        return 0;
    }

    [GeneratedRegex(@"^Pedestal\d\d([A-Za-z]+)$")]
    private static partial Regex PedestalName();
}
