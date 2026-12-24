using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CastleContainers.Shards;

/// <summary>The Skyshards of a hold that is finished, in gold: one model for each hold, with a crystal wherever the map has one of its Skyshards, and a large one for its
/// bookcases. On the map the crystal of the Skyshards mod stays where it is, for the player points at it: the golden one is drawn around it, a little larger, and nothing
/// collides with it. The shape is ours, in the gold of the game; no part of it comes from the other mod.</summary>
/// <remarks>One model for a hold and not one for a crystal: the patch is light, and has no room for 108 more records.</remarks>
static partial class GoldShards
{
    const string Folder = @"meshes\BSC\Arcanaeum";

    /// <summary>The large one, as large as the crystal of the mod: its reference gives its size.</summary>
    public const string Large = Folder + @"\GoldShard.nif";

    /// <summary>The model of a hold, whose origin is the middle of the map.</summary>
    public static string ModelOf(string hold) => $@"{Folder}\Gold{hold}.nif";

    /// <summary>Size of a crystal on the map. ShardMapWriter.OnMap is the same.</summary>
    public const float OnMap = 0.13f;

    /// <summary>Where the crystals stand is written once, for the plugin and for these models.</summary>
    public static string Layout(string assets) => Path.Combine(assets, "..", "tools", "works", "layouts", "skyshards.json");

    /// <summary>It shines by itself, so that it is gold in the darkest corner of the room, and takes the lamps as a coin does.</summary>
    static readonly GemLook Gold = new("clutter/gold01", "cubemaps/bronze_e", Light: new(1, 0.8f, 0.35f), Strength: 1.6f, Highlight: new(1, 0.86f, 0.52f));

    /// <summary>One crystal of the bunch: six sides, and a point that leans.</summary>
    /// <param name="Foot">Middle of its foot, that the others or the map hide.</param>
    /// <param name="Radius">From its axis to its edges.</param>
    /// <param name="Spin">Degrees around its axis.</param>
    /// <param name="Shoulder">Share of its length where the point begins.</param>
    readonly record struct Prong(Vector3 Foot, Vector3 Tip, float Radius, float Spin, float Shoulder);

    /// <summary>Chosen around the crystal of the mod until none of it showed: drawn together from 264 directions, from level to straight above, no point of it is in front of the gold. The foot of
    /// the others is apart.</summary>
    static readonly Prong[] Bunch =
    [
        new(new(-2, -1, -10), new(5, -1.5f, 74), 15.5f, 20, 0.74f),
        new(new(-5, -4, -12), new(-32, 12, 47), 11.5f, 10, 0.72f),
        new(new(8, 6, -8), new(28, -13, 48), 11.5f, 0, 0.72f),
        new(new(-6, -5, -6), new(0, -29, 23), 7.5f, 0, 0.7f),
        new(new(-6, 7, -8), new(-3, 17, 37), 7.5f, 15, 0.72f),
    ];

    /// <summary>The stone they grow from. Around the crystal of the mod it covers the rock of that one; the large crystal has nothing inside, and stands on a bookcase that is 35 deep.</summary>
    static readonly Prong Stone = new(new(-2, -1.5f, -12), new(-2, -1.5f, 16), 28, 5, 0.5f), LargeStone = Stone with { Radius = 20 };

    /// <summary>Underside of the crystal of the mod, on which the large one stands. Those of the map go deeper, into the paper.</summary>
    const float Underside = -9;

    record Spot(string Key, float[] At, float[] Turn);

    record Map(Spot[] Crystals);

    [GeneratedRegex(@"\d+$")] private static partial Regex Number();

    /// <summary>The crystals of each hold, from the layout of the works: <c>Whiterun01</c> is of Whiterun.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<Matrix4x4>> Places(string layout)
    {
        var map = JsonSerializer.Deserialize<Map>(File.ReadAllText(layout), new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip });
        return map.Crystals.GroupBy(c => Number().Replace(c.Key, "")).ToDictionary(g => g.Key, g => (IReadOnlyList<Matrix4x4>)g
            .Select(c => Matrix4x4.CreateScale(OnMap) * Part.Turned(c.Turn) * Matrix4x4.CreateTranslation(c.At[0], c.At[1], c.At[2])).ToList());
    }

    public static void Write(MeshWriter writer, string layout, string data, Action<string> built)
    {
        Write(Large, Shape(LargeStone, Underside));
        var bunch = Shape(Stone);
        foreach (var (hold, places) in Places(layout)) Write(ModelOf(hold), Model.Join(places.Select(bunch.Placed).ToList()));

        void Write(string path, Model model)
        {
            writer.Write(Path.GetFileNameWithoutExtension(path), model, Gold, Path.Combine(data, path));
            built(path);
        }
    }

    /// <summary>The bunch at the size of the crystal of the mod, each face flat, with corners of its own.</summary>
    /// <param name="lowest">Nothing goes under that height.</param>
    static Model Shape(Prong stone, float lowest = float.MinValue)
    {
        var (corners, normals, uvs) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>());
        foreach (var prong in Bunch.Append(stone)) AddProng(prong);
        return Model.Checked([.. corners], [.. normals], [.. uvs], Enumerable.Range(0, corners.Count).ToArray());

        void AddProng(Prong prong)
        {
            const float Foot = 1.05f, Neck = 0.92f, Lean = 0.3f;
            var axis = prong.Tip - prong.Foot;
            var up = Vector3.Normalize(axis);
            var across = Vector3.Normalize(Vector3.Cross(up, Vector3.UnitY));
            var along = Vector3.Cross(up, across);
            Vector3 Side(int i)
            {
                var (sin, cos) = MathF.SinCos((prong.Spin + 60 * i) * MathF.PI / 180);
                return (across * cos + along * sin) * prong.Radius;
            }
            var shoulder = prong.Foot + axis * prong.Shoulder;
            var point = prong.Tip + Side(0) * Lean;
            for (int i = 0; i < 6; i++)
            {
                // Every other edge starts its point a little higher: no crystal has a level shoulder.
                Vector3 Low(int k)
                {
                    var low = prong.Foot + Side(k) * Foot;
                    return low with { Z = MathF.Max(low.Z, lowest) };
                }
                Vector3 High(int k) => shoulder + Side(k) * Neck + axis * (k % 2 == 0 ? 0.04f : -0.02f);
                AddFace(prong, up, Low(i), Low(i + 1), High(i + 1));
                AddFace(prong, up, Low(i), High(i + 1), High(i));
                AddFace(prong, up, High(i), High(i + 1), point);
            }
        }

        void AddFace(Prong prong, Vector3 up, Vector3 a, Vector3 b, Vector3 c)
        {
            // Units of the crystal that one repeat of the gold covers.
            const float Tile = 64;
            var normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            var across = Vector3.Normalize(Vector3.Cross(up, normal));
            foreach (var corner in new[] { a, b, c })
            {
                corners.Add(corner);
                normals.Add(normal);
                uvs.Add(new Vector2(Vector3.Dot(corner - prong.Foot, across), -Vector3.Dot(corner - prong.Foot, up)) / Tile);
            }
        }
    }
}

/// <summary>An opaque stone or metal of the base game that also shines by itself.</summary>
/// <param name="Texture">Its colour: path under textures, without the extension. Its normal map is the same with _n.</param>
/// <param name="Reflection">Cube map, same form.</param>
/// <param name="Light">Added to the light that falls on it, whatever the room is.</param>
/// <param name="Strength">Times that light.</param>
/// <param name="Highlight">Colour of its highlight.</param>
sealed record GemLook(string Texture, string Reflection, Vector3 Light, float Strength, Vector3 Highlight);
