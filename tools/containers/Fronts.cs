using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CastleContainers;

/// <summary>Which way a model of the game faces, as someone saw it from its six sides.</summary>
/// <param name="Front">Side meant for the visitor, as an axis of the model ("+Y", "-Z"...). Null when every side will do.</param>
/// <param name="Up">Side that stays on top: the neck of a breastplate, not its chest.</param>
sealed record Facing(string Up, string Front = null)
{
    public static Vector3 Axis(string name)
    {
        var axis = name is { Length: 2 } && name[0] is '+' or '-' ? name[1] switch { 'X' => Vector3.UnitX, 'Y' => Vector3.UnitY, 'Z' => Vector3.UnitZ, _ => Vector3.Zero } : Vector3.Zero;
        if (axis == Vector3.Zero) throw new InvalidOperationException($"unknown axis {name}");
        return name[0] == '-' ? -axis : axis;
    }
}

/// <summary>What has a face, in a recipe, shows it to the visitor and stands on its feet. Once built, a container is one model: nothing sees any more that the breastplate on it hangs by the
/// waist, or that its helmets look at the wall. A piece of armour or of clothing, a skull or a board for weapons that has no line in <c>assets/fronts.json</c> is refused: nobody has looked at it.</summary>
sealed class Fronts
{
    public const string File = "fronts.json";

    /// How far a piece may turn away from the visitor, and lean, in degrees: a helmet looks a little aside, a shield leans on what is behind it.
    const float Aside = 45, Lean = 30;

    /// Rings and amulets lie as they fall.
    static readonly Regex Faced = new(@"(^|/)(armor|clothes)/(?!amuletsandrings/)|skull|/wrplaque", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly JsonSerializerOptions Format = new() { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    readonly IReadOnlyDictionary<string, Facing> byMesh;

    /// <param name="byMesh">Under the path of the model, without its extension.</param>
    public Fronts(IReadOnlyDictionary<string, Facing> byMesh) => this.byMesh = byMesh.ToDictionary(f => Key(f.Key), f => f.Value);

    public static Fronts Load(string assets) => new(JsonSerializer.Deserialize<Dictionary<string, Facing>>(System.IO.File.ReadAllText(Path.Combine(assets, File)), Format));

    /// <summary>The visitor stands at -Y. A piece placed by its own origin follows the body or the model that it is drawn on, and a loose one lies as it fell.</summary>
    /// <exception cref="InvalidOperationException">A piece turns its back, lies on its side, or was never looked at.</exception>
    public Recipe Check(Recipe recipe)
    {
        var problems = (recipe.Parts ?? []).Where(p => !p.Own && !p.Loose).Select(p => (p.Mesh, Problem: Problem(p))).Where(p => p.Problem != null).Select(p => $"{p.Mesh} {p.Problem}").ToList();
        return problems.Count == 0 ? recipe : throw new InvalidOperationException(string.Join("; ", problems));
    }

    string Problem(Part part)
    {
        if (!byMesh.TryGetValue(Key(part.Mesh), out var facing)) return Faced.IsMatch(Key(part.Mesh)) ? $"has no line in {File}: look at it from its six sides, and say where its front and its top are" : null;
        var top = Vector3.TransformNormal(Facing.Axis(facing.Up), part.Pose);
        if (top.Z < Cosine(Lean)) return FormattableString.Invariant($"does not stand up: its top points to {top.X:0.0}, {top.Y:0.0}, {top.Z:0.0}");
        if (facing.Front == null) return null;
        var face = Vector3.TransformNormal(Facing.Axis(facing.Front), part.Pose);
        return -face.Y < Cosine(Aside) ? FormattableString.Invariant($"does not face the visitor: its front points to {face.X:0.0}, {face.Y:0.0}, {face.Z:0.0}") : null;
    }

    static float Cosine(float degrees) => MathF.Cos(degrees * MathF.PI / 180);

    static string Key(string mesh) => mesh.Replace('\\', '/').ToLowerInvariant();
}
