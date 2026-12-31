using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Noggog;

namespace CastleWorks;

/// <summary>Carries the collections into the gallery of the guests, in the text of the patches (<c>plugins/</c>): each stretch of plinths goes to its new wall
/// as one rigid group, with its pedestals, pieces, casts, register and chest. How a piece was turned and set on its pedestal by hand does not change.</summary>
/// <remarks>A save keeps a persistent reference where it first met it: what it knows gets a new number (<see cref="Records.New"/>), and the old one goes to
/// <see cref="Retired"/>, where a number given here may end in its turn. A pedestal is read again from the plugin on each visit, and a chest walks to the marker it is linked to: both keep theirs. Run again,
/// it changes nothing.</remarks>
static class Regroup
{
    const string Main = "BetterSkystoneCastle", Hall = "BSC_CollectionHall";

    /// <summary>Origin, in the cell, of the hall that the groups leave.</summary>
    static readonly P3Float Before = new(8192, 8192, 8192);

    /// <param name="First">First number to give, by collection: past every number that its patch ever had.</param>
    public sealed record Table(Dictionary<string, string> First, Group[] Groups);

    /// <param name="From">x, y, z and turn in degrees of a point of the group, from the origin of the hall it leaves.</param>
    /// <param name="To">The same point from the origin of the gallery.</param>
    /// <param name="Records">By collection.</param>
    public sealed record Group(string Key, float[] From, float[] To, Dictionary<string, Records> Records);

    /// <param name="New">What gets a new number, as ranges.</param>
    /// <param name="Kept">What moves under its own.</param>
    public sealed record Records(string New = "", string Kept = "");

    /// <param name="Files">Text by file name, with LF, of the files that change.</param>
    /// <param name="Numbers">New number by former number.</param>
    public sealed record Result(IReadOnlyDictionary<string, string> Files, IReadOnlyDictionary<uint, uint> Numbers, int Moved);

    public static Table Read() => Layout.Read<Table>("regroup");

    /// <summary>What a group does to a point and to what stands there.</summary>
    /// <param name="turn">Radians, clockwise from above.</param>
    public static (P3Float Position, P3Float Rotation) Carry(P3Float position, P3Float rotation, P3Float from, P3Float to, float turn)
    {
        var offset = position - from;
        var at = Geometry.Turned(offset.X, offset.Y, turn) + to;
        return (new(at.X, at.Y, offset.Z + to.Z), Turned(rotation, turn));
    }

    /// <summary>The rotation of an object once the whole of its group turns about the vertical: its own axes, turned, read back as angles.</summary>
    static P3Float Turned(P3Float rotation, float turn)
    {
        // Upright, or upside down along x or y: nothing to work out, and nothing lost to rounding.
        if (rotation.X == 0 && rotation.Y == 0) return new(0, 0, Tidy(Geometry.Wrapped(rotation.Z + turn)));
        var axes = new[] { new P3Float(1, 0, 0), new P3Float(0, 1, 0), new P3Float(0, 0, 1) }.Select(a => Geometry.Rotated(a, rotation)).Select(a => Geometry.Turned(a.X, a.Y, turn) + new P3Float(0, 0, a.Z)).ToArray();
        // Rx(-x) * Ry(-y) * Rz(-z): the first line holds y, and z with it; the last column holds x.
        double sine = Math.Clamp(-axes[2].X, -1.0, 1.0), y = Math.Asin(sine);
        const double Straight = 0.99999;
        double x = Math.Abs(sine) < Straight ? Math.Atan2(axes[2].Y, axes[2].Z) : Math.Atan2(-axes[1].Z, axes[1].Y);
        double z = Math.Abs(sine) < Straight ? Math.Atan2(axes[1].X, axes[0].X) : 0;
        return new(Tidy((float)x), Tidy((float)y), Tidy((float)z));
    }

    /// A hair away from no turn at all is none.
    static float Tidy(float angle) => MathF.Abs(angle) < 1e-5f || MathF.Abs(angle - 2 * MathF.PI) < 1e-5f ? 0 : angle;

    /// <param name="files">Text of the patch by file name.</param>
    /// <param name="collection">End of its name.</param>
    /// <param name="origin">Of the gallery, in the cell.</param>
    /// <param name="spent">Numbers of the patch that a later version replaced again.</param>
    public static Result Move(Table table, IReadOnlyDictionary<string, string> files, string collection, P3Float origin, IReadOnlySet<uint> spent = null)
    {
        var groups = table.Groups.Where(g => g.Records.ContainsKey(collection)).Select(g => (Group: g, New: Numbers(g.Records[collection].New), Kept: Numbers(g.Records[collection].Kept))).ToList();
        uint next = Convert.ToUInt32(table.First[collection], 16);
        var numbers = groups.SelectMany(g => g.New).Order().ToDictionary(n => n, _ => next++);
        string plugin = $"{Main}-{collection}.esp", room = files.Keys.Single(IsRoom);
        var records = Split(files[room].Replace("\r\n", "\n"));
        var byNumber = records.Select(r => (Number: NumberOf(r, plugin), Record: r)).Where(r => r.Number != null).ToDictionary(r => r.Number.Value, r => r.Record);

        int left = numbers.Keys.Count(byNumber.ContainsKey), done = numbers.Values.Count(n => byNumber.ContainsKey(n) || spent?.Contains(n) == true);
        if (left == 0 && done == numbers.Count) return new(new Dictionary<string, string>(), numbers, 0);
        if (left != numbers.Count || done > 0) throw new InvalidOperationException($"{plugin}: {left} of the {numbers.Count} references to renumber are there, and {done} of the new ones");
        if (next > 0x1000) throw new InvalidOperationException($"{plugin}: a light plugin ends at FFF, not at {next - 1:X}");
        var known = groups.SelectMany(g => g.New.Concat(g.Kept)).ToHashSet();
        if (byNumber.Keys.Where(n => !known.Contains(n)).ToList() is { Count: > 0 } strays) throw new InvalidOperationException($"{plugin}: no group takes {string.Join(", ", strays.Select(s => $"{s:X6}"))}");

        foreach (var (group, fresh, kept) in groups)
            foreach (uint number in fresh.Concat(kept))
                Place(byNumber.TryGetValue(number, out var record) ? record : throw new InvalidOperationException($"{plugin}: {group.Key} holds {number:X6}, which is not in the hall"), group, origin);
        var changed = new Dictionary<string, string>();
        foreach (var (name, text) in files)
        {
            string before = text.Replace("\r\n", "\n");
            string after = Reference(plugin).Replace(name == room ? string.Join('\n', records.SelectMany(r => r)) : before,
                m => numbers.TryGetValue(Convert.ToUInt32(m.Groups[1].Value, 16), out uint number) ? $"{number:X6}:{plugin}" : m.Value);
            if (after != before) changed[name] = after;
        }
        return new(changed, numbers, byNumber.Count);
    }

    static bool IsRoom(string file) => Path.GetFileName(Path.GetDirectoryName(file) ?? "").StartsWith(Hall + " ", StringComparison.Ordinal) && Path.GetFileName(file) == "RecordData.yaml";

    static void Place(List<string> record, Group group, P3Float origin)
    {
        const string Position = "    Position: ", Rotation = "    Rotation: ";
        int at = record.FindIndex(l => l.StartsWith(Position, StringComparison.Ordinal)), turned = record.FindIndex(l => l.StartsWith(Rotation, StringComparison.Ordinal));
        var (position, rotation) = Carry(Vector(record[at][Position.Length..]), turned < 0 ? default : Vector(record[turned][Rotation.Length..]),
            Before + new P3Float(group.From[0], group.From[1], group.From[2]), origin + new P3Float(group.To[0], group.To[1], group.To[2]), (group.To[3] - group.From[3]) * Geometry.Degree);
        record[at] = Position + Text(position);
        if (turned >= 0) record.RemoveAt(turned);
        if (rotation != default) record.Insert(at + 1, Rotation + Text(rotation));

        static P3Float Vector(string text) => text.Split(", ").Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray() is [var x, var y, var z] ? new(x, y, z) : throw new FormatException(text);
        static string Text(P3Float v) => string.Create(CultureInfo.InvariantCulture, $"{v.X + 0f}, {v.Y + 0f}, {v.Z + 0f}");
    }

    internal static List<List<string>> Split(string text)
    {
        var records = new List<List<string>>();
        foreach (string line in text.Split('\n'))
            if (records.Count == 0 || line.StartsWith("- MutagenObjectType:", StringComparison.Ordinal) || !line.StartsWith(' ')) records.Add([line]);
            else records[^1].Add(line);
        return records;
    }

    static uint? NumberOf(List<string> record, string plugin) =>
        record.Count > 1 && Reference(plugin).Match(record[1]) is { Success: true } own && record[1].StartsWith("  FormKey: ", StringComparison.Ordinal) ? Convert.ToUInt32(own.Groups[1].Value, 16) : null;

    internal static Regex Reference(string plugin) => new(@"\b([0-9A-F]{6}):" + Regex.Escape(plugin), RegexOptions.CultureInvariant);

    static IReadOnlyList<uint> Numbers(string ranges) => ranges == "" ? [] : Retired.Parse(ranges).Order().ToList();

    /// <summary>Called by <c>tools/regroup.ps1</c>.</summary>
    /// <param name="plugins">Folder of the text of the plugins.</param>
    public static int Run(string plugins)
    {
        var (table, retired) = (Read(), Retired.Read());
        var origin = GalleryWriter.Room.Read().OriginInCell;
        foreach (string collection in table.First.Keys)
        {
            string plugin = $"{Main}-{collection}";
            var files = Directory.GetFiles(Path.Combine(plugins, plugin), "*.yaml", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllText);
            var spent = retired.Single(r => r.Key.Name == plugin).Value;
            var result = Move(table, files, collection, origin, spent);
            if (result.Numbers.Keys.Where(n => !spent.Contains(n)).ToList() is { Count: > 0 } missing) throw new InvalidOperationException($"{plugin}: layouts/retired.json has no {string.Join(", ", missing.Select(n => $"{n:X6}"))}");
            if (result.Moved > 0 && result.Numbers.Values.Where(spent.Contains).ToList() is { Count: > 0 } used) throw new InvalidOperationException($"{plugin}: {used[0]:X6} served already");
            foreach (var (file, text) in result.Files) File.WriteAllText(file, text, new UTF8Encoding(false));
            Console.WriteLine($"  {plugin}: {result.Moved} references carried, {(result.Moved == 0 ? 0 : result.Numbers.Count)} of them under a new number{(result.Moved == 0 ? ", nothing to change" : "")}");
        }
        return 0;
    }
}
