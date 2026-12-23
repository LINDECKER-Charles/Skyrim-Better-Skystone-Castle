using CastleWorks;
using Mutagen.Bethesda.Plugins;

namespace CastleTests;

/// <summary>The catalogue of the Great Library, and what is refused in it.</summary>
public class BooksTests
{
    static Books.Book Book(string key, string section = "a", string series = null, int volume = 0, string id = null) =>
        new(key, key, section, [$"{id ?? Convert.ToHexString([(byte)key[0], (byte)key[^1]]).PadLeft(6, '0')}:Skyrim.esm"], Series: series, Volume: volume);

    static Books.Catalogue Catalogue(params Books.Book[] books) =>
        new(true, [], [new("one", "One"), new("two", "Two")], [new("a", "A", "one"), new("b", "B", "two")], [new("letters", "Letters")], books, [new("letters", "A letter", "00F001:Skyrim.esm")]);

    static readonly Books.Book First = Book("first"), Second = Book("second"), Other = Book("other", "b");

    static void Refuses(string text, Books.Catalogue books, params FormKey[] elsewhere) => Assert.Contains(text, Assert.Throws<InvalidOperationException>(() => books.Checked(elsewhere)).Message);

    [Fact]
    public void The_real_catalogue_passes()
    {
        var books = Books.Read(Uniques.Read());
        Assert.True(books.Items.Length > 600);
        Assert.All(books.Vaults, v => Assert.InRange(books.Items.Count(b => books.VaultOf(b) == v.Key), 1, 120));
        Assert.All(books.Models.Values, m => Assert.All(new[] { m.Solid, m.Glass }, name => Assert.True(File.Exists(Path.Combine(Repository.Meshes, "Books", name + ".json")), name)));
    }

    [Fact]
    public void A_small_one_passes() => Assert.Equal(3, Catalogue(First, Second, Other).Checked().Items.Length);

    [Fact]
    public void A_record_that_has_two_places()
    {
        Refuses($"{First.Records[0]} belongs to first and second", Catalogue(First, Second with { Records = First.Records }, Other));
        Refuses("belongs to first and letters", Catalogue(First with { Records = ["00F001:Skyrim.esm"] }, Second, Other));
        Refuses("is shown in the Deep Armory", Catalogue(First, Second, Other), First.Shown);
    }

    [Fact]
    public void Two_books_that_nobody_could_tell_apart()
    {
        Refuses("two books are named first", Catalogue(First, Second with { Key = "first" }, Other));
        Refuses("first and second are both called first", Catalogue(First, Second with { Name = "first" }, Other));
        Assert.NotNull(Catalogue(First, Second with { Name = "first", Place = "Riften" }, Other).Checked());
    }

    [Fact]
    public void What_leads_nowhere()
    {
        var good = Catalogue(First, Second, Other);
        Refuses("second has no record", Catalogue(First, Second with { Records = [] }, Other));
        Refuses("is in c, which is no section", Catalogue(First, Second with { Section = "c" }, Other));
        Refuses("is kept in three, which is no chest", good with { Sections = [good.Sections[0], good.Sections[1] with { Vault = "three" }] });
        Refuses("is filed under bin, which is no cabinet", good with { Notes = [good.Notes[0] with { Archive = "bin" }] });
    }

    [Fact]
    public void What_is_not_in_order()
    {
        Refuses("the books of a do not follow one another", Catalogue(First, Other, Second));
        Refuses("not in the order of the sections", Catalogue(Other, First));
        Refuses("or a section has none", Catalogue(First, Second));
        var good = Catalogue(First, Second, Other);
        Refuses("the sections of the chest one do not follow one another", good with { Sections = [.. good.Sections, new("c", "C", "one")] });
    }

    [Fact]
    public void A_series_that_is_not_whole()
    {
        var (one, two) = (Book("v1", series: "saga", volume: 1), Book("v2", series: "saga", volume: 2));
        Assert.NotNull(Catalogue(First, one, two, Other).Checked());
        Refuses("the volumes of saga", Catalogue(one, First, two, Other));
        Refuses("the volumes of saga", Catalogue(two, one, Other));
        Refuses("the volumes of saga", Catalogue(one, two with { Volume = 3 }, Other));
    }

    [Fact]
    public void A_doubtful_book_does_not_count()
    {
        Refuses("it must not count", Catalogue(First, Second with { Doubt = "Seen nowhere." }, Other));
        Assert.NotNull(Catalogue(First, Second with { Doubt = "Seen nowhere.", Uncounted = true }, Other).Checked());
        Refuses("may be used up for good", Catalogue(First, Second with { Single = true, Uncounted = true }, Other));
    }

    /// <summary>The game has one copy of each, which goes once it is read: who read it already must still complete the total. Flame Thrall has two.</summary>
    [Fact]
    public void Tomes_that_reading_uses_up_for_good_do_not_count()
    {
        var books = Books.Read(Uniques.Read()).Items;
        Assert.Equal(["0045B0:Dawnguard.esm", "0045B1:Dawnguard.esm", "0045B2:Dawnguard.esm", "0A271C:Skyrim.esm", "0B45F7:Skyrim.esm", "0D2B4E:Skyrim.esm", "0F4997:Skyrim.esm"],
            books.Where(b => b.Single).SelectMany(b => b.Records).Order(StringComparer.Ordinal));
        Assert.All(books.Where(b => b.Single), b => Assert.True(b.Uncounted && b.Doubt != null, b.Key));
        Assert.False(books.Single(b => b.Records.Contains("0A26FA:Skyrim.esm")).Uncounted);
    }
}
