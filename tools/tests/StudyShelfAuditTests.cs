using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The register that fills the shelves of the castle, as the works write it: it passes the audit, and a defect in any of it is found.</summary>
public class StudyShelfAuditTests
{
    readonly MiniThemeAudit themed = new();
    readonly SkyrimMod main;

    public StudyShelfAuditTests()
    {
        main = themed.Castle.Main;
        MiniBooks.Write(themed.Castle);
        themed.DeliveredBooks = MiniBooks.Delivered;
        MiniStudy.Write(themed.Castle);
    }

    void Finds(string text) => Assert.True(themed.Problems().Any(p => p.Contains(text)), $"nobody says: {text}\n" + string.Join("\n", themed.Problems()));
    FormList List(uint id) => main.FormLists.Single(l => l.FormKey.ID == id);
    PlacedObject Placed(string name) => main.EnumerateMajorRecords<PlacedObject>().Single(r => r.EditorID == name);

    [Fact]
    public void What_the_works_write_has_no_problem() => Assert.True(themed.Problems().Count == 0, string.Join("\n", themed.Problems()));

    /// <summary>Whoever reads the register sees the work begin: the nearest bookcase, and in it the shelf at the height of the eyes.</summary>
    [Fact]
    public void The_nearest_bookcase_comes_first() =>
        Assert.Equal(new[] { 2, 1, 3, 0, 6, 5, 7, 4 }.Select(MiniStudy.Shelf), List(StudyShelvesWriter.ShelvesId).Items.Select(i => i.FormKey));

    [Fact]
    public void The_shelves_of_the_castle_are_left_alone() => Assert.DoesNotContain(main.EnumerateMajorRecords<IPlacedObjectGetter>(), p => p.Base.FormKey == StudyShelvesWriter.Shelf);

    [Fact]
    public void Papers_are_not_among_the_books()
    {
        var books = List(StudyShelvesWriter.BooksId).Items.Select(i => i.FormKey).ToList();
        Assert.Contains(MiniBooks.Second, books);
        Assert.DoesNotContain(MiniBooks.Letter, books);
    }

    [Fact]
    public void A_shelf_that_is_left_out_is_found()
    {
        List(StudyShelvesWriter.ShelvesId).Items.RemoveAt(3);
        Finds("would never fill");
    }

    [Fact]
    public void A_shelf_listed_twice_is_found()
    {
        List(StudyShelvesWriter.ShelvesId).Items.Add(MiniStudy.Shelf(1).ToLink<ISkyrimMajorRecordGetter>());
        Finds("two hands would fill it at once");
    }

    [Fact]
    public void Something_else_among_the_shelves_is_found()
    {
        List(StudyShelvesWriter.ShelvesId).Items.Add(MiniBooks.Second.ToLink<ISkyrimMajorRecordGetter>());
        Finds("which is no shelf of that room");
    }

    [Fact]
    public void A_wrong_number_of_places_is_found()
    {
        Placed("BSC_StudyShelvesRef").VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptIntProperty>().Single(p => p.Name == "Places").Data++;
        Finds("places on shelves that have 24");
    }

    [Fact]
    public void A_hand_without_its_script_is_found()
    {
        Placed("BSC_StudyHand3").VirtualMachineAdapter = null;
        Finds("a job would stop on it");
    }

    [Fact]
    public void A_hand_listed_twice_is_found()
    {
        var hands = List(StudyShelvesWriter.HandsId);
        hands.Items.Add(hands.Items[0]);
        Finds("BSC_StudyHands has");
    }

    [Fact]
    public void Nobody_to_do_the_work_is_found()
    {
        List(StudyShelvesWriter.HandsId).Items.Clear();
        Finds("nobody fills the shelves");
    }

    [Fact]
    public void A_paper_among_the_books_is_found()
    {
        List(StudyShelvesWriter.BooksId).Items.Add(MiniBooks.Letter.ToLink<ISkyrimMajorRecordGetter>());
        Finds("files as a paper");
    }

    [Fact]
    public void Something_that_is_no_book_is_found()
    {
        List(StudyShelvesWriter.BooksId).Items.Add(MiniBooks.Spell.ToLink<ISkyrimMajorRecordGetter>());
        Finds("which is no book");
    }

    [Fact]
    public void An_empty_list_of_books_is_found()
    {
        List(StudyShelvesWriter.BooksId).Items.Clear();
        Finds("BSC_StudyBooks is empty");
    }

    [Fact]
    public void A_menu_with_other_buttons_is_found()
    {
        main.Messages.Single(m => m.EditorID == "BSC_StudyMenu").MenuButtons.RemoveAt(1);
        Finds("does not have the buttons");
    }

    [Fact]
    public void A_leader_without_its_script_is_found()
    {
        Placed("BSC_StudyShelvesRef").VirtualMachineAdapter = null;
        Finds("does not carry BSC_StudyShelves");
    }

    [Fact]
    public void A_second_register_is_found()
    {
        var register = Placed("BSC_StudyRegisterRef");
        Placed("BSC_StudyHand1").VirtualMachineAdapter = register.VirtualMachineAdapter.DeepCopy();
        Finds("not one");
    }

    [Fact]
    public void A_register_beside_its_lectern_is_found()
    {
        Placed("BSC_StudyRegisterStandRef").Placement.Position += new P3Float(30, 0, 0);
        Finds("does not lie on its lectern");
    }

    [Fact]
    public void A_register_without_its_lectern_is_found()
    {
        Placed("BSC_StudyRegisterStandRef").VirtualMachineAdapter = null;
        Finds("has 0 lecterns that open it");
    }
}

/// <summary>Two bookcases of four shelves with three places each, in the keep.</summary>
static class MiniStudy
{
    static readonly FormKey[] Names = [.. Enumerable.Range(0, 3).Select(i => FormKey.Factory($"{0x0D5B87 + i:X6}:Skyrim.esm"))];

    /// Not the place of a book.
    static readonly FormKey Trigger = FormKey.Factory("0E8500:Skyrim.esm");

    static readonly float[] Heights = [27, 76, 123, 167];

    public static FormKey Shelf(int number) => FormKey.Factory($"{0x000A40 + number:X6}:SkystoneCastle.esp");

    /// <summary>In the masters, before anything reads them.</summary>
    public static void AddShelves(SkyrimMod game, SkyrimMod castle, Cell room)
    {
        game.Containers.Add(new Container(StudyShelvesWriter.Shelf, SkyrimRelease.SkyrimSE) { EditorID = "PlayerBookShelfContainer", Model = new() { File = "shelf.nif" } });
        foreach (var (key, i) in Names.Select((k, i) => (k, i))) game.Keywords.Add(new Keyword(key, SkyrimRelease.SkyrimSE) { EditorID = $"BookShelfBook{i + 1:00}" });
        game.Keywords.Add(new Keyword(Trigger, SkyrimRelease.SkyrimSE) { EditorID = "BookShelfTrigger01" });
        for (int i = 0; i < 8; i++)
        {
            var shelf = new PlacedObject(Shelf(i), SkyrimRelease.SkyrimSE)
            {
                MajorRecordFlagsRaw = (int)PluginBuilder.PersistentFlag, Placement = new() { Position = MiniCastle.Here + new P3Float(i < 4 ? 200 : 500, 0, Heights[i % 4]) },
            };
            shelf.Base.SetTo(StudyShelvesWriter.Shelf);
            foreach (var name in Names.Append(Trigger))
            {
                var link = new LinkedReferences();
                link.KeywordOrReference.SetTo(name);
                link.Reference.SetTo(new FormKey(castle.ModKey, 0x000A60));
                shelf.LinkedReferences.Add(link);
            }
            room.Persistent.Add(shelf);
        }
    }

    public static void Write(MiniCastle castle)
    {
        var at = MiniCastle.Here;
        StudyShelvesWriter.Write(castle.Builder, castle.Builder.CellOf(castle.Keep.FormKey), new("shelves", Lectern.Model.ToString(), [at.X, at.Y, at.Z]), [castle.Keep],
            Enumerable.Range(0, 14).Select(MiniBooks.Record).Append(MiniBooks.Second));
    }
}
