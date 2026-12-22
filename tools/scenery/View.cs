using System.Numerics;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Draws the outside as people see it on their way to the castle, to judge what a theme makes of it. Neither sky, fog nor night: the shapes,
/// their colours and what they hide.</summary>
static class View
{
    const int Wide = 960, Tall = 600;

    /// Height of the eyes over the ground.
    const float Eyes = 120;

    /// <param name="Z">Height of the ground; the one of the world when left out.</param>
    /// <param name="Field">Width of what is seen, in degrees.</param>
    /// <param name="Far">Seen from beyond the cells that the game loads: only what is drawn from afar shows.</param>
    sealed record Stand(string Name, Vector2 Eye, Vector3 At, float Field, float? Z = null, bool Far = false);

    static readonly Stand[] Stands =
    [
        new("the plain, on the side of Whiterun, through a spyglass: only what is drawn from afar", new(-8000, -16500), new(-12110, -26000, -4300), 50, -5600, true),
        new("the junction of the road", new(-13865, -18691), new(-12400, -24000, -4900), 65),
        new("the last climb", new(-10900, -21300), new(-12200, -24500, -4800), 80),
        new("the ground before the gate", new(-12110, -21900), new(-12110, -24000, -4850), 85),
        new("the courtyard, where a fast travel ends", new(-12110, -25100), new(-12110, -26900, -4700), 85, -5189),
        new("above the road", new(-14600, -19400), new(-12110, -26000, -4700), 60, -3400),
    ];

    /// <returns>What each frame shows, from left to right, then from top to bottom.</returns>
    public static IReadOnlyList<string> Draw(SceneReader reader, ThemeState state, TextureReader textures, string file)
    {
        const int Across = 2;
        var shown = reader.Shown(Outside.World, state).ToDictionary(r => r.FormKey.ToString());
        var parts = reader.Read(Outside.World, state, everywhere: true).Where(p => !IsCloud(p)).ToLookup(p => !shown.TryGetValue(p.Id, out var r) || (r.MajorRecordFlagsRaw & ExteriorCheck.FullLod) != 0,
            p => shown.TryGetValue(p.Id, out var r) ? PartsOf(p, reader.SkinOf(r)) : PartsOf(p, null));
        var (far, all) = (parts[true].SelectMany(p => p).ToList(), parts.SelectMany(g => g).SelectMany(p => p).ToList());
        var picture = new Picture(Across * Wide, (Stands.Length + Across - 1) / Across * Tall);
        for (int i = 0; i < Stands.Length; i++)
        {
            var stand = Stands[i];
            var (left, top) = (i % Across * Wide, i / Across * Tall);
            var eye = new Vector3(stand.Eye, (stand.Z ?? reader.Outside.GroundAt(stand.Eye.X, stand.Eye.Y)) + Eyes);
            picture.Look(stand.Far ? far : all, textures, eye, stand.At, stand.Field, (left, top, left + Wide - 4, top + Tall - 4));
        }
        picture.Save(file);
        return Stands.Select(s => s.Name).ToList();
    }

    /// The clouds that hang on the mountains: without their transparency, a white dome behind the castle.
    static bool IsCloud(Piece piece)
    {
        if (piece.Body.Count == 0 || !(piece.Model.Contains(@"\effects\") || piece.Model.Contains(@"\sky\"))) return false;
        var (low, high) = Solid.Bounds(piece.Body);
        return (high - low).Length() > 1500;
    }

    /// The shapes of a piece where it stands, with the textures of its record. The ground has none: it is painted as grass.
    static IEnumerable<MeshPart> PartsOf(Piece piece, IReadOnlyDictionary<string, string> skin) => piece.Mesh.Parts.Select(p => p with
    {
        Corners = p.Corners.Select(piece.ToRoom).ToArray(),
        Texture = skin?.GetValueOrDefault(p.Name) ?? p.Texture,
        Tint = skin == null ? Enumerable.Repeat(new Vector3(0.35f, 0.45f, 0.25f), p.Tint.Length).ToArray() : p.Tint,
    });
}
