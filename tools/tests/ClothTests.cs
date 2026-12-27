using System.IO;
using System.Numerics;
using System.Text;
using CastleScenery;
using Mesh = CastleScenery.Mesh;

namespace CastleTests;

/// <summary>A hung cloth goes through nothing at any moment of its animation, and hangs where its bones carry it.</summary>
public class ClothTests
{
    const string Banner = "banner", Rod = "rod", Suit = "suit";

    static readonly Reviews Seen = new(new Dictionary<string, Review>
    {
        [ThemedRoom.Path("shell")] = new(Mount.Room),
        [ThemedRoom.Path("table")] = new(Mount.Stands),
        [ThemedRoom.Path(Suit)] = new(Mount.Worn, "-Y"),
        [ThemedRoom.Path("flame")] = new(Mount.Free),
        [ThemedRoom.Path(Banner)] = new(Mount.Wall, "-Y", Gap: 24),
        [ThemedRoom.Path(Rod)] = new(Mount.Wall, "-Y", Bears: true),
    });

    readonly ThemedRoom room = new();

    /// A cloth 60 wide and 100 long that hangs from its origin, then swings 8 units back and 4 forth.
    static Mesh Cloth()
    {
        var moments = new[] { 0f, 8, -4 }.Select(Sheet).ToList();
        return new([new MeshPart("cloth", moments[0], new Vector2[moments[0].Length], Enumerable.Repeat(Vector3.One, moments[0].Length).ToArray(), "", false, false, Sway: moments)], []);

        static Vector3[] Sheet(float back) => Enumerable.Range(0, 6).SelectMany(x => Enumerable.Range(0, 10).SelectMany(z =>
        {
            Vector3 a = At(x, z), b = At(x + 1, z), c = At(x + 1, z + 1), d = At(x, z + 1);
            return new[] { a, b, c, a, c, d };
            Vector3 At(int column, int row) => new(-30 + 10 * column, back * row / 10, -10 * row);
        })).ToArray();
    }

    (IReadOnlyList<string> Cut, int Cloths) Judge(Func<Piece, bool> judged = null)
    {
        var judge = new CellJudge(room.Reader(), ThemedRoom.Cell, Seen, CollisionLayers.Everything, judged);
        return (judge.Problems().Where(p => p.Contains("as it sways")).ToList(), judge.Cloths.Count);
    }

    IReadOnlyList<string> Problems() => new CellJudge(room.Reader(), ThemedRoom.Cell, Seen, CollisionLayers.Everything).Problems();

    void Hang(float fromWall) => room.Place(room.Static(Banner, Cloth()), new(0, ThemedRoom.Half - fromWall, 200));

    /// At 5 units it stands clear of the wall at first: only the swing takes it in.
    [Theory]
    [InlineData(10, false)]
    [InlineData(5, true)]
    [InlineData(-3, true)] // Buried whole, but for its swing.
    public void A_cloth_stays_out_of_the_wall_during_its_whole_swing(float fromWall, bool isCut)
    {
        Hang(fromWall);
        var (cut, cloths) = Judge();
        Assert.Equal(1, cloths);
        if (isCut) Assert.Contains("goes through shell", Assert.Single(cut));
        else Assert.Empty(cut);
    }

    [Fact]
    public void A_cloth_does_not_wipe_what_stands_before_it()
    {
        Hang(12);
        room.Place(room.Block("table", new(-20, -10, 0), new(20, 10, 130)), new(0, ThemedRoom.Half - 24, 0));
        Assert.Contains("goes through table", Assert.Single(Judge().Cut));
    }

    /// Between the wall and a banner drawn 45 units from it, then before the banner, then behind a board that already hides it.
    [Theory]
    [InlineData(20, false, true)]
    [InlineData(80, false, false)]
    [InlineData(20, true, false)]
    public void A_cloth_hides_nothing_on_show(float fromWall, bool hasBoard, bool isHidden)
    {
        Hang(45);
        room.Place(room.Block(Suit, new(-15, -5, 0), new(15, 5, 120)), new(0, ThemedRoom.Half - fromWall, 20));
        if (hasBoard) room.Place(room.Block("table", new(-20, -1, 0), new(20, 1, 130)), new(0, ThemedRoom.Half - 29, 15));
        Assert.Equal(isHidden, Problems().Any(p => p.Contains("hangs before suit")));
    }

    [Fact]
    public void A_banner_that_nothing_moves_hides_nothing_on_show_either()
    {
        room.Place(room.Block(Banner, new(-30, -2, -100), new(30, 2, 0)), new(0, ThemedRoom.Half - 45, 200));
        room.Place(room.Block(Suit, new(-15, -5, 0), new(15, 5, 120)), new(0, ThemedRoom.Half - 20, 20));
        Assert.Contains(Problems(), p => p.Contains("hangs before suit"));
    }

    [Fact]
    public void A_flame_does_not_stop_a_cloth()
    {
        Hang(12);
        room.Place(room.Block("flame", new(-20, -10, 0), new(20, 10, 130)), new(0, ThemedRoom.Half - 24, 0));
        Assert.Empty(Judge().Cut);
    }

    /// The same rod, over which the cloth goes, then halfway down it.
    [Theory]
    [InlineData(0, false)]
    [InlineData(-50, true)]
    public void A_cloth_goes_over_its_rod_and_through_no_other(float height, bool isCut)
    {
        Hang(12);
        room.Place(room.Block(Rod, new(-35, -3, -3), new(35, 12, 3)), new(0, ThemedRoom.Half - 12, 200 + height));
        Assert.Equal(isCut, Judge().Cut.Count == 1);
    }

    /// The wall draws away from the banner, whose rod is long enough to reach it. Without that rod, it hangs in the air.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_rod_that_its_wall_holds_holds_its_cloth(bool hasRod)
    {
        Hang(45);
        if (hasRod) room.Place(room.Block(Rod, new(-35, -3, -3), new(35, 44, 3)), new(0, ThemedRoom.Half - 45, 200));
        Assert.Equal(!hasRod, Problems().Any(p => p.Contains("hangs in the air")));
    }

    /// A theme puts its table before a banner of the room: the banner is judged, even when only the pieces of the themes are.
    [Fact]
    public void What_a_theme_puts_in_the_way_of_a_cloth_is_found()
    {
        Hang(12);
        var desk = room.Element("Hunters", 1, "Desk");
        room.Place(room.Block("table", new(-20, -10, 0), new(20, 10, 130)), new(0, ThemedRoom.Half - 24, 0), desk.Marker);
        room.Theme("Hunters", 1, desk.Reference);
        room.Controller();
        Assert.Contains("goes through table", Assert.Single(Judge(_ => false).Cut));
    }

    [Fact]
    public void A_piece_that_stays_still_is_no_cloth()
    {
        room.Place(room.Block(Banner, new(-30, -2, -100), new(30, 2, 0)), new(0, ThemedRoom.Half - 1, 200));
        Assert.Equal(0, Judge().Cloths);
    }

    [Fact]
    public void The_bones_of_a_skin_share_its_points()
    {
        var skin = new Skin([new(0, 0, 0), new(0, 0, -10)], [[(0, 1), (1, 0)], [(0, .5f), (1, .5f)]], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(0, 0, 10)]);
        var points = skin.Posed([Matrix4x4.CreateTranslation(5, 0, 0), Matrix4x4.CreateTranslation(7, 0, -10)]);
        Assert.Equal(new Vector3(5, 0, 0), points[0]);
        Assert.Equal(new Vector3(6, 0, -10), points[1]);
    }

    [Theory]
    [InlineData(-1, 0)] // Before the first key.
    [InlineData(1, 5)]
    [InlineData(9, 10)]
    public void A_node_goes_straight_from_key_to_key(float time, float x)
    {
        var move = new Move(new(new(1, 2, 3), Quaternion.Identity, 2), null, null, [(0, Vector3.Zero), (2, new(10, 0, 0))], null);
        Assert.Equal(new Stance(new(x, 0, 0), Quaternion.Identity, 2), move.At(time));
    }

    /// The point is kept at 100 units on X, its bone hangs it at 3 and carries it to 7.
    [Fact]
    public void The_file_of_a_cloth_gives_where_its_bones_carry_it()
    {
        var poses = new ClothReader(new NifBlocks(Model(true))).Poses(2);
        Assert.Equal(new Vector3(3, 0, -20), Rounded(poses[0][0]));
        Assert.Equal(new Vector3(7, 0, -20), Rounded(poses[^1][0]));
        static Vector3 Rounded(Vector3 v) => new(MathF.Round(v.X, 3), MathF.Round(v.Y, 3), MathF.Round(v.Z, 3));
    }

    /// A suit has bones that nothing moves: it is drawn as it was, from the points of its shape.
    [Fact]
    public void A_skin_that_nothing_animates_is_left_as_it_is_kept() => Assert.Null(new ClothReader(new NifBlocks(Model(false))).Poses(2));

    /// The soil of a garden settles when someone plants in it, the bellows of a forge wait for the smith.
    [Theory]
    [InlineData("SpecialIdle", 0, true)]
    [InlineData("AnimIdle01", 2, false)] // Once.
    [InlineData("Wait", 0, false)]
    public void Only_what_a_model_does_by_itself_moves_it(string name, int cycle, bool moves) =>
        Assert.Equal(moves, new ClothReader(new NifBlocks(Model(true, name: name, cycle: cycle))).Poses(2) != null);

    /// A furniture marker is named as a node, and holds nothing of one.
    [Fact]
    public void A_place_to_sit_is_not_read_as_a_node() => Assert.NotNull(new ClothReader(new NifBlocks(Model(true, hasSeat: true))).Poses(2));

    [Fact]
    public void A_cloth_that_cannot_be_read_is_told() =>
        Assert.Throws<InvalidOperationException>(() => new ClothReader(new NifBlocks(Model(true, hasPoints: false))).Poses(2));

    /// A model with a root, a bone and a shape of one point: what the reader of the cloths looks at, and nothing else.
    static byte[] Model(bool isAnimated, bool hasPoints = true, string name = "SpecialIdle", int cycle = 0, bool hasSeat = false)
    {
        var blocks = new List<(string Kind, Action<BinaryWriter> Write)>
        {
            ("BSFadeNode", w => { Placed(w, 0, new(0, 0, 0)); w.Write(2); w.Write(1); w.Write(2); }),
            ("NiNode", w => { Placed(w, 1, new(50, 0, 0)); w.Write(0); }),
            ("BSTriShape", w => { Placed(w, 2, new(0, 0, 0)); Zeros(w, 16); w.Write(3); }),
            ("NiSkinInstance", w => { w.Write(4); w.Write(5); w.Write(0); w.Write(1); w.Write(1); }),
            ("NiSkinData", w => { Zeros(w, 52); w.Write(1); w.Write((byte)0); Turned(w); Point(w, new(-100, 0, 0)); w.Write(1f); Zeros(w, 16); w.Write((ushort)0); }),
            ("NiSkinPartition", w =>
            {
                w.Write(1); w.Write(hasPoints ? 28 : 0); w.Write(hasPoints ? 28 : 0);
                w.Write((ulong)4 << 28); // The weights begin 16 bytes after the point.
                Point(w, new(100, 0, -20)); w.Write(0);
                w.Write((Half)1); Zeros(w, 6); Zeros(w, 4);
            }),
        };
        if (isAnimated)
        {
            blocks.Add(("NiControllerSequence", w => { w.Write(3); w.Write(1); w.Write(1); w.Write(7); w.Write(-1); w.Write((byte)0); w.Write(1); Zeros(w, 16); Zeros(w, 8); w.Write(cycle); w.Write(1f); w.Write(0f); w.Write(2f); }));
            blocks.Add(("NiTransformInterpolator", w => { Point(w, new(3, 0, 0)); w.Write(1f); Zeros(w, 12); w.Write(1f); w.Write(8); }));
            blocks.Add(("NiTransformData", w => { w.Write(0); w.Write(2); w.Write(1); w.Write(0f); Point(w, new(3, 0, 0)); w.Write(2f); Point(w, new(7, 0, 0)); w.Write(0); }));
        }
        if (hasSeat) blocks.Add(("BSFurnitureMarkerNode", w => w.Write(-1)));
        string[] texts = ["root", "bone", "cloth", name], kinds = blocks.Select(b => b.Kind).ToArray();
        var bodies = blocks.Select(b => Bytes(b.Write)).ToList();
        return Bytes(w =>
        {
            w.Write(Encoding.Latin1.GetBytes("Gamebryo File Format\n"));
            w.Write(0x14020007); w.Write((byte)1); w.Write(12); w.Write(bodies.Count); w.Write(100);
            for (int i = 0; i < 3; i++) w.Write((byte)0);
            w.Write((ushort)kinds.Length);
            foreach (string kind in kinds) Text(w, kind);
            for (int i = 0; i < kinds.Length; i++) w.Write((ushort)i);
            foreach (byte[] body in bodies) w.Write(body.Length);
            w.Write(texts.Length); w.Write(texts.Max(t => t.Length));
            foreach (string text in texts) Text(w, text);
            w.Write(0);
            foreach (byte[] body in bodies) w.Write(body);
        });

        static byte[] Bytes(Action<BinaryWriter> write)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            write(writer);
            return stream.ToArray();
        }
        static void Placed(BinaryWriter w, int name, Vector3 at) { w.Write(name); w.Write(0); w.Write(-1); w.Write(0); Point(w, at); Turned(w); w.Write(1f); w.Write(-1); }
        static void Point(BinaryWriter w, Vector3 at) { w.Write(at.X); w.Write(at.Y); w.Write(at.Z); }
        static void Turned(BinaryWriter w) { for (int i = 0; i < 9; i++) w.Write(i % 4 == 0 ? 1f : 0f); }
        static void Zeros(BinaryWriter w, int count) => w.Write(new byte[count]);
        static void Text(BinaryWriter w, string text) { w.Write(text.Length); w.Write(Encoding.Latin1.GetBytes(text)); }
    }
}
