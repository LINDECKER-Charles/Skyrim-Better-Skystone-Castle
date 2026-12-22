using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>The outside, judged as one more cell: each test but the first breaks one of its rules.</summary>
public class SceneryExteriorTests
{
    static readonly Vector3 Small = new(30, 30, 0);
    readonly ThemedOutside world = new();

    [Fact]
    public void A_piece_that_stands_on_the_ground_beside_the_ways_is_right()
    {
        world.Place(world.Block("block", Small, 200), ThemedOutside.Free);
        Assert.Contains(Outside.World, world.Reader().Cells);
        Assert.Empty(world.Problems());
    }

    [Fact]
    public void Without_a_piece_of_ours_the_outside_is_not_a_cell_of_ours() => Assert.DoesNotContain(Outside.World, world.Reader().Cells);

    [Fact]
    public void The_ground_is_read_from_its_steps()
    {
        var outside = world.Reader().Outside;
        Assert.Equal(ThemedOutside.Ground, outside.GroundAt(-11000, -26000));
        Assert.Equal(ThemedOutside.Ground + 64, outside.GroundAt(ThemedOutside.Slope + 128, -26000), 1);
        Assert.Equal(ThemedOutside.Ground + 32, outside.GroundAt(ThemedOutside.Slope + 64, -26050), 1);
        Assert.True(float.IsNaN(outside.GroundAt(0, 0)));
        Assert.True(float.IsNaN(outside.GroundAt(-15000, -26000)));
    }

    [Fact]
    public void A_piece_in_the_air_floats()
    {
        world.Place(world.Block("block", Small, 200), ThemedOutside.Free + new Vector3(0, 0, 40));
        Assert.Contains(world.Problems(), p => p.Contains("floats: 40 units under it"));
    }

    [Fact]
    public void A_piece_sunk_in_the_ground_is_buried()
    {
        world.Place(world.Block("block", Small, 200), ThemedOutside.Free - new Vector3(0, 0, 150));
        Assert.Contains(world.Problems(), p => p.Contains("buried"));
    }

    [Fact]
    public void A_wide_foot_hangs_over_a_slope()
    {
        // Held by the ground on its east side, which rises by one for two.
        world.Place(world.Block("block", new(100, 30, 0), 400), new(ThemedOutside.Slope + 300, -26500, ThemedOutside.Ground + 190));
        Assert.Contains(world.Problems(), p => p.Contains("its foot hangs over"));
    }

    [Fact]
    public void A_piece_in_the_way_of_people_needs_a_box_that_goes_with_it()
    {
        var middle = new Vector3(ThemedOutside.South.X + 50, -27200, ThemedOutside.Ground);
        world.Place(world.Block("block", Small, 200), middle);
        Assert.Contains(world.Problems(), p => p.Contains("people walk through it"));
        world.Cut(middle, new(96, 96, 400));
        Assert.Empty(world.Problems());
    }

    [Fact]
    public void A_box_may_not_part_two_doors()
    {
        var middle = new Vector3(ThemedOutside.South.X, -27200, ThemedOutside.Ground);
        world.Place(world.Block("wall", new(80, 10, 0), 200), middle);
        world.Cut(middle, new(200, 60, 400));
        Assert.Contains(world.Problems(), p => p.Contains("people can no longer walk from the door"));
    }

    [Fact]
    public void The_arrival_of_a_door_and_the_perch_of_a_dragon_stay_clear()
    {
        world.Move(ThemedOutside.Perch, ThemedOutside.Free);
        world.Place(world.Block("block", Small, 200), ThemedOutside.Free + new Vector3(200, 0, 0));
        world.Place(world.Block("wall", Small, 200), ThemedOutside.North + new Vector3(0, 60, 0));
        var problems = world.Problems();
        Assert.Contains(problems, p => p.Contains("stands in the perch of a dragon"));
        Assert.Contains(problems, p => p.Contains("stands in the arrival of a door"));
    }

    /// <summary>All the doors lie inside the walls: only the ends of the ways tell that the gate is closed.</summary>
    [Fact]
    public void A_box_may_not_close_the_gate_from_the_road()
    {
        var (road, passage) = (End("the ground before the gate"), End("the passage of the gate"));
        world.Walk(passage, road with { X = passage.X });
        var middle = new Vector3(road.X, -23600, ThemedOutside.Ground);
        world.Place(world.Block("wall", new(10, 10, 0), 30), ThemedOutside.Free);
        world.Cut(middle, new(60, 60, 1200));
        Assert.Empty(world.Problems());
        world.Cut(middle, new(200, 60, 1200));
        Assert.Contains(world.Problems(), p => p.Contains("no longer walk from the ground before the gate") && p.Contains("to the passage of the gate"));

        static Vector3 End(string name) => ExteriorCheck.Ends.Single(e => e.Name == name).At;
    }

    [Fact]
    public void A_box_may_not_cover_a_door()
    {
        world.Place(world.Block("block", Small, 200), ThemedOutside.Free);
        world.Cut(ThemedOutside.South, new(400, 400, 400));
        Assert.Contains(world.Problems(), p => p.Contains("people can no longer stand at the door"));
    }

    [Fact]
    public void Nothing_stands_where_a_guard_does()
    {
        foreach (var post in ExteriorCheck.Places.Where(p => p.Name.Contains("guard")).Select(p => p.Reference))
        {
            var outside = new ThemedOutside();
            outside.Place(outside.Block("block", Small, 200), ThemedOutside.Free);
            outside.Move(post, ThemedOutside.Free + new Vector3(110, 0, 0));
            Assert.Empty(outside.Problems());
            outside.Move(post, ThemedOutside.Free + new Vector3(60, 0, 0));
            Assert.Contains(outside.Problems(), p => p.Contains("stands in the post of a guard"));
        }
    }

    [Fact]
    public void A_place_or_an_end_that_the_castle_no_longer_has_is_told()
    {
        world.Place(world.Block("block", Small, 200), ThemedOutside.Free);
        world.Forget(ThemedOutside.Perch);
        world.Close();
        var problems = world.Problems();
        Assert.Contains(problems, p => p.Contains($"[{ThemedOutside.Perch}] is not found"));
        Assert.Equal(ExteriorCheck.Ends.Count, problems.Count(p => p.Contains("is on no way")));
    }

    [Fact]
    public void The_camp_of_another_mod_stays_clear()
    {
        world.Place(world.Block("block", Small, 200), new(-9500, -21600, ThemedOutside.Ground));
        Assert.Contains(world.Problems(), p => p.Contains("stands in the camp of Lord's Mail"));
    }

    [Fact]
    public void A_large_piece_over_the_walls_that_is_not_drawn_from_afar_is_told()
    {
        var tower = ThemedOutside.Free with { Z = -4338 };
        var block = world.Block("block", Small, 200);
        world.Place(block, ThemedOutside.Free);
        world.Place(block, tower, far: true);
        world.Place(world.Block("wall", Small, 100), tower);
        Assert.Empty(world.OnlyNear());
        world.Place(block, tower);
        Assert.Contains("rises to -4138", Assert.Single(world.OnlyNear()));
    }

    [Theory]
    [InlineData(500, false)]
    [InlineData(501, true)]
    public void What_is_drawn_from_afar_is_light(int cubes, bool refused)
    {
        var cube = Solid.Box(new(-30, -30, 0), new(30, 30, 200)).ToArray();
        world.Place(world.Room.Static("fine", ThemedRoom.Mesh(Enumerable.Repeat(cube, cubes).SelectMany(c => c).ToArray())), ThemedOutside.Free, far: true);
        Assert.Equal(refused, world.Problems().Any(p => p.Contains($"drawn from afar with {cubes * 12} triangles")));
    }

    [Fact]
    public void Few_pieces_are_drawn_from_afar()
    {
        var block = world.Block("block", Small, 200);
        for (int i = 0; i < ExteriorCheck.MostFar; i++) world.Place(block, ThemedOutside.Free + new Vector3(0, 0, i * 1000), far: true);
        Assert.DoesNotContain(world.Problems(), p => p.Contains("pieces drawn from afar"));
        world.Place(block, ThemedOutside.Free - new Vector3(0, 0, 1000), far: true);
        Assert.Contains(world.Problems(), p => p.Contains($"{ExteriorCheck.MostFar + 1} pieces drawn from afar, more than {ExteriorCheck.MostFar}"));
    }

    [Fact]
    public void Too_many_triangles_go_over_the_budget()
    {
        // A glow is drawn like the rest, and holds nothing: the judge has no other work with it.
        const int Triangles = 12_500;
        var block = ThemedRoom.Mesh(Solid.Box(new(-30, -30, 0), new(30, 30, 200)).ToArray());
        var glow = ThemedRoom.Mesh(new Vector3[3 * (Triangles - 12)]).Parts[0] with { IsGlow = true };
        var fine = world.Room.Static("fine", block with { Parts = [.. block.Parts, glow] });
        for (int i = 0; i < ExteriorCheck.MostNearTriangles / Triangles; i++) world.Place(fine, ThemedOutside.Free + new Vector3(0, 0, i * 1000));
        Assert.DoesNotContain(world.Problems(), p => p.Contains("triangles, more than"));
        world.Place(fine, ThemedOutside.Free - new Vector3(0, 0, 1000));
        Assert.Contains(world.Problems(), p => p.Contains($"triangles, more than {ExteriorCheck.MostNearTriangles}"));
    }

    [Fact]
    public void There_are_few_new_lights_none_too_wide_nor_with_a_shadow()
    {
        world.Place(world.Room.Light("Wide", 2000), ThemedOutside.Free);
        world.Place(world.Room.Light("Shadow", 500, Light.Flag.ShadowOmnidirectional), ThemedOutside.Free);
        var small = world.Room.Light("Small", 500);
        for (int i = 0; i < 7; i++) world.Place(small, ThemedOutside.Free);
        var problems = world.Problems();
        Assert.Contains(problems, p => p.Contains("9 new lights"));
        Assert.Contains(problems, p => p.Contains("reaches 2000"));
        Assert.Contains(problems, p => p.Contains("casts shadows"));
        Assert.Equal(3, problems.Count);
    }

    [Fact]
    public void Too_many_pieces_go_over_the_budget()
    {
        var block = world.Block("block", Small, 200);
        for (int i = 0; i <= ExteriorCheck.MostNear; i++) world.Place(block, ThemedOutside.Free + new Vector3(0, 0, i * 1000));
        Assert.Contains(world.Problems(), p => p.Contains($"{ExteriorCheck.MostNear + 1} references"));
    }

    [Fact]
    public void A_dump_of_the_outside_holds_the_ground()
    {
        world.Place(world.Block("block", Small, 200), ThemedOutside.Free);
        string folder = Path.Combine(Path.GetTempPath(), "bsc-outside-" + Guid.NewGuid());
        try
        {
            string text = File.ReadAllText(Dump.Write(world.Reader(), Outside.World, new ThemeState.Theme(1), folder));
            var ground = System.Text.Json.JsonDocument.Parse(text).RootElement.GetProperty("ground");
            Assert.Equal(128, ground.GetProperty("step").GetSingle());
            // The first cell of the four from the west and from the south is empty; the ground starts 2 cells east and 1 north of the corner.
            Assert.Equal(ThemedOutside.Ground, ground.GetProperty("heights")[32][64].GetSingle());
            Assert.Equal(System.Text.Json.JsonValueKind.Null, ground.GetProperty("heights")[0][0].ValueKind);
        }
        finally { Directory.Delete(folder, true); }
    }
}
