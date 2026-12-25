using Mutagen.Bethesda.Plugins;
using Noggog;

namespace CastleWorks;

/// <summary>The lectern of the registers, and how their open book lies on it. Measured on the two models: the desk leans by 28.8 degrees towards the reader, who stands at -Y.</summary>
static class Lectern
{
    /// <summary>NobleLectern01.</summary>
    public static readonly FormKey Model = FormKey.Factory("0F4B4B:Skyrim.esm");

    /// <summary>Of the lecterns that serve a part of a room: the one of the whole room is the larger one.</summary>
    public const float SmallScale = .85f;

    const float Lean = 28.827f * Geometry.Degree, Ahead = 4.922f, Height = 98.92f;

    /// Between the pegs, and short of the ledge.
    const float BookScale = .95f;

    /// <param name="foot">Where the lectern stands.</param>
    /// <param name="turn">Of the lectern, in radians.</param>
    public static (P3Float Position, P3Float Rotation, float Scale) Book(P3Float foot, float turn, float scale)
    {
        P3Float Placed(P3Float local) => Geometry.Rotated(Geometry.Rotated(local, new(-Lean, 0, 0)), new(0, 0, turn));
        // The angles that the game wants for it, from where the axes of the book end up: Geometry.Rotated read backwards.
        var (right, ahead, up) = (Placed(new(1, 0, 0)), Placed(new(0, 1, 0)), Placed(new(0, 0, 1)));
        return (foot + Geometry.Rotated(new P3Float(0, -Ahead, Height) * scale, new(0, 0, turn)),
            new(MathF.Atan2(up.Y, up.Z), MathF.Asin(-up.X), MathF.Atan2(ahead.X, right.X)), BookScale * scale);
    }
}
