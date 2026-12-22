using System.Numerics;
using CastleScenery;
using CastleWorks;

namespace CastleTests;

/// <summary>Which way the unique items are turned, by the turn of the game itself.</summary>
public sealed class UniquePoseTests
{
    static readonly string[] Axes = ["+X", "-X", "+Y", "-Y", "+Z", "-Z"];

    public static TheoryData<string, string> Poses
    {
        get
        {
            var all = new TheoryData<string, string>();
            foreach (string front in Axes) foreach (string up in Axes.Where(u => u[1] != front[1])) all.Add(front, up);
            return all;
        }
    }

    static Vector3 Axis(string name) => new Review(Mount.Stands, name).FrontAxis.Value;
    static Matrix4x4 AsPlaced(Matrix4x4 turn) => CastleWorks.Poses.Angles(turn) is var a ? Piece.Rotation(a.X, a.Y, a.Z) : default;
    static void Same(Vector3 one, Vector3 other) => Assert.True((one - other).Length() < 0.001f, $"{one} is not {other}");

    [Theory]
    [MemberData(nameof(Poses))]
    public void A_model_faces_the_visitor_with_its_top_up(string front, string up)
    {
        var placed = AsPlaced(new Uniques.Look(front, up).Turn);
        Same(-Vector3.UnitY, Vector3.Transform(Axis(front), placed));
        Same(Vector3.UnitZ, Vector3.Transform(Axis(up), placed));
        Assert.Equal(1, placed.GetDeterminant(), 3);
    }

    /// <summary>The top goes away from the visitor, whatever the axes of the model, and the place turns the piece as a whole.</summary>
    [Theory]
    [MemberData(nameof(Poses))]
    public void A_model_leans_back_in_a_place_that_is_turned(string front, string up)
    {
        var leaning = new Uniques.Look(front, up, 20).Turn;
        Assert.True(Vector3.Transform(Axis(up), AsPlaced(leaning)).Y > 0.3f);
        var turned = leaning * Piece.Rotation(0, 0, 1.2f);
        var placed = AsPlaced(turned);
        foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ }) Same(Vector3.Transform(axis, turned), Vector3.Transform(axis, placed));
    }
}
