using System.Numerics;
using CastleScenery;

namespace CastleNavmesh;

/// <summary>Finds the floor of a room under a point, and tells whether someone has the space to walk there.</summary>
sealed class Ground
{
    /// <summary>Size of the people the meshes are made for, highest step they climb, steepest slope in degrees. Seats, beds and tables are higher than the step.
    /// The tallest race of the game stands 138 high: under a ceiling at 129, a player bumps their head and stays there.</summary>
    public const float Radius = 18, Height = 140, Climb = 22, Slope = 45;
    readonly Space space;

    public Ground(IReadOnlyList<Vector3> solids) => space = new(new[] { (0, solids) });

    /// <summary>Height of the floor near a point. Null when there is none within a step.</summary>
    public float? Under(Vector3 point)
    {
        var drop = space.Cast(point + Vector3.UnitZ * Climb, -Vector3.UnitZ, 2 * Climb).Distance;
        return float.IsInfinity(drop) ? null : point.Z + Climb - drop;
    }

    /// <summary>Someone can stand there: a floor, and nothing around the body above the highest step, nor over it.</summary>
    public bool IsFree(Vector3 point)
    {
        if (Under(point) is not { } floor) return false;
        if (space.Cast(new Vector3(point.X, point.Y, floor + Climb), Vector3.UnitZ, Height - Climb).Owner >= 0) return false;
        for (float z = Climb + 4; z < Height; z += 20)
            for (int side = 0; side < 8; side++)
            {
                var way = new Vector3(MathF.Cos(side * MathF.PI / 4), MathF.Sin(side * MathF.PI / 4), 0);
                if (space.Cast(new Vector3(point.X, point.Y, floor + z), way, Radius - 2).Owner >= 0) return false;
            }
        return true;
    }
}
