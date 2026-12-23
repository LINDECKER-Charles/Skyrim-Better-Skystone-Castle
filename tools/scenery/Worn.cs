using System.Numerics;

namespace CastleScenery;

/// <summary>A shape as it stands in the room, in the textures that its record gives it.</summary>
/// <param name="Set">EditorID of the texture set that dresses it, null when it wears the textures of the model.</param>
/// <param name="IsCast">A script turns the piece to glass: what its record makes it wear is only seen without that script.</param>
sealed record Worn(Piece Piece, LitShape Shape, string Set = null, bool IsCast = false)
{
    Vector3[] corners;

    /// <summary>Three per triangle, in the room.</summary>
    public Vector3[] Corners => corners ??= Shape.Corners.Select(Piece.ToRoom).ToArray();

    /// <summary>Hides what is behind it.</summary>
    public bool IsSolid => !Shape.Look.IsEffect && !Shape.Look.IsBlended && !Shape.Look.HasHoles;

    public string Label => $"{Piece}, {Path.GetFileNameWithoutExtension(Piece.Model.Replace('\\', '/'))}#{Shape.Number} {Shape.Name}{(Set == null ? "" : $" in {Set}")}";
}

/// <summary>Something wrong with the look of a room.</summary>
/// <param name="Rule">Name of the rule, one word.</param>
/// <param name="Text">Where, on what, and how much.</param>
/// <param name="IsOurs">One of our pieces, or one of our models, has a part in it.</param>
/// <param name="Size">To sort the worst first.</param>
/// <param name="Measure">How far it goes, in the unit of its rule.</param>
/// <param name="On">The pieces that have a part in it.</param>
sealed record Defect(string Rule, string Text, bool IsOurs, float Size, float Measure, params Piece[] On)
{
    public override string ToString() => $"{Rule}: {Text}";
}
