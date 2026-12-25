using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleNavmesh;

/// <summary>Whoever comes in by a load door can walk to everything that is used in our rooms. <see cref="Patches"/> keeps nothing of a floor that no door leads to, and
/// the rest of the mesh has nothing wrong: only what stands on that floor tells that it is missing.</summary>
static class StoreyCheck
{
    /// How far from the floor, seen from above, something is used, and how high above its floor or how deep under it. Two storeys are further apart.
    const float Beside = 200, Above = 300, Under = 60;
    const int Named = 4;

    /// <summary>Something that people use in a room.</summary>
    public sealed record Thing(string Name, Vector3 At);

    /// <summary>Every interior cell that the plugin adds, with its meshes as they are in it, whoever made them.</summary>
    /// <returns>Problems found, none when all is well.</returns>
    public static IReadOnlyList<string> Run(ISkyrimModGetter mod, RoomReader rooms) => mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells)
        .Where(c => c.FormKey.ModKey == mod.ModKey && c.Flags.HasFlag(Cell.Flag.IsInteriorCell)).OrderBy(c => c.EditorID, StringComparer.Ordinal)
        .SelectMany(c => Problems(c.NavigationMeshes.Where(m => m.Data is { Triangles.Count: > 0 }).Select(m => Shape.Of(m.Data)).ToList(), Things(rooms, c.EditorID)).Select(p => $"{c.EditorID}: {p}")).ToList();

    /// <param name="floors">The meshes of the room, with their doors.</param>
    public static IReadOnlyList<string> Problems(IReadOnlyList<Shape> floors, IReadOnlyList<Thing> things)
    {
        var walked = floors.SelectMany(Walked).ToList();
        var lost = things.Where(t => !walked.Any(f => IsWithinReach(t.At, f))).OrderBy(t => t.At.Z).ToList();
        var storeys = new List<List<Thing>>();
        foreach (var thing in lost)
            if (storeys.Count > 0 && thing.At.Z - storeys[^1][0].At.Z <= Above) storeys[^1].Add(thing);
            else storeys.Add([thing]);
        return storeys.Select(s => $"nobody can walk from a door to {s.Count} thing(s) to use at height {s[0].At.Z:0}{(s[^1].At.Z - s[0].At.Z >= 1 ? $" to {s[^1].At.Z:0}" : "")}: "
            + string.Join(", ", s.Take(Named).Select(t => $"{t.Name} at {t.At.X:0}, {t.At.Y:0}")) + (s.Count > Named ? ", ..." : "")).ToList();
    }

    /// Shown in any state that the floor is worked out for.
    static IReadOnlyList<Thing> Things(RoomReader rooms, string room) => rooms.Scenes.Judged.SelectMany(s => rooms.Scenes.Read(room, s)).Where(p => p.IsOurs && p.IsUsed)
        .DistinctBy(p => p.Id).Select(p => new Thing($"{p.Name} [{p.Id}]", p.Position)).ToList();

    /// The triangles that one walks to from a load door of the mesh.
    static IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> Walked(Shape floor)
    {
        var parts = Patches.Parts(floor.Faces);
        var led = floor.Doors.Select(d => parts[d.Face]).ToHashSet();
        return floor.Faces.Where((_, i) => led.Contains(parts[i])).Select(f => (floor.Points[f.A], floor.Points[f.B], floor.Points[f.C]));
    }

    static bool IsWithinReach(Vector3 thing, (Vector3 A, Vector3 B, Vector3 C) face)
    {
        var near = Nearest(new(thing.X, thing.Y), face);
        return Vector2.Distance(new(near.X, near.Y), new(thing.X, thing.Y)) <= Beside && thing.Z - near.Z is >= -Under and <= Above;
    }

    /// The point of a triangle that is nearest to a place, seen from above.
    static Vector3 Nearest(Vector2 place, (Vector3 A, Vector3 B, Vector3 C) face)
    {
        var (a, b, c) = face;
        float whole = Cross(Flat(b - a), Flat(c - a));
        if (whole != 0)
        {
            float u = Cross(place - Flat(a), Flat(c - a)) / whole, v = Cross(Flat(b - a), place - Flat(a)) / whole;
            if (u >= 0 && v >= 0 && u + v <= 1) return a + u * (b - a) + v * (c - a);
        }
        return new[] { On(a, b), On(b, c), On(c, a) }.MinBy(p => Vector2.DistanceSquared(Flat(p), place));

        Vector3 On(Vector3 from, Vector3 to)
        {
            var along = Flat(to - from);
            return from + (to - from) * Math.Clamp(Vector2.Dot(place - Flat(from), along) / MathF.Max(along.LengthSquared(), 1e-6f), 0, 1);
        }
        static Vector2 Flat(Vector3 p) => new(p.X, p.Y);
        static float Cross(Vector2 p, Vector2 q) => p.X * q.Y - p.Y * q.X;
    }
}
