using System.Numerics;
using CastleScenery;

namespace CastleTests;

/// <summary>A door must close its opening: looking past its edges, the eye lands right behind it, never far behind nor on nothing.</summary>
public partial class SceneryTests
{
    /// 120 wide, 8 thick and 200 high, its foot in the middle of its underside.
    static readonly Mesh Leaf = Block(new(-60, -4, 0), new(60, 4, 200));

    [Fact]
    public void A_door_standing_in_front_of_a_wall_leaves_a_gap() => Assert.Contains("leaves a gap", Assert.Single(Seal(DoorAt(Half - 4 - 25))));

    [Fact]
    public void A_door_flush_on_a_wall_is_sealed() => Assert.Empty(Seal(DoorAt(Half - 4)));

    /// As the wing door of the castle: a door that fits its arch within a unit, a recess of 119 units behind it.
    [Fact]
    public void A_door_in_its_arch_with_a_recess_behind_is_sealed()
    {
        const float Front = 200, Recess = 208 + 119, Back = 330, Side = 61, Top = 201;
        var arch = new[]
        {
            Fixed(new(-Half, Front, 0), new(-Side, Back, Ceiling)), Fixed(new(Side, Front, 0), new(Half, Back, Ceiling)),
            Fixed(new(-Side, Front, Top), new(Side, Back, Ceiling)), Fixed(new(-Side, Recess, 0), new(Side, Back, Top)),
        };
        Assert.Empty(Seal(arch.Append(DoorAt(Front + 4)).ToArray()));
    }

    [Fact]
    public void Doors_of_the_castle_are_not_judged() => Assert.Empty(Seal(DoorAt(Half - 4 - 25) with { IsOurs = false }));

    /// A glass case of the game is a door to the plugin, because its lid opens. Only its model tells it from a real door.
    [Theory]
    [InlineData(@"meshes\clutter\displaycases\displaycaselgflat01.nif", 0)]
    [InlineData(@"meshes\clutter\display\door.nif", 1)]
    public void Only_a_glass_case_is_no_door(string model, int problems) => Assert.Equal(problems, Seal(DoorAt(Half - 4 - 25) with { Model = model }).Count);

    static Piece DoorAt(float y) => new("000004", "door", @"meshes\door.nif", Leaf, new(0, y, 0), Matrix4x4.Identity, 1, true, true, true);

    static IReadOnlyList<string> Seal(params Piece[] pieces)
    {
        var room = Room().Concat(pieces).ToList();
        return new SealCheck(room, new ReachCheck(room).Standing(new[] { Door })).Problems().ToList();
    }
}
