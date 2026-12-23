using System.Numerics;
using CastleScenery;
using CastleWorks;
using Shelf = CastleWorks.BookPacker.Shelf;
using Way = CastleWorks.BookPacker.Way;

namespace CastleTests;

/// <summary>The books share the boards of the Great Library: each one is on a board, whole, apart from the others, in the order of the catalogue, and nothing stands in front of it.</summary>
public class BookPackerTests
{
    const float Width = 85, Depth = 27.1f, Height = 48.2f;

    /// <summary>The bookcases of the room, storey by storey: they look every way.</summary>
    static IReadOnlyList<Shelf> Room(params (string Storey, int Bays)[] storeys) =>
        [.. from storey in storeys from bay in Enumerable.Range(0, storey.Bays) from level in Enumerable.Range(0, 4)
            select new Shelf($"{storey.Storey}:{bay}:{level}", $"{storey.Storey}:{bay}", level, [200 * bay, 300, 20 + 55 * level], [0, 0, 90 * (bay % 4)], Width, Height, Depth)];

    static IReadOnlyList<BookPacker.Volume> Volumes(IEnumerable<Books.Book> books, float thick = 4.4f) => books.Select(b => new BookPacker.Volume(b, new(-9.5f, -13, 0), new(9.5f, 13, thick))).ToList();

    static IEnumerable<Books.Book> Section(string name, int count, string series = null) =>
        Enumerable.Range(1, count).Select(i => new Books.Book($"{name}{series}{i}", $"{name} {series} {i}", name, [$"{i:X6}:Skyrim.esm"], Series: series, Volume: series == null ? 0 : i));

    static readonly IReadOnlyList<BookPacker.Keepsake> Keepsakes = [new("Skull", new(-7, -9, 0), new(7, 9, 15)), new("Inkwell", new(-3.5f, -3.5f, 0), new(3.5f, 3.5f, 8)), new("Lamp", new(-10, -10, 0), new(10, 10, 31)), new("Tower", new(-6, -6, 0), new(6, 6, 90))];

    static IReadOnlyList<BookPacker.Placed> Fill(IReadOnlyList<Shelf> shelves, IReadOnlyList<BookPacker.Volume> volumes) => BookPacker.Fill(shelves, volumes).Books;

    /// <summary>Its bounds, seen from its board: x along it, y to the wall, z up.</summary>
    static (Vector3 Low, Vector3 High) Bounds(BookPacker.Placed placed) => Bounds(placed.Shelf, placed.Volume.Low, placed.Volume.High, placed.At, placed.Turn);

    static (Vector3 Low, Vector3 High) Bounds(Shelf shelf, Vector3 low, Vector3 high, Vector3 at, Matrix4x4 turn)
    {
        Assert.True(Matrix4x4.Invert(shelf.Pose, out var back));
        return Solid.Bounds((from x in new[] { low.X, high.X } from y in new[] { low.Y, high.Y } from z in new[] { low.Z, high.Z }
            select Vector3.Transform(Vector3.Transform(new Vector3(x, y, z), turn) + at - shelf.Place, back)).ToList());
    }

    static void IsTidy(IReadOnlyList<BookPacker.Placed> placed, int books, IReadOnlyList<BookPacker.Kept> kept = null)
    {
        Assert.Equal(books, placed.Select(p => p.Volume.Book.Key).Distinct().Count());
        Assert.Equal(books, placed.Count);
        var things = placed.Select(p => (p.Shelf, p.Volume.Book.Key, Box: Bounds(p))).Concat((kept ?? []).Select(k => (k.Shelf, k.Key, Box: Bounds(k.Shelf, k.Keepsake.Low, k.Keepsake.High, k.At, k.Turn))));
        foreach (var board in things.GroupBy(t => t.Shelf))
        {
            var all = board.Select(t => (t.Key, t.Box)).ToList();
            foreach (var (key, (low, high)) in all)
                Assert.True(low.X >= -Width / 2 && high.X <= Width / 2 && low.Y >= -Depth && high.Y <= 0 && low.Z >= -.01f && high.Z <= Height, $"{key} leaves its board: {low} {high}");
            for (int i = 0; i < all.Count; i++)
                for (int j = 0; j < i; j++)
                {
                    var (a, b) = (all[i].Box, all[j].Box);
                    bool beside = a.High.X <= b.Low.X || b.High.X <= a.Low.X, above = a.High.Z <= b.Low.Z || b.High.Z <= a.Low.Z;
                    Assert.True(beside || above, $"{all[i].Key} and {all[j].Key} hide each other");
                }
        }
    }

    /// <summary>The whole catalogue in a room like the one of the castle: 46 bookcases on three storeys.</summary>
    [Fact]
    public void Every_book_of_the_catalogue_has_a_board()
    {
        var books = Books.Read(Uniques.Read());
        var filled = BookPacker.Fill(Room(("hall", 14), ("gallery", 14), ("top", 8)), Volumes(books.Items), Keepsakes);
        var placed = filled.Books;
        IsTidy(placed, books.Items.Length, filled.Keepsakes);
        // About half of them show their cover: that is what a visitor points at.
        Assert.True(placed.Count(p => p.Way == Way.Cover) > .45f * books.Items.Length);
        // A bookcase holds one section, and no storey is bare.
        Assert.All(placed.GroupBy(p => p.Shelf.Bay), b => Assert.Single(b.Select(p => p.Volume.Book.Section).Distinct()));
        Assert.Equal(36, placed.Select(p => p.Shelf.Bay).Distinct().Count());
        // Full boards, and hardly one with covers alone.
        var boards = placed.GroupBy(p => p.Shelf).ToList();
        Assert.Equal(4 * 36, boards.Count);
        Assert.True(boards.Count(b => b.Any(p => p.Way != Way.Cover)) > .6f * boards.Count);
        Assert.All(boards, b => Assert.True(Widest(b.Select(Bounds).Concat(filled.Keepsakes.Where(k => k.Shelf == b.Key).Select(k => Bounds(k.Shelf, k.Keepsake.Low, k.Keepsake.High, k.At, k.Turn)))) <= 12, $"{b.Key.Key} has a hole"));
    }

    /// <summary>The widest hole of a board, its two ends included.</summary>
    static float Widest(IEnumerable<(Vector3 Low, Vector3 High)> things)
    {
        float reached = -Width / 2, widest = 0;
        foreach (var (low, high) in things.OrderBy(t => t.Low.X)) (widest, reached) = (MathF.Max(widest, low.X - reached), MathF.Max(reached, high.X));
        return MathF.Max(widest, Width / 2 - reached);
    }

    /// <summary>Only the books of a pile share a place along the board.</summary>
    [Fact]
    public void Books_are_read_from_the_top_left_in_their_order()
    {
        var placed = Fill(Room(("hall", 2)), Volumes(Section("a", 40)));
        IsTidy(placed, 40);
        var order = Section("a", 40).Select(b => b.Key).ToList();
        var blocks = placed.GroupBy(p => (p.Shelf, X: p.Way == Way.Pile ? 0 : Bounds(p).Low.X, p.Way == Way.Pile))
            .OrderBy(b => b.Key.Shelf.Bay).ThenByDescending(b => b.Key.Shelf.Level).ThenBy(b => b.Min(p => Bounds(p).Low.X)).Select(b => b.Select(p => order.IndexOf(p.Volume.Book.Key)).Order());
        Assert.Equal(Enumerable.Range(0, 40), blocks.SelectMany(b => b));
        Assert.Contains(placed, p => p.Way == Way.Pile);
        Assert.Contains(placed, p => p.Way == Way.Spine);
    }

    /// <summary>The top board is higher than the eyes: whatever is at its back hides behind its edge.</summary>
    [Fact]
    public void Books_stand_at_the_front_of_a_board_above_the_eyes()
    {
        var placed = Fill(Room(("hall", 6)), Volumes(Section("a", 90)));
        IsTidy(placed, 90);
        var high = placed.Where(p => p.Shelf.Level == 3).ToList();
        Assert.Equal([Way.Cover, Way.Spine], high.Select(p => p.Way).Distinct().Order());
        Assert.All(high.Where(p => p.Way == Way.Cover), p => Assert.InRange(Bounds(p).Low.Y, -Depth, -Depth + 2));
        Assert.Contains(placed, p => p.Way == Way.Pile);
        Assert.All(placed.Where(p => p.Way == Way.Cover && p.Shelf.Level < 3), p => Assert.InRange(Bounds(p).High.Y, -.5f, 0));
    }

    /// <summary>A gap that no book fills gets a trinket, that fits under the next board, and no two of a kind on one board.</summary>
    [Fact]
    public void A_keepsake_holds_the_books_where_a_gap_stays()
    {
        var filled = BookPacker.Fill(Room(("hall", 2)), Volumes(Section("a", 20)), Keepsakes);
        IsTidy(filled.Books, 20, filled.Keepsakes);
        Assert.NotEmpty(filled.Keepsakes);
        Assert.DoesNotContain(filled.Keepsakes, k => k.Keepsake.Model == "Tower");
        Assert.All(filled.Keepsakes.GroupBy(k => k.Shelf), b => Assert.Equal(b.Count(), b.Select(k => k.Keepsake).Distinct().Count()));
        Assert.Equal(filled.Keepsakes.Count, filled.Keepsakes.Select(k => k.Key).Distinct().Count());
    }

    [Fact]
    public void A_free_bookcase_holds_keepsakes_alone()
    {
        var filled = BookPacker.Fill(Room(("hall", 3)), Volumes(Section("a", 40)), Keepsakes, new HashSet<string> { "hall:1" });
        IsTidy(filled.Books, 40, filled.Keepsakes);
        Assert.DoesNotContain(filled.Books, p => p.Shelf.Bay == "hall:1");
        Assert.Equal(4, filled.Keepsakes.Where(k => k.Shelf.Bay == "hall:1").Select(k => k.Shelf).Distinct().Count());
    }

    [Fact]
    public void A_long_series_stands_spine_to_spine_on_one_board()
    {
        var placed = Fill(Room(("hall", 1)), Volumes([.. Section("a", 2), .. Section("a", 6, "saga"), .. Section("a", 2, "pair")]));
        IsTidy(placed, 10);
        var saga = placed.Where(p => p.Volume.Book.Series == "saga").ToList();
        Assert.All(saga, p => Assert.Equal(Way.Spine, p.Way));
        Assert.Single(saga.Select(p => p.Shelf).Distinct());
        Assert.Equal(saga.Select(p => p.Volume.Book.Volume), saga.OrderBy(p => Bounds(p).Low.X).Select(p => p.Volume.Book.Volume));
        // The spine of the model is on -X: it looks out of the bookcase.
        Assert.All(saga, p => Assert.True(Vector3.Dot(Vector3.TransformNormal(-Vector3.UnitX, p.Turn), Vector3.TransformNormal(-Vector3.UnitY, p.Shelf.Pose)) > .99f));
    }

    /// <summary>Nobody could point at a spine as thin as a finger.</summary>
    [Fact]
    public void Journals_never_turn_their_spine()
    {
        var placed = Fill(Room(("hall", 2)), Volumes(Section("a", 6, "diary"), thick: 1.2f));
        IsTidy(placed, 6);
        Assert.All(placed, p => Assert.Equal(Way.Cover, p.Way));
    }

    [Fact]
    public void Books_are_only_larger_where_there_is_room()
    {
        Assert.All(Fill(Room(("hall", 2)), Volumes(Section("a", 10))), p => Assert.Equal(1.25f, p.Volume.Scale));
        var crowded = Fill(Room(("hall", 1)), Volumes(Section("a", 52)));
        IsTidy(crowded, 52);
        Assert.All(crowded, p => Assert.InRange(p.Volume.Scale, 1, 1.2f));
    }

    [Fact]
    public void Each_section_starts_a_bookcase_and_stays_on_its_storey()
    {
        var placed = Fill(Room(("hall", 3), ("top", 2)), Volumes([.. Section("a", 20), .. Section("b", 9), .. Section("c", 14)]));
        IsTidy(placed, 43);
        Assert.All(placed.GroupBy(p => p.Shelf.Bay), b => Assert.Single(b.Select(p => p.Volume.Book.Section).Distinct()));
        Assert.All(placed.GroupBy(p => p.Volume.Book.Section), s => Assert.Single(s.Select(p => p.Shelf.Storey).Distinct()));
    }

    [Fact]
    public void Too_many_books_are_refused()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => Fill(Room(("hall", 1)), Volumes(Section("a", 90))));
        Assert.Contains("a has 90 books", refused.Message);
        Assert.Throws<InvalidOperationException>(() => Fill(Room(("hall", 1)), Volumes([.. Section("a", 1), .. Section("b", 1)])));
    }

    /// <summary>A new version of the castle must not move a book for nothing: the turn of each one comes from its name.</summary>
    [Fact]
    public void The_same_books_always_stand_the_same_way() =>
        Assert.Equal(Fill(Room(("hall", 2)), Volumes(Section("a", 14))).Select(p => (p.At, p.Turn)), Fill(Room(("hall", 2)), Volumes(Section("a", 14))).Select(p => (p.At, p.Turn)));
}
