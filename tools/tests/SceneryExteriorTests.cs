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
        world.Castle(ThemedOutside.Perch, ThemedOutside.Free);
        world.Place(world.Block("block", Small, 200), ThemedOutside.Free + new Vector3(200, 0, 0));
        world.Place(world.Block("wall", Small, 200), ThemedOutside.North + new Vector3(0, 60, 0));
        var problems = world.Problems();
        Assert.Contains(problems, p => p.Contains("stands in the perch of a dragon"));
        Assert.Contains(problems, p => p.Contains("stands in the arrival of a door"));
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
