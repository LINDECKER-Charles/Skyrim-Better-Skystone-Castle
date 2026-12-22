using System.Numerics;
using CastleContainers;

namespace CastleTests;

/// <summary>Faces taken out of a shape: none of its points moves, and nothing opens.</summary>
public sealed class SimplifierTests
{
    /// A square of n by n cells, two faces each. Along the middle column, each place holds a point for the left and one for the right: a seam of the texture.
    static (List<Vector3> Points, List<int> Faces) Sheet(int n, bool seam, Func<float, float, float> height)
    {
        var points = new List<Vector3>();
        var faces = new List<int>();
        var number = new Dictionary<(int, int, bool), int>();
        int At(int x, int y, bool right)
        {
            var key = (x, y, seam && x == n / 2 && right);
            if (number.TryGetValue(key, out int known)) return known;
            points.Add(new(x, y, height(x, y)));
            return number[key] = points.Count - 1;
        }
        for (int x = 0; x < n; x++)
            for (int y = 0; y < n; y++)
            {
                bool right = x >= n / 2;
                var (a, b, c, d) = (At(x, y, right), At(x + 1, y, right), At(x + 1, y + 1, right), At(x, y + 1, right));
                faces.AddRange([a, b, c, a, c, d]);
            }
        return (points, faces);
    }

    static float Area(IReadOnlyList<Vector3> points, IReadOnlyList<int> faces) =>
        Enumerable.Range(0, faces.Count / 3).Sum(f => Vector3.Cross(points[faces[3 * f + 1]] - points[faces[3 * f]], points[faces[3 * f + 2]] - points[faces[3 * f]]).Length() / 2);

    /// How many edges, by place, belong to one face only.
    static int OpenEdges(IReadOnlyList<Vector3> points, IReadOnlyList<int> faces) =>
        Enumerable.Range(0, faces.Count).Select(i => (A: points[faces[i]], B: points[faces[i % 3 == 2 ? i - 2 : i + 1]]))
            .GroupBy(e => e.A.GetHashCode() < e.B.GetHashCode() ? (e.A, e.B) : (e.B, e.A)).Count(g => g.Count() == 1);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_flat_sheet_loses_most_of_its_faces_and_none_of_its_surface(bool seam)
    {
        var (points, faces) = Sheet(10, seam, (_, _) => 0);
        var left = Simplifier.Reduce(points, faces, .1f);
        Assert.InRange(left.Length / 3, 2, 20);
        Assert.Equal(100, Area(points, left), 2);
    }

    /// <summary>The faces on one side of a seam never take a point of the other: the texture would jump across the sheet.</summary>
    [Fact]
    public void A_seam_stays_between_its_two_sides()
    {
        var (points, faces) = Sheet(10, true, (x, y) => MathF.Sin(x) + MathF.Cos(y));
        var sideOf = new Dictionary<int, bool>();
        for (int i = 0; i < faces.Count; i++) sideOf[faces[i]] = i / 6 / 10 >= 5;
        var left = Simplifier.Reduce(points, faces, .3f);
        Assert.InRange(left.Length / 3, 2, 70);
        Assert.All(left.Chunk(3), f => Assert.Single(f.Select(p => sideOf[p]).Distinct()));
    }

    [Fact]
    public void A_closed_shape_stays_closed()
    {
        var (points, faces) = Ball(12);
        Assert.Equal(0, OpenEdges(points, faces));
        var left = Simplifier.Reduce(points, faces, .3f);
        Assert.True(left.Length < faces.Count * .35f);
        Assert.Equal(0, OpenEdges(points, left));
    }

    /// <summary>A handle is worth little beside a blade: taken by what it costs alone, it is the first to go.</summary>
    [Fact]
    public void A_thin_piece_stays_beside_a_large_one()
    {
        var (points, faces) = Ball(16);
        var all = points.Concat(points.Select(p => new Vector3(p.X * .01f, p.Y * .01f, p.Z + 5))).ToList();
        var left = Simplifier.Reduce(all, faces.Concat(faces.Select(f => f + points.Count)).ToList(), .25f);
        var thin = left.Where(p => p >= points.Count).ToList();
        Assert.True(thin.Count >= faces.Count * .14f);
        Assert.InRange(thin.Max(p => all[p].Z) - thin.Min(p => all[p].Z), 1.8f, 2);
        Assert.Equal(0, OpenEdges(all, left));
    }

    /// <summary>Each face of a cut stone has points of its own.</summary>
    [Fact]
    public void Flat_faces_that_share_no_point_are_taken_out_all_the_same()
    {
        var (points, faces) = Ball(12);
        var apart = faces.Select(p => points[p]).ToList();
        var left = Simplifier.Reduce(apart, Enumerable.Range(0, apart.Count).ToList(), .3f);
        Assert.True(left.Length < faces.Count * .35f);
        Assert.Equal(0, OpenEdges(apart, left));
    }

    [Fact]
    public void Everything_is_kept_when_nothing_is_asked()
    {
        var (points, faces) = Sheet(4, false, (_, _) => 0);
        Assert.Equal(faces, Simplifier.Reduce(points, faces, 1));
    }

    /// <summary>Two halves of a handle, one after the other: neither shrinks away from where they meet.</summary>
    [Fact]
    public void A_piece_keeps_its_length()
    {
        var (points, faces) = Ball(12);
        var rod = points.Select(p => new Vector3(p.X * .1f, p.Y * .1f, p.Z * 5)).ToList();
        var left = Simplifier.Reduce(rod, faces, .12f);
        Assert.True(left.Length < faces.Count * .2f);
        Assert.Equal(10, left.Max(p => rod[p].Z) - left.Min(p => rod[p].Z), 1);
    }

    // ---- What a lightened model lost of its outline

    static float Lost(IReadOnlyList<Vector3> points, IReadOnlyList<int> before, IReadOnlyList<int> after)
    {
        var outline = new Outline();
        outline.Add(points, before, after);
        return outline.Lost();
    }

    [Fact]
    public void An_outline_that_lost_nothing()
    {
        var (points, faces) = Ball(16);
        Assert.Equal(0, Lost(points, faces, faces));
        Assert.InRange(Lost(points, faces, Simplifier.Reduce(points, faces, .5f)), 0, Outline.MostLost);
    }

    /// <summary>Its outline is whole, but one sees through its front to the back of it.</summary>
    [Fact]
    public void A_hole_in_a_closed_shape_counts_as_lost()
    {
        var (points, faces) = Ball(16);
        var holed = faces.Chunk(3).Where(f => f.Average(p => points[p].X) < .6f).SelectMany(f => f).ToList();
        Assert.True(Lost(points, faces, holed) > Outline.MostLost);
        var outline = new Outline();
        outline.Add(points, faces, holed);
        Assert.Contains("comes apart or changes shape", Assert.Throws<InvalidOperationException>(() => outline.Check("Ball.nif", .5f)).Message);
    }

    [Fact]
    public void A_part_that_is_gone_counts_as_lost()
    {
        var (points, faces) = Ball(16);
        var two = points.Concat(points.Select(p => p + new Vector3(3, 0, 0))).ToList();
        Assert.True(Lost(two, faces.Concat(faces.Select(f => f + points.Count)).ToList(), faces) > .3f);
    }

    static (List<Vector3>, List<int>) Ball(int n)
    {
        var points = new List<Vector3> { new(0, 0, 1), new(0, 0, -1) };
        var faces = new List<int>();
        for (int ring = 1; ring < n; ring++)
            for (int i = 0; i < n; i++)
            {
                var (tilt, turn) = (MathF.PI * ring / n, 2 * MathF.PI * i / n);
                points.Add(new(MathF.Sin(tilt) * MathF.Cos(turn), MathF.Sin(tilt) * MathF.Sin(turn), MathF.Cos(tilt)));
            }
        int At(int ring, int i) => 2 + (ring - 1) * n + i % n;
        for (int i = 0; i < n; i++)
        {
            faces.AddRange([0, At(1, i), At(1, i + 1), 1, At(n - 1, i + 1), At(n - 1, i)]);
            for (int ring = 1; ring < n - 1; ring++) faces.AddRange([At(ring, i), At(ring + 1, i), At(ring + 1, i + 1), At(ring, i), At(ring + 1, i + 1), At(ring, i + 1)]);
        }
        return (points, faces);
    }
}
