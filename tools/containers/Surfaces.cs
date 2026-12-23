using System.Numerics;

namespace CastleContainers;

/// <summary>Corners of a flat shape, the side they face, where each one is on the texture, and its triangles, three corners each.</summary>
sealed record Surface(Vector3[] Corners, Vector3 Normal, Vector2[] TextureAt, int[] Triangles);

/// <summary>A flat face, lit like the walls and textured from the base game. Nothing collides with it.</summary>
/// <param name="Corners">x, y, z of each corner, in order, counterclockwise seen from the front. They lie in one plane.</param>
/// <param name="Texture">Colour texture of the base game: path under textures, without the extension.</param>
/// <param name="Normals">Its normal map, same form. The colour texture followed by _n when left out.</param>
/// <param name="Tile">Units covered by one repeat of the texture, across and down the face. 256 when left out, or the tile of the material.</param>
/// <param name="Offset">u and v added to the place on the texture: to carry on the texture of a neighbouring face.</param>
/// <param name="DoubleSided">Also drawn from behind.</param>
/// <param name="Skin">Material of assets/materials, instead of a texture of the base game.</param>
/// <param name="Fit">The texture is shown once, stretched over the whole face: a painting, a tapestry, a window.</param>
/// <param name="Glass">See-through, with a reflection. An ordinary wall when left out. Not with a skin, whose material decides the shader.</param>
sealed record Flat(float[][] Corners, string Texture = null, string Normals = null, float? Tile = null, float[] Offset = null, bool DoubleSided = false, string Skin = null, bool Fit = false, GlassLook Glass = null)
{
    /// <summary>Units covered by one repeat of a texture of the base game, unless the face says otherwise.</summary>
    public const float GameTile = 256;

    public string ColourPath => TexturePath.Of(Texture);
    public string NormalsPath => TexturePath.Of(Normals ?? Texture + "_n");

    public void Check(string file)
    {
        if (Corners is not { Length: >= 3 } || Corners.Any(c => c is not { Length: 3 })) throw new InvalidOperationException($"{file}: a flat needs three corners or more, of three numbers each");
        if (Texture == null == (Skin == null)) throw new InvalidOperationException($"{file}: a flat needs a texture or a skin");
        if (Fit && (Tile != null || Offset != null)) throw new InvalidOperationException($"{file}: a flat that fits its texture has no tile nor offset");
        if (Tile <= 0 || Offset is { Length: not 2 }) throw new InvalidOperationException($"{file}: a flat needs a tile above zero and two numbers in \"offset\"");
        if (Glass != null && Skin != null) throw new InvalidOperationException($"{file}: a flat is of glass or has a skin, not both");
        Glass?.Check(file);
        Shape();
    }

    /// <summary>The texture is laid flat on the face, upright: its top towards +z, or towards +y on a face that lies flat.</summary>
    /// <param name="usual">Units covered by one repeat, when the face does not say.</param>
    public Surface Shape(float usual = GameTile)
    {
        var corners = Corners.Select(c => new Vector3(c[0], c[1], c[2])).ToArray();
        var normal = Polygon.Normal(corners);
        var up = MathF.Abs(normal.Z) > 0.99f ? Vector3.UnitY : Vector3.UnitZ;
        up = Vector3.Normalize(up - Vector3.Dot(up, normal) * normal);
        var across = Vector3.Cross(up, normal);
        var flat = corners.Select(c => new Vector2(Vector3.Dot(c, across), Vector3.Dot(c, up))).ToArray();
        if (Fit)
        {
            var (left, top) = (flat.Min(p => p.X), flat.Max(p => p.Y));
            var size = new Vector2(flat.Max(p => p.X) - left, top - flat.Min(p => p.Y));
            return new(corners, normal, flat.Select(p => new Vector2(p.X - left, top - p.Y) / size).ToArray(), Polygon.Triangles(flat));
        }
        float tile = Tile ?? usual;
        var (u, v) = Offset is { } o ? (o[0], o[1]) : (0f, 0f);
        return new(corners, normal, flat.Select(p => new Vector2(p.X / tile + u, -p.Y / tile + v)).ToArray(), Polygon.Triangles(flat));
    }
}

/// <summary>What makes a flat glass: the shader of the windows and gems of the game, that reflects a picture of the surroundings.</summary>
/// <param name="Opacity">From 0, invisible, to 1. It belongs to the material, not to the texture.</param>
/// <param name="Reflection">Cube map of the base game: path under textures, without the extension.</param>
/// <param name="Repeat">Times the textures are repeated, by the material itself: it goes with the material when that one is copied, unlike the tile of the flat.</param>
/// <param name="Texture">For a part, which leaves its own textures: its colour, a path under textures without the extension. A flat has its own.</param>
/// <param name="Normals">For a part. Left out, it keeps the relief of its largest shape: the cover of a book, embossed as it is.</param>
/// <param name="Edge">For a part: the opacity along the edges of its box, where a pane of glass is seen from its side. The faces have the other one.</param>
/// <param name="Rim">Units over which the edge fades into the faces.</param>
sealed record GlassLook(float Opacity, string Reflection, float Repeat = 1, string Texture = null, string Normals = null, float? Edge = null, float Rim = 1.5f)
{
    public string ReflectionPath => TexturePath.Of(Reflection);

    public void Check(string file)
    {
        if (Opacity is not (> 0 and < 1)) throw new InvalidOperationException($"{file}: the \"opacity\" of a glass flat goes from 0 to 1, neither of them");
        if (Reflection == null) throw new InvalidOperationException($"{file}: a glass flat needs a \"reflection\"");
        if (Repeat <= 0) throw new InvalidOperationException($"{file}: the \"repeat\" of a glass flat must be above zero");
        if (Edge is { } edge && (edge < Opacity || edge > 1) || Rim <= 0) throw new InvalidOperationException($"{file}: the \"edge\" of a glass goes from its \"opacity\" to 1, over a \"rim\" above zero");
    }
}

/// <summary>A picture that gives its own light and is drawn from both sides: it lies at z = 0, facing up, its middle at the origin. Nothing collides with it.</summary>
/// <param name="Texture">Picture of the base game: path under textures, without the extension.</param>
/// <param name="Size">Width along x and depth along y, in units.</param>
/// <param name="Uv">Part of the picture that is shown: u, v at the corner -x +y, then u, v at the corner +x -y. All of it when left out.</param>
/// <param name="Cutout">Where the alpha of the picture is below this, from 0 to 255, it is cut out. Never when left out.</param>
/// <param name="Brightness">1 shows the picture as it is.</param>
/// <param name="Skin">Material of assets/materials whose colour is the picture, instead of one of the base game.</param>
sealed record Glow(string Texture, float[] Size, float[] Uv = null, int? Cutout = null, float Brightness = 1, string Skin = null)
{
    public string PicturePath => TexturePath.Of(Texture);

    public void Check(string file)
    {
        if (Texture == null == (Skin == null) || Size is not { Length: 2 } || Size.Any(s => s <= 0)) throw new InvalidOperationException($"{file}: a glow needs a texture or a skin, and a size of two numbers above zero");
        if (Uv is { Length: not 4 }) throw new InvalidOperationException($"{file}: \"uv\" of a glow needs four numbers");
        if (Cutout is < 0 or > 255) throw new InvalidOperationException($"{file}: \"cutout\" goes from 0 to 255");
        if (Brightness <= 0) throw new InvalidOperationException($"{file}: \"brightness\" must be above zero");
    }

    public Surface Shape()
    {
        var (x, y) = (Size[0] / 2, Size[1] / 2);
        var uv = Uv ?? new float[] { 0, 0, 1, 1 };
        return new(new Vector3[] { new(-x, -y, 0), new(x, -y, 0), new(x, y, 0), new(-x, y, 0) }, Vector3.UnitZ,
            new Vector2[] { new(uv[0], uv[3]), new(uv[2], uv[3]), new(uv[2], uv[1]), new(uv[0], uv[1]) }, new[] { 0, 1, 2, 0, 2, 3 });
    }
}

static class Polygon
{
    /// <summary>The side a polygon faces, from the order of its corners. Fails when they do not lie in one plane.</summary>
    public static Vector3 Normal(IReadOnlyList<Vector3> corners)
    {
        var sum = Vector3.Zero;
        for (int i = 0; i < corners.Count; i++)
        {
            var (a, b) = (corners[i], corners[(i + 1) % corners.Count]);
            sum += new Vector3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
        }
        if (sum.Length() < 1e-4f) throw new InvalidOperationException("the corners of a flat enclose nothing");
        var normal = Vector3.Normalize(sum);
        float size = corners.Max(c => Vector3.Distance(c, corners[0]));
        if (corners.Any(c => MathF.Abs(Vector3.Dot(c - corners[0], normal)) > size * 1e-3f)) throw new InvalidOperationException("the corners of a flat do not lie in one plane");
        return normal;
    }

    /// <summary>Cuts a polygon into triangles, by its ears, keeping its order. Fails when its sides cross.</summary>
    /// <param name="corners">Counterclockwise.</param>
    public static int[] Triangles(IReadOnlyList<Vector2> corners)
    {
        var left = Enumerable.Range(0, corners.Count).ToList();
        var triangles = new List<int>();
        while (left.Count > 3)
        {
            int ear = Enumerable.Range(0, left.Count).FirstOrDefault(i => IsEar(corners, left, i), -1);
            if (ear < 0) throw new InvalidOperationException("the sides of a flat cross each other");
            triangles.AddRange(new[] { left[(ear + left.Count - 1) % left.Count], left[ear], left[(ear + 1) % left.Count] });
            left.RemoveAt(ear);
        }
        triangles.AddRange(left);
        float cut = 0;
        for (int i = 0; i < triangles.Count; i += 3) cut += Area(corners[triangles[i]], corners[triangles[i + 1]], corners[triangles[i + 2]]);
        if (Area(corners) <= 0 || MathF.Abs(cut - Area(corners)) > Area(corners) * 1e-4f) throw new InvalidOperationException("the sides of a flat cross each other");
        return triangles.ToArray();
    }

    /// <summary>Positive when the corners turn counterclockwise.</summary>
    /// Measured from the first corner: far from the origin, the area of a thin strip would drown in the rounding.
    public static float Area(IReadOnlyList<Vector2> corners) =>
        Enumerable.Range(0, corners.Count).Sum(i => Cross(corners[i] - corners[0], corners[(i + 1) % corners.Count] - corners[0])) / 2;

    static float Area(Vector2 a, Vector2 b, Vector2 c) => Cross(b - a, c - a) / 2;

    static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    static bool IsEar(IReadOnlyList<Vector2> corners, List<int> left, int i)
    {
        var (a, b, c) = (corners[left[(i + left.Count - 1) % left.Count]], corners[left[i]], corners[left[(i + 1) % left.Count]]);
        if (Area(a, b, c) <= 0) return false;
        return left.Where((_, j) => Math.Abs(j - i) > 1 && Math.Abs(j - i) < left.Count - 1).All(k => !Inside(corners[k], a, b, c));
    }

    static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c) => Area(a, b, p) >= 0 && Area(b, c, p) >= 0 && Area(c, a, p) >= 0;
}
