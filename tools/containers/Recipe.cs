using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using CastleScenery;

namespace CastleContainers;

/// <summary>A model that the base game does not have: pieces of the base game put together, flat faces and glowing pictures.</summary>
/// <param name="Parts">In the order they are put down: a piece can only rest on the ones before it.</param>
/// <param name="Collision">Boxes that stop the player and the crosshair: x, y, z of two opposite corners. Left out: one box around the parts.</param>
/// <param name="Material">What steps and blows sound like.</param>
/// <param name="Flats">Flat faces, that nothing collides with.</param>
/// <param name="Glows">Pictures that give their own light, that nothing collides with.</param>
sealed record Recipe(IReadOnlyList<Part> Parts = null, IReadOnlyList<float[]> Collision = null, Material Material = Material.Wood,
    IReadOnlyList<Flat> Flats = null, IReadOnlyList<Glow> Glows = null)
{
    internal static readonly JsonSerializerOptions Format = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };

    public static Recipe Load(string file)
    {
        var recipe = JsonSerializer.Deserialize<Recipe>(File.ReadAllText(file), Format);
        recipe = recipe with { Parts = recipe.Parts ?? [], Flats = recipe.Flats ?? [], Glows = recipe.Glows ?? [] };
        if (recipe.Parts.Count + recipe.Flats.Count + recipe.Glows.Count == 0) throw new InvalidOperationException($"{file} has no parts, flats nor glows");
        if (recipe.Parts.FirstOrDefault(p => p.Mesh == null || p.At is not { Length: 2 or 3 } || p.Turn is { Length: not 3 }) is { } bad)
            throw new InvalidOperationException($"{file}: a part needs a mesh, two or three numbers in \"at\" and three in \"turn\": {bad.Mesh}");
        if (recipe.Collision?.Any(b => b.Length != 6 || b[0] >= b[3] || b[1] >= b[4] || b[2] >= b[5]) == true)
            throw new InvalidOperationException($"{file}: a box needs six numbers, its lowest corner first");
        foreach (var flat in recipe.Flats) flat.Check(file);
        foreach (var glow in recipe.Glows) glow.Check(file);
        return recipe;
    }
}

/// <summary>Materials of the game: the value is the hash of their name, in lower case.</summary>
enum Material : uint { Wood = 500811281, Stone = 3741512247 }

/// <summary>A model of the base game and where it goes.</summary>
/// <param name="Mesh">Path under meshes, without the extension.</param>
/// <param name="At">Where the middle of its underside goes, once turned. Without a height, the piece falls onto what is already there.</param>
/// <param name="Turn">Degrees around x, then y, then z.</param>
/// <param name="Without">Shapes of the model to leave out, by the start of their name.</param>
sealed record Part(string Mesh, float[] At, float[] Turn = null, float Scale = 1, string[] Without = null)
{
    public string File => GameFiles.ModelPath(Mesh + ".nif");

    /// <summary>Same direction as the angles of a reference in the game: seen from above, z turns clockwise.</summary>
    public Matrix4x4 Pose => Turn == null ? Matrix4x4.Identity
        : Matrix4x4.CreateRotationX(Radians(Turn[0])) * Matrix4x4.CreateRotationY(Radians(Turn[1])) * Matrix4x4.CreateRotationZ(-Radians(Turn[2]));

    static float Radians(float degrees) => degrees * MathF.PI / 180;
}

/// <summary>Models name their textures with the folder and the extension.</summary>
static class TexturePath
{
    /// <param name="texture">Path under textures, without the extension.</param>
    public static string Of(string texture) => @"textures\" + texture.Replace('/', '\\').ToLowerInvariant() + ".dds";
}
