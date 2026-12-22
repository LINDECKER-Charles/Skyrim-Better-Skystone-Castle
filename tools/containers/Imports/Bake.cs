using System.Numerics;

namespace CastleContainers;

/// <summary>Another material where the model says so.</summary>
/// <param name="Skin">Material of assets/materials.</param>
/// <param name="Below">Taken where the occlusion picture of the model is below this, from 0 to 1: the hollows.</param>
/// <param name="Under">Taken below this height, in units.</param>
/// <param name="Soft">Width of the change, in the same measure.</param>
sealed record Inlay(string Skin, float? Below = null, float? Under = null, float Soft = 0.05f);

/// <summary>Paints a material on the texture of a model that has one place per point: no seam, no repeat that follows the triangles, and the
/// relief of the full model on the reduced one.</summary>
/// <param name="Size">Width of the textures, a power of two.</param>
/// <param name="Hollows">Occlusion picture of the model, "source/file", when the model does not name it: its red is taken.</param>
sealed record Bake(int Size = 2048, Inlay Inlay = null, string Hollows = null);

static class Baker
{
    readonly record struct Point(Vector3 At, Vector3 Normal, bool Known);

    /// Share of the texture that two parts of the model may take together: more than the rounding of its edges.
    const float Crowded = 0.02f;

    /// <param name="path">Of the textures under Data, without the extension.</param>
    /// <param name="full">The model as it came, in its final place.</param>
    /// <param name="reduced">What the game draws.</param>
    /// <param name="alongU">Direction of the texture across, at each corner of the reduced model; <paramref name="alongV"/>: down.</param>
    /// <param name="own">Pictures of the model, for its occlusion.</param>
    public static GameSkin Paint(string path, Bake bake, Model full, Model reduced, Vector3[] alongU, Vector3[] alongV, SkinMaps skin, SkinMaps inlay, SkinMaps own, string data)
    {
        if (full.TextureAt.Any(t => MathF.Min(t.X, t.Y) < -0.01f || MathF.Max(t.X, t.Y) > 1.01f)) throw new InvalidOperationException("the model repeats its texture: it cannot be painted, leave \"bake\" out");
        int size = bake.Size;
        var points = new Point[size * size];
        int twice = 0, once = 0;
        Fill(full, size, (pixel, f, w) =>
        {
            var at = Mix(full.Corners, full.Faces, f, w);
            if (points[pixel].Known && Vector3.DistanceSquared(points[pixel].At, at) > 4) twice++;
            once++;
            points[pixel] = new(at, Vector3.Normalize(Mix(full.Normals, full.Faces, f, w)), true);
        });
        if (once == 0) throw new InvalidOperationException("the model has no places on a texture: it cannot be painted, leave \"bake\" out");
        if (twice > Crowded * once) throw new InvalidOperationException($"the model uses {twice / (float)once:P0} of its texture twice: it cannot be painted, leave \"bake\" out");

        var texels = new Texel[size * size];
        var known = new bool[size * size];
        Fill(reduced, size, (pixel, f, w) =>
        {
            var (across, down, outwards) = (Mix(alongU, reduced.Faces, f, w), Mix(alongV, reduced.Faces, f, w), Vector3.Normalize(Mix(reduced.Normals, reduced.Faces, f, w)));
            var point = points[pixel].Known ? points[pixel] : new(Mix(reduced.Corners, reduced.Faces, f, w), outwards, true);
            var uv = new Vector2((pixel % size + 0.5f) / size, (pixel / size + 0.5f) / size);
            float shade = own.At(uv).Occlusion;
            var t = AllRound(skin, point.At, point.Normal);
            if (bake.Inlay is { } i && inlay != null)
            {
                float share = 1;
                if (i.Below is { } below) share *= Step(below - shade, i.Soft);
                if (i.Under is { } under) share *= Step(under - point.At.Z, i.Soft);
                if (share > 0) t = Blend(t, AllRound(inlay, point.At, point.Normal), share);
            }
            // The normal of the full model, seen from the surface of the reduced one.
            var frame = new Matrix4x4(across.X, across.Y, across.Z, 0, down.X, down.Y, down.Z, 0, outwards.X, outwards.Y, outwards.Z, 0, 0, 0, 0, 1);
            var seen = Matrix4x4.Invert(frame, out var back) ? Vector3.TransformNormal(t.Normal, back) : Vector3.UnitZ;
            texels[pixel] = t with { Normal = seen, Occlusion = t.Occlusion * shade };
            known[pixel] = true;
        });
        Spread(texels, known, size);
        return GameSkin.Painted(path, skin, size, (x, y) => texels[y * size + x], data);
    }

    /// The material seen along the three axes, mixed by how much the surface faces each of them.
    static Texel AllRound(SkinMaps skin, Vector3 at, Vector3 normal)
    {
        var share = Vector3.Abs(normal);
        share = share * share * share * share;
        share /= share.X + share.Y + share.Z;
        float tile = skin.Recipe.Tile;
        var (sum, bent) = (new Texel(), normal);
        void Add(float weight, Vector3 u, Vector3 v)
        {
            if (weight < 0.01f) return;
            var t = skin.At(new(Vector3.Dot(at, u) / tile, Vector3.Dot(at, v) / tile));
            sum = new(sum.Colour + weight * t.Colour, sum.Metal + weight * t.Metal, sum.Rough + weight * t.Rough, sum.Occlusion + weight * t.Occlusion, default, sum.Glow + weight * t.Glow, sum.Opacity + weight * t.Opacity);
            bent += weight * (t.Normal.X * u + t.Normal.Y * v);
        }
        Add(share.X, Vector3.UnitY, -Vector3.UnitZ);
        Add(share.Y, Vector3.UnitX, -Vector3.UnitZ);
        Add(share.Z, Vector3.UnitX, -Vector3.UnitY);
        return sum with { Normal = Vector3.Normalize(bent) };
    }

    static Texel Blend(Texel a, Texel b, float share) => new(Vector3.Lerp(a.Colour, b.Colour, share), float.Lerp(a.Metal, b.Metal, share), float.Lerp(a.Rough, b.Rough, share),
        float.Lerp(a.Occlusion, b.Occlusion, share), Vector3.Normalize(Vector3.Lerp(a.Normal, b.Normal, share)), Vector3.Lerp(a.Glow, b.Glow, share), float.Lerp(a.Opacity, b.Opacity, share));

    static float Step(float over, float soft) => Math.Clamp(over / MathF.Max(soft, 1e-4f) + 0.5f, 0, 1);

    static Vector3 Mix(Vector3[] values, int[] faces, int f, Vector3 w) => w.X * values[faces[3 * f]] + w.Y * values[faces[3 * f + 1]] + w.Z * values[faces[3 * f + 2]];

    /// Calls back for each pixel of the texture whose middle a triangle covers, with the share of its three corners.
    static void Fill(Model model, int size, Action<int, int, Vector3> pixel)
    {
        for (int f = 0; f < model.Triangles; f++)
        {
            Vector2 Uv(int k) => model.TextureAt[model.Faces[3 * f + k]] * size - new Vector2(0.5f);
            var (a, b, c) = (Uv(0), Uv(1), Uv(2));
            float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
            if (MathF.Abs(area) < 1e-9f) continue;
            int x0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(a.X, MathF.Min(b.X, c.X)))), x1 = Math.Min(size - 1, (int)MathF.Max(a.X, MathF.Max(b.X, c.X)));
            int y0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)))), y1 = Math.Min(size - 1, (int)MathF.Max(a.Y, MathF.Max(b.Y, c.Y)));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float v = ((x - a.X) * (c.Y - a.Y) - (c.X - a.X) * (y - a.Y)) / area, w = ((b.X - a.X) * (y - a.Y) - (x - a.X) * (b.Y - a.Y)) / area;
                    if (v >= 0 && w >= 0 && v + w <= 1) pixel(y * size + x, f, new(1 - v - w, v, w));
                }
        }
    }

    /// Pixels that no triangle covers take the colour of their neighbours: mipmaps and filtering read them.
    static void Spread(Texel[] texels, bool[] known, int size)
    {
        var queue = new Queue<int>(Enumerable.Range(0, known.Length).Where(i => known[i]));
        while (queue.TryDequeue(out int i))
        {
            int x = i % size, y = i / size;
            foreach (int j in new[] { x > 0 ? i - 1 : -1, x < size - 1 ? i + 1 : -1, y > 0 ? i - size : -1, y < size - 1 ? i + size : -1 })
                if (j >= 0 && !known[j])
                {
                    (texels[j], known[j]) = (texels[i] with { Normal = Vector3.UnitZ }, true);
                    queue.Enqueue(j);
                }
        }
    }
}
