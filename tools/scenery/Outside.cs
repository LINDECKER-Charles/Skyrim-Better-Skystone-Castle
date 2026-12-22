using System.Numerics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>The world around the castle, read as one more cell: what stands there, the ground, and where people walk.</summary>
/// <remarks>The world is one cell to the checks and the dumps, under its own name. Only the cells from which the castle is seen up close are
/// read: the castle, its road and its cliffs. Each reference counts as the last plugin that has it leaves it, wherever that moves it.</remarks>
sealed class Outside
{
    /// <summary>Name of the world, as the layouts of tools/works write it.</summary>
    public const string World = "Tamriel";

    public static readonly FormKey WorldKey = FormKey.Factory("00003C:Skyrim.esm");

    /// <summary>First and last cells read, by their place in the grid of the world.</summary>
    public static readonly (int X, int Y) First = (-5, -8), Last = (-2, -5);

    /// <summary>Size of a cell, and points of the ground along each of its sides, the shared ones included.</summary>
    public const float CellSize = 4096;
    public const int Points = 33;
    const float Step = CellSize / (Points - 1);

    /// <summary>What stands within this distance of a piece of ours is read with it. Beyond, nothing can hold it nor touch it.</summary>
    const float Near = 700;

    readonly Lazy<IReadOnlyList<IPlacedGetter>> references;
    readonly Lazy<float[,]> heights;
    readonly Lazy<IReadOnlyList<Vector3[]>> ways;

    public Outside(IReadOnlyList<ISkyrimModGetter> mods)
    {
        var worlds = mods.SelectMany(m => m.Worldspaces).Where(w => w.FormKey == WorldKey).ToList();
        var cells = new Lazy<IReadOnlyList<ICellGetter>>(() => worlds.SelectMany(w => w.SubCells).SelectMany(b => b.Items).SelectMany(s => s.Items).Where(IsNear).ToList());
        references = new(() =>
        {
            var last = new Dictionary<FormKey, IPlacedGetter>();
            foreach (var reference in mods.SelectMany(m => m.Worldspaces.Where(w => w.FormKey == WorldKey)
                         .SelectMany(w => w.SubCells.SelectMany(b => b.Items).SelectMany(s => s.Items).Where(IsNear).Append(w.TopCell)).Where(c => c != null)
                         .SelectMany(c => c.Persistent.Concat(c.Temporary)))) last[reference.FormKey] = reference;
            return last.Values.Where(r => !r.IsDeleted && r.Placement is { } p && IsNear(p.Position.X, p.Position.Y)).ToList();
        });
        heights = new(() => ReadGround(cells.Value));
        ways = new(() => cells.Value.SelectMany(c => c.NavigationMeshes).GroupBy(m => m.FormKey).Select(g => g.Last()).Where(m => !m.IsDeleted && m.Data != null)
            .SelectMany(m => m.Data.Triangles.Select(t => new[] { t.Vertices.X, t.Vertices.Y, t.Vertices.Z }.Select(v => m.Data.Vertices[v]).Select(v => new Vector3(v.X, v.Y, v.Z)).ToArray())).ToList());
    }

    /// <summary>Every reference around the castle, shown or not.</summary>
    public IReadOnlyList<IPlacedGetter> References => references.Value;

    /// <summary>The triangles that people walk on.</summary>
    public IReadOnlyList<Vector3[]> Ways => ways.Value;

    /// <summary>Heights of the ground from the south west corner of the first cell, [east, north], every 128 units. NaN where no cell gives it.</summary>
    public float[,] Heights => heights.Value;

    /// <summary>South west corner of the heights.</summary>
    public static Vector2 Corner => new(First.X * CellSize, First.Y * CellSize);

    /// <summary>Height of the ground at a place. NaN outside what is read.</summary>
    public float GroundAt(float x, float y)
    {
        float east = (x - Corner.X) / Step, north = (y - Corner.Y) / Step;
        int i = (int)MathF.Floor(east), j = (int)MathF.Floor(north);
        if (i < 0 || j < 0 || i + 1 >= Heights.GetLength(0) || j + 1 >= Heights.GetLength(1)) return float.NaN;
        var (u, v) = (east - i, north - j);
        float low = Heights[i, j], right = Heights[i + 1, j], left = Heights[i, j + 1], high = Heights[i + 1, j + 1];
        return IsRising(i, j) ? u >= v ? low + u * (right - low) + v * (high - right) : low + v * (left - low) + u * (high - left)
            : u + v <= 1 ? low + u * (right - low) + v * (left - low) : high + (1 - u) * (left - high) + (1 - v) * (right - high);
    }

    /// <summary>The ground as a piece of the castle, that others stand on.</summary>
    public Piece Ground()
    {
        var corners = new List<Vector3>();
        for (int i = 0; i + 1 < Heights.GetLength(0); i++)
            for (int j = 0; j + 1 < Heights.GetLength(1); j++)
            {
                Vector3 At(int x, int y) => new(Corner.X + (i + x) * Step, Corner.Y + (j + y) * Step, Heights[i + x, j + y]);
                var face = IsRising(i, j) ? new[] { At(0, 0), At(1, 0), At(1, 1), At(0, 0), At(1, 1), At(0, 1) } : new[] { At(0, 0), At(1, 0), At(0, 1), At(1, 0), At(1, 1), At(0, 1) };
                if (!face.Any(c => float.IsNaN(c.Z))) corners.AddRange(face);
            }
        var all = corners.ToArray();
        var part = new MeshPart("ground", all, new Vector2[all.Length], Enumerable.Repeat(Vector3.One, all.Length).ToArray(), "", false, false);
        return new("ground", "the ground", "", new Mesh([part], all), Vector3.Zero, Matrix4x4.Identity, 1, false, false, false);
    }

    /// <summary>The references that stand near one of our plugins' own, and those themselves.</summary>
    /// <param name="radius">Reach of a reference around its position; null when it is not known, and it is kept then.</param>
    public static IReadOnlyList<T> Around<T>(IReadOnlyList<T> all, Func<T, Vector3> at, Func<T, float?> radius, Func<T, bool> isOurs)
    {
        var ours = all.Where(isOurs).Select(r => (At: at(r), Radius: radius(r) ?? 0)).ToList();
        return all.Where(r => isOurs(r) || radius(r) is not { } size || ours.Any(o => Vector2.Distance(Flat(o.At), Flat(at(r))) < Near + size + o.Radius)).ToList();

        static Vector2 Flat(Vector3 p) => new(p.X, p.Y);
    }

    static bool IsNear(ICellGetter cell) => cell.Grid?.Point is { } p && p.X >= First.X && p.X <= Last.X && p.Y >= First.Y && p.Y <= Last.Y;

    static bool IsNear(float x, float y) => x >= First.X * CellSize && x < (Last.X + 1) * CellSize && y >= First.Y * CellSize && y < (Last.Y + 1) * CellSize;

    /// The squares of the ground are cut along one diagonal, then the other, like a chessboard.
    static bool IsRising(int i, int j) => (i + j) % 2 == 0;

    /// The file gives a first height, then steps of 8 units: up the west side, then east along each row.
    static float[,] ReadGround(IEnumerable<ICellGetter> cells)
    {
        const int Side = Points - 1;
        var heights = new float[(Last.X - First.X + 1) * Side + 1, (Last.Y - First.Y + 1) * Side + 1];
        for (int i = 0; i < heights.GetLength(0); i++)
            for (int j = 0; j < heights.GetLength(1); j++) heights[i, j] = float.NaN;
        foreach (var cell in cells.Where(c => c.Landscape?.VertexHeightMap != null))
        {
            var map = cell.Landscape.VertexHeightMap;
            int east = (cell.Grid.Point.X - First.X) * Side, north = (cell.Grid.Point.Y - First.Y) * Side;
            float row = map.Offset;
            for (int y = 0; y < Points; y++)
            {
                float height = row += map.HeightMap[0, y];
                heights[east, north + y] = height * 8;
                for (int x = 1; x < Points; x++) heights[east + x, north + y] = (height += map.HeightMap[x, y]) * 8;
            }
        }
        return heights;
    }
}
