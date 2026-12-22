using System.Text.Json;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Writes what a state shows in a cell, for the renders: every reference with a model, and every light.</summary>
static class Dump
{
    const int IsMarker = 0x800000;
    static readonly JsonSerializerOptions Format = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <param name="Rotation">In radians, as the record holds it.</param>
    /// <param name="Light">Lights only.</param>
    /// <param name="Skins">What its shapes wear instead of the textures of the model. None for most.</param>
    public sealed record Entry(string Id, string Base, string EditorId, string Model, float[] Position, float[] Rotation, float Scale, LightEntry Light, IReadOnlyList<SkinEntry> Skins);

    /// <param name="Shape">Number of the shape, as the alternate textures of the record count them.</param>
    /// <param name="Name">Name of the shape.</param>
    /// <param name="Diffuse">Path under textures. Null when the set gives none, as the others.</param>
    public sealed record SkinEntry(int Shape, string Name, string Diffuse, string Normal, string Environment, string Mask, string Glow);

    /// <param name="Color">Red, green and blue of the base, 0 to 255.</param>
    /// <param name="Radius">The radius of the base; the reference adds <paramref name="ReferenceRadius"/> to it.</param>
    public sealed record LightEntry(int[] Color, float Radius, string Flags, float ReferenceRadius);

    public static IReadOnlyList<Entry> Of(SceneReader reader, string cell, ThemeState state) =>
        reader.Shown(cell, state).Where(r => r.Placement != null).Select(r => (Reference: r, Base: reader.BaseOf(r))).Where(r => r.Base != null).Select(r => EntryOf(reader, r.Reference, r.Base))
            .Where(e => e != null).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();

    /// <returns>The file written: <c>&lt;folder&gt;/&lt;cell&gt;.json</c>.</returns>
    public static string Write(SceneReader reader, string cell, ThemeState state, string folder)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, cell + ".json");
        File.WriteAllText(file, JsonSerializer.Serialize(new { Cell = cell, State = state.ToString(), References = Of(reader, cell, state) }, Format));
        return file;
    }

    static SkinEntry SkinOf(SceneReader reader, IAlternateTextureGetter texture)
    {
        var set = reader.Find<ITextureSetGetter>(texture.NewTexture.FormKey);
        return new(texture.Index, texture.Name, set?.Diffuse?.GivenPath, set?.NormalOrGloss?.GivenPath, set?.Environment?.GivenPath, set?.EnvironmentMaskOrSubsurfaceTint?.GivenPath,
            set?.GlowOrDetailMap?.GivenPath);
    }

    static Entry EntryOf(SceneReader reader, IPlacedObjectGetter reference, ISkyrimMajorRecordGetter item)
    {
        var (at, turn) = (reference.Placement.Position, reference.Placement.Rotation);
        string model = item is IModeledGetter { Model: { } m } && !string.IsNullOrEmpty(m.File.ToString()) ? GameFiles.ModelPath(m.File.ToString()) : null;
        var light = item is ILightGetter l ? new LightEntry([l.Color.R, l.Color.G, l.Color.B], l.Radius, l.Flags.ToString(), reference.Radius ?? 0) : null;
        if (light == null && (model == null || (item.MajorRecordFlagsRaw & IsMarker) != 0)) return null;
        return new(reference.FormKey.ToString(), item.FormKey.ToString(), item.EditorID, model, [at.X, at.Y, at.Z], [turn.X, turn.Y, turn.Z], reference.Scale ?? 1, light,
            (item as IModeledGetter)?.Model?.AlternateTextures is { Count: > 0 } skins ? skins.Select(s => SkinOf(reader, s)).ToList() : null);
    }
}
