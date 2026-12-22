using System.Numerics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>What only the outside asks of a piece: out of the ground, clear of the places that the world needs, out of the way of people or
/// cutting it, and light enough to be drawn from the whole valley.</summary>
sealed class ExteriorCheck
{
    /// <summary>What one theme may add outside.</summary>
    public const int MostNear = 190, MostFar = 20, MostNearTriangles = 250_000, MostFarTriangles = 6_000, MostLights = 8;
    public const float MostRadius = 1024;

    /// <summary>Drawn at any distance.</summary>
    public const int FullLod = 0x10000;

    /// Share of a piece that may be underground: its foot, on a slope.
    const float Buried = 0.35f;
    /// The band above the ground where a body walks, what it steps over left out, and the distance between the points looked at.
    const float Low = 24, High = 140, Step = 16;
    /// Room that may show under the low side of a foot on a slope, the share of the foot that must have less, and how deep a foot may start.
    const float Hanging = 24, Held = 0.8f, Sunk = 24;
    /// Room kept around where a door drops the player.
    const float Arrival = 72, Standing = 140;

    /// <summary>A place that the world needs empty: a cylinder around a reference.</summary>
    /// <param name="Below">How far under the reference it starts; over it when negative.</param>
    public sealed record Kept(string Name, FormKey Reference, float Radius, float Below, float Above);

    public static readonly IReadOnlyList<Kept> Places =
    [
        new("the perch of a dragon on the keep", FormKey.Factory("AC9E77:SkystoneCastle.esp"), 300, 20, 600),
        new("the perch of a dragon on the wall", FormKey.Factory("AC9E74:SkystoneCastle.esp"), 300, 20, 600),
        new("the sign that sells the castle", FormKey.Factory("7992C1:SkystoneCastle.esp"), 60, 20, 140),
        new("the marker of the map", FormKey.Factory("181CF8:SkystoneCastle.esp"), 100, 20, 160),
        new("where a fast travel ends", FormKey.Factory("1B99F0:SkystoneCastle.esp"), 100, 20, 160),
        new("the button of the gate", FormKey.Factory("943110:SkystoneCastle.esp"), 60, 160, 60),
        new("the button of the gate", FormKey.Factory("943111:SkystoneCastle.esp"), 60, 160, 60),
        new("the post of a guard in the courtyard", FormKey.Factory("6B9ECE:SkystoneCastle.esp"), 64, -Low, Standing),
        new("the post of a guard in the courtyard", FormKey.Factory("6B9ECF:SkystoneCastle.esp"), 64, -Low, Standing),
        new("the post of a guard on the wall", FormKey.Factory("8C976E:SkystoneCastle.esp"), 64, -Low, Standing),
        new("the post of a guard on the wall", FormKey.Factory("8C9773:SkystoneCastle.esp"), 64, -Low, Standing),
    ];

    /// <summary>Where people come from and go to, besides the doors, which all lie inside the walls.</summary>
    public static readonly IReadOnlyList<WayMap.Place> Ends =
    [
        new("the junction of the road", new(-13827, -19625, -6392)),
        new("the ground before the gate", new(-12110, -22700, -5510)),
        new("the passage of the gate", new(-12110, -24500, -5536)),
        new("the west wall walk", new(-13838, -24071, -4504)),
        new("the east wall walk", new(-10382, -24071, -4504)),
    ];

    /// Above this, the walk on top of the walls: what stands there is seen from the plain.
    const float WallWalk = -4504;
    /// Smaller than this, a piece is not worth drawing from afar.
    const float FarSize = 128;

    /// The camp of Lord's Mail, a mod that many have: its ground, seen from above.
    static readonly (Vector2 Low, Vector2 High) Camp = (new(-9741, -22094), new(-9224, -21219));

    readonly SceneReader reader;
    readonly IReadOnlyList<Vector3> arrivals;
    readonly WayMap ways;
    readonly IReadOnlyList<(Kept Place, Vector3 At)> kept;

    readonly Reviews reviews;

    public ExteriorCheck(SceneReader reader, Reviews reviews)
    {
        (this.reader, this.reviews) = (reader, reviews);
        arrivals = reader.Arrivals(Outside.World);
        ways = new(reader.Outside.Ways, arrivals.Select(a => new WayMap.Place("the door", a)).Concat(Ends).ToList());
        var at = reader.Outside.References.ToDictionary(r => r.FormKey, r => new Vector3(r.Placement.Position.X, r.Placement.Position.Y, r.Placement.Position.Z));
        kept = Places.Where(p => at.ContainsKey(p.Reference)).Select(p => (p, at[p.Reference])).ToList();
    }

    /// <param name="room">The pieces that the state shows, the ground among them.</param>
    /// <param name="judged">The pieces to judge, among ours. All of them when left out.</param>
    public IEnumerable<string> Problems(ThemeState state, List<Piece> room, Func<Piece, bool> judged = null)
    {
        // Once is enough: they are the same in every state.
        if (state is ThemeState.Bare)
        {
            foreach (var place in Places.Where(p => !kept.Any(k => k.Place == p))) yield return $"{place.Name} [{place.Reference}] is not found, so nothing keeps it clear: correct ExteriorCheck.Places";
            foreach (var end in Ends.Where(e => !ways.Holds(e))) yield return $"{end} is on no way, so nothing tells whether people still get there: correct ExteriorCheck.Ends";
        }
        var ours = room.Where(p => p.IsOurs && !p.IsBox && reader.IsThemePiece(p) && judged?.Invoke(p) != false).ToList();
        var shown = reader.Shown(Outside.World, state);
        var cuts = Cut.Among(shown);
        var space = new Lazy<Space>(() => new(room.Select((p, i) => (i, p.IsBox ? [] : p.Body))));
        foreach (var piece in ours)
        {
            if (reviews[piece.Model] is { Mount: Mount.Stands } && UnderFoot(piece, room.IndexOf(piece), space.Value) is > Hanging and var gap)
                yield return $"{piece}: its foot hangs over {(float.IsInfinity(gap) ? "nothing" : $"{gap:0} units of air")} on one side: sink it, turn it along the slope or take a smaller one";
            if (Underground(piece) is > Buried and var share) yield return $"{piece}: buried: {share:0%} of it is underground";
            if (piece.Collision.Count == 0) continue;
            foreach (var place in InTheWayOf(piece)) yield return $"{piece}: stands in {place}";
            if (Walked(piece).FirstOrDefault(p => !cuts.Any(c => c.Parent == piece.Parent && c.Holds(p)), new(float.NaN)) is { X: not float.NaN } walked)
                yield return $"{piece}: people walk through it at ({walked.X:0}, {walked.Y:0}, {walked.Z:0}): nothing cuts their way there. Give it a size (tools/scenery.ps1 -Solids, then the works)";
        }
        foreach (string closed in ways.Closed(cuts)) yield return $"{state}: {closed}";
        if (state is ThemeState.Theme theme)
            foreach (string over in Budget(theme, shown, room)) yield return over;
    }

    /// <summary>What a theme brings outside, one line for the table of the budget.</summary>
    public string Line(ThemeState.Theme theme, IReadOnlyList<Piece> room)
    {
        var shown = reader.Shown(Outside.World, theme);
        var (near, far, triangles, _) = Added(theme, shown, room);
        return $"budget outside theme {theme.Number}: references {near.Count} (at most {MostNear}), triangles {triangles} (at most {MostNearTriangles}), "
            + $"drawn from afar {far.Count} (at most {MostFar}, of {MostFarTriangles} triangles each), new lights {NewLights(shown)} (at most {MostLights})";
    }

    /// <summary>The large pieces of a theme that rise over the walls and yet vanish with the cells of the castle: from the plain, nobody sees them.
    /// Right for what is worth it from near only; a mistake on a tower.</summary>
    public IEnumerable<string> OnlyNear(ThemeState.Theme theme, IReadOnlyList<Piece> room)
    {
        foreach (var piece in Added(theme, reader.Shown(Outside.World, theme), room).Near.Where(p => p.Body.Count > 0))
        {
            var (low, high) = Solid.Bounds(piece.Body);
            var size = high - low;
            if (high.Z > WallWalk + Low && MathF.Max(size.X, MathF.Max(size.Y, size.Z)) >= FarSize) yield return $"theme {theme.Number} outside: {piece} rises to {high.Z:0}, over the walls, but is not drawn from afar";
        }
    }

    IEnumerable<string> Budget(ThemeState.Theme theme, IReadOnlyList<IPlacedObjectGetter> shown, IReadOnlyList<Piece> room)
    {
        var (near, far, triangles, lights) = Added(theme, shown, room);
        string where = $"budget of theme {theme.Number} outside";
        if (near.Count > MostNear) yield return $"{where}: {near.Count} references, more than {MostNear}";
        if (triangles > MostNearTriangles) yield return $"{where}: {triangles} triangles, more than {MostNearTriangles}";
        if (far.Count > MostFar) yield return $"{where}: {far.Count} pieces drawn from afar, more than {MostFar}";
        if (NewLights(shown) is > MostLights and var brought) yield return $"{where}: {brought} new lights, more than {MostLights}";
        foreach (var piece in far.Where(p => TrianglesOf(p) > MostFarTriangles)) yield return $"{where}: {piece} is drawn from afar with {TrianglesOf(piece)} triangles, more than {MostFarTriangles}";
        foreach (var (reference, light) in lights)
        {
            if (light.Radius + (reference.Radius ?? 0) is > MostRadius and var radius) yield return $"{where}: {light.EditorID} [{reference.FormKey}] reaches {radius:0}, more than {MostRadius:0}";
            if ((light.Flags & (Light.Flag.ShadowSpotlight | Light.Flag.ShadowHemisphere | Light.Flag.ShadowOmnidirectional)) != 0) yield return $"{where}: {light.EditorID} [{reference.FormKey}] casts shadows";
        }
    }

    /// The lights on top of those of the bare castle: a relight takes the place of one of them.
    int NewLights(IReadOnlyList<IPlacedObjectGetter> shown)
    {
        return Lights(shown) - Lights(reader.Shown(Outside.World, new ThemeState.Bare()));

        int Lights(IEnumerable<IPlacedObjectGetter> references) => references.Count(r => reader.BaseOf(r) is ILightGetter);
    }

    /// What the elements of a theme bring with them. The layers of Lazz's own pieces are not counted: he already paid for them.
    (List<Piece> Near, List<Piece> Far, long Triangles, List<(IPlacedObjectGetter, ILightGetter)> Lights) Added(ThemeState.Theme theme, IReadOnlyList<IPlacedObjectGetter> shown, IReadOnlyList<Piece> room)
    {
        var markers = reader.Themes.ThemeNumbered(theme.Number).Elements.Select(e => e.Marker).ToHashSet();
        var added = shown.Where(r => r.EnableParent is { } parent && markers.Contains(parent.Reference.FormKey)).ToList();
        var far = added.Where(r => (r.MajorRecordFlagsRaw & FullLod) != 0).Select(r => r.FormKey.ToString()).ToHashSet();
        var ids = added.Select(r => r.FormKey.ToString()).ToHashSet();
        var pieces = room.Where(p => ids.Contains(p.Id) && p.Mesh.Parts.Count > 0).ToLookup(p => far.Contains(p.Id));
        return (pieces[false].ToList(), pieces[true].ToList(), pieces[false].Sum(TrianglesOf),
            added.Select(r => (r, reader.BaseOf(r) as ILightGetter)).Where(r => r.Item2 != null).ToList());
    }

    static long TrianglesOf(Piece piece) => piece.Mesh.Parts.Sum(p => (long)p.Corners.Length / 3);

    /// How far over what holds it the worst side of a foot is, a fifth of it left out.
    float UnderFoot(Piece piece, int index, Space space)
    {
        float foot = piece.Body.Min(p => p.Z);
        // The part of a foot that is underground is held, however deep.
        var gaps = Solid.Points(piece.Body).Where(p => p.Z < foot + 4)
            .Select(p => p.Z <= reader.Outside.GroundAt(p.X, p.Y) ? 0 : space.Cast(p + Vector3.UnitZ * Sunk, -Vector3.UnitZ, float.PositiveInfinity, index).Distance - Sunk).Order().ToList();
        return gaps[(int)(Held * (gaps.Count - 1))];
    }

    float Underground(Piece piece)
    {
        var points = Solid.Points(piece.Body).ToList();
        return points.Count == 0 ? 0 : (float)points.Count(p => p.Z < reader.Outside.GroundAt(p.X, p.Y)) / points.Count;
    }

    IEnumerable<string> InTheWayOf(Piece piece)
    {
        foreach (var arrival in arrivals.Where(a => Enters(piece, a, Arrival, -Low, Standing))) yield return $"the arrival of a door at ({arrival.X:0}, {arrival.Y:0}, {arrival.Z:0})";
        foreach (var (place, at) in kept.Where(k => Enters(piece, k.At, k.Place.Radius, k.Place.Below, k.Place.Above))) yield return place.Name;
        var (low, high) = Solid.Bounds(piece.Collision);
        if (low.X < Camp.High.X && high.X > Camp.Low.X && low.Y < Camp.High.Y && high.Y > Camp.Low.Y) yield return "the camp of Lord's Mail";
    }

    /// Whether a piece enters a cylinder. Its faces are cut fine enough to be judged by their points.
    static bool Enters(Piece piece, Vector3 at, float radius, float below, float above)
    {
        var (low, high) = Solid.Bounds(piece.Collision);
        var nearest = Vector3.Clamp(at, low, high);
        if (low.Z > at.Z + above || high.Z < at.Z - below || Flat(nearest - at) > radius) return false;
        var body = new Space([(0, piece.Collision)]);
        for (float x = -radius; x <= radius; x += Step)
            for (float y = -radius; y <= radius; y += Step)
                if (x * x + y * y <= radius * radius && Fills(body, at + new Vector3(x, y, -below), above + below)) return true;
        return false;

        static float Flat(Vector3 v) => new Vector2(v.X, v.Y).Length();
    }

    /// Whether a piece meets an upright line, or holds the whole of it: a pillar has no face at the height of a body.
    static bool Fills(Space body, Vector3 from, float height) => body.Cast(from, Vector3.UnitZ) is { Owner: >= 0 } over
        && (over.Distance <= height || body.Cast(from, -Vector3.UnitZ).Owner >= 0);

    /// Points of the ways that the collision of a piece covers, at the height of a body.
    IEnumerable<Vector3> Walked(Piece piece)
    {
        var (low, high) = Solid.Bounds(piece.Collision);
        var body = new Lazy<Space>(() => new Space([(0, piece.Collision)]));
        foreach (var way in reader.Outside.Ways)
        {
            var (from, to) = Solid.Bounds(way);
            if (from.X > high.X || to.X < low.X || from.Y > high.Y || to.Y < low.Y || from.Z + High < low.Z || to.Z + Low > high.Z) continue;
            foreach (var point in WayMap.PointsOf(way, Step, Vector3.Max(low, from), Vector3.Min(high, to)))
                if (Fills(body.Value, point + Vector3.UnitZ * Low, High - Low)) yield return point + Vector3.UnitZ * Low;
        }
    }
}
