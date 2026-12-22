using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>What a theme may add to a cell of the castle, compared with the castle as Lazz built it, and what one showroom set may hold.</summary>
/// <remarks>Counted per castle cell and per theme on <see cref="ThemeState.Theme"/> against <see cref="ThemeState.AsBuilt"/>; the new lights
/// against <see cref="ThemeState.Bare"/>. Every run prints the whole table, so that the authors see how much room is left.</remarks>
sealed class Budget
{
    /// <summary>Shares of the castle as built, and counts, that a theme may not go over.</summary>
    public const float MostReferences = 1.8f, MostTriangles = 2, MostRadius = 1024;
    public const int MostNewLights = 8, MostSetReferences = 600, MostSetLights = 8;

    /// <summary>Triangles that a theme may bring a cell to, whatever the castle had there: the size of the Volkihar guildhall of the game.</summary>
    public const long MostTrianglesInCell = 1_450_000;
    const Light.Flag Shadows = Light.Flag.ShadowSpotlight | Light.Flag.ShadowHemisphere | Light.Flag.ShadowOmnidirectional;

    /// <summary>A light reference: its base's radius and flags, and the radius its reference adds to it.</summary>
    /// <param name="IsTheme">Brought in by an element of the theme: a relight copy or a light of its own.</param>
    public sealed record Lamp(string Name, float BaseRadius, float ReferenceRadius, bool CastsShadows, bool IsTheme)
    {
        public float Radius => BaseRadius + ReferenceRadius;

        public static Lamp Of(IPlacedObjectGetter reference, ILightGetter light, bool isTheme) =>
            new($"{light.EditorID} [{reference.FormKey}]", light.Radius, reference.Radius ?? 0, (light.Flags & Shadows) != 0, isTheme);
    }

    /// <summary>References with a model and the triangles of those models.</summary>
    public sealed record Count(int References, long Triangles)
    {
        public static Count Of(IEnumerable<Piece> pieces)
        {
            var shown = pieces.Where(p => p.Model != "" && p.Mesh.Parts.Count > 0).ToList();
            return new(shown.Count, shown.Sum(p => (long)p.Mesh.Parts.Sum(part => part.Corners.Length / 3)));
        }
    }

    readonly List<string> lines = new(), problems = new();

    public IReadOnlyList<string> Problems => problems;

    /// <summary>The table, one line per cell and theme, then one per showroom set.</summary>
    public IReadOnlyList<string> Lines => lines;

    /// <param name="shown">The cell in the theme with all its elements.</param>
    /// <param name="asBuilt">The cell as Lazz built it.</param>
    /// <param name="lamps">The lights that the theme shows in the cell.</param>
    /// <param name="bareLights">The number of lights of the bare castle in the cell.</param>
    public void Cell(string cell, int theme, Count shown, Count asBuilt, IReadOnlyList<Lamp> lamps, int bareLights)
    {
        int added = lamps.Count - bareLights;
        lines.Add($"budget {cell} theme {theme}: references {shown.References}/{asBuilt.References} ({Share(shown.References, asBuilt.References)}, at most {MostReferences:0.0#}), "
            + $"triangles {shown.Triangles}/{asBuilt.Triangles} ({Share(shown.Triangles, asBuilt.Triangles)}, at most {MostTriangles:0.0#} and {MostTrianglesInCell}), new lights {added} (at most {MostNewLights})");
        string where = $"budget of theme {theme} in {cell}";
        if (shown.References > MostReferences * asBuilt.References) problems.Add($"{where}: {shown.References} references shown, more than {MostReferences:0.0#} times the {asBuilt.References} of the castle as built");
        if (shown.Triangles > MostTriangles * asBuilt.Triangles) problems.Add($"{where}: {shown.Triangles} triangles, more than {MostTriangles:0.0#} times the {asBuilt.Triangles} of the castle as built");
        if (shown.Triangles > MostTrianglesInCell) problems.Add($"{where}: {shown.Triangles} triangles, more than {MostTrianglesInCell}");
        if (added > MostNewLights) problems.Add($"{where}: {added} new lights, more than {MostNewLights}");
        foreach (var lamp in lamps.Where(l => l.IsTheme))
        {
            if (lamp.CastsShadows) problems.Add($"{where}: {lamp.Name} casts shadows");
            if (lamp.Radius > MostRadius) problems.Add($"{where}: {lamp.Name} reaches {lamp.Radius:0}, more than {MostRadius:0}");
        }
    }

    /// <param name="references">Every reference that follows the marker of the set.</param>
    /// <param name="lights">Those of them that are lights.</param>
    public void Set(int theme, int references, int lights)
    {
        lines.Add($"budget showroom set {theme}: references {references} (at most {MostSetReferences}), lights {lights} (at most {MostSetLights})");
        if (references > MostSetReferences) problems.Add($"budget of showroom set {theme}: {references} references, more than {MostSetReferences}");
        if (lights > MostSetLights) problems.Add($"budget of showroom set {theme}: {lights} lights, more than {MostSetLights}");
    }

    static string Share(long part, long whole) => whole == 0 ? "-" : $"{(double)part / whole:0.00}";
}
