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

    /// <summary>Its bounds, seen from its board: x along it, y to the wall, z up.</summary>
    static (Vector3 Low, Vector3 High) Bounds(BookPacker.Placed placed)
    {
        Assert.True(Matrix4x4.Invert(placed.Shelf.Pose, out var back));
        var (low, high) = (placed.Volume.Low, placed.Volume.High);
        return Solid.Bounds((from x in new[] { low.X, high.X } from y in new[] { low.Y, high.Y } from z in new[] { low.Z, high.Z }
            select Vector3.Transform(Vector3.Transform(new Vector3(x, y, z), placed.Turn) + placed.At - placed.Shelf.Place, back)).ToList());
    }

    static void IsTidy(IReadOnlyList<BookPacker.Placed> placed, int books)
    {
        Assert.Equal(books, placed.Select(p => p.Volume.Book.Key).Distinct().Count());
        Assert.Equal(books, placed.Count);
        foreach (var board in placed.GroupBy(p => p.Shelf))
        {
            var all = board.Select(p => (p.Volume.Book.Key, Box: Bounds(p))).ToList();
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
        var placed = BookPacker.Fill(Room(("hall", 18), ("gallery", 18), ("top", 10)), Volumes(books.Items));
        IsTidy(placed, books.Items.Length);
        // Covers first: that is what a visitor points at.
        Assert.True(placed.Count(p => p.Way == Way.Cover) > books.Items.Length / 2);
        // A bookcase holds one section, and no storey is bare.
        Assert.All(placed.GroupBy(p => p.Shelf.Bay), b => Assert.Single(b.Select(p => p.Volume.Book.Section).Distinct()));
        Assert.Equal(46, placed.Select(p => p.Shelf.Bay).Distinct().Count());
    }

    [Fact]
    public void Books_are_read_from_the_top_left_in_their_order()
    {
        var placed = BookPacker.Fill(Room(("hall", 2)), Volumes(Section("a", 14)));
        IsTidy(placed, 14);
        var read = placed.OrderBy(p => p.Shelf.Bay).ThenByDescending(p => p.Shelf.Level).ThenBy(p => Bounds(p).Low.X).Select(p => p.Volume.Book.Key);
        Assert.Equal(Section("a", 14).Select(b => b.Key), read);
    }

    [Fact]
    public void A_long_series_stands_spine_to_spine_on_one_board()
    {
        var placed = BookPacker.Fill(Room(("hall", 1)), Volumes([.. Section("a", 2), .. Section("a", 6, "saga"), .. Section("a", 2, "pair")]));
        IsTidy(placed, 10);
        var saga = placed.Where(p => p.Volume.Book.Series == "saga").ToList();
        Assert.All(saga, p => Assert.Equal(Way.Spine, p.Way));
        Assert.Single(saga.Select(p => p.Shelf).Distinct());
        Assert.Equal(saga.Select(p => p.Volume.Book.Volume), saga.OrderBy(p => Bounds(p).Low.X).Select(p => p.Volume.Book.Volume));
        // The spine of the model is on -X: it looks out of the bookcase.
        Assert.All(saga, p => Assert.True(Vector3.Dot(Vector3.TransformNormal(-Vector3.UnitX, p.Turn), Vector3.TransformNormal(-Vector3.UnitY, p.Shelf.Pose)) > .99f));
        Assert.All(placed.Except(saga), p => Assert.Equal(Way.Cover, p.Way));
    }

    /// <summary>Nobody could point at a spine as thin as a finger.</summary>
    [Fact]
    public void Journals_never_turn_their_spine()
    {
        var placed = BookPacker.Fill(Room(("hall", 2)), Volumes(Section("a", 6, "diary"), thick: 1.2f));
        IsTidy(placed, 6);
        Assert.All(placed, p => Assert.Equal(Way.Cover, p.Way));
    }

    [Fact]
    public void Books_are_only_larger_where_there_is_room()
    {
        Assert.All(BookPacker.Fill(Room(("hall", 2)), Volumes(Section("a", 10))), p => Assert.Equal(1.25f, p.Volume.Scale));
        var crowded = BookPacker.Fill(Room(("hall", 1)), Volumes(Section("a", 14)));
        IsTidy(crowded, 14);
        Assert.All(crowded, p => Assert.InRange(p.Volume.Scale, 1, 1.1f));
        Assert.Contains(crowded, p => p.Way == Way.Pile);
    }

    [Fact]
    public void Each_section_starts_a_bookcase_and_stays_on_its_storey()
    {
        var placed = BookPacker.Fill(Room(("hall", 3), ("top", 2)), Volumes([.. Section("a", 20), .. Section("b", 9), .. Section("c", 14)]));
        IsTidy(placed, 43);
        Assert.All(placed.GroupBy(p => p.Shelf.Bay), b => Assert.Single(b.Select(p => p.Volume.Book.Section).Distinct()));
        Assert.All(placed.GroupBy(p => p.Volume.Book.Section), s => Assert.Single(s.Select(p => p.Shelf.Storey).Distinct()));
    }

    [Fact]
    public void Too_many_books_are_refused()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => BookPacker.Fill(Room(("hall", 1)), Volumes(Section("a", 90))));
        Assert.Contains("a has 90 books", refused.Message);
        Assert.Throws<InvalidOperationException>(() => BookPacker.Fill(Room(("hall", 1)), Volumes([.. Section("a", 1), .. Section("b", 1)])));
    }

    /// <summary>A new version of the castle must not move a book for nothing: the turn of each one comes from its name.</summary>
    [Fact]
    public void The_same_books_always_stand_the_same_way() =>
        Assert.Equal(BookPacker.Fill(Room(("hall", 2)), Volumes(Section("a", 14))).Select(p => (p.At, p.Turn)), BookPacker.Fill(Room(("hall", 2)), Volumes(Section("a", 14))).Select(p => (p.At, p.Turn)));
}
