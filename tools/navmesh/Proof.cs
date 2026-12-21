using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleNavmesh;

/// <summary>Works out the records of the interiors of a plugin from their points, faces and doors alone, and compares them with the ones that
/// the Creation Kit wrote: this is what tells that our own meshes are written the way the game expects.</summary>
sealed class Proof
{
    const NavmeshTriangle.Flag EdgeFlags = NavmeshTriangle.Flag.EdgeLink_0_1 | NavmeshTriangle.Flag.EdgeLink_1_2 | NavmeshTriangle.Flag.EdgeLink_2_0;
    readonly SortedDictionary<string, (int Equal, int All, string First)> fields = new(StringComparer.Ordinal);
    readonly SortedDictionary<string, int> facts = new(StringComparer.Ordinal);
    readonly IReadOnlyDictionary<FormKey, Vector3> arrivals;

    Proof(IReadOnlyDictionary<FormKey, Vector3> arrivals) => this.arrivals = arrivals;

    /// <param name="arrivals">Where each load door drops the one who comes through it, by the door it leads to.</param>
    public static IEnumerable<string> Run(ISkyrimModGetter mod, IReadOnlyDictionary<FormKey, Vector3> arrivals)
    {
        var proof = new Proof(arrivals);
        var infos = mod.NavigationMeshInfoMaps.SelectMany(m => m.MapInfos).ToDictionary(i => i.NavigationMesh.FormKey);
        int meshes = 0;
        foreach (var cell in mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells))
            foreach (var mesh in cell.NavigationMeshes.Where(m => !m.IsDeleted && m.Data is { Triangles.Count: > 0 }))
            {
                meshes++;
                proof.Compare(mesh, cell.FormKey, infos.GetValueOrDefault(mesh.FormKey));
            }
        return proof.fields.Select(f => $"  {f.Value.Equal,7} of {f.Value.All,-7} {f.Key}{(f.Value.First == null ? "" : $" (first that differs: {f.Value.First})")}")
            .Concat(proof.facts.Select(f => $"  {f.Value,7} {f.Key}"))
            .Prepend($"{mod.ModKey}: {meshes} interior navigation meshes");
    }

    void Compare(INavigationMeshGetter mesh, FormKey cell, INavigationMapInfoGetter info)
    {
        var (was, id) = (mesh.Data, mesh.FormKey.ToString());
        var shape = Shape.Of(was);
        var now = DerivedFields.Data(shape, cell);

        Note("header", was.NavmeshVersion == now.NavmeshVersion && was.CrcHash == now.CrcHash && was.Parent is ICellNavmeshParentGetter parent && parent.Parent.FormKey == cell, id);
        Note("extent", Near(was.Min, now.Min, 0.01f) && Near(was.Max, now.Max, 0.01f), id);
        Note("divisor", was.NavmeshGridDivisor == now.NavmeshGridDivisor, id);
        Note("size of a square", MathF.Abs(was.MaxDistanceX - now.MaxDistanceX) < 0.01f && MathF.Abs(was.MaxDistanceY - now.MaxDistanceY) < 0.01f, id);
        // With the extent of the record: a mesh that kept the extent of an older shape says nothing about the rule.
        var grid = DerivedFields.Grid(shape, new(was.Min.X, was.Min.Y, was.Min.Z), new(was.MaxDistanceX, was.MaxDistanceY), (int)was.NavmeshGridDivisor);
        Note("grid, byte for byte", was.NavmeshGrid.Span.SequenceEqual(grid), id);

        for (int i = 0; i < shape.Faces.Count; i++)
        {
            var (old, own) = (was.Triangles[i], now.Triangles[i]);
            for (int e = 0; e < 3; e++)
                if ((old.Flags & (NavmeshTriangle.Flag)(1 << e)) != 0) Count("edges that lead to another mesh: left out");
                else Note("neighbour of an edge", Edge(old, e) == Edge(own, e), $"{id} triangle {i}");
            Note("counterclockwise from above", shape.Area(shape.Faces[i]) > 0, $"{id} triangle {i}");
            const NavmeshTriangle.Flag Ours = NavmeshTriangle.Flag.Found | NavmeshTriangle.Flag.Door;
            Note("flags Found and Door", (old.Flags & Ours) == (own.Flags & Ours), $"{id} triangle {i}");
            if ((old.Flags & ~Ours & ~EdgeFlags) != 0) Count("triangles with the flag Preferred or Water, put by hand or by the water: not worked out");
            if (old.CoverFlags != 0) Count("triangles with cover for fights, worked out from the walls: not worked out");
        }

        foreach (var door in shape.Doors)
            if (arrivals.TryGetValue(door.Door, out var place)) Note("door on the triangle where its visitors arrive", shape.Height(door.Face, place) != null, $"{id} door {door.Door}");
        if (info != null) Compare(info, DerivedFields.Info(mesh.FormKey, cell, was), id);
    }

    void Compare(INavigationMapInfoGetter was, NavigationMapInfo now, string id)
    {
        Note("map: centre", Near(was.Point, now.Point, 0.5f), id);
        Note("map: doors, in order", was.LinkedDoors.Select(d => (d.Unknown, d.Door.FormKey)).SequenceEqual(now.LinkedDoors.Select(d => (d.Unknown, d.Door.FormKey))), id);
        Note("map: island when it has no door", (was.Island != null) == (now.Island != null) && was.Unknown == now.Unknown, id);
        if (was.Island != null && now.Island != null)
            Note("map: island, copy of the mesh", was.Island.Triangles.SequenceEqual(now.Island.Triangles) && was.Island.Vertices.Zip(now.Island.Vertices).All(p => Near(p.First, p.Second, 0.01f))
                && Near(was.Island.Min, now.Island.Min, 0.01f) && Near(was.Island.Max, now.Island.Max, 0.01f), id);
    }

    void Note(string field, bool isEqual, string where)
    {
        var (equal, all, first) = fields.GetValueOrDefault(field);
        fields[field] = (equal + (isEqual ? 1 : 0), all + 1, isEqual ? first : first ?? where);
    }

    void Count(string fact) => facts[fact] = facts.GetValueOrDefault(fact) + 1;

    public static short Edge(INavmeshTriangleGetter triangle, int edge) => edge switch { 0 => triangle.EdgeLink_0_1, 1 => triangle.EdgeLink_1_2, _ => triangle.EdgeLink_2_0 };

    static bool Near(Noggog.P3Float a, Noggog.P3Float b, float limit) => MathF.Abs(a.X - b.X) < limit && MathF.Abs(a.Y - b.Y) < limit && MathF.Abs(a.Z - b.Z) < limit;
}
