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
    /// Hangs from another piece of the same enable parent, which the ceiling or a wall holds in the end: a bone on its chain, a chain on its hook, herbs under a shelf.
    /// Or lies on what is below it, once taken down.
    Hung,
    /// Runs from wall to wall: a pipe, a beam. The walls it meets hold it, or a held piece of the same enable parent that it touches.
    Span,
    /// Is a piece of a suit on its stand, drawn around one body with the others: it lies in them, and touches the ground or one of them that does.
    Worn,
}

/// <summary>What someone saw when looking at a model: which way it faces and what holds it.</summary>
/// <param name="Front">Side meant for the visitor, as an axis of the model ("-Y", "+X"...). Null when every side will do.</param>
/// <param name="Up">Side that must stay on top. Null when it may lie on any side.</param>
/// <param name="Lean">Degrees it may lean, for a book on a lectern.</param>
/// <param name="Gap">Room that may be left behind a wall piece: walls are uneven, and a banner hangs from a post.</param>
/// <param name="Hangs">A wall piece that may hang from the ceiling too: moss.</param>
/// <param name="Stacks">Stands on another one of its model, in the same place and turned the same way: a plinth whose foot is wider than its rim.</param>
/// <param name="Ends">Both of its ends must touch something, not only one: a chain, a rib.</param>
/// <param name="Bears">A rod or a post that a cloth goes over: see <see cref="ClothCheck"/>. Standing on its own feet, it also holds what hangs from it: a pot on its spit. Of a hung one: a leg, that holds the rest of the skeleton when it lies on the ground.</param>
/// <param name="Cloth">False for what sways and is no cloth: a mushroom, game on its hook. Any other model that sways is judged as one.</param>
/// <param name="Skew">Degrees that the model is made askew, around its top: a shield drawn for an arm, whose back is not square to an axis. What has one lies flat on its wall.</param>
sealed record Review(Mount Mount, string Front = null, string Up = "+Z", float Lean = 12, float Gap = Review.UsualGap, bool Ends = false, bool Hangs = false, bool Stacks = false, bool Bears = false, bool Cloth = true, float Skew = 0)
{
    public const float UsualGap = 16;

    public Vector3? FrontAxis => Axis(Front) is { } front ? Vector3.Transform(front, Quaternion.CreateFromAxisAngle(UpAxis ?? Vector3.UnitZ, Skew * MathF.PI / 180)) : null;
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
    /// The folder next to models.json, one file per author: each theme its own, so that no two lanes write the same file.
    public const string Folder = "models";
    static readonly JsonSerializerOptions Format = new() { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
    readonly IReadOnlyDictionary<string, Review> byModel;

    public Reviews(IReadOnlyDictionary<string, Review> byModel) => this.byModel = byModel;

    /// <summary>Reads models.json, then every file of the <see cref="Folder"/> beside it, when there is one.</summary>
    /// <exception cref="InvalidOperationException">Two files give one model different lines.</exception>
    public static Reviews Load(string file)
    {
        string folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), Folder);
        var files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json").Order(StringComparer.OrdinalIgnoreCase).Prepend(file) : [file];
        var byModel = new Dictionary<string, (Review Review, string File)>(StringComparer.Ordinal);
        foreach (string one in files)
            foreach (var (model, review) in JsonSerializer.Deserialize<Dictionary<string, Review>>(File.ReadAllText(one), Format))
                if (!byModel.TryAdd(model, (review, one)) && byModel[model].Review != review)
                    throw new InvalidOperationException($"{model} has two different lines, in {Path.GetFileName(byModel[model].File)} and {Path.GetFileName(one)}");
        return new(byModel.ToDictionary(m => m.Key, m => m.Value.Review));
    }

    /// <summary>The models that have a line.</summary>
    public IEnumerable<string> Models => byModel.Keys;

    /// <returns>Null when nobody has looked at the model yet.</returns>
    public Review this[string model] => byModel.GetValueOrDefault(model);
}
