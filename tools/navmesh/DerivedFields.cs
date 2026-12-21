using System.Numerics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleNavmesh;

/// <summary>Everything that the records of a navigation mesh hold besides its points, faces and doors, worked out as the Creation Kit does.
/// The rules come from the records of the game: the "prove" command compares them with what the Creation Kit wrote.</summary>
static class DerivedFields
{
    public const uint Version = 12;
    /// Checksums of "PathingCell" and "PathingDoor".
    public const uint PathingCell = 0xA5E9A03C;
    public const int PathingDoor = unchecked((int)0xE48B73F3);
    /// <summary>Flag of the information of a mesh without doors, which then holds a copy of the mesh.</summary>
    public const int IsIsland = 0x20;
    /// <summary>What an edge without a neighbour holds.</summary>
    public const short Border = -1;
    const int MostDivisions = 12;

    public static NavigationMeshData Data(Shape shape, FormKey cell)
    {
        var data = new NavigationMeshData
        {
            NavmeshVersion = Version,
            CrcHash = PathingCell,
            Parent = new CellNavmeshParent { Parent = { FormKey = cell } },
        };
        data.Vertices.AddRange(shape.Points.Select(p => new P3Float(p.X, p.Y, p.Z)));
        var neighbours = Neighbours(shape.Faces);
        for (int i = 0; i < shape.Faces.Count; i++) data.Triangles.Add(Triangle(shape.Faces[i], neighbours[i]));
        foreach (var door in shape.Doors) Link(data, door);
        Measure(data);
        return data;
    }

    public static NavmeshTriangle Triangle(Face face, IReadOnlyList<short> neighbours) => new()
    {
        Vertices = new P3Int16((short)face.A, (short)face.B, (short)face.C),
        EdgeLink_0_1 = neighbours[0],
        EdgeLink_1_2 = neighbours[1],
        EdgeLink_2_0 = neighbours[2],
        // The EdgeLink flags are for edges that lead to another mesh: ours have none.
        Flags = NavmeshTriangle.Flag.Found,
    };

    /// <summary>Tells a mesh that one of its triangles is where a load door leads.</summary>
    public static void Link(NavigationMeshData data, DoorFace door)
    {
        data.DoorTriangles.Add(new DoorTriangle { TriangleBeforeDoor = (short)door.Face, Unknown = PathingDoor, Door = { FormKey = door.Door } });
        data.Triangles[door.Face].Flags |= NavmeshTriangle.Flag.Door;
    }

    /// <summary>Extent and grid, to work out again after any change of the points or of the triangles.</summary>
    public static void Measure(NavigationMeshData data)
    {
        var shape = Shape.Of(data);
        var (low, high) = Extent(shape);
        uint divisor = Divisor(shape.Faces.Count);
        (data.Min, data.Max) = (new P3Float(low.X, low.Y, low.Z), new P3Float(high.X, high.Y, high.Z));
        data.NavmeshGridDivisor = divisor;
        (data.MaxDistanceX, data.MaxDistanceY) = ((high.X - low.X) / divisor, (high.Y - low.Y) / divisor);
        data.NavmeshGrid = Grid(shape, low, new Vector2(data.MaxDistanceX, data.MaxDistanceY), (int)divisor);
    }

    public static (Vector3 Low, Vector3 High) Extent(Shape shape) => (shape.Points.Aggregate(Vector3.Min), shape.Points.Aggregate(Vector3.Max));

    /// <summary>For each edge of each face (AB, BC, CA), the face that shares it.</summary>
    public static IReadOnlyList<short[]> Neighbours(IReadOnlyList<Face> faces)
    {
        var edges = new Dictionary<(int From, int To), short>();
        for (int i = 0; i < faces.Count; i++)
            for (int e = 0; e < 3; e++) edges.TryAdd((faces[i][e], faces[i][(e + 1) % 3]), (short)i);
        return faces.Select(f => Enumerable.Range(0, 3).Select(e => edges.GetValueOrDefault((f[(e + 1) % 3], f[e]), Border)).ToArray()).ToList();
    }

    /// <summary>Number of columns, and of rows, of the grid.</summary>
    public static uint Divisor(int faces) => faces <= 16 ? 1 : (uint)Math.Min(faces / 50 + 2, MostDivisions);

    /// <summary>For each square, row after row from the lowest Y, how many triangles touch it, then their numbers.</summary>
    public static byte[] Grid(Shape shape, Vector3 low, Vector2 size, int divisor)
    {
        using var grid = new MemoryStream();
        using var writer = new BinaryWriter(grid);
        var corners = shape.Faces.Select(f => Enumerable.Range(0, 3).Select(c => new Vector2(shape.Points[f[c]].X, shape.Points[f[c]].Y)).ToArray()).ToList();
        for (int row = 0; row < divisor; row++)
            for (int column = 0; column < divisor; column++)
            {
                var from = new Vector2(low.X + column * size.X, low.Y + row * size.Y);
                var inside = Enumerable.Range(0, corners.Count).Where(i => Touches(corners[i], from, from + size)).ToList();
                writer.Write(inside.Count);
                foreach (int face in inside) writer.Write((short)face);
            }
        return grid.ToArray();
    }

    /// <summary>What the map of all the meshes holds about one of them.</summary>
    public static NavigationMapInfo Info(FormKey mesh, FormKey cell, INavigationMeshDataGetter data)
    {
        var info = new NavigationMapInfo
        {
            NavigationMesh = { FormKey = mesh },
            Point = Centre(data),
            Unknown2 = unchecked((int)PathingCell),
            Parent = new NavigationMapInfoCellParent { ParentCell = { FormKey = cell } },
        };
        info.LinkedDoors.AddRange(data.DoorTriangles.Select(d => new LinkedDoor { Unknown = PathingDoor, Door = { FormKey = d.Door.FormKey } }));
        if (data.DoorTriangles.Count > 0) return info;

        info.Unknown = IsIsland;
        info.Island = new IslandData { Min = data.Min, Max = data.Max };
        info.Island.Triangles.AddRange(data.Triangles.Select(t => t.Vertices));
        info.Island.Vertices.AddRange(data.Vertices.Select(p => Rounded(p, data.Min, data.Max)));
        return info;
    }

    /// <summary>The copy of a mesh in the map has its points on a grid of 250 steps. The Creation Kit also leaves points out of the copy of a large
    /// one, by a rule that its records do not tell: ours keep them all.</summary>
    static P3Float Rounded(P3Float point, P3Float low, P3Float high)
    {
        return new P3Float(Step(point.X, low.X, high.X), Step(point.Y, low.Y, high.Y), Step(point.Z, low.Z, high.Z));

        static float Step(float at, float from, float to)
        {
            float steps = 250 / MathF.Max(to - from, 1);
            return from + MathF.Floor((at - from) * steps) / steps;
        }
    }

    /// <summary>Average of the points of a mesh.</summary>
    public static P3Float Centre(INavigationMeshDataGetter data)
    {
        var sum = data.Vertices.Aggregate(Vector3.Zero, (total, p) => total + new Vector3(p.X, p.Y, p.Z)) / data.Vertices.Count;
        return new P3Float(sum.X, sum.Y, sum.Z);
    }

    static bool Touches(Vector2[] face, Vector2 low, Vector2 high)
    {
        Vector2 from = Vector2.Min(face[0], Vector2.Min(face[1], face[2])), to = Vector2.Max(face[0], Vector2.Max(face[1], face[2]));
        // A square owns its lower and left sides only.
        if (to.X < low.X || from.X >= high.X || to.Y < low.Y || from.Y >= high.Y) return false;
        return PassesUnder(face[1], face[2], low, high) || !IsBesideAnEdge(face, low, high);
    }

    /// The Creation Kit also counts a triangle whose second edge goes from under the square to beside it, even when it only passes near the
    /// corner. One triangle too many in a square does no harm: the rule is only here to give the same bytes.
    static bool PassesUnder(Vector2 from, Vector2 to, Vector2 low, Vector2 high) =>
        from.X >= low.X && from.X <= high.X && from.Y < low.Y && (to.X < low.X || to.X > high.X) && to.Y >= low.Y && to.Y <= high.Y;

    static bool IsBesideAnEdge(Vector2[] face, Vector2 low, Vector2 high)
    {
        for (int i = 0; i < 3; i++)
        {
            var edge = face[(i + 1) % 3] - face[i];
            var left = new Vector2(-edge.Y, edge.X);
            // The corner of the square that lies furthest to the left of the edge, where the face is.
            var corner = new Vector2(left.X > 0 ? high.X : low.X, left.Y > 0 ? high.Y : low.Y);
            if (Vector2.Dot(corner - face[i], left) < 0) return true;
        }
        return false;
    }
}
