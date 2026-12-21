using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CastleScenery;

/// <summary>What holds a model in place.</summary>
enum Mount
{
    /// Stands on a floor, a table or a shelf.
    Stands,
    /// Is fixed to a wall by its back, or lies on it.
    Wall,
    /// Lies flat or hangs flat on a wall, on either side: a weapon. Its front is one of its two flat sides.
    Flat,
    /// Hangs from the ceiling.
    Ceiling,
    /// Nothing holds it: a flame, a glow, a marker.
    Free,
    /// Is part of the walls and floors.
    Room,
}

/// <summary>What someone saw when looking at a model: which way it faces and what holds it.</summary>
/// <param name="Front">Side meant for the visitor, as an axis of the model ("-Y", "+X"...). Null when every side will do.</param>
/// <param name="Up">Side that must stay on top. Null when it may lie on any side.</param>
/// <param name="Lean">Degrees it may lean, for a book on a lectern.</param>
/// <param name="Gap">Room that may be left behind a wall piece: walls are uneven, and a banner hangs from a post.</param>
sealed record Review(Mount Mount, string Front = null, string Up = "+Z", float Lean = 12, float Gap = 16)
{
    public Vector3? FrontAxis => Axis(Front);
    public Vector3? UpAxis => Axis(Up);

    static Vector3? Axis(string name)
    {
        if (name == null) return null;
        var axis = name[1..] switch { "X" => Vector3.UnitX, "Y" => Vector3.UnitY, "Z" => Vector3.UnitZ, _ => throw new InvalidOperationException($"unknown axis {name}") };
        return name[0] == '-' ? -axis : axis;
    }
}

/// <summary>Every model that someone has looked at. A model that is not here cannot be placed: that is what keeps pieces from being turned by guess.</summary>
sealed class Reviews
{
    static readonly JsonSerializerOptions Format = new() { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
    readonly IReadOnlyDictionary<string, Review> byModel;

    public Reviews(IReadOnlyDictionary<string, Review> byModel) => this.byModel = byModel;

    public static Reviews Load(string file) => new(JsonSerializer.Deserialize<Dictionary<string, Review>>(File.ReadAllText(file), Format));

    /// <returns>Null when nobody has looked at the model yet.</returns>
    public Review this[string model] => byModel.GetValueOrDefault(model);
}
