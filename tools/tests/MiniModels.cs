using System.Numerics;
using CastleScenery;
using CastleWorks;

namespace CastleTests;

/// <summary>Models made of one block each, as the stands of the showroom need them.</summary>
static class MiniModels
{
    public const string Shape = "Body", Flame = "Flame";

    /// <param name="models">Path under <c>meshes</c>, triangles, and what someone saw of it: null for a model that nobody has looked at.</param>
    public static StandModels Of(params (string Path, Vector3[] Corners, Review Review)[] models)
    {
        var known = models.ToDictionary(m => GameFiles.ModelPath(m.Path), m => m);
        var meshes = new MeshReader(known.ToDictionary(m => m.Key, m => MeshOf(m.Value.Corners)));
        var reviews = new Reviews(known.Where(m => m.Value.Review != null).ToDictionary(m => m.Key, m => m.Value.Review));
        return new(meshes, reviews, path => known.ContainsKey(path) ? [Shape] : null, path => known.ContainsKey(path) ? [new(Shape, true, new(Shape, null), [])] : null);
    }

    public static Mesh MeshOf(Vector3[] corners) => new([new(Shape, corners, new Vector2[corners.Length], new Vector3[corners.Length], "", false, false)], corners);
}

/// <summary>What holds the pieces of a stand of the showroom that hang, as blocks.</summary>
static class MiniSupports
{
    /// <summary>A beam on two posts, with three arms: see <c>assets/meshes/BSC/Showroom/Rack.json</c>.</summary>
    public static Vector3[] Rack =>
    [
        .. Solid.Box(new(-141, -13, 0), new(-115, 13, 264)), .. Solid.Box(new(115, -13, 0), new(141, 13, 264)), .. Solid.Box(new(-146, -15, 262), new(146, 15, 291)),
        .. new[] { -86, 0, 86 }.SelectMany(x => Solid.Box(new(x - 6.5f, -66, 254), new(x + 6.5f, 66, 267))),
    ];

    /// <summary>A rail from pier to pier, over a stand of the wall.</summary>
    public static Vector3[] Rail => [.. Solid.Box(new(-184, -5, 0), new(184, 5, 7))];

    /// <summary>A bay of the room between two piers, its face at 0, with the foot of its wall.</summary>
    public static Vector3[] Bay => [.. Solid.Box(new(-256, 0, 0), new(256, 20, 400)), .. Solid.Box(new(-256, -32, 0), new(256, 0, 25))];
}
