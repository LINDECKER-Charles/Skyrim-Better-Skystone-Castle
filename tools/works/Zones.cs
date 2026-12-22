using System.Text.Json;
using System.Text.RegularExpressions;
using Noggog;

namespace CastleWorks;

/// <summary>Named parts of the cells, which the decoration themes address (<c>tools/works/layouts/zones.json</c>). Every cell that has zones is
/// cut into them with nothing left over: the first zone of the cell whose box holds a point takes it, and the one zone of the cell that has no
/// box takes what no box holds.</summary>
/// <remarks>Mutagen and Noggog only, so that other tools can compile this file as it is.</remarks>
sealed class Zones
{
    /// <summary>Every zone that a theme may decorate.</summary>
    public const string Everywhere = "*";

    /// <summary>Marks a set in a zone expression: <c>#Hall</c>.</summary>
    public const char SetMark = '#';

    static readonly Regex Name = new("^[A-Z][A-Za-z0-9]*$", RegexOptions.CultureInvariant);

    /// <param name="Key">PascalCase, never the EditorID of a cell. It goes into EditorIDs and FormID keys: it never changes once delivered.</param>
    /// <param name="Cell">EditorID of the cell, or <see cref="Exterior.World"/> for the outside.</param>
    /// <param name="Section">Section that must be bought before anything there can be reached; none when it is open from the start.</param>
    /// <param name="Boxes"><c>[x0, y0, z0, x1, y1, z1]</c> in cell coordinates, from inclusive to exclusive. None for the zone that takes the
    /// rest of its cell.</param>
    /// <param name="Themed">False for the zones that no theme ever decorates: they are in no set and outside <see cref="Everywhere"/>.</param>
    /// <param name="Far">Outside, seen from beyond the cells that the game loads around the player: its large pieces are drawn at any distance.</param>
    public record Zone(string Key, string Cell, string Section = null, float[][] Boxes = null, bool Themed = true, bool Far = false)
    {
        public bool Holds(P3Float at) => Boxes?.Any(b => at.X >= b[0] && at.X < b[3] && at.Y >= b[1] && at.Y < b[4] && at.Z >= b[2] && at.Z < b[5]) == true;
    }

    /// <param name="Sets">Named lists of themed zones: <c>Hall</c>, <c>Wings</c>.</param>
    public record Data(Zone[] Zones, Dictionary<string, string[]> Sets);

    static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    readonly Dictionary<string, Zone> byKey;
    readonly Dictionary<string, Zone[]> byCell;
    readonly Dictionary<string, string[]> sets;

    public Zones(Data data)
    {
        All = data.Zones ?? throw new InvalidOperationException("zones: no zone");
        sets = data.Sets ?? new();
        byKey = new(StringComparer.Ordinal);
        foreach (var zone in All)
        {
            if (!Name.IsMatch(zone.Key ?? "")) throw new InvalidOperationException($"zones: \"{zone.Key}\" is not PascalCase");
            if (string.IsNullOrEmpty(zone.Cell)) throw new InvalidOperationException($"zones: {zone.Key} has no cell");
            if (!byKey.TryAdd(zone.Key, zone)) throw new InvalidOperationException($"zones: two zones are named {zone.Key}");
            if (zone.Far && zone.Cell != Exterior.World) throw new InvalidOperationException($"zones: {zone.Key} is seen from afar, but lies inside");
            if (zone.Boxes?.FirstOrDefault(b => b.Length != 6 || b[0] >= b[3] || b[1] >= b[4] || b[2] >= b[5]) is { } wrong)
                throw new InvalidOperationException($"zones: {zone.Key} has a box that is not [x0, y0, z0, x1, y1, z1] with each start below its end: [{string.Join(", ", wrong)}]");
        }
        byCell = All.GroupBy(z => z.Cell, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
        foreach (var (cell, zones) in byCell)
        {
            if (byKey.ContainsKey(cell)) throw new InvalidOperationException($"zones: the zone {cell} bears the name of a cell");
            int rest = zones.Count(z => z.Boxes == null || z.Boxes.Length == 0);
            if (rest != 1) throw new InvalidOperationException($"zones: {cell} has {rest} zones without a box; one, and one only, takes what the boxes leave");
        }
        foreach (var (set, members) in sets)
        {
            if (!Name.IsMatch(set)) throw new InvalidOperationException($"zones: \"{set}\" is not a set name");
            if (members.FirstOrDefault(m => !byKey.TryGetValue(m, out var zone) || !zone.Themed) is { } stray) throw new InvalidOperationException($"zones: set {set} names {stray}, which is not a themed zone");
        }
    }

    public static Zones Parse(string json) => new(JsonSerializer.Deserialize<Data>(json, Options));

    public static Zones Parse(Stream json) => new(JsonSerializer.Deserialize<Data>(json, Options));

    /// <summary>In the order of the file.</summary>
    public IReadOnlyList<Zone> All { get; }

    public IReadOnlyCollection<string> Cells => byCell.Keys;

    public IReadOnlyDictionary<string, string[]> Sets => sets;

    public Zone this[string key] => byKey.TryGetValue(key, out var zone) ? zone : throw new InvalidOperationException($"there is no zone {key}");

    public bool Contains(string key) => byKey.ContainsKey(key);

    /// <summary>The zone of a point of a cell.</summary>
    public string Of(string cell, P3Float at)
    {
        if (!byCell.TryGetValue(cell, out var zones)) throw new InvalidOperationException($"the cell {cell} has no zone");
        return (zones.FirstOrDefault(z => z.Holds(at)) ?? zones.Single(z => z.Boxes == null || z.Boxes.Length == 0)).Key;
    }

    /// <summary>Zones of a zone expression: a zone, the EditorID of a cell (its themed zones), <see cref="Everywhere"/> (every themed zone) or a
    /// set (<c>#Wings</c>). In the order of the file.</summary>
    public IReadOnlyList<string> Expand(string expression)
    {
        if (expression == Everywhere) return All.Where(z => z.Themed).Select(z => z.Key).ToList();
        if (expression?.StartsWith(SetMark) == true)
            return sets.TryGetValue(expression[1..], out var members) ? All.Where(z => members.Contains(z.Key)).Select(z => z.Key).ToList()
                : throw new InvalidOperationException($"there is no set of zones {expression[1..]}");
        if (expression != null && byKey.ContainsKey(expression)) return new[] { expression };
        if (expression != null && byCell.TryGetValue(expression, out var inCell)) return inCell.Where(z => z.Themed).Select(z => z.Key).ToList();
        throw new InvalidOperationException($"\"{expression}\" is neither a zone, a cell, a set nor {Everywhere}");
    }
}
