using System.Numerics;
using CastleScenery;

namespace CastleContainers;

/// <summary>The pieces of a recipe, each at its place, with its flat faces and glows.</summary>
/// <param name="Placed">Part, and what takes its model to its place.</param>
/// <param name="Boxes">Collision, as two opposite corners.</param>
sealed record Assembly(IReadOnlyList<(Part Part, Matrix4x4 Place)> Placed, IReadOnlyList<(Vector3 Low, Vector3 High)> Boxes, Material Material,
    IReadOnlyList<Flat> Flats, IReadOnlyList<Glow> Glows, IReadOnlyList<Ramp> Ramps, IReadOnlyList<Flight> Flights)
{
    public static Assembly Build(Recipe recipe, MeshReader meshes)
    {
        var placed = new List<(Part, Matrix4x4)>();
        var below = new List<IReadOnlyList<Vector3>>();
        foreach (var part in recipe.Parts ?? [])
        {
            var body = Body(part, meshes);
            var turn = part.Pose * Matrix4x4.CreateScale(part.Scale);
            var turned = body.Select(p => Vector3.Transform(p, turn)).ToList();
            var (low, high) = Solid.Bounds(turned);
            var move = new Vector3(part.At[0] - (low.X + high.X) / 2, part.At[1] - (low.Y + high.Y) / 2, 0);
            if (part.Own) move = new(part.At[0], part.At[1], part.At[2]);
            else move.Z = (part.At.Length == 3 ? part.At[2] : Landing(turned.Select(p => p + move).ToList(), low.Z, below)) - low.Z;
            placed.Add((part, turn * Matrix4x4.CreateTranslation(move)));
            below.Add(turned.Select(p => p + move).ToList());
        }
        var boxes = recipe.Collision?.Select(b => (new Vector3(b[0], b[1], b[2]), new Vector3(b[3], b[4], b[5]))).ToList()
            ?? (below.Count == 0 ? [] : [Solid.Bounds(below.SelectMany(p => p))]);
        return new(placed, boxes, recipe.Material, recipe.Flats ?? [], recipe.Glows ?? [], recipe.Ramps ?? [], recipe.Flights ?? []);
    }

    static IReadOnlyList<Vector3> Body(Part part, MeshReader meshes)
    {
        var mesh = meshes[part.File];
        if (mesh.Parts.Count == 0) throw new InvalidOperationException($"{part.File} is not in the base game, or shows nothing");
        var body = mesh.Parts.Where(p => !p.IsGlow && Keeps(part, p.Name)).SelectMany(p => p.Corners).ToList();
        if (part.Within == null) return body;
        var cut = Clipper.Inside(body.Select(p => new Corner(p, default, default, default)).ToList(), part.Within).Select(c => c.At).ToList();
        return cut.Count > 0 ? cut : throw new InvalidOperationException($"{part.File} has nothing within {string.Join(", ", part.Within)}");
    }

    /// <summary>Blood is drawn on weapons that have just hit something. The Bloodskal Blade is named after it.</summary>
    public static bool Keeps(Part part, string shape) =>
        !shape.Replace("BloodSword", "").Contains("Blood", StringComparison.OrdinalIgnoreCase) && part.Without?.Any(w => shape.StartsWith(w, StringComparison.OrdinalIgnoreCase)) != true;

    /// Height of the underside of a piece that falls from above onto the others. Both ways, so that a rim is not missed between two corners.
    static float Landing(IReadOnlyList<Vector3> piece, float low, IReadOnlyList<IReadOnlyList<Vector3>> below)
    {
        if (below.Count == 0) return 0;
        const float Above = 1000;
        var floor = new Space(below.Select((b, i) => (i, b)));
        var falling = new Space(new[] { (0, piece) });
        var (from, to) = Solid.Bounds(piece);
        float room = Solid.Points(piece).Min(p => floor.Cast(p + Vector3.UnitZ * Above, -Vector3.UnitZ).Distance) - Above;
        foreach (var p in below.SelectMany(Solid.Points).Where(p => p.X >= from.X && p.X <= to.X && p.Y >= from.Y && p.Y <= to.Y))
            room = MathF.Min(room, falling.Cast(p - Vector3.UnitZ * Above, Vector3.UnitZ).Distance - Above);
        return MathF.Max(0, low - MathF.Min(room, low));
    }
}
