using System.Buffers.Binary;
using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleNavmesh;

/// <summary>Checks the navigation meshes of a plugin from its records alone, whoever made them.</summary>
sealed class Verifier
{
    /// How far from a mesh someone may be placed.
    const float Beside = 32;
    readonly ISkyrimModGetter mod;
    readonly IReadOnlyDictionary<FormKey, INavigationMapInfoGetter> map;
    /// The meshes whose indices all point to something: the others are only reported.
    readonly Dictionary<FormKey, Shape> shapes = new();
    readonly List<string> problems = new();

    Verifier(ISkyrimModGetter mod)
    {
        this.mod = mod;
        map = mod.NavigationMeshInfoMaps.SelectMany(m => m.MapInfos).GroupBy(i => i.NavigationMesh.FormKey).ToDictionary(g => g.Key, g => g.Last());
    }

    /// <returns>Problems found, none when all is well.</returns>
    public static IReadOnlyList<string> Problems(ISkyrimModGetter mod)
    {
        var verifier = new Verifier(mod);
        var cells = mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).ToList();
        foreach (var cell in cells)
        {
            foreach (var mesh in cell.NavigationMeshes) verifier.CheckMesh(cell, mesh);
            if (cell.FormKey.ModKey == mod.ModKey && cell.Flags.HasFlag(Cell.Flag.IsInteriorCell)) verifier.CheckRoom(cell);
        }
        verifier.CheckDoors(cells);
        verifier.CheckMap(cells);
        return verifier.problems;
    }

    void CheckMesh(ICellGetter cell, INavigationMeshGetter mesh)
    {
        string name = $"{cell.EditorID} {mesh.FormKey}";
        if (mesh.Data is not { Triangles.Count: > 0 } data)
        {
            problems.Add($"{name}: no triangle");
            return;
        }
        var shape = Shape.Of(data);
        if (data.NavmeshVersion != DerivedFields.Version || data.CrcHash != DerivedFields.PathingCell || data.Parent is not ICellNavmeshParentGetter parent || parent.Parent.FormKey != cell.FormKey)
            problems.Add($"{name}: its header does not name its cell");
        var lost = shape.Faces.Where(f => Enumerable.Range(0, 3).Any(c => f[c] < 0 || f[c] >= shape.Points.Count)).ToList();
        if (lost.Count > 0 || shape.Doors.Any(d => d.Face < 0 || d.Face >= shape.Faces.Count))
        {
            problems.Add($"{name}: an index points to nothing");
            return;
        }

        shapes[mesh.FormKey] = shape;
        CheckFaces(name, data, shape);
        CheckGrid(name, data, shape);
        // The meshes of the castle are as their author made them.
        if (mesh.FormKey.ModKey == mod.ModKey) CheckSeams(name, shape);
        CheckInfo(name, mesh, cell);
    }

    void CheckFaces(string name, INavigationMeshDataGetter data, Shape shape)
    {
        var neighbours = DerivedFields.Neighbours(shape.Faces);
        var edges = new HashSet<(int, int)>();
        var doors = shape.Doors.Select(d => d.Face).ToHashSet();
        for (int i = 0; i < shape.Faces.Count; i++)
        {
            var (triangle, face) = (data.Triangles[i], shape.Faces[i]);
            if (shape.Area(face) <= 0) problems.Add($"{name}: triangle {i} is flat or upside down");
            for (int e = 0; e < 3; e++)
            {
                if (!edges.Add((face[e], face[(e + 1) % 3]))) problems.Add($"{name}: triangle {i} lies over another one that has the same edge");
                // An edge that leads to another mesh holds the number of a link.
                bool leavesMesh = (triangle.Flags & (NavmeshTriangle.Flag)(1 << e)) != 0;
                int link = Proof.Edge(triangle, e);
                if (leavesMesh ? link < 0 || link >= data.EdgeLinks.Count : link != neighbours[i][e]) problems.Add($"{name}: edge {e} of triangle {i} leads to {link}, its neighbour is {neighbours[i][e]}");
            }
            if (triangle.Flags.HasFlag(NavmeshTriangle.Flag.Door) != doors.Contains(i)) problems.Add($"{name}: triangle {i} and the list of doors disagree");
        }
    }

    void CheckGrid(string name, INavigationMeshDataGetter data, Shape shape)
    {
        var (low, high) = DerivedFields.Extent(shape);
        const float Rounding = 0.01f;
        if (data.NavmeshGridDivisor == 0 || Vector3.Distance(low, new(data.Min.X, data.Min.Y, data.Min.Z)) > Rounding || Vector3.Distance(high, new(data.Max.X, data.Max.Y, data.Max.Z)) > Rounding)
        {
            problems.Add($"{name}: its extent is not the one of its points");
            return;
        }
        var written = Squares(data.NavmeshGrid.Span);
        var needed = Squares(DerivedFields.Grid(shape, low, new(data.MaxDistanceX, data.MaxDistanceY), (int)data.NavmeshGridDivisor));
        if (written == null || written.Count != needed.Count) problems.Add($"{name}: its grid cannot be read");
        else if (written.Any(s => s.Any(f => f < 0 || f >= shape.Faces.Count))) problems.Add($"{name}: its grid points to nothing");
        else if (Enumerable.Range(0, needed.Count).Sum(i => needed[i].Except(written[i]).Count()) is > 0 and var missing) problems.Add($"{name}: {missing} triangle(s) missing in its grid");
    }

    /// Null when the bytes do not add up.
    static List<short[]> Squares(ReadOnlySpan<byte> grid)
    {
        var squares = new List<short[]>();
        while (grid.Length >= 4)
        {
            int count = BinaryPrimitives.ReadInt32LittleEndian(grid);
            if (count < 0 || 4 + 2L * count > grid.Length) return null;
            var square = new short[count];
            for (int i = 0; i < count; i++) square[i] = BinaryPrimitives.ReadInt16LittleEndian(grid[(4 + 2 * i)..]);
            squares.Add(square);
            grid = grid[(4 + 2 * count)..];
        }
        return grid.Length == 0 ? squares : null;
    }

    /// A point in the middle of the edge of another triangle: both sides look joined, and nobody can cross.
    void CheckSeams(string name, Shape shape)
    {
        var neighbours = DerivedFields.Neighbours(shape.Faces);
        var borders = shape.Faces.SelectMany((f, i) => Enumerable.Range(0, 3).Where(e => neighbours[i][e] == DerivedFields.Border).Select(e => (Face: i, From: f[e], To: f[(e + 1) % 3]))).ToList();
        foreach (var (face, from, to) in borders)
        {
            Vector3 a = shape.Points[from], along = shape.Points[to] - a;
            foreach (int point in borders.Select(b => b.From).Where(p => p != from && p != to))
            {
                float at = Vector3.Dot(shape.Points[point] - a, along) / along.LengthSquared();
                if (at is > 0.001f and < 0.999f && Vector3.Distance(shape.Points[point], a + at * along) < 0.05f) problems.Add($"{name}: point {point} cuts an edge of triangle {face} without being one of its corners");
            }
        }
    }

    void CheckInfo(string name, INavigationMeshGetter mesh, ICellGetter cell)
    {
        if (!map.TryGetValue(mesh.FormKey, out var info))
        {
            problems.Add($"{name}: missing in the map of the meshes (NAVI)");
            return;
        }
        if (info.Parent is not INavigationMapInfoCellParentGetter parent || parent.ParentCell.FormKey != cell.FormKey) problems.Add($"{name}: the map puts it in another cell");
        if (!info.LinkedDoors.Select(d => d.Door.FormKey).SequenceEqual(mesh.Data.DoorTriangles.Select(d => d.Door.FormKey))) problems.Add($"{name}: the map does not have its doors");
        // Only our own rule: the game has a few meshes that say otherwise.
        if (mesh.FormKey.ModKey == mod.ModKey && (info.Island != null) != (mesh.Data.DoorTriangles.Count == 0)) problems.Add($"{name}: an island is a mesh without doors, and only that");
    }

    void CheckRoom(ICellGetter cell)
    {
        var floors = Shapes(cell);
        if (cell.NavigationMeshes.Count == 0)
        {
            problems.Add($"{cell.EditorID}: no navigation mesh, nobody can walk there");
            return;
        }
        foreach (var person in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedNpcGetter>().Where(p => p.Placement != null && !p.IsDeleted && !RoomReader.IsMannequin(p)))
        {
            var place = new Vector3(person.Placement.Position.X, person.Placement.Position.Y, person.Placement.Position.Z);
            if (!floors.Any(s => IsNear(s, place))) problems.Add($"{cell.EditorID}: {person.FormKey} is placed away from the navigation mesh, at {place.X:0}, {place.Y:0}, {place.Z:0}");
        }
    }

    IReadOnlyList<Shape> Shapes(ICellGetter cell) => cell.NavigationMeshes.Where(m => shapes.ContainsKey(m.FormKey)).Select(m => shapes[m.FormKey]).ToList();

    static bool IsNear(Shape shape, Vector3 place)
    {
        if (Patches.FaceNear(shape, place) >= 0) return true;
        return shape.Faces.Any(f => Enumerable.Range(0, 3).Any(e => Patches.Distance(shape.Points[f[e]], shape.Points[f[(e + 1) % 3]], place) <= Beside));
    }

    void CheckDoors(IReadOnlyList<ICellGetter> cells)
    {
        var known = cells.ToDictionary(c => c.FormKey);
        foreach (var door in Doorways.Read([mod]).Values.Where(d => d.Door.ModKey == mod.ModKey && known.ContainsKey(d.Cell)).OrderBy(d => d.Door.ID))
        {
            var cell = known[door.Cell];
            var links = cell.NavigationMeshes.Where(m => shapes.ContainsKey(m.FormKey)).SelectMany(m => shapes[m.FormKey].Doors.Where(d => d.Door == door.Door).Select(d => (Mesh: m.FormKey, Shape: shapes[m.FormKey], d.Face))).ToList();
            if (links.Count != 1) problems.Add($"{cell.EditorID}: the door {door.Door} is linked to {links.Count} triangles instead of one");
            else if (links[0].Shape.Height(links[0].Face, door.Arrival) is not { } height || MathF.Abs(height - door.Arrival.Z) > Ground.Climb)
                problems.Add($"{cell.EditorID}: the visitors of the door {door.Door} do not arrive on its triangle");
            else if (cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().First(r => r.FormKey == door.Door).NavigationDoorLink is not { } back || back.NavMesh.FormKey != links[0].Mesh || back.TeleportMarkerTriangle != links[0].Face)
                problems.Add($"{cell.EditorID}: the door {door.Door} does not name the triangle that leads to it");
        }
    }

    void CheckMap(IEnumerable<ICellGetter> cells)
    {
        var written = cells.SelectMany(c => c.NavigationMeshes).Select(m => m.FormKey).ToHashSet();
        foreach (var gone in map.Keys.Where(k => k.ModKey == mod.ModKey && !written.Contains(k))) problems.Add($"the map (NAVI) names {gone}, which is not a mesh of the plugin");
    }
}
