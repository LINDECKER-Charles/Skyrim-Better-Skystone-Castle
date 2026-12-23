using System.Numerics;
using CastleScenery;

namespace CastleWorks;

/// <summary>Puts the books on the boards of the Great Library, as in a library that someone loves: covers towards the reader, leaning against the back of the bookcase, long
/// series spine to spine, and here and there a small pile.</summary>
static class BookPacker
{
    /// <summary>One board of a bookcase, as <c>library.json</c> gives it.</summary>
    /// <param name="Bay">The bookcase. What stands before the colon is its storey: a section does not go on from one storey to the next.</param>
    /// <param name="Level">From the bottom, 0 first.</param>
    /// <param name="At">Middle of its back edge, on the surface that the books stand on. Its own +Y goes into the wall, the visitor stands at -Y.</param>
    /// <param name="Height">Free above the board.</param>
    public sealed record Shelf(string Key, string Bay, int Level, float[] At, float[] Turn, float Width, float Height, float Depth)
    {
        public string Storey => Bay.Contains(':') ? Bay[..Bay.IndexOf(':')] : "";
        public Vector3 Place => new(At[0], At[1], At[2]);
        public Matrix4x4 Pose => Turn == null ? Matrix4x4.Identity : CastleScenery.Piece.Rotation(Turn[0] * Geometry.Degree, Turn[1] * Geometry.Degree, Turn[2] * Geometry.Degree);
    }

    /// <param name="Scale">A little more than life size where there is room, as the bookcases.</param>
    /// <param name="Low">Lowest corner of its model at that scale, lying on its back: the cover is on +Z, its top on +Y and the spine on -X, as the books of the game are all drawn.</param>
    public sealed record Volume(Books.Book Book, Vector3 Low, Vector3 High, float Scale = 1)
    {
        public Vector3 Size => High - Low;

        /// A journal is as thin as a finger: nobody would point at its spine.
        public bool IsThin => Size.Z < 3 * Scale;

        public Volume At(float scale) => new(Book, Low / Scale * scale, High / Scale * scale, scale);
    }

    public enum Way { Cover, Spine, Pile }

    /// <param name="At">From the origin of the room, where the origin of the model goes.</param>
    /// <param name="Turn">Of the model.</param>
    public sealed record Placed(Volume Volume, Shelf Shelf, Way Way, Vector3 At, Matrix4x4 Turn);

    /// <summary>What stays together on a board.</summary>
    sealed record Block(Way Way, IReadOnlyList<Volume> Volumes)
    {
        public float Width => Way switch { Way.Spine => Volumes.Sum(v => v.Size.Z + Leaf), Way.Pile => Volumes.Max(v => v.Size.Y) + 2, _ => Volumes[0].Size.X };
        public float Height => Way switch { Way.Pile => Volumes.Sum(v => v.Size.Z + Leaf), _ => Volumes.Max(v => v.Size.Y) + 1 };
        public float Depth => Way switch { Way.Spine or Way.Pile => DepthOf(Volumes), _ => 16 };

        public static float DepthOf(IEnumerable<Volume> volumes) => volumes.Max(v => v.Size.X) + 2;
    }

    /// <param name="Scale">Of the books. Never less than life size: they must be easy to point at.</param>
    /// <param name="Spines">Series of this many volumes at least turn their spines.</param>
    /// <param name="Piles">One small pile for this many books that stand alone.</param>
    sealed record Manner(float Scale, int Spines, int Piles);

    /// The roomiest first: a section takes the first one that fits on its boards.
    static readonly Manner[] Manners = [new(1.25f, 4, 15), new(1.2f, 4, 15), new(1.15f, 4, 15), new(1.1f, 4, 15), new(1.05f, 3, 12), new(1, 3, 12), new(1, 2, 9), new(1, 2, 5)];

    /// <summary>Between two books that touch, between two covers, and at each end of a board.</summary>
    const float Leaf = .15f, Gap = 3, End = 2;

    const int PileOf = 3;

    /// <summary>Gives every book its place.</summary>
    /// <param name="volumes">In the order of the catalogue.</param>
    public static IReadOnlyList<Placed> Fill(IReadOnlyList<Shelf> shelves, IReadOnlyList<Volume> volumes)
    {
        if (volumes.Count == 0) return [];
        // One reads a bookcase from its top.
        var bays = shelves.GroupBy(s => s.Bay).Select(g => (IReadOnlyList<Shelf>)g.OrderByDescending(s => s.Level).ToList()).ToList();
        var sections = volumes.GroupBy(v => v.Book.Section).Select(g => (IReadOnlyList<Volume>)g.ToList()).ToList();
        float depth = shelves.Min(s => s.Depth);
        var needs = sections.Select(s => Blocks(s, Manners[0], depth).Sum(b => b.Width + Gap)).ToList();
        var placed = new List<Placed>();
        int first = 0, section = 0;
        foreach (var storey in Storeys(bays, needs))
        {
            foreach (var (books, count) in sections.Skip(section).Take(storey.Sections).Zip(Shares(needs.GetRange(section, storey.Sections), storey.Bays)))
            {
                var boards = bays.Skip(first).Take(count).SelectMany(b => b).ToList();
                var loads = Manners.Select(manner => Spread(Blocks(books, manner, depth), boards)).FirstOrDefault(l => l != null)
                    ?? throw new InvalidOperationException($"{books[0].Book.Section} has {books.Count} books for {boards.Sum(b => b.Width):0} units of board: they do not fit, even in piles and with their spines out");
                foreach (var (board, load) in boards.Zip(loads)) placed.AddRange(Lay(board, load));
                first += count;
            }
            section += storey.Sections;
        }
        return placed;
    }

    /// <summary>A run of books, cut into what stays together: the long series, then a pile from time to time.</summary>
    /// <param name="depth">Of the boards: what is too deep for them turns its cover.</param>
    static IReadOnlyList<Block> Blocks(IReadOnlyList<Volume> natural, Manner manner, float depth)
    {
        var section = natural.Select(v => v.At(manner.Scale)).ToList();
        var blocks = new List<Block>();
        int alone = 0;
        for (int i = 0; i < section.Count;)
        {
            var series = section[i].Book.Series is { } name ? section.Skip(i).TakeWhile(v => v.Book.Series == name).ToList() : null;
            if (series?.Count >= manner.Spines && !series.Any(v => v.IsThin) && Block.DepthOf(series) <= depth)
            {
                blocks.Add(new(Way.Spine, series));
                i += series.Count;
                continue;
            }
            var pile = section.Skip(i).Take(PileOf).ToList();
            if (++alone >= manner.Piles && pile.Count == PileOf && !pile.Any(v => v.IsThin || v.Book.Series != null) && Block.DepthOf(pile) <= depth)
            {
                // The largest at the bottom.
                blocks.Add(new(Way.Pile, pile.OrderByDescending(v => v.Size.Y).ToList()));
                (alone, i) = (0, i + PileOf);
                continue;
            }
            blocks.Add(new(Way.Cover, [section[i++]]));
        }
        return blocks;
    }

    /// <summary>How many sections go to each storey, so that none is crowded while another is bare.</summary>
    static IReadOnlyList<(int Bays, int Sections)> Storeys(IReadOnlyList<IReadOnlyList<Shelf>> bays, IReadOnlyList<float> needs)
    {
        var sizes = new List<(string Name, int Bays)>();
        foreach (var bay in bays)
            if (sizes.Count > 0 && sizes[^1].Name == bay[0].Storey) sizes[^1] = (sizes[^1].Name, sizes[^1].Bays + 1);
            else sizes.Add((bay[0].Storey, 1));
        (float Worst, IReadOnlyList<int> Cut) best = (float.MaxValue, null);
        Try(0, 0, [], 0);
        return sizes.Zip(best.Cut ?? throw new InvalidOperationException("the library has more storeys than sections, or fewer bookcases"), (s, count) => (s.Bays, count)).ToList();

        void Try(int storey, int from, IReadOnlyList<int> cut, float worst)
        {
            if (worst >= best.Worst) return;
            if (storey == sizes.Count)
            {
                if (from == needs.Count) best = (worst, cut);
                return;
            }
            float load = 0;
            for (int count = 1; from + count <= needs.Count && count <= sizes[storey].Bays; count++)
            {
                load += needs[from + count - 1];
                Try(storey + 1, from + count, [.. cut, count], MathF.Max(worst, load / sizes[storey].Bays));
            }
        }
    }

    /// <summary>Bookcases of each section: one at least, then each next one to the most crowded.</summary>
    static IReadOnlyList<int> Shares(IReadOnlyList<float> needs, int bays)
    {
        var shares = needs.Select(_ => 1).ToArray();
        for (int left = bays - shares.Length; left > 0; left--) shares[Enumerable.Range(0, needs.Count).MaxBy(i => needs[i] / shares[i])]++;
        return shares;
    }

    /// <summary>Which blocks go to which board, in their order and as evenly as they can. Null when they do not fit.</summary>
    static IReadOnlyList<IReadOnlyList<Block>> Spread(IReadOnlyList<Block> blocks, IReadOnlyList<Shelf> boards)
    {
        float even = blocks.Sum(b => b.Width + Gap) / boards.Count;
        // The least crowded way to put the first n blocks on the boards so far, and how many of them the last board takes.
        var (best, last) = (new float[boards.Count + 1, blocks.Count + 1], new int[boards.Count + 1, blocks.Count + 1]);
        for (int n = 1; n <= blocks.Count; n++) best[0, n] = float.PositiveInfinity;
        for (int b = 1; b <= boards.Count; b++)
            for (int n = 0; n <= blocks.Count; n++)
            {
                best[b, n] = float.PositiveInfinity;
                float load = 0;
                for (int taken = 0; taken <= n; taken++)
                {
                    if (taken > 0)
                    {
                        var block = blocks[n - taken];
                        load += block.Width + Gap;
                        if (load - Gap > boards[b - 1].Width - 2 * End || block.Height > boards[b - 1].Height || block.Depth > boards[b - 1].Depth) break;
                    }
                    float cost = best[b - 1, n - taken] + (load - even) * (load - even);
                    if (cost < best[b, n]) (best[b, n], last[b, n]) = (cost, taken);
                }
            }
        if (float.IsInfinity(best[boards.Count, blocks.Count])) return null;
        var loads = new IReadOnlyList<Block>[boards.Count];
        for (int b = boards.Count, n = blocks.Count; b > 0; n -= last[b, n], b--) loads[b - 1] = blocks.Skip(n - last[b, n]).Take(last[b, n]).ToList();
        return loads;
    }

    // ---- On one board

    static IEnumerable<Placed> Lay(Shelf board, IReadOnlyList<Block> blocks)
    {
        // What is left goes between the blocks and at both ends, evenly.
        float gap = (board.Width - blocks.Sum(b => b.Width)) / (blocks.Count + 1), x = -board.Width / 2 + gap;
        foreach (var block in blocks)
        {
            foreach (var placed in block.Way switch { Way.Spine => Spines(board, block, x), Way.Pile => Pile(board, block, x), _ => [Cover(board, block.Volumes[0], x)] }) yield return placed;
            x += block.Width + gap;
        }
    }

    /// <summary>It leans on the back of the bookcase: far back on the low boards, that one looks down on, and hardly on the high ones.</summary>
    static Placed Cover(Shelf board, Volume volume, float x)
    {
        float lean = board.Level switch { 0 => 21, 1 => 16, 2 => 11, _ => 7 };
        var turn = Poses.Facing(Vector3.UnitZ, Vector3.UnitY) * Matrix4x4.CreateRotationX(-lean * Geometry.Degree) * Yaw(volume, 2.5f);
        return Put(board, volume, Way.Cover, turn, (low, high) => new(x + volume.Size.X / 2 - (low.X + high.X) / 2, -.2f - high.Y, -low.Z));
    }

    static IEnumerable<Placed> Spines(Shelf board, Block block, float x)
    {
        // All flush, a finger behind the edge of the board.
        float front = -MathF.Min(board.Depth - 3, block.Volumes.Max(v => v.Size.X) + 3);
        foreach (var volume in block.Volumes)
        {
            float left = x + Leaf / 2;
            yield return Put(board, volume, Way.Spine, Poses.Facing(-Vector3.UnitX, Vector3.UnitY), (low, _) => new(left - low.X, front - low.Y, -low.Z));
            x += volume.Size.Z + Leaf;
        }
    }

    static IEnumerable<Placed> Pile(Shelf board, Block block, float x)
    {
        var (middle, z) = (new Vector2(x + block.Width / 2, -board.Depth / 2), 0f);
        foreach (var volume in block.Volumes)
        {
            float under = z;
            yield return Put(board, volume, Way.Pile, Poses.Facing(-Vector3.UnitX, Vector3.UnitZ) * Yaw(volume, 5), (low, high) => new(middle.X - (low.X + high.X) / 2, middle.Y - (low.Y + high.Y) / 2, under - low.Z));
            z += volume.Size.Z + Leaf;
        }
    }

    /// <summary>Nobody lines up books with a ruler: each has a turn of its own, always the same.</summary>
    static Matrix4x4 Yaw(Volume volume, float most)
    {
        uint hash = volume.Book.Key.Aggregate(2166136261u, (sum, letter) => (sum ^ letter) * 16777619);
        return Matrix4x4.CreateRotationZ((hash % 1000 / 499.5f - 1) * most * Geometry.Degree);
    }

    /// <param name="move">What brings the turned model to its place on the board, from its bounds.</param>
    static Placed Put(Shelf board, Volume volume, Way way, Matrix4x4 turn, Func<Vector3, Vector3, Vector3> move)
    {
        var (low, high) = Solid.Bounds(Corners(volume.Low, volume.High).Select(c => Vector3.Transform(c, turn)));
        return new(volume, board, way, board.Place + Vector3.Transform(move(low, high), board.Pose), turn * board.Pose);
    }

    static IEnumerable<Vector3> Corners(Vector3 low, Vector3 high) =>
        from x in new[] { low.X, high.X } from y in new[] { low.Y, high.Y } from z in new[] { low.Z, high.Z } select new Vector3(x, y, z);
}
