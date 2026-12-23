using System.Numerics;
using CastleScenery;

namespace CastleNavmesh;

/// <summary>Keeps the pieces of the themes out of the way of the people of the castle. The cells of the castle keep their own navigation
/// meshes: what an element stands on a walkable floor, in the height of a body, would be walked through, unless a box that shows with it makes
/// them walk around (<c>CastleWorks.Ways</c>). The boxes themselves leave room to pass and to stand.</summary>
/// <remarks>
/// A piece enters the way when its collision lies in the column above a walkable triangle, between <see cref="Low"/> and <see cref="High"/>
/// above it. Pieces without collision pass, and so does what stays lower, a rug. An arch only has to leave <see cref="Solid.Head"/> free
/// between its feet. Lazz's own pieces, shown through the layers, are not judged.
/// <para>Some of Lazz's pieces already stand in that band, the castle as he built it. A restyle copy of one of them passes, whatever its
/// model; so does a piece whose origin lies within <see cref="Anchor"/> units of the origin of one of them and whose collision stays inside
/// its column: a banner on Lazz's banner post, a head in a niche of a pier. A new piece at the very place of one of Lazz's is no restyle: it
/// keeps to the column too. Each piece let through is told, with the piece of Lazz that lets it be.</para>
/// </remarks>
static class ClearanceCheck
{
    /// <summary>The band above a walkable triangle that the pieces of the themes keep out of, and how near an anchor stands.</summary>
    public const float Low = 22, High = Solid.High, Anchor = 16;
    /// <summary>Room that the boxes leave around a door, a bed, a workbench or someone's post, and the width that the ways between the doors keep.</summary>
    public const float Room = 160;
    /// Distance between the points looked at on a triangle, and the margin of a column.
    const float Step = 8, Edge = 1;

    /// <param name="Exempted">The pieces that enter the band at the place of one of Lazz's, and that piece.</param>
    public sealed record Result(IReadOnlyList<string> Problems, IReadOnlyList<string> Exempted);

    /// <param name="floors">The navigation meshes of the cell: ours where we override one, the castle's otherwise.</param>
    /// <param name="judged">The pieces that the elements bring into the cell: their own and the restyle copies.</param>
    /// <param name="castle">The cell as Lazz built it: its pieces that already enter the band are anchors.</param>
    /// <param name="restyled">The piece of Lazz that each restyle copy stands for, by their <see cref="Piece.Id"/>.</param>
    /// <param name="cuts">The boxes that people walk around, whatever shows them.</param>
    public static Result Run(IReadOnlyList<Shape> floors, IReadOnlyList<Piece> judged, IReadOnlyList<Piece> castle, IReadOnlyDictionary<string, string> restyled = null, IReadOnlyList<Cut> cuts = null)
    {
        restyled ??= new Dictionary<string, string>();
        var anchors = castle.Where(p => !p.IsOurs && p.Collision.Count > 0 && judged.Any(j => Vector3.Distance(j.Position, p.Position) <= Anchor) && Meets(p, floors)).ToList();
        var (problems, exempted) = (new List<string>(), new List<string>());
        var boxes = (cuts ?? []).Where(c => c.Parent != null).ToLookup(c => c.Parent);
        foreach (var piece in judged.Where(p => p.Collision.Count > 0 && Enters(p, floors, p.Parent == null ? [] : boxes[p.Parent].ToList())))
        {
            if (anchors.FirstOrDefault(a => Holds(a, piece, restyled.GetValueOrDefault(piece.Id))) is { } anchor) exempted.Add($"{piece} stands at the place of {anchor}, which already stands there");
            else problems.Add($"{piece} stands where the people of the castle walk: hang it {High:0} above the floor, put it against a wall, or give it a size (tools/scenery.ps1 -Solids, then the works) so that they walk around it");
        }
        return new(problems, exempted);
    }

    /// <summary>What the boxes of one state close: the place of someone or something, or the way between two of them.</summary>
    /// <param name="cuts">The boxes that the state shows.</param>
    public static IEnumerable<string> Closed(IReadOnlyList<Shape> floors, IReadOnlyList<Cut> cuts, IReadOnlyList<WayMap.Place> doors, IReadOnlyList<WayMap.Place> posts)
    {
        if (cuts.Count == 0) yield break;
        foreach (var place in doors.Concat(posts))
            if (cuts.Where(c => MathF.Abs(c.At.Z - place.At.Z) < c.Half.Z + Low).Select(c => c.Beside(place.At)).DefaultIfEmpty(Room).Min() is < Room and var beside)
                yield return $"a piece stands {beside:0} units from {place}: leave {Room:0}";
        var ways = floors.SelectMany(f => f.Faces.Select(face => new[] { f.Points[face.A], f.Points[face.B], f.Points[face.C] })).ToList();
        var closed = new WayMap(ways, [.. doors, .. posts]).Closed(cuts).ToList();
        foreach (string way in closed) yield return way;
        if (closed.Count > 0) yield break;
        foreach (string way in new WayMap(ways, doors).Closed(cuts, Room / 2)) yield return $"{way} on a way {Room:0} wide";
    }

    /// <summary>Whether a piece of Lazz lets another one stand in the band: its restyle copy, or a piece near its origin inside its column.</summary>
    /// <param name="original">The piece of Lazz that <paramref name="piece"/> restyles, or null.</param>
    static bool Holds(Piece anchor, Piece piece, string original)
    {
        if (original == anchor.Id) return true;
        if (Vector3.Distance(anchor.Position, piece.Position) > Anchor) return false;
        var (low, high) = Solid.Bounds(anchor.Collision);
        var (pieceLow, pieceHigh) = Solid.Bounds(piece.Collision);
        return pieceLow.X >= low.X - Edge && pieceLow.Y >= low.Y - Edge && pieceHigh.X <= high.X + Edge && pieceHigh.Y <= high.Y + Edge;
    }

    /// <summary>Whether a piece is in the way of those who walk: it meets the floor, and still does once it steps aside by <see cref="Solid.Brush"/>,
    /// whichever the side. The works lay no box for less.</summary>
    /// <param name="cuts">Boxes that make people walk around the piece: what stands over the floor they cover is out of the way.</param>
    static bool Enters(Piece piece, IReadOnlyList<Shape> floors, IReadOnlyList<Cut> cuts) =>
        Meets(piece, floors, cuts) && new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY }.All(way => Meets(piece, floors, cuts, way * Solid.Brush));

    /// <summary>Whether the collision of a piece lies in the band above some walkable triangle. Every triangle under the piece is looked at,
    /// not only the nearest one: floors lie over one another.</summary>
    /// <param name="aside">How far from its place the piece is looked at.</param>
    static bool Meets(Piece piece, IReadOnlyList<Shape> floors, IReadOnlyList<Cut> cuts = null, Vector3 aside = default)
    {
        var (low, high) = Solid.Bounds(piece.Collision);
        (low, high) = (low + aside, high + aside);
        var body = new Space([(0, piece.Collision)]);
        float headroom = Solid.Feet(piece.Collision).Count > 1 ? Solid.Head : High;
        foreach (var floor in floors)
            for (int face = 0; face < floor.Faces.Count; face++)
            {
                var (a, b, c) = (floor.Points[floor.Faces[face].A], floor.Points[floor.Faces[face].B], floor.Points[floor.Faces[face].C]);
                var (faceLow, faceHigh) = (Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
                if (faceHigh.X < low.X || faceLow.X > high.X || faceHigh.Y < low.Y || faceLow.Y > high.Y) continue;
                if (high.Z < faceLow.Z + Low || low.Z > faceHigh.Z + headroom) continue;
                foreach (var (x, y) in Points(Vector2.Max(new(faceLow.X, faceLow.Y), new(low.X, low.Y)), Vector2.Min(new(faceHigh.X, faceHigh.Y), new(high.X, high.Y))))
                    if (floor.Height(face, new(x, y, 0)) is { } ground && cuts?.Any(c => c.Holds(new(x, y, ground + 1))) != true
                        && (body.Cast(new Vector3(x, y, ground + Low) - aside, Vector3.UnitZ, headroom - Low).Owner >= 0 || IsInside(body, new Vector3(x, y, ground + (Low + headroom) / 2) - aside)))
                        return true;
            }
        return false;
    }

    /// <summary>A point that the piece surrounds: its faces lie on every side. What faces outward is not asked, since the collision of a
    /// model, cut into strips, does not tell it. A piece that spans the whole band holds its middle.</summary>
    static bool IsInside(Space body, Vector3 point) =>
        new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ }.All(way => body.Cast(point, way).Owner >= 0);

    /// The points of a grid over a part of the floor, its edges included.
    static IEnumerable<(float X, float Y)> Points(Vector2 from, Vector2 to)
    {
        int across = Math.Max(1, (int)MathF.Ceiling((to.X - from.X) / Step)), along = Math.Max(1, (int)MathF.Ceiling((to.Y - from.Y) / Step));
        for (int i = 0; i <= across; i++)
            for (int j = 0; j <= along; j++)
                yield return (from.X + (to.X - from.X) * i / across, from.Y + (to.Y - from.Y) * j / along);
    }
}
