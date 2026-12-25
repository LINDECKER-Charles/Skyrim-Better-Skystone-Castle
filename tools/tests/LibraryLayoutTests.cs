using CastleWorks;

namespace CastleTests;

/// <summary>What the layout of the Great Library must keep. The places were measured on the models, which these tests do not read: the pillars and the stairs
/// stand as in <c>assets/meshes/BSC/Library</c> and the Hall of the Elements, the same every 30 degrees.</summary>
public class LibraryLayoutTests
{
    static readonly LibraryWriter.Room Room = LibraryWriter.Room.Read();

    /// Of the chair and of the candle stand, from their middle.
    const float ChairWide = 31, ChairDeep = 32.2f, Stand = 26.3f;

    static Layout.Piece Piece(string key) => Room.Pieces.Single(p => p.Key == key);

    /// <summary>Along and out from the middle of the hall, for who looks at this angle from there.</summary>
    static (float Along, float Out) Seen(Layout.Piece piece, float angle)
    {
        var (sin, cos) = MathF.SinCos(angle * MathF.PI / 180);
        return (piece.At[0] * cos - piece.At[1] * sin, piece.At[0] * sin + piece.At[1] * cos);
    }

    /// <summary>How far out the stone of a pillar comes, between these two places along it.</summary>
    static float Pillar(float from, float to)
    {
        float near = from <= 0 && to >= 0 ? 0 : MathF.Min(MathF.Abs(from), MathF.Abs(to));
        return near switch { < 20.5f => 929, < 48.5f => 896, < 95 => 865, _ => 0 };
    }

    public static TheoryData<string, int> Nooks()
    {
        var nooks = new TheoryData<string, int>();
        foreach (string floor in new[] { "hall", "gallery" })
            foreach (int angle in new[] { 15, 45, 75, 105, 135, 225, 255, 285, 315, 345 }) nooks.Add(floor, angle);
        return nooks;
    }

    /// They stood inside the stone in 0.3.0.
    [Theory, MemberData(nameof(Nooks))]
    public void The_seat_and_the_lamp_of_a_pillar_stand_clear_of_its_stone(string floor, int angle)
    {
        var (chair, lamp) = (Piece($"nook:{floor}:{angle:000}:chair"), Piece($"nook:{floor}:{angle:000}:lamp"));
        Assert.Equal(angle, chair.Turn[2]);
        var (seat, light) = (Seen(chair, angle), Seen(lamp, angle));
        Assert.True(seat.Out - ChairDeep >= Pillar(seat.Along - ChairWide, seat.Along + ChairWide), $"{chair.Key} is in the pillar");
        Assert.True(light.Out - Stand >= Pillar(light.Along - Stand, light.Along + Stand), $"{lamp.Key} is in the pillar");
        // Beside the chair, or behind its back where the chair leaves the way open: clear of it either way, and near enough to read by.
        var (across, away) = (MathF.Abs(seat.Along - light.Along), MathF.Abs(seat.Out - light.Out));
        Assert.True(across >= ChairWide + Stand || away >= ChairDeep + Stand, $"{lamp.Key} is in the chair");
        Assert.InRange(MathF.Sqrt(across * across + away * away), 0, 90);
    }

    /// Beside the stairs, the way between the pillar and their wall is 71 wide.
    [Theory, InlineData(135, 1), InlineData(225, -1)]
    public void The_seats_beside_the_stairs_leave_the_way_open(int angle, int side)
    {
        const float Corner = 15, Wall = 1000, Way = 55;
        foreach (string floor in new[] { "hall", "gallery" })
        {
            var (along, away) = Seen(Piece($"nook:{floor}:{angle:000}:chair"), angle);
            float across = Corner - (along * side + ChairWide), ahead = Wall - (away + ChairDeep);
            Assert.True(across > 0 && MathF.Sqrt(across * across + ahead * ahead) >= Way, $"{floor}: the chair closes the way beside the stairs");
        }
    }

    [Fact]
    public void The_register_lies_on_its_desk_and_reads_from_the_chair()
    {
        const float Left = -80.5f, Right = 83.2f, Front = -49.2f, Back = 12.5f, HalfWide = 30.6f, HalfDeep = 19.4f, Margin = 2;
        var (desk, register) = (Piece("desk"), Room.Places.Single(p => p.Kind == "register"));
        var (x, y) = Into(desk, register.At);
        Assert.Equal(0, (register.Turn[2] - desk.Turn[2]) % 180);
        Assert.InRange(x, Left + HalfWide + Margin, Right - HalfWide - Margin);
        Assert.InRange(y, Front + HalfDeep + Margin, Back - HalfDeep - Margin);

        // One reads it from its -Y.
        var chair = Piece("desk:chair");
        var (sin, cos) = MathF.SinCos(register.Turn[2] * MathF.PI / 180);
        Assert.True((chair.At[0] - register.At[0]) * -sin + (chair.At[1] - register.At[1]) * -cos > 0, "the register turns its back to the chair");

        foreach (var other in Room.Pieces.Where(p => p.Key.StartsWith("desk:book", StringComparison.Ordinal) || p.Key == "desk:candle"))
        {
            const float Around = 16;
            var there = Into(desk, other.At);
            Assert.True(MathF.Abs(there.X - x) >= HalfWide + 10 || MathF.Abs(there.Y - y) >= HalfDeep + Around, $"{other.Key} lies on the register");
        }

        static (float X, float Y) Into(Layout.Piece frame, float[] at)
        {
            var (sin, cos) = MathF.SinCos(frame.Turn[2] * MathF.PI / 180);
            var (x, y) = (at[0] - frame.At[0], at[1] - frame.At[1]);
            return (x * cos - y * sin, x * sin + y * cos);
        }
    }
}
