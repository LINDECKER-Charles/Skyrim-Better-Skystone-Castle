using System.Numerics;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>Where a reference puts its model. The game turns around x, then y, then z, each one clockwise seen from the end of its axis.</summary>
static class Placing
{
    public static Matrix4x4 Turning(P3Float rotation) =>
        Matrix4x4.CreateRotationX(-rotation.X) * Matrix4x4.CreateRotationY(-rotation.Y) * Matrix4x4.CreateRotationZ(-rotation.Z);

    public static Vector3 ToVector(P3Float point) => new(point.X, point.Y, point.Z);

    /// <summary>Corners of the bounds of the model as placed: turned, scaled and moved. Empty when the model has no bounds.</summary>
    public static IReadOnlyList<Vector3> Corners(ILinkCache links, IPlacedObjectGetter placed)
    {
        if (!links.TryResolve<IObjectBoundedGetter>(placed.Base.FormKey, out var shown) || shown.ObjectBounds is not { } bounds) return [];
        var turning = Turning(placed.Placement.Rotation);
        var at = ToVector(placed.Placement.Position);
        return (from x in new[] { bounds.First.X, bounds.Second.X }
                from y in new[] { bounds.First.Y, bounds.Second.Y }
                from z in new[] { bounds.First.Z, bounds.Second.Z }
                select Vector3.Transform(new Vector3(x, y, z) * (placed.Scale ?? 1), turning) + at).ToList();
    }

    /// <summary>Box around the model as placed.</summary>
    public static (Vector3 Low, Vector3 High)? Bounds(ILinkCache links, IPlacedObjectGetter placed)
    {
        var corners = Corners(links, placed);
        return corners.Count == 0 ? null : (corners.Aggregate(Vector3.Min), corners.Aggregate(Vector3.Max));
    }

    /// <summary>A point of the world in the frame of a reference, in units of the world: its model would see it there at scale 1.</summary>
    public static Vector3 Into(IPlacedObjectGetter frame, Vector3 point)
    {
        Matrix4x4.Invert(Turning(frame.Placement.Rotation), out var back);
        return Vector3.Transform(point - ToVector(frame.Placement.Position), back);
    }

    /// <summary>How a reference is turned, seen from another one.</summary>
    public static Matrix4x4 TurnedFrom(IPlacedObjectGetter frame, IPlacedObjectGetter placed)
    {
        Matrix4x4.Invert(Turning(frame.Placement.Rotation), out var back);
        return Turning(placed.Placement.Rotation) * back;
    }
}
