using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CastleAudit;

/// <summary>What the player entrusts to one version of the plugins, and what a save remembers of it by FormID: <see cref="HoldingsReader"/> reads it from a
/// build, <see cref="HoldingChecks"/> compares a published one with the next. Records are named <c>ID:Plugin</c>.</summary>
/// <param name="Holders">Containers, mannequins, racks, stands: each reference that something is put in or on.</param>
/// <param name="Chests">Chests that show what they hold: the records that each one knows. Another one stays inside, neither shown nor counted.</param>
/// <param name="Scripts">Scripts that remember something, as <c>record script</c>, with the records that their properties name: a save keeps both.</param>
/// <param name="Things">Records of ours that a bag, a chest or a save holds by themselves, with their type.</param>
/// <param name="Aliases">Aliases by quest: a running quest keeps them by number.</param>
/// <param name="Rooms">Cells of ours: he may drop things there.</param>
sealed record Holdings(
    SortedDictionary<string, Holdings.Holder> Holders,
    SortedDictionary<string, string[]> Chests,
    SortedDictionary<string, SortedDictionary<string, string[]>> Scripts,
    SortedDictionary<string, string> Things,
    SortedDictionary<string, int[]> Aliases,
    SortedDictionary<string, Holdings.Room> Rooms)
{
    /// <param name="Kind">Container, mannequin, or the script of the game that makes it a stand.</param>
    /// <param name="Stays">Persistent: a save keeps it where it was, whatever the plugin says later.</param>
    /// <param name="Hidden">Out of sight as the plugin starts, with its marker or by itself.</param>
    /// <param name="Follows">The reference that shows or hides it, <c>!</c> before it when it does the opposite.</param>
    /// <param name="Empties">The game empties it every few days.</param>
    /// <param name="Within">The player reaches it from where people walk; null when no mesh says where they do on that storey.</param>
    /// <param name="Holds">What a new game finds inside, as <c>record count</c>: a save only keeps the difference.</param>
    public sealed record Holder(string Kind, string Base, string Cell, float[] At, bool Stays = false, bool Hidden = false, string Follows = null, bool Empties = false, bool? Within = null, string[] Holds = null);

    /// <param name="Resets">The game may put the cell back as it was: what lies on its floors goes.</param>
    /// <param name="Ways">Doors that lead there from another cell.</param>
    /// <param name="Floor">Where people walk, by squares of <see cref="HoldingsReader.Square"/> units: column, row, height.</param>
    public sealed record Room(string Name, bool Resets, int Ways, int[] Floor);

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static Holdings Parse(Stream file) => JsonSerializer.Deserialize<Holdings>(file, Options);

    /// <summary>One line for each entry: the next version adds lines, and changes none.</summary>
    public string ToJson()
    {
        return "{\n" + string.Join(",\n", Part(nameof(Holders), Holders), Part(nameof(Chests), Chests), Part(nameof(Scripts), Scripts), Part(nameof(Things), Things), Part(nameof(Aliases), Aliases), Part(nameof(Rooms), Rooms)) + "\n}\n";

        static string Part<T>(string name, SortedDictionary<string, T> entries) =>
            $"  \"{JsonNamingPolicy.CamelCase.ConvertName(name)}\": {{\n{string.Join(",\n", entries.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => $"    {JsonSerializer.Serialize(e.Key, Options)}: {JsonSerializer.Serialize(e.Value, Options)}"))}\n  }}";
    }

    public static SortedDictionary<string, T> Sorted<T>(IEnumerable<KeyValuePair<string, T>> entries)
    {
        var sorted = new SortedDictionary<string, T>(StringComparer.Ordinal);
        foreach (var (key, value) in entries) sorted[key] = value;
        return sorted;
    }
}
