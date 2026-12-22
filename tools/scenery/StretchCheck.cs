using System.Numerics;

namespace CastleScenery;

/// <summary>Textures drawn much larger, much smaller or much longer than the game draws them: what makes a wall look like a block with a picture on it.</summary>
static class StretchCheck
{
    /// How many times larger or smaller than the usual range of the game a texture may be drawn.
    public const float Beyond = 1.7f;
    /// Scales of a reference that a model of the game bears in its own textures: whatever size they have there, someone chose it.
    public const float Smallest = 0.6f, Largest = 1.6f;
    /// The same for a model of the game that stands smaller than made: the game does it often, and finer grain is hardly seen before this.
    public const float Shrunk = 3;
    /// How many times longer one way than the other, when the game never does it with that texture.
    public const float Skew = 3;
    /// Smallest surface judged, in square units: a foot square.
    public const float Least = 900;
    /// For a texture of ours, that no model of the game wears: texels per unit. The walls of the game have 4 to 8.
    public const float Coarse = 1.5f;
    /// Rocks, bones and earth have no size that anyone knows, a plain black none at all.
    static readonly string[] Shapeless = ["black", @"\landscape\", @"\bones\", "rock", "cave", "dirt", "snow", "ice", "moss", "skeleton"];

    /// <param name="scale">Measured on the game.</param>
    /// <param name="sizeOf">Width and height of a texture in pixels, null when it is not known.</param>
    public static IEnumerable<Defect> Find(IReadOnlyList<Worn> room, TextureScale scale, Func<string, (int Width, int Height)?> sizeOf)
    {
        // The pieces that repeat have the same defect: it is told once.
        foreach (var same in room.GroupBy(w => (w.Piece.Model, w.Shape.Number, w.Shape.Name, w.Set, MathF.Round(w.Piece.Scale, 2))))
        {
            var worn = same.First();
            string texture = worn.Shape.Slots[LitShape.Diffuse];
            if (worn.Shape.Look.IsEffect || worn.IsCast || texture == "" || Shapeless.Any(s => texture.Contains(s, StringComparison.Ordinal))) continue;
            if (TextureScale.Of(worn.Corners, worn.Shape.TextureAt) is not { } drawn || drawn.Area < Least) continue;
            bool ours = same.Any(w => w.Piece.IsOurs) || GameFiles.IsOurs(worn.Piece.Model);
            string on = $"{worn.Label}{(same.Skip(1).Any() ? $" and {same.Count() - 1} more" : "")}, {drawn.Area:0} square units: {Path.GetFileNameWithoutExtension(texture.Replace('\\', '/'))}";
            if (scale[texture] is not { } usual)
            {
                if (GameFiles.IsOwnTexture(texture) && sizeOf(texture) is { } size && drawn.Repeats * MathF.Sqrt((float)size.Width * size.Height) is var texels && texels < Coarse)
                    yield return new("stretch", $"{on} has {texels:0.0} texels per unit, a wall of the game 4 to 8", ours, drawn.Area * Coarse / texels, Coarse / texels, worn.Piece);
                continue;
            }
            bool asMade = worn.Set == null && !GameFiles.IsOurs(worn.Piece.Model);
            if (asMade && worn.Piece.Scale is >= Smallest and <= Largest) continue;
            float larger = usual.Low / drawn.Repeats, smaller = drawn.Repeats / usual.High;
            string game = $"{(asMade ? $"at scale {worn.Piece.Scale:0.00}, " : "")}on {usual.Shapes} shape(s) of the game one repeat covers {1 / usual.High:0} to {1 / usual.Low:0} units";
            if (larger > Beyond) yield return new("stretch", $"{on} is drawn {larger:0.0} times too large: one repeat covers {1 / drawn.Repeats:0} units, {game}", ours, drawn.Area * larger, larger, worn.Piece);
            else if (smaller > (asMade ? Shrunk : Beyond)) yield return new("stretch", $"{on} is drawn {smaller:0.0} times too small: one repeat covers {1 / drawn.Repeats:0} units, {game}", ours, drawn.Area * smaller, smaller, worn.Piece);
            if (drawn.Skew > Skew && drawn.Skew > usual.Skew * Beyond)
                yield return new("stretch", $"{on} is {drawn.Skew:0.0} times longer one way than the other, {usual.Skew:0.0} at most in the game", ours, drawn.Area * drawn.Skew, drawn.Skew, worn.Piece);
        }
    }
}
