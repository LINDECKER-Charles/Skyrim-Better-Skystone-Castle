using System.IO;
using System.Numerics;
using CastleScenery;
using nifly;
using Mesh = CastleScenery.Mesh;
using Vector3 = System.Numerics.Vector3;

namespace CastleTests;

/// <summary>Every piece touches the castle, or a piece that does; a chain and a rib do at both ends.</summary>
public partial class SceneryTests
{
    const string Chain = @"meshes\chain.nif", Wall = @"meshes\hoarding.nif", Rib = @"meshes\rib.nif", OnPost = @"meshes\onpost.nif";

    static readonly Reviews Held = new(new Dictionary<string, Review> { [Shelf] = new(Mount.Stands), [Flame] = new(Mount.Free), [Chain] = new(Mount.Ceiling, Ends: true), [Wall] = new(Mount.Room), [Rib] = new(Mount.Room, Ends: true), [OnPost] = new(Mount.Wall, "-Y", Gap: 24), [Coat] = new(Mount.Worn) });

    static Piece Block(string model, string id, Vector3 low, Vector3 high, string parent = null) =>
        new(id, Path.GetFileNameWithoutExtension(model), model, Block(low, high), Vector3.Zero, Matrix4x4.Identity, 1, true, false, false, Parent: parent);

    static IReadOnlyList<string> Contacts(params Piece[] pieces) =>
        new PlacementCheck(Room().Concat(pieces).ToList(), Held).Contacts(new HashSet<string>(), new HashSet<Vector3>(), _ => true, p => !p.IsOurs).Select(d => d.Text).ToList();

    /// The floor is at 0: 4 units are not seen, 7 are. The room is empty around.
    [Theory]
    [InlineData(4, null)]
    [InlineData(7, "touches nothing: 7 units from wall")]
    [InlineData(-10, null)]
    public void A_piece_touches_the_castle(float height, string problem)
    {
        var found = Contacts(Block(Wall, "1", new(0, 0, height), new(200, 20, height + 100)));
        if (problem == null) Assert.Empty(found);
        else Assert.Contains(problem, Assert.Single(found));
    }

    /// A banner hangs from a post: the gap that its line gives is the one that someone drew.
    [Theory]
    [InlineData(20, null)]
    [InlineData(27, "touches nothing: 27 units from wall")]
    public void A_wall_piece_keeps_the_gap_that_its_line_gives(float height, string problem)
    {
        var found = Contacts(Block(OnPost, "1", new(0, 0, height), new(60, 2, height + 100)));
        if (problem == null) Assert.Empty(found);
        else Assert.Contains(problem, Assert.Single(found));
    }

    [Fact]
    public void A_piece_may_touch_another_that_the_castle_holds()
    {
        var (foot, top) = (Block(Shelf, "1", new(0, 0, 0), new(20, 20, 100)), Block(Shelf, "2", new(0, 0, 102), new(20, 20, 150)));
        Assert.Empty(Contacts(foot, top));
        Assert.Contains("touches nothing", Assert.Single(Contacts(top)));
    }

    [Fact]
    public void Pieces_that_only_hold_one_another_are_found()
    {
        var found = Contacts(Block(Shelf, "1", new(0, 0, 100), new(20, 20, 150)), Block(Shelf, "2", new(0, 0, 150), new(20, 20, 200)));
        Assert.Equal(2, found.Count(f => f.Contains("touches only 1 piece(s) that nothing holds either")));
    }

    /// The boots hold the coat, and nothing holds a suit in the air.
    [Fact]
    public void A_suit_is_held_by_the_piece_that_touches_the_ground()
    {
        Piece Boots(float height) => Block(Coat, "1", new(0, 0, height), new(20, 20, height + 30));
        Piece Body(float height) => Block(Coat, "2", new(0, 0, height + 10), new(20, 20, height + 110));
        Assert.Empty(Contacts(Boots(0), Body(0)));
        Assert.Equal(2, Contacts(Boots(20), Body(20)).Count);
        Assert.Contains("touches nothing", Assert.Single(Contacts(Body(0))));
    }

    /// The corners of the small one are far from every corner of the large one.
    [Fact]
    public void A_tip_touches_the_middle_of_a_large_face() => Assert.Empty(Contacts(Block(Shelf, "1", new(30, 30, 2), new(31, 31, 60))));

    [Fact]
    public void A_flame_holds_nothing_and_needs_nothing()
    {
        var flame = Block(Flame, "1", new(0, 0, 50), new(10, 10, 100));
        Assert.Empty(Contacts(flame));
        Assert.Contains("touches nothing", Assert.Single(Contacts(flame, Block(Shelf, "2", new(0, 0, 100), new(10, 10, 150)))));
    }

    [Theory]
    [InlineData(200, "its end towards the floor touches nothing")]
    [InlineData(4, null)]
    public void Both_ends_of_a_chain_touch_something(float low, string problem)
    {
        var found = Contacts(Block(Chain, "1", new(0, 0, low), new(6, 6, Ceiling)));
        if (problem == null) Assert.Empty(found);
        else Assert.Contains(problem, Assert.Single(found));
        // Any other piece may hang by one end.
        Assert.Empty(Contacts(Block(Shelf, "1", new(0, 0, low), new(6, 6, Ceiling))));
    }

    [Fact]
    public void A_rib_may_rise_free_from_its_foot_but_not_a_chain()
    {
        Assert.Empty(Contacts(Block(Rib, "1", new(0, 0, 0), new(6, 6, 200))));
        Assert.Contains("its end towards the floor touches nothing", Assert.Single(Contacts(Block(Rib, "1", new(0, 0, 100), new(6, 6, Ceiling)))));
        Assert.Contains("its end towards the east touches nothing", Assert.Single(Contacts(Block(Rib, "1", new(-Half, 0, 100), new(0, 6, 106)))));
        Assert.Contains("its end towards the ceiling touches nothing", Assert.Single(Contacts(Block(Chain, "1", new(0, 0, 0), new(6, 6, 200)))));
    }

    [Fact]
    public void A_shape_without_a_material_does_not_show()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            ContainersTests.WriteModel(folder, "bone", ("bone", new(0, 0, 0), new(1, 1, 1)), ("bone_C", new(0, 0, 0), new(9, 9, 9)));
            string file = Path.Combine(folder, "meshes", "bone.nif");
            using (var nif = new NifFile(new vectoruchar(File.ReadAllBytes(file))))
            {
                nif.DeleteShader(nif.GetShapes().Single(s => s.name.get() == "bone_C"));
                nif.Save(file);
            }
            Assert.Equal("bone", Assert.Single(MeshReader.Read(File.ReadAllBytes(file)).Parts).Name);
            Assert.Equal("bone", Assert.Single(LitShape.Of(File.ReadAllBytes(file))).Name);
        }
        finally { Directory.Delete(folder, true); }
    }
}
