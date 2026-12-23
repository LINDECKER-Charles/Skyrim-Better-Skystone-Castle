using System.Numerics;
using CastleScenery;

namespace CastleWorks;

/// <summary>Puts the books on the boards of the Great Library, as in a library that someone loves: full boards, where covers lean on the back of the bookcase between runs of spines and small
/// piles, and a keepsake holds the books where a gap stays.</summary>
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

        /// <summary>Higher than the eyes: the board itself hides what stands at its back.</summary>
        public bool IsHigh => Level > 2;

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

    /// <summary>A trinket that keeps the books upright. It belongs to no list: nobody can take it.</summary>
    /// <param name="Facing">Degrees that turn its front to the reader.</param>
    public sealed record Keepsake(string Model, Vector3 Low, Vector3 High, float Facing = 0)
    {
        public Vector3 Size => Facing % 180 == 0 ? High - Low : new(High.Y - Low.Y, High.X - Low.X, High.Z - Low.Z);
    }

    /// <param name="Key">Its board, and its number on it.</param>
    public sealed record Kept(string Key, Keepsake Keepsake, Shelf Shelf, Vector3 At, Matrix4x4 Turn);

    public sealed record Filled(IReadOnlyList<Placed> Books, IReadOnlyList<Kept> Keepsakes);

    /// <summary>What stays together on a board.</summary>
    sealed record Block(Way Way, IReadOnlyList<Volume> Volumes, Keepsake Keepsake = null)
    {
        public bool IsRun => Keepsake == null && Way == Way.Spine;

        public float Width => Keepsake != null ? Keepsake.Size.X + 1 : BooksWidth;
        float BooksWidth => Way switch { Way.Spine => Volumes.Sum(v => v.Size.Z + Leaf), Way.Pile => Volumes.Max(v => v.Size.Y) + 2, _ => Volumes[0].Size.X };
        public float Height => Way switch { Way.Pile => Volumes.Sum(v => v.Size.Z + Leaf), _ => Volumes.Max(v => v.Size.Y) + 1 };
        public float Depth => Way switch { Way.Spine or Way.Pile => DepthOf(Volumes), _ => 16 };

        public static float DepthOf(IEnumerable<Volume> volumes) => volumes.Max(v => v.Size.X) + 2;
    }

    /// <summary>Of the books, the largest first: a section takes the first one that fits on its boards. Never less than life size: they must be easy to point at.</summary>
    static readonly float[] Scales = [1.25f, 1.2f, 1.15f, 1.1f, 1.05f, 1];

    /// <summary>Between two books that touch, between two blocks at least, and at each end of a board.</summary>
    const float Leaf = .15f, Gap = 1.6f, End = 1.5f;

    /// <summary>A cover on a high board leaves this much of it in front.</summary>
    const float Edge = 1;

    /// <summary>Series of this many volumes at least always turn their spines, all together.</summary>
    const int LongSeries = 4;

    const int LeastRun = 2, MostRun = 6, LeastPile = 3, MostPile = 4;

    /// <summary>What a board would like to have besides its covers, from one to the next: no two neighbours look alike.</summary>
    static readonly Way[] Rota = [Way.Spine, Way.Pile, Way.Spine, Way.Spine, Way.Pile];

    /// <summary>Gives every book its place.</summary>
    /// <param name="volumes">In the order of the catalogue.</param>
    /// <param name="keepsakes">What may stand where a gap stays.</param>
    /// <param name="free">Bookcases that hold keepsakes alone.</param>
    public static Filled Fill(IReadOnlyList<Shelf> shelves, IReadOnlyList<Volume> volumes, IReadOnlyList<Keepsake> keepsakes = null, IReadOnlySet<string> free = null)
    {
        var (placed, kept) = (new List<Placed>(), new List<Kept>());
        keepsakes ??= [];
        if (volumes.Count == 0) return new(placed, kept);
        // One reads a bookcase from its top.
        var bays = shelves.Where(s => free?.Contains(s.Bay) != true).GroupBy(s => s.Bay).Select(g => (IReadOnlyList<Shelf>)g.OrderByDescending(s => s.Level).ToList()).ToList();
        var sections = volumes.GroupBy(v => v.Book.Section).Select(g => (IReadOnlyList<Volume>)g.ToList()).ToList();
        var needs = sections.Select(Need).ToList();
        int first = 0, section = 0;
        foreach (var storey in Storeys(bays, needs))
        {
            foreach (var (books, count) in sections.Skip(section).Take(storey.Sections).Zip(Shares(needs.GetRange(section, storey.Sections), storey.Bays)))
            {
                var boards = bays.Skip(first).Take(count).SelectMany(b => b).ToList();
                var loads = Scales.Select(scale => Spread([.. books.Select(v => v.At(scale))], boards)).FirstOrDefault(l => l != null)
                    ?? throw new InvalidOperationException($"{books[0].Book.Section} has {books.Count} books for {boards.Sum(b => b.Width):0} units of board: they do not fit, even in piles and with their spines out");
                foreach (var (board, load) in boards.Zip(loads)) Lay(board, Held(board, load, keepsakes), placed, kept);
                first += count;
            }
            section += storey.Sections;
        }
        foreach (var board in shelves.Where(s => free?.Contains(s.Bay) == true)) Lay(board, Shown(board, keepsakes), placed, kept);
        return new(placed, kept);
    }

    /// <summary>Length of board that a section would like: a little more than half of its books with their cover out.</summary>
    static float Need(IReadOnlyList<Volume> section) => section.GroupBy(v => v.Book.Series ?? v.Book.Key)
        .Sum(series => series.Sum(v => v.IsThin ? v.Size.X + Gap : series.Count() >= LongSeries ? v.Size.Z : .6f * (v.Size.X + Gap) + .4f * v.Size.Z));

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

    /// <summary>Which books go to which board, in their order, and how they stand there: the boards as full as they can, each with something else than covers. Null when they do not fit.</summary>
    static IReadOnlyList<IReadOnlyList<Block>> Spread(IReadOnlyList<Volume> books, IReadOnlyList<Shelf> boards)
    {
        var known = new Dictionary<(int, Way, float, float, float, bool), IReadOnlyList<(float Cost, IReadOnlyList<Block> Blocks)>>();
        // The best way to put the first n books on the boards so far, and what the last board holds then.
        var (best, last) = (new float[boards.Count + 1, books.Count + 1], new IReadOnlyList<Block>[boards.Count + 1, books.Count + 1]);
        for (int b = 0; b <= boards.Count; b++) for (int n = 0; n <= books.Count; n++) best[b, n] = float.PositiveInfinity;
        best[0, 0] = 0;
        for (int b = 0; b < boards.Count; b++)
            for (int n = 0; n <= books.Count; n++)
            {
                if (float.IsInfinity(best[b, n])) continue;
                var (board, wish) = (boards[b], Rota[b % Rota.Length]);
                var asked = (n, wish, board.Width, board.Height, board.Depth, board.IsHigh);
                if (!known.TryGetValue(asked, out var ways)) known[asked] = ways = Ways(books, n, board, wish);
                for (int taken = 0; taken < ways.Count; taken++)
                    if (ways[taken].Blocks != null && best[b, n] + ways[taken].Cost < best[b + 1, n + taken]) (best[b + 1, n + taken], last[b + 1, n + taken]) = (best[b, n] + ways[taken].Cost, ways[taken].Blocks);
            }
        if (float.IsInfinity(best[boards.Count, books.Count])) return null;
        var loads = new IReadOnlyList<Block>[boards.Count];
        for (int b = boards.Count, n = books.Count; b > 0; b--) n -= (loads[b - 1] = last[b, n]).Sum(block => block.Volumes.Count);
        return loads;
    }

    /// <summary>The best way to put 0, 1, 2... books on one board, from a given one on.</summary>
    static IReadOnlyList<(float Cost, IReadOnlyList<Block> Blocks)> Ways(IReadOnlyList<Volume> books, int from, Shelf board, Way wish)
    {
        const float Bare = 40, Small = 9, Wide = 28;
        var (ways, blocks) = (new List<(float Cost, IReadOnlyList<Block> Blocks)> { (Bare, []) }, new List<Block>());
        Go(from, board.Width - 2 * End);
        return ways;

        void Go(int at, float left)
        {
            if (at > from)
            {
                while (ways.Count <= at - from) ways.Add((float.PositiveInfinity, null));
                float cost = Cost(left);
                if (cost < ways[at - from].Cost) ways[at - from] = (cost, blocks.ToList());
            }
            foreach (var block in Next(at))
            {
                float rest = left - block.Width - (blocks.Count > 0 ? Gap : 0);
                if (rest < 0 || block.Height > board.Height || block.Depth > board.Depth) continue;
                blocks.Add(block);
                Go(at + block.Volumes.Count, rest);
                blocks.RemoveAt(blocks.Count - 1);
            }
        }

        IEnumerable<Block> Next(int at)
        {
            if (at == books.Count) yield break;
            int series = SeriesFrom(at);
            if (series >= LongSeries && StartsSeries(at))
            {
                var run = new Block(Way.Spine, [.. books.Skip(at).Take(series)]);
                if (!run.Volumes.Any(v => v.IsThin) && run.Width <= board.Width - 2 * End && run.Depth <= board.Depth)
                {
                    yield return run;
                    yield break;
                }
            }
            yield return new(Way.Cover, [books[at]]);
            if (!StartsSeries(at)) yield break;
            var before = blocks.Count > 0 ? blocks[^1] : null;
            for (int count = LeastRun; count <= MostRun && at + count <= books.Count && !books[at + count - 1].IsThin; count++)
            {
                if (books.Skip(at).Take(count).Any(v => v.IsThin) || at + count < books.Count && !StartsSeries(at + count)) continue;
                var volumes = books.Skip(at).Take(count).ToList();
                if (volumes.GroupBy(v => v.Book.Series).Any(g => g.Key != null && g.Count() >= LongSeries)) continue;
                if (before?.IsRun != true) yield return new(Way.Spine, volumes);
                // The largest at the bottom. Never above the eyes: a book that lies there shows nothing but its edge.
                if (!board.IsHigh && count is >= LeastPile and <= MostPile && blocks.All(b => b.Way != Way.Pile)) yield return new(Way.Pile, [.. volumes.OrderByDescending(v => v.Size.Y)]);
            }
        }

        bool StartsSeries(int at) => books[at].Book.Series == null || at == 0 || books[at - 1].Book.Series != books[at].Book.Series;

        int SeriesFrom(int at) => books[at].Book.Series is { } name ? books.Skip(at).TakeWhile(v => v.Book.Series == name).Count() : 1;

        // Air costs the most, then a board with no cover, or with nothing else.
        float Cost(float left)
        {
            // One keepsake fills a gap that is wide enough, two of them hardly do.
            float air = left < Small ? left * left / Small / Small : .7f + (left - Small) * .04f + MathF.Max(0, left - Wide) * .3f, covers = blocks.Count(b => b.Way == Way.Cover);
            float cost = air + (covers == 0 ? 1.5f : 0) + (blocks.Sum(b => b.Volumes.Count) < 3 ? .8f : 0) + (blocks.All(b => b.Way != wish) ? .7f : 0) + (covers == blocks.Count ? 2 : 0);
            foreach (var block in blocks.Where(b => b.Way != Way.Cover && b.Volumes[0].Book.Series == null)) cost += .14f * block.Volumes.Count;
            return cost + Hash(string.Join(' ', blocks.Select(b => $"{b.Way}{b.Volumes[0].Book.Key}"))) % 100 * .002f;
        }
    }

    // ---- On one board

    /// <summary>Puts a keepsake where a gap would stay: against the spines, that would fall over without it, or at one end.</summary>
    static IReadOnlyList<Block> Held(Shelf board, IReadOnlyList<Block> blocks, IReadOnlyList<Keepsake> keepsakes)
    {
        var all = blocks.ToList();
        for (int n = 0; n < 2; n++)
        {
            // Some air stays around each block.
            float left = board.Width - 2 * End - all.Sum(b => b.Width + Gap) - Gap;
            if (Choose(board, n, left, keepsakes, all) is not { } chosen) break;
            uint side = Hash(board.Key + n) % 2;
            int run = all.FindIndex(b => b.IsRun);
            all.Insert(run >= 0 && n == 0 ? run + (run == 0 ? 0 : run == all.Count - 1 ? 1 : (int)side) : side == 0 ? 0 : all.Count, new(Way.Cover, [], chosen));
        }
        return all;
    }

    /// <summary>A board of keepsakes alone.</summary>
    static IReadOnlyList<Block> Shown(Shelf board, IReadOnlyList<Keepsake> keepsakes)
    {
        const float Air = 9;
        var all = new List<Block>();
        while (Choose(board, all.Count, board.Width - all.Sum(b => b.Width + Air) - 2 * Air, keepsakes, all) is { } chosen) all.Add(new(Way.Cover, [], chosen));
        return all;
    }

    /// <summary>One of the largest that go in, always the same one, and none twice on a board.</summary>
    static Keepsake Choose(Shelf board, int number, float width, IReadOnlyList<Keepsake> keepsakes, IReadOnlyList<Block> there)
    {
        var fit = keepsakes.Where(k => k.Size.X + 1 <= width && k.Size.Y + 2 <= board.Depth && k.Size.Z < board.Height && there.All(b => b.Keepsake != k)).OrderByDescending(k => k.Size.X).ToList();
        fit = fit.Where(k => k.Size.X >= fit[0].Size.X * .6f).ToList();
        return fit.Count == 0 ? null : fit[(int)(Hash($"{board.Key}/{number}") % fit.Count)];
    }

    static void Lay(Shelf board, IReadOnlyList<Block> blocks, List<Placed> books, List<Kept> kept)
    {
        // What is left goes between the blocks, and at both ends.
        float gap = (board.Width - 2 * End - blocks.Sum(b => b.Width)) / (blocks.Count + 1), x = -board.Width / 2 + End + gap;
        int number = 0;
        foreach (var block in blocks)
        {
            if (block.Keepsake is { } keepsake) kept.Add(Stand(board, keepsake, $"{board.Key}:{number++}", x));
            else books.AddRange(block.Way switch { Way.Spine => Spines(board, block, x), Way.Pile => Pile(board, block, x), _ => [Cover(board, block.Volumes[0], x)] });
            x += block.Width + gap;
        }
    }

    static Kept Stand(Shelf board, Keepsake keepsake, string key, float x)
    {
        var turn = Matrix4x4.CreateRotationZ(keepsake.Facing * Geometry.Degree);
        var (low, high) = Solid.Bounds(Corners(keepsake.Low, keepsake.High).Select(c => Vector3.Transform(c, turn)));
        var at = new Vector3(x + .5f - low.X, -board.Depth / 2 - (low.Y + high.Y) / 2, -low.Z);
        return new(key, keepsake, board, board.Place + Vector3.Transform(at, board.Pose), turn * board.Pose);
    }

    /// <summary>It leans on the back of the bookcase: far back on the low boards, that one looks down on. On the high ones it hardly leans, and stands at the edge.</summary>
    static Placed Cover(Shelf board, Volume volume, float x)
    {
        float lean = board.Level switch { 0 => 21, 1 => 16, 2 => 11, _ => 7 };
        var turn = Poses.Facing(Vector3.UnitZ, Vector3.UnitY) * Matrix4x4.CreateRotationX(-lean * Geometry.Degree) * Yaw(volume, 2.5f);
        return Put(board, volume, Way.Cover, turn, (low, high) => new(x + volume.Size.X / 2 - (low.X + high.X) / 2, board.IsHigh ? Edge - board.Depth - low.Y : -.2f - high.Y, -low.Z));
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
    static Matrix4x4 Yaw(Volume volume, float most) => Matrix4x4.CreateRotationZ((Hash(volume.Book.Key) % 1000 / 499.5f - 1) * most * Geometry.Degree);

    static uint Hash(string text) => text.Aggregate(2166136261u, (sum, letter) => (sum ^ letter) * 16777619);

    /// <param name="move">What brings the turned model to its place on the board, from its bounds.</param>
    static Placed Put(Shelf board, Volume volume, Way way, Matrix4x4 turn, Func<Vector3, Vector3, Vector3> move)
    {
        var (low, high) = Solid.Bounds(Corners(volume.Low, volume.High).Select(c => Vector3.Transform(c, turn)));
        return new(volume, board, way, board.Place + Vector3.Transform(move(low, high), board.Pose), turn * board.Pose);
    }

    static IEnumerable<Vector3> Corners(Vector3 low, Vector3 high) =>
        from x in new[] { low.X, high.X } from y in new[] { low.Y, high.Y } from z in new[] { low.Z, high.Z } select new Vector3(x, y, z);
}
