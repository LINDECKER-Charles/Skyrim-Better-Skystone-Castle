using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using CastleScenery;

namespace CastleContainers;

/// <summary>A model that the base game does not have: pieces of the base game put together, flat faces, glowing pictures, and pieces of our own.</summary>
/// <param name="Parts">In the order they are put down: a piece can only rest on the ones before it.</param>
/// <param name="Collision">Boxes that stop the player and the crosshair: x, y, z of two opposite corners. Left out: one box around the parts.</param>
/// <param name="Material">What steps and blows sound like.</param>
/// <param name="Flats">Flat faces, that nothing collides with.</param>
/// <param name="Ramps">Tilted boxes, for the collision of straight stairs and of railings.</param>
/// <param name="Flights">Floors that turn as they climb, for the collision of curved stairs.</param>
/// <param name="Glows">Pictures that give their own light, that nothing collides with.</param>
/// <param name="Imports">Models from elsewhere, converted.</param>
/// <param name="Turned">Pieces turned on a lathe.</param>
/// <param name="Hangings">Cloths that hang in folds.</param>
/// <param name="Domes">Skies seen from inside.</param>
/// <param name="Hulls">Solids that stop the player around the imports, at most. None when left out.</param>
sealed record Recipe(IReadOnlyList<Part> Parts = null, IReadOnlyList<float[]> Collision = null, Material Material = Material.Wood,
    IReadOnlyList<Flat> Flats = null, IReadOnlyList<Glow> Glows = null,
    IReadOnlyList<Import> Imports = null, IReadOnlyList<Turned> Turned = null, int Hulls = 0, IReadOnlyList<Ramp> Ramps = null,
    IReadOnlyList<Hanging> Hangings = null, IReadOnlyList<Dome> Domes = null, IReadOnlyList<Flight> Flights = null)
{
    internal static readonly JsonSerializerOptions Format = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };

    public static Recipe Load(string file)
    {
        var recipe = JsonSerializer.Deserialize<Recipe>(File.ReadAllText(file), Format);
        recipe = recipe with { Parts = recipe.Parts ?? [], Flats = recipe.Flats ?? [], Glows = recipe.Glows ?? [], Imports = recipe.Imports ?? [], Turned = recipe.Turned ?? [], Ramps = recipe.Ramps ?? [], Hangings = recipe.Hangings ?? [], Domes = recipe.Domes ?? [], Flights = recipe.Flights ?? [] };
        if (recipe.Parts.Count + recipe.Flats.Count + recipe.Glows.Count + recipe.Imports.Count + recipe.Turned.Count + recipe.Hangings.Count + recipe.Domes.Count == 0)
            throw new InvalidOperationException($"{file} has no parts, flats, glows, imports, turned pieces, hangings nor domes");
        if (recipe.Hulls is < 0 or > MostHulls) throw new InvalidOperationException($"{file}: \"hulls\" goes from 0 to {MostHulls}");
        if (recipe.Parts.FirstOrDefault(p => p.Mesh == null || p.At is not { Length: 2 or 3 } || p.Turn is { Length: not 3 }) is { } bad)
            throw new InvalidOperationException($"{file}: a part needs a mesh, two or three numbers in \"at\" and three in \"turn\": {bad.Mesh}");
        if (recipe.Parts.FirstOrDefault(p => p.Detail is <= 0 or > 1 || p.Own && p.At.Length != 3) is { } odd)
            throw new InvalidOperationException($"{file}: \"detail\" is a share above 0, up to 1, and a part placed by its own origin needs its height: {odd.Mesh}");
        if (recipe.Parts.FirstOrDefault(p => p.Within != null && (!IsBox(p.Within) || !p.Own || p.Detail < 1 || p.Mannequin)) is { } uncut)
            throw new InvalidOperationException($"{file}: \"within\" needs six numbers, its lowest corner first, on a whole piece placed by its own origin, that is not a mannequin: {uncut.Mesh}");
        if (recipe.Parts.FirstOrDefault(p => p.Stretch != null && (p.Stretch.Length != 3 || p.Stretch.Any(s => s <= 0)) || p.Slope is { Length: not 2 }) is { } bent)
            throw new InvalidOperationException($"{file}: \"stretch\" is three numbers above zero, and \"slope\" two numbers: {bent.Mesh}");
        foreach (var part in recipe.Parts.Where(p => p.Glass != null))
        {
            part.Glass.Check(file);
            if (part.Glass.Texture == null) throw new InvalidOperationException($"{file}: the glass of a part needs a \"texture\": {part.Mesh}");
            if (part.Skins != null || part.Within != null || part.Detail < 1 || part.Mannequin) throw new InvalidOperationException($"{file}: a part of glass is whole, and wears nothing else: {part.Mesh}");
        }
        if (recipe.Collision?.Any(b => !IsBox(b)) == true)
            throw new InvalidOperationException($"{file}: a box needs six numbers, its lowest corner first");
        if (recipe.Flats.FirstOrDefault(f => f.Glass?.Edge != null) != null) throw new InvalidOperationException($"{file}: a flat has no \"edge\": only a part does");
        foreach (var flat in recipe.Flats) flat.Check(file);
        foreach (var glow in recipe.Glows) glow.Check(file);
        foreach (var import in recipe.Imports) import.Check(file);
        foreach (var turned in recipe.Turned) turned.Check(file);
        foreach (var ramp in recipe.Ramps) ramp.Check(file);
        foreach (var flight in recipe.Flights) flight.Check(file);
        if (recipe.Ramps.SelectMany(a => recipe.Ramps.Where(b => b != a).Select(b => a.LipTo(b))).DefaultIfEmpty().Max() is var lip && lip > Ramp.MostLip)
            throw new InvalidOperationException(FormattableString.Invariant($"{file}: two ramps meet with a lip of {lip:0.0}, that stops whoever climbs: a curved stair is a \"flight\""));
        foreach (var hanging in recipe.Hangings) hanging.Check(file);
        foreach (var dome in recipe.Domes) dome.Check(file);
        return recipe;
    }

    static bool IsBox(float[] box) => box.Length == 6 && box[0] < box[3] && box[1] < box[4] && box[2] < box[5];

    /// More solids than this cost the game more than they are worth.
    const int MostHulls = 64;

    /// <summary>Materials of assets/materials that the model wears.</summary>
    [JsonIgnore] public IEnumerable<string> Skins => Imports.SelectMany(i => (i.Skins?.Values ?? Enumerable.Empty<string>()).Append(i.Skin).Append(i.Bake?.Inlay?.Skin))
        .Concat(Turned.Select(t => t.Skin)).Concat(Hangings.Select(h => h.Skin)).Concat(Domes.Select(d => d.Skin)).Concat(Flats.Select(f => f.Skin)).Concat(Glows.Select(g => g.Skin)).Concat(Parts.SelectMany(p => p.Skins?.Values ?? Enumerable.Empty<string>())).Where(s => s != null).Distinct();
}

/// <summary>Materials of the game: the value is the hash of their name, in lower case. The game carries whoever walks on stairs as on a slope:
/// a flight to climb is of <see cref="StoneStairs"/>, as every one of its own.</summary>
enum Material : uint { Wood = 500811281, Stone = 3741512247, Metal = 1288358971, StoneStairs = 899511101 }

/// <summary>A box that goes up or down, that the player walks on: stairs climb as smoothly as a slope.</summary>
/// <param name="From">x, y, z of the middle of one end of its upper face.</param>
/// <param name="To">x, y, z of the middle of the other end.</param>
/// <param name="Width">Across, level.</param>
/// <param name="Depth">Under the upper face, square to it.</param>
sealed record Ramp(float[] From, float[] To, float Width, float Depth)
{
    static Vector3 At(float[] point) => new(point[0], point[1], point[2]);

    public float Length => Vector3.Distance(At(From), At(To));

    public Vector3 Size => new(Width, Length, Depth);

    /// <summary>Level, along the ramp, and out of its upper face: what the axes of the box become.</summary>
    public (Vector3 Across, Vector3 Along, Vector3 Up) Axes
    {
        get
        {
            var along = Vector3.Normalize(At(To) - At(From));
            var across = Vector3.Normalize(Vector3.Cross(along, Vector3.UnitZ));
            return (across, along, Vector3.Cross(across, along));
        }
    }

    public Vector3 Centre => (At(From) + At(To)) / 2 - Axes.Up * Depth / 2;

    /// <summary>What stops the player, in the place of the model: the game gets no box turned on a node of its own.</summary>
    public List<Vector3> Body
    {
        get
        {
            var (across, along, up) = Axes;
            var turn = new Matrix4x4(across.X, across.Y, across.Z, 0, along.X, along.Y, along.Z, 0, up.X, up.Y, up.Z, 0, 0, 0, 0, 1);
            return Solid.Hull(Solid.Box(-Size / 2, Size / 2).Distinct().Select(p => Vector3.Transform(p, turn) + Centre).ToList()).ToList();
        }
    }

    /// <summary>What the foot of the player does not feel, between two ramps that he walks on.</summary>
    public const float MostLip = 2;

    /// Narrower than this, it is a railing: nobody walks on it.
    const float Walked = 60;

    /// <summary>How far the ends of another ramp stick out of this one, where they lie on it. 0 when one of the two is a railing.</summary>
    public float LipTo(Ramp other)
    {
        if (Width < Walked || other.Width < Walked) return 0;
        var (from, way) = (At(From), At(To) - At(From));
        var level = new Vector2(way.X, way.Y);
        return new[] { At(other.From), At(other.To) }.SelectMany(end => new[] { end - other.Axes.Across * other.Width / 2, end + other.Axes.Across * other.Width / 2 }).Select(corner =>
        {
            var from2 = new Vector2(corner.X - from.X, corner.Y - from.Y);
            float share = Vector2.Dot(from2, level) / level.LengthSquared(), aside = MathF.Abs(from2.X * level.Y - from2.Y * level.X) / level.Length();
            return share is < 0 or > 1 || aside > Width / 2 ? 0 : corner.Z - (from.Z + way.Z * share);
        }).Append(0).Max();
    }

    public void Check(string file)
    {
        if (From is not { Length: 3 } || To is not { Length: 3 } || Width <= 0 || Depth <= 0) throw new InvalidOperationException($"{file}: a ramp needs two points of three numbers, a width and a depth above zero");
        if (From[0] == To[0] && From[1] == To[1]) throw new InvalidOperationException($"{file}: a ramp goes somewhere");
    }
}

/// <summary>A floor that turns as it climbs, for stairs along a curve: one solid from each edge to the next, that share it whole. Tilted boxes laid end to end
/// meet with a lip there, and it stops the player.</summary>
/// <param name="Edges">From one end to the other: x, y, z of both ends of each edge, the same side first. An edge is level.</param>
/// <param name="Depth">Under the edges.</param>
sealed record Flight(float[][] Edges, float Depth)
{
    static Vector3 Left(float[] edge) => new(edge[0], edge[1], edge[2]);

    static Vector3 Right(float[] edge) => new(edge[3], edge[4], edge[5]);

    public IEnumerable<List<Vector3>> Bodies => Edges.Zip(Edges.Skip(1), (a, b) =>
    {
        Vector3[] top = [Left(a), Right(a), Left(b), Right(b)];
        return Solid.Hull([.. top, .. top.Select(p => p - Vector3.UnitZ * Depth)]).ToList();
    });

    public void Check(string file)
    {
        if (Edges is not { Length: > 1 } || Edges.Any(e => e is not { Length: 6 } || e[2] != e[5]) || Depth <= 0)
            throw new InvalidOperationException($"{file}: a flight needs a depth above zero and two edges at least, level, of six numbers each");
        if (Edges.Zip(Edges.Skip(1), (a, b) => Vector3.Dot(Right(a) - Left(a), Right(b) - Left(b)) <= 0).Any(crossed => crossed))
            throw new InvalidOperationException($"{file}: the edges of a flight all name the same side first");
    }
}

/// <summary>A model of the base game and where it goes.</summary>
/// <param name="Mesh">Path under meshes, without the extension.</param>
/// <param name="At">Where the middle of its underside goes, once turned. Without a height, the piece falls onto what is already there.</param>
/// <param name="Turn">Degrees around x, then y, then z.</param>
/// <param name="Without">Shapes of the model to leave out, by the start of their name.</param>
/// <param name="Skins">Materials of assets/materials, by the colour texture they take the place of: its name without folder nor extension.</param>
/// <param name="Own">Its own origin goes to <paramref name="At"/>, not the middle of its underside: pieces drawn around one body, or what a node holds.</param>
/// <param name="Detail">Share of its faces to keep, for what is only seen from some steps away.</param>
/// <param name="Mannequin">The skin that a suit leaves bare is the wood of the mannequins of the game. A recipe cannot turn skin as it is: the game lights it by a map of
/// its own directions, and shapes a head after each face.</param>
/// <param name="Glass">All of the model becomes one see-through shape, that shows as it is, without a script.</param>
/// <param name="Within">Box of the model to keep, in its own coordinates: x, y, z of two opposite corners. All of it when left out.</param>
/// <param name="Stretch">Times it is longer along each of its own axes, before it is turned: a bay of railing as long as the way it closes.</param>
/// <param name="Colours">False: the colours of its points, that the game paints gems and potions with, become white.</param>
/// <param name="Slope">How much it rises for each unit along x, and along y, once turned: a railing that follows a stair. What stood upright still does.</param>
/// <param name="Loose">Lies as it fell, or turns in the air: any of its sides may show (<see cref="Fronts"/>).</param>
sealed record Part(string Mesh, float[] At, float[] Turn = null, float Scale = 1, string[] Without = null, Dictionary<string, string> Skins = null, bool Own = false, float Detail = 1, bool Mannequin = false, float[] Within = null, GlassLook Glass = null,
    float[] Stretch = null, float[] Slope = null, bool Loose = false, bool Colours = true)
{
    public string File => GameFiles.ModelPath(Mesh + ".nif");

    /// <summary>Same direction as the angles of a reference in the game: seen from above, z turns clockwise.</summary>
    [JsonIgnore] public Matrix4x4 Pose => Turned(Turn);

    /// <summary>What becomes of the model before it goes to its place: stretched, turned, sized, then sloped.</summary>
    [JsonIgnore] public Matrix4x4 Shape => (Stretch == null ? Matrix4x4.Identity : Matrix4x4.CreateScale(Stretch[0], Stretch[1], Stretch[2])) * Pose * Matrix4x4.CreateScale(Scale)
        * (Slope == null ? Matrix4x4.Identity : Matrix4x4.Identity with { M13 = Slope[0], M23 = Slope[1] });

    /// <param name="turn">Degrees around x, then y, then z. Null: not turned.</param>
    public static Matrix4x4 Turned(float[] turn) => turn == null ? Matrix4x4.Identity
        : Matrix4x4.CreateRotationX(Radians(turn[0])) * Matrix4x4.CreateRotationY(Radians(turn[1])) * Matrix4x4.CreateRotationZ(-Radians(turn[2]));

    /// <summary>Tells apart the copies of one model that do not wear the same materials.</summary>
    [JsonIgnore] public string SkinNames => string.Join(";", Skins?.Select(s => $"{s.Key}={s.Value}") ?? []);

    /// <param name="texture">Colour texture of a shape of the model.</param>
    /// <returns>Null when the shape keeps its own.</returns>
    public string SkinOf(string texture) => Skins?.FirstOrDefault(s => s.Key.Equals(Path.GetFileNameWithoutExtension(texture), StringComparison.OrdinalIgnoreCase)).Value;

    static float Radians(float degrees) => degrees * MathF.PI / 180;
}

/// <summary>Models name their textures with the folder and the extension.</summary>
static class TexturePath
{
    /// <param name="texture">Path under textures, without the extension.</param>
    public static string Of(string texture) => @"textures\" + texture.Replace('/', '\\').ToLowerInvariant() + ".dds";
}
