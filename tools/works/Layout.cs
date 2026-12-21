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
    public record Piece(string Key, string Base, float[] At, float[] Turn = null, float Scale = 1, float? Radius = null)
    {
        public FormKey Object => FormKey.Factory(Base);
        public P3Float Position => new(At[0], At[1], At[2]);
        public P3Float Rotation => Turn == null ? default : new(Turn[0] * Geometry.Degree, Turn[1] * Geometry.Degree, Turn[2] * Geometry.Degree);
    }

    public static T Read<T>(string name)
    {
        using var file = typeof(Layout).Assembly.GetManifestResourceStream($"{name}.json") ?? throw new InvalidOperationException($"no layout named {name}");
        return JsonSerializer.Deserialize<T>(file, Options);
    }
}
