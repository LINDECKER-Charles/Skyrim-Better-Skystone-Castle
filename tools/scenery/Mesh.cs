using System.Numerics;

namespace CastleScenery;

/// <summary>What the player sees and bumps into, in the frame of the model.</summary>
/// <param name="Parts">Visible shapes.</param>
/// <param name="Collision">Triangles that stop the player and the crosshair. Empty when nothing does.</param>
/// <param name="Layers">Collision layer of each triangle, from its rigid body. Null when it is not known: the crosshair then meets every triangle.</param>
sealed record Mesh(IReadOnlyList<MeshPart> Parts, IReadOnlyList<Vector3> Collision, IReadOnlyList<int> Layers = null)
{
    public static readonly Mesh Empty = new(Array.Empty<MeshPart>(), Array.Empty<Vector3>());

    /// <summary>Corners of the shapes that have a body: glows, flames and smoke are left out, unless the model is nothing else.</summary>
    public IReadOnlyList<Vector3> Body { get; } = Parts.Any(p => !p.IsGlow)
        ? Parts.Where(p => !p.IsGlow).SelectMany(p => p.Corners).ToList()
        : Parts.SelectMany(p => p.Corners).ToList();

    /// <summary>Collision layers of the triangles, each one once.</summary>
    public IEnumerable<int> UsedLayers => Layers?.Distinct() ?? [];

    /// <summary>Whether the crosshair meets a triangle of the collision.</summary>
    public bool IsPicked(int triangle, CollisionLayers layers) => Layers == null || layers.IsPicked(Layers[triangle]);
}

/// <param name="Corners">Three per triangle.</param>
/// <param name="Tint">Colour of each corner, that the texture is multiplied by. The game paints potions and gems this way.</param>
/// <param name="Texture">Path of the colour texture, or an empty string.</param>
sealed record MeshPart(string Name, Vector3[] Corners, Vector2[] TextureAt, Vector3[] Tint, string Texture, bool HasHoles, bool IsGlow);
