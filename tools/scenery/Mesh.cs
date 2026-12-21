using System.Numerics;

namespace CastleScenery;

/// <summary>What the player sees and bumps into, in the frame of the model.</summary>
/// <param name="Parts">Visible shapes.</param>
/// <param name="Collision">Triangles that stop the player and the crosshair. Empty when nothing does.</param>
sealed record Mesh(IReadOnlyList<MeshPart> Parts, IReadOnlyList<Vector3> Collision)
{
    public static readonly Mesh Empty = new(Array.Empty<MeshPart>(), Array.Empty<Vector3>());

    /// <summary>Corners of the shapes that have a body: glows, flames and smoke are left out, unless the model is nothing else.</summary>
    public IReadOnlyList<Vector3> Body { get; } = Parts.Any(p => !p.IsGlow)
        ? Parts.Where(p => !p.IsGlow).SelectMany(p => p.Corners).ToList()
        : Parts.SelectMany(p => p.Corners).ToList();
}

/// <param name="Corners">Three per triangle.</param>
/// <param name="Tint">Colour of each corner, that the texture is multiplied by. The game paints potions and gems this way.</param>
/// <param name="Texture">Path of the colour texture, or an empty string.</param>
sealed record MeshPart(string Name, Vector3[] Corners, Vector2[] TextureAt, Vector3[] Tint, string Texture, bool HasHoles, bool IsGlow);
