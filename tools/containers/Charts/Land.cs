using System.Numerics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleContainers.Charts;

/// <summary>Heights of the outside world of the base game, one point every 128 units.</summary>
sealed class Land
{
    const int PerCell = 32;
    const float Step = 128, CellSize = PerCell * Step, HeightUnit = 8;
    static readonly FormKey Tamriel = FormKey.Factory("00003C:Skyrim.esm");

    readonly Dictionary<(int X, int Y), float[,]> cells = new();

    Land() { }

    /// <summary>Land made up for a test: the height of every place.</summary>
    public static Land Of(Func<float, float, float> height, int cells)
    {
        var land = new Land();
        for (int cx = -cells; cx < cells; cx++)
            for (int cy = -cells; cy < cells; cy++)
            {
                var points = new float[PerCell + 1, PerCell + 1];
                for (int row = 0; row <= PerCell; row++)
                    for (int column = 0; column <= PerCell; column++) points[row, column] = height(cx * CellSize + column * Step, cy * CellSize + row * Step);
                land.cells[(cx, cy)] = points;
            }
        return land;
    }

    /// <param name="master">Path of Skyrim.esm.</param>
    public static Land Read(string master)
    {
        using var game = SkyrimMod.CreateFromBinaryOverlay(master, SkyrimRelease.SkyrimSE);
        var land = new Land();
        var world = game.Worldspaces.First(w => w.FormKey == Tamriel);
        foreach (var cell in world.SubCells.SelectMany(b => b.Items).SelectMany(b => b.Items))
            if (cell.Grid is { } grid && cell.Landscape?.VertexHeightMap is { } heights) land.cells[(grid.Point.X, grid.Point.Y)] = Points(heights);
        if (land.cells.Count == 0) throw new InvalidOperationException($"{master} has no land");
        return land;
    }

    /// The record keeps the step from one point to the next, eastwards, and from one row to the next for the first point of each.
    static float[,] Points(ILandscapeVertexHeightMapGetter heights)
    {
        var points = new float[PerCell + 1, PerCell + 1];
        float start = heights.Offset;
        for (int row = 0; row <= PerCell; row++)
        {
            float at = start += (sbyte)heights.HeightMap[0, row];
            points[row, 0] = at * HeightUnit;
            for (int column = 1; column <= PerCell; column++) points[row, column] = (at += (sbyte)heights.HeightMap[column, row]) * HeightUnit;
        }
        return points;
    }

    /// <returns>Null where the world has no land.</returns>
    public float? Height(float x, float y)
    {
        var (cx, cy) = ((int)MathF.Floor(x / CellSize), (int)MathF.Floor(y / CellSize));
        if (!cells.TryGetValue((cx, cy), out var points)) return null;
        var (u, v) = ((x - cx * CellSize) / Step, (y - cy * CellSize) / Step);
        var (column, row) = (Math.Clamp((int)u, 0, PerCell - 1), Math.Clamp((int)v, 0, PerCell - 1));
        (u, v) = (u - column, v - row);
        return float.Lerp(float.Lerp(points[row, column], points[row, column + 1], u), float.Lerp(points[row + 1, column], points[row + 1, column + 1], u), v);
    }
}
