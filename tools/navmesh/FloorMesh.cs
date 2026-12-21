using System.Numerics;
using CastleScenery;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Recast;

namespace CastleNavmesh;

/// <summary>Covers the floors of a room with triangles, wherever someone fits, with Recast. Neighbouring triangles always share a whole edge.</summary>
static class FloorMesh
{
    /// Width and height of the blocks that the room is cut into.
    const float Cell = 3, Layer = 2;
    /// Longest edge along a wall, and how far it may leave the wall, in blocks.
    const int LongestEdge = (int)(360 / Cell);
    const float WallError = 1.3f;
    /// Areas in square blocks: smaller patches are left out, smaller regions join their neighbour.
    const int LeastRegion = 80, MergedRegion = 400;

    /// Two surfaces nearer to each other than this are one, in layers: a rug and its floor.
    const int SameSurface = 4;

    /// <returns>Every walkable patch of the room, reachable or not.</returns>
    public static Shape Build(Room room)
    {
        var (low, high) = Solid.Bounds(room.Solids);
        // Room above the highest floor.
        high.Z += Ground.Height;
        var context = new RcContext();
        RcVec3f from = Turn(low), to = Turn(high);
        RcRecast.CalcGridSize(from, to, Cell, out int width, out int depth);
        var blocks = new RcHeightfield(width, depth, from, to, Cell, Layer, 0);
        int climb = (int)(Ground.Climb / Layer), tall = (int)(Ground.Height / Layer);

        // The things last: where they stand on a floor, the place is theirs.
        Fill(room.Shell, IsFloor);
        Fill(room.Things, (_, _, _) => false);
        RcFilters.FilterLedgeSpans(context, tall, climb, blocks);
        RcFilters.FilterWalkableLowHeightSpans(context, tall, blocks);

        var floors = RcCompacts.BuildCompactHeightfield(context, tall, climb, blocks);
        RcAreas.ErodeWalkableArea(context, (int)MathF.Ceiling(Ground.Radius / Cell), floors);
        RcRegions.BuildDistanceField(context, floors);
        RcRegions.BuildRegions(context, floors, LeastRegion, MergedRegion);
        var contours = RcContours.BuildContours(context, floors, WallError, LongestEdge, RcBuildContoursFlags.RC_CONTOUR_TESS_WALL_EDGES);
        return Read(RcMeshs.BuildPolyMesh(context, contours, 3), new Ground(room.Solids));

        void Fill(IReadOnlyList<Vector3> solids, Func<Vector3, Vector3, Vector3, bool> isFloor)
        {
            var corners = solids.SelectMany(p => new[] { p.X, p.Z, p.Y }).ToArray();
            var areas = Enumerable.Range(0, solids.Count / 3).Select(i => isFloor(solids[3 * i], solids[3 * i + 1], solids[3 * i + 2]) ? RcRecast.RC_WALKABLE_AREA : RcRecast.RC_NULL_AREA).ToArray();
            RcRasterizations.RasterizeTriangles(context, corners, areas, areas.Length, blocks, SameSurface);
        }
    }

    /// Recast has Y upwards.
    static RcVec3f Turn(Vector3 p) => new(p.X, p.Z, p.Y);

    /// The side that a triangle of the collision looks at is not reliable: a ceiling counts too, but nobody reaches what is above it.
    static bool IsFloor(Vector3 a, Vector3 b, Vector3 c)
    {
        var normal = Vector3.Cross(b - a, c - a);
        return MathF.Abs(normal.Z) > normal.Length() * MathF.Cos(Ground.Slope * MathF.PI / 180);
    }

    static Shape Read(RcPolyMesh mesh, Ground ground)
    {
        var points = Enumerable.Range(0, mesh.nverts).Select(i =>
        {
            var point = new Vector3(mesh.bmin.X + mesh.verts[3 * i] * mesh.cs, mesh.bmin.Z + mesh.verts[3 * i + 2] * mesh.cs, mesh.bmin.Y + mesh.verts[3 * i + 1] * mesh.ch);
            return ground.Under(point) is { } floor ? point with { Z = floor } : point;
        }).ToList();
        var faces = Enumerable.Range(0, mesh.npolys).Select(i => i * mesh.nvp * 2).Select(at => new Face(mesh.polys[at], mesh.polys[at + 1], mesh.polys[at + 2])).ToList();
        // All turn the same way. Triangle by triangle, a flat one would not tell which.
        if (faces.Sum(f => Shape.Area(points[f.A], points[f.B], points[f.C])) < 0) faces = faces.Select(f => new Face(f.A, f.C, f.B)).ToList();
        return EdgeFlips.Apply(new(points, faces, []));
    }
}
