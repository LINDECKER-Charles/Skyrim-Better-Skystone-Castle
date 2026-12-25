using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CastleWorks;

/// <summary>Gives the collections one pedestal under each piece, the same whatever theme is on, in the text of the patches (<c>plugins/</c>).</summary>
/// <remarks>Until 2026-12-22, a pedestal followed the walls of the bare hall and had one copy per theme, in the dress of that theme. The copies go, and the
/// pedestal keeps following <see cref="Marker"/>. The room of a patch is reworked by hand in the Creation Kit, so everything else stays as it is, letter
/// for letter; run again, it changes nothing.
/// <para>Two long pedestals side by side also close up (<see cref="Joint"/>): their edges are bevelled, and the piece in the middle of the pair would stand over
/// the groove. They are temporary references, so every save follows.</para></remarks>
static partial class Supports
{
    const string Hall = "BSC_CollectionHall", Main = "BetterSkystoneCastle";

    /// <summary>EditorID and FormKey of the marker that the pedestals follow, that of the walls of the hall. It must stay on them: a save made while a theme
    /// dressed these walls holds each pedestal as disabled, and only its enable parent turns it on again.</summary>
    public const string MarkerName = "BSC_Shell_CollectionHall", Marker = "021438:" + Main + ".esp";

    /// <summary>Static of the long pedestal.</summary>
    public const string Long = "0F0101:" + Main + ".esp";

    /// <summary>Static of the square one.</summary>
    public const string Square = "0F0100:" + Main + ".esp";

    /// <summary>What <see cref="Alone"/> did.</summary>
    /// <param name="Text">With LF, whatever the text given had.</param>
    /// <param name="Removed">Copies taken out.</param>
    /// <param name="Closed">Pairs of pedestals brought together.</param>
    public sealed record Result(string Text, int Pedestals, int Removed, int Closed = 0);

    /// <summary>Two long pedestals of one size and height, side by side.</summary>
    /// <remarks>Measured on the model at scale 1: the body is 160.9 long, and its top is flat over 152.3 of them, the bevel left out. At that distance, from middle to middle, the
    /// two tops touch. The ends of the bodies then run into each other, so one of the two stands <see cref="Aside"/> further back: no two faces share a plane.</remarks>
    public static class Joint
    {
        const float Body = 160.9f, Top = 152.3f, Aside = .4f, Near = .05f;

        /// <summary>From the middle of one to the middle of the other, along them and across.</summary>
        static (float Along, float Across) Between(Pedestal a, Pedestal b)
        {
            var (sin, cos) = MathF.SinCos(a.Turn);
            float x = b.X - a.X, y = b.Y - a.Y;
            return (x * cos - y * sin, x * sin + y * cos);
        }

        /// <summary>True when they stand side by side, whatever is left between their tops.</summary>
        public static bool Pairs(Pedestal a, Pedestal b)
        {
            if (MathF.Abs(a.Z - b.Z) > Near || MathF.Abs(a.Scale - b.Scale) > .001f || MathF.Abs(MathF.Sin(a.Turn - b.Turn)) > .001f) return false;
            var (along, across) = Between(a, b);
            return MathF.Abs(across) < 1 && MathF.Abs(along) > Top * a.Scale * .9f && MathF.Abs(along) < Body * a.Scale + 1;
        }

        /// <summary>True when nothing opens between their tops.</summary>
        public static bool Closed(Pedestal a, Pedestal b) => MathF.Abs(Between(a, b).Along) < Top * a.Scale + Near;

        /// <summary>Both, as far from the middle of the pair as they should be.</summary>
        public static (Pedestal, Pedestal) Close(Pedestal a, Pedestal b)
        {
            var (sin, cos) = MathF.SinCos(a.Turn);
            float along = MathF.CopySign(Top * a.Scale / 2, Between(a, b).Along);
            float x = (a.X + b.X) / 2, y = (a.Y + b.Y) / 2;
            return (a with { X = x - along * cos - Aside / 2 * sin, Y = y + along * sin - Aside / 2 * cos }, b with { X = x + along * cos + Aside / 2 * sin, Y = y - along * sin + Aside / 2 * cos });
        }
    }

    /// <summary>Where a pedestal stands. <paramref name="Turn"/> is in radians, clockwise.</summary>
    public readonly record struct Pedestal(float X, float Y, float Z, float Turn, float Scale);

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
        int closed = CloseUp(pedestals.Where(p => BaseOf(p) == Long).ToList(), plugin);
        return new(string.Join('\n', records.SelectMany(r => r)), pedestals.Count, copies.Count, closed);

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

    /// <summary>Brings the pedestals that stand side by side together.</summary>
    /// <returns>Pairs that were open.</returns>
    static int CloseUp(IReadOnlyList<List<string>> pedestals, string plugin)
    {
        var at = pedestals.Select(p => Read(p, plugin)).ToArray();
        int closed = 0;
        for (int i = 0; i < at.Length; i++)
            for (int j = i + 1; j < at.Length; j++)
                if (Joint.Pairs(at[i], at[j]) && !Joint.Closed(at[i], at[j]))
                {
                    (at[i], at[j]) = Joint.Close(at[i], at[j]);
                    Move(pedestals[i], at[i]);
                    Move(pedestals[j], at[j]);
                    closed++;
                }
        return closed;
    }

    const string Position = "    Position: ", Rotation = "    Rotation: ", Size = "  Scale: ";

    static Pedestal Read(List<string> record, string plugin)
    {
        float[] Numbers(string field) => record.Find(l => l.StartsWith(field, StringComparison.Ordinal))?[field.Length..].Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray();
        return Numbers(Position) is [var x, var y, var z] ? new(x, y, z, Numbers(Rotation)?[2] ?? 0, Numbers(Size)?[0] ?? 1)
            : throw new InvalidOperationException($"{plugin}: a pedestal has no position: {string.Join(' ', record.Select(l => l.Trim()))}");
    }

    static void Move(List<string> record, Pedestal to)
    {
        // As doubles: a custom format keeps seven digits of a float, not enough for three decimals here.
        int line = record.FindIndex(l => l.StartsWith(Position, StringComparison.Ordinal));
        record[line] = string.Create(CultureInfo.InvariantCulture, $"{Position}{(double)to.X:0.###}, {(double)to.Y:0.###}, {(double)to.Z:0.###}");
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
                Console.WriteLine($"  {plugin}: {result.Pedestals} pedestals, {result.Removed} copies taken out, {result.Closed} pairs closed up{(same ? ", nothing to change" : "")}");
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
