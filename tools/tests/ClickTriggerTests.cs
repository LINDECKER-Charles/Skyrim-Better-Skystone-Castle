using System.Numerics;
using CastleScenery;
using CastleWorks;
using Noggog;
using Vector3 = System.Numerics.Vector3;

namespace CastleTests;

/// <summary>Where the writers put the invisible click trigger (PluginBuilder.ClickTrigger) over a page, a key plaque and a plate: in front of what
/// the player aims at, never behind it. The collision of the trigger is 29 x 16 x 40, its origin on its back face, its local +Y out.</summary>
public class ClickTriggerTests
{
    static readonly IReadOnlyList<Vector3> Collision = Solid.Box(new(-14.5f, 0, -20), new(14.5f, 16, 20)).ToList();

    /// Not turned: from just behind the origin of the page to 8.6 units on its +Y side, out of the frame of the board, as the box it replaced.
    [Fact]
    public void Over_a_page_it_stands_out_of_the_board() =>
        AssertBounds(PeopleWriter.PageTrigger, default, PeopleWriter.PageScale, new(-9.9f, -2.25f, -13.6f), new(9.9f, 8.6f, 13.6f));

    /// The plaques of the keys hang on a wall that faces +X.
    [Fact]
    public void Over_a_key_plaque_it_faces_the_room() =>
        AssertBounds(GuestWriter.PlaqueTrigger, GuestWriter.PlaqueTurn, GuestWriter.PlaqueScale, new(1, -10.9f, -15), new(13, 10.9f, 15));

    /// A plate lies on the table: the trigger lies on its back, from the bottom of the plate up.
    [Fact]
    public void Over_a_plate_it_lies_on_the_table() =>
        AssertBounds(default, ServiceWriter.PlateTurn, ServiceWriter.PlateScale, new(-12.3f, -17, 0), new(12.3f, 17, 13.6f));

    static void AssertBounds(P3Float offset, P3Float turn, float scale, Vector3 low, Vector3 high)
    {
        var trigger = new Piece("000001", "trigger", @"meshes\trigger.nif", new Mesh(Array.Empty<MeshPart>(), Collision), new(offset.X, offset.Y, offset.Z),
            Piece.Rotation(turn.X, turn.Y, turn.Z), scale, true, true, false, true);
        var (min, max) = Solid.Bounds(trigger.Collision);
        Assert.True(Vector3.Distance(min, low) < 0.1f && Vector3.Distance(max, high) < 0.1f, $"bounds {min} .. {max}, expected {low} .. {high}");
    }
}
