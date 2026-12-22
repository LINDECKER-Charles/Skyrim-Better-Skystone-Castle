using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;

namespace CastleScenery;

/// <summary>How large the game draws each of its textures: repeats per unit on its own models, and how much longer one way than the other.</summary>
sealed class TextureScale
{
    /// <param name="Shapes">Shapes of the game that wear the texture.</param>
    /// <param name="Low">Repeats per unit of nearly the largest drawing of it: one shape in ten draws it larger. The very largest when there are few shapes.</param>
    /// <param name="High">Same, of nearly the smallest drawing.</param>
    /// <param name="Skew">Nearly the most that it is stretched one way.</param>
    public sealed record Range(int Shapes, float Low, float High, float Skew);

    /// <summary>The drawing of a texture on a shape: the middle of its surface.</summary>
    /// <param name="Repeats">Per unit, both ways together.</param>
    /// <param name="Skew">Repeats per unit the way they are the most, over the way they are the least.</param>
    /// <param name="Area">In square units.</param>
    public readonly record struct Measure(float Repeats, float Skew, float Area);

    readonly IReadOnlyDictionary<string, Range> ranges;

    public TextureScale(IReadOnlyDictionary<string, Range> ranges) => this.ranges = ranges;

    /// <returns>Null when no model of the game wears the texture.</returns>
    public Range this[string texture] => ranges.GetValueOrDefault(texture);

    public int Count => ranges.Count;

    /// <summary>Measured on the corners given, in the room or in the frame of a model.</summary>
    /// <returns>Null when the shape has no surface, or no place on its texture.</returns>
    public static Measure? Of(Vector3[] corners, Vector2[] at)
    {
        var faces = new List<(float Repeats, float Skew, float Area)>(corners.Length / 3);
        float all = 0, drawn = 0;
        for (int i = 0; i + 2 < corners.Length; i += 3)
        {
            Vector3 one = corners[i + 1] - corners[i], other = corners[i + 2] - corners[i];
            float length = one.Length(), area = Vector3.Cross(one, other).Length() / 2;
            if (area < 1e-3f) continue;
            all += area;
            // The face laid flat: x along its first side.
            float x = Vector3.Dot(other, one) / length, y = 2 * area / length;
            Vector2 s = at[i + 1] - at[i], t = at[i + 2] - at[i];
            Vector2 du = s / length, dv = (t - s * (x / length)) / y;
            // The two stretches of the map from the face to the texture.
            float a = Vector2.Dot(du, du), b = Vector2.Dot(du, dv), c = Vector2.Dot(dv, dv);
            float half = (a + c) / 2, spread = MathF.Sqrt(MathF.Max(0, (a - c) * (a - c) / 4 + b * b));
            float most = MathF.Sqrt(half + spread), least = MathF.Sqrt(MathF.Max(0, half - spread));
            if (most < 1e-7f) continue;
            drawn += area;
            faces.Add((MathF.Sqrt(most * MathF.Max(least, most * 1e-3f)), most / MathF.Max(least, most * 1e-3f), area));
        }
        if (all == 0 || drawn < all / 2) return null;
        return new(Middle(faces.Select(f => (f.Repeats, f.Area)).ToList()), Middle(faces.Select(f => (f.Skew, f.Area)).ToList()), all);
    }

    static float Middle(List<(float Value, float Weight)> values)
    {
        values.Sort((a, b) => a.Value.CompareTo(b.Value));
        float half = values.Sum(v => v.Weight) / 2;
        foreach (var (value, weight) in values)
            if ((half -= weight) <= 0) return value;
        return values[^1].Value;
    }

    /// <summary>Reads every model of the archives of the game, and keeps the result: half a minute the first time, nothing afterwards.</summary>
    /// <param name="cache">File where the result is kept, with the archives it was read from.</param>
    public static TextureScale Read(GameFiles files, string cache)
    {
        string key = files.ArchiveKey + "|1";
        if (File.Exists(cache) && JsonSerializer.Deserialize<Kept>(File.ReadAllText(cache)) is { } kept && kept.Key == key) return new(kept.Ranges);
        var found = new ConcurrentDictionary<string, ConcurrentBag<Measure>>();
        int lost = 0;
        Parallel.ForEach(files.Archived.Where(IsScenery), path =>
        {
            try
            {
                foreach (var shape in TextureLayout.Of(files.Read(path)))
                    if (Of(shape.Corners, shape.TextureAt) is { } measure) found.GetOrAdd(shape.Texture, _ => new()).Add(measure);
            }
            catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException) { Interlocked.Increment(ref lost); }
        });
        Console.WriteLine($"texture scale: {found.Count} textures measured on the models of the game, {lost} models could not be read");
        var ranges = found.ToDictionary(f => f.Key, f => RangeOf(f.Value.ToList()));
        Directory.CreateDirectory(Path.GetDirectoryName(cache));
        File.WriteAllText(cache, JsonSerializer.Serialize(new Kept(key, ranges)));
        return new(ranges);
    }

    sealed record Kept(string Key, Dictionary<string, Range> Ranges);

    /// <summary>What nine shapes in ten do.</summary>
    public static Range RangeOf(IReadOnlyList<Measure> shapes)
    {
        const int Few = 10;
        var (repeats, skews) = (shapes.Select(s => s.Repeats).Order().ToList(), shapes.Select(s => s.Skew).Order().ToList());
        int cut = shapes.Count < Few ? 0 : shapes.Count / 10;
        return new(shapes.Count, repeats[cut], repeats[^(1 + cut)], skews[^(1 + cut)]);
    }

    /// Characters bend, and their pictures are not those of a room.
    static bool IsScenery(string path) => path.StartsWith(@"meshes\", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".nif", StringComparison.OrdinalIgnoreCase)
        && !path.StartsWith(@"meshes\actors\", StringComparison.OrdinalIgnoreCase) && !path.Contains("facegen", StringComparison.OrdinalIgnoreCase) && !path.Contains(@"\lod\", StringComparison.OrdinalIgnoreCase)
        && !path.Contains("lod.nif", StringComparison.OrdinalIgnoreCase) && !path.StartsWith(@"meshes\bsc\", StringComparison.OrdinalIgnoreCase);
}
