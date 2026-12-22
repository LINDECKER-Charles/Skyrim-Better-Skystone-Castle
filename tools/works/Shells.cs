namespace CastleWorks;

/// <summary>The models that make the walls, floors, ceilings and pillars of the castle and of our rooms, and the shapes of each as the alternate
/// textures of a record number them. Written by <c>tools/scenery.ps1 -Shells</c> from the game's own files, so that the works need no model
/// at hand: only names, never a file of someone else.</summary>
sealed class Shells
{
    /// <param name="Name">Name of the shape, which the record repeats beside its number.</param>
    /// <param name="Texture">The diffuse it wears, without folder nor <c>.dds</c>, in lower case. Empty for what has none.</param>
    /// <param name="Reflects">Path under textures of the cube map that its shader reflects. None for most shapes: no texture set makes them shine.</param>
    /// <param name="Glows">Its shader takes a glow map.</param>
    public sealed record Shape(string Name, string Texture, string Reflects = null, bool Glows = false);

    readonly Dictionary<string, Shape[]> models;

    /// <param name="models">By path under meshes, in lower case with backslashes.</param>
    public Shells(IReadOnlyDictionary<string, Shape[]> models) => this.models = new(models, StringComparer.OrdinalIgnoreCase);

    /// <summary>The ones of <c>layouts/shells.json</c>.</summary>
    public static Shells Read() => new(Layout.Read<Dictionary<string, Shape[]>>("shells"));

    public IReadOnlyCollection<string> Models => models.Keys;

    /// <summary>The shapes of a model, the one that alternate textures number 0 first. Null for a model that is no shell.</summary>
    /// <param name="model">As a record writes it, with or without <c>meshes\</c> in front.</param>
    public IReadOnlyList<Shape> Of(string model) => model != null && models.TryGetValue(PathOf(model), out var shapes) ? shapes : null;

    /// <summary>Path of a model as the keys of <see cref="Models"/> write it.</summary>
    public static string PathOf(string model)
    {
        string path = model.Replace('/', '\\').ToLowerInvariant();
        return path.StartsWith(@"meshes\", StringComparison.Ordinal) ? path[@"meshes\".Length..] : path;
    }
}
