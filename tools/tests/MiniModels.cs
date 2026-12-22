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
