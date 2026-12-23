using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Noggog;

namespace CastleWorks;

/// <summary>Where the objects of a room go. Kept in the files of the layouts folder: they are drawn and checked with a renderer, not by hand.</summary>
static class Layout
{
    static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <param name="Key">Name of the object, unique in its room: it gives the FormID.</param>
    /// <param name="At">Relative to the origin of the room.</param>
    /// <param name="Turn">Around each axis, in degrees.</param>
    /// <param name="Radius">Lights only: added to the one of the light.</param>
    /// <param name="Moves">For a model given by its path: it moves by a behaviour graph, which a static would never play. It becomes a movable static.</param>
    /// <param name="Fade">Lights only: added to the strength of the light.</param>
    public record Piece(string Key, string Base, float[] At, float[] Turn = null, float Scale = 1, float? Radius = null, bool Moves = false, float? Fade = null)
    {
        public FormKey Object => FormKey.Factory(Base);
        public P3Float Position => new(At[0], At[1], At[2]);
        public P3Float Rotation => Turn == null ? default : new(Turn[0] * Geometry.Degree, Turn[1] * Geometry.Degree, Turn[2] * Geometry.Degree);
    }

    /// <param name="At">Middle of the box, relative to the origin of the room.</param>
    public record Box(string Key, float[] At, float[] Size)
    {
        public P3Float Middle => new(At[0], At[1], At[2]);
        public P3Float Extent => new(Size[0], Size[1], Size[2]);
    }

    /// <summary>What becomes of a room of the castle.</summary>
    /// <param name="Cell">EditorID, or FormID when it is outside.</param>
    /// <param name="Gone">References of the castle that are taken out.</param>
    /// <param name="Uses">What the player can use there: a writer gives each one its script.</param>
    /// <param name="Blocked">Where people can no longer walk, because something stands there now.</param>
    /// <param name="Markers">Places that people are sent to.</param>
    /// <param name="Moved">Markers of the castle, given by their base, that change place.</param>
    /// <param name="Beds">Beds kept for the people of the castle.</param>
    public record Room(string Key, string Cell, string[] Gone = null, Piece[] Pieces = null, Piece[] Uses = null, Piece[] Racks = null, Box[] Blocked = null,
        Piece[] Markers = null, Piece[] Moved = null, string[] Beds = null, Piece[] Plates = null);

    /// <param name="Bed">Bed of the castle, kept for them.</param>
    /// <param name="At">Where they stand when they arrive, next to the bed.</param>
    public record GuestRoom(string Key, string Section, string Title, string Bed, float[] At, float Turn, Guest[] Guests);

    /// <param name="Face">NPC of the game whose face, voice and race they borrow.</param>
    /// <param name="Rent">Gold per day.</param>
    /// <param name="Spending">Gold per day on food and drink, when someone sells them.</param>
    /// <param name="Tip">Most gold they may leave on top of that in a day. 0 for the ones who never do.</param>
    /// <param name="Gift">Leveled list, drawn <paramref name="GiftCount"/> times a day.</param>
    public record Guest(string Key, string Name, string Trade, string Face, string Outfit, int Rent, int Spending, int Tip, string Gift, int GiftCount, string GiftName);

    public static T Read<T>(string name)
    {
        using var file = typeof(Layout).Assembly.GetManifestResourceStream($"{name}.json") ?? throw new InvalidOperationException($"no layout named {name}");
        return JsonSerializer.Deserialize<T>(file, Options);
    }

    public static T Parse<T>(Stream file) => JsonSerializer.Deserialize<T>(file, Options);

    /// <summary>Every layout of a folder of the layouts (<c>themes</c>), in the order of their names.</summary>
    /// <param name="parse">Reads one file, and refuses it when it is wrong.</param>
    public static IReadOnlyList<T> ReadAll<T>(string folder, Func<Stream, T> parse)
    {
        string prefix = folder + "/";
        return typeof(Layout).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).Select(name =>
            {
                using var file = typeof(Layout).Assembly.GetManifestResourceStream(name);
                try { return parse(file); }
                catch (JsonException problem) { throw new InvalidOperationException($"{name}: {problem.Message}"); }
            }).ToList();
    }

    /// <summary>The zones of the cells, from <c>zones.json</c>.</summary>
    public static Zones Zones()
    {
        using var file = typeof(Layout).Assembly.GetManifestResourceStream("zones.json") ?? throw new InvalidOperationException("no layout named zones");
        return CastleWorks.Zones.Parse(file);
    }
}
