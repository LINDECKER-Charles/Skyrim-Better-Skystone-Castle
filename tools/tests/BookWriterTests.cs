using System.Numerics;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What the works write for the Great Library passes the audit, and a defect in any of it is found.</summary>
public class BookWriterTests
{
    readonly MiniThemeAudit themed = new();
    readonly SkyrimMod main;

    public BookWriterTests()
    {
        main = themed.Castle.Main;
        MiniBooks.Write(themed.Castle);
        themed.DeliveredBooks = MiniBooks.Delivered;
    }

    IReadOnlyList<string> Problems() => themed.Problems();
    void Finds(string text) => Assert.True(Problems().Any(p => p.Contains(text)), $"nobody says: {text}\n" + string.Join("\n", Problems()));
    FormList List(string name) => main.FormLists.Single(l => l.EditorID == name);
    PlacedObject Placed(string name) => main.EnumerateMajorRecords<PlacedObject>().Single(r => r.EditorID == name);
    Mutagen.Bethesda.Skyrim.Activator Base(string name) => main.Activators.Single(a => a.EditorID == name);
    PlacedObject Shelved(string name) => main.EnumerateMajorRecords<PlacedObject>().Single(r => r.Base.FormKey == Base(name).FormKey);

    [Fact]
    public void What_the_works_write_has_no_problem() => Assert.True(Problems().Count == 0, string.Join("\n", Problems()));

    [Fact]
    public void Off_it_writes_nothing()
    {
        var off = new MiniThemeAudit();
        MiniBooks.Write(off.Castle, enabled: false);
        Assert.Empty(off.Problems());
        Assert.DoesNotContain(off.Castle.Main.EnumerateMajorRecords(), r => r.EditorID?.StartsWith("BSC_Library") == true);
    }

    /// A save made with 0.3.0 has it over the edge of its desk.
    [Fact]
    public void An_older_save_gets_the_register_back_on_its_desk()
    {
        var register = Placed("BSC_LibraryRegister");
        Assert.Equal(new[] { "BSC_LibraryRegister", "BSC_Fixture" }, register.VirtualMachineAdapter.Scripts.Select(s => s.Name));
        var link = Assert.Single(register.LinkedReferences);
        Assert.True(link.KeywordOrReference.IsNull);
        var spot = main.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey == link.Reference.FormKey);
        Assert.Equal((register.Placement.Position, register.Placement.Rotation), (spot.Placement.Position, spot.Placement.Rotation));
    }

    [Fact]
    public void Each_title_is_followed_by_its_versions()
    {
        var titles = List("BSC_Library_One_Titles").Items.Select(i => i.FormKey).ToList();
        Assert.Equal([Shelved("BSC_Library_Book0").FormKey, MiniBooks.Record(0), MiniBooks.Second, Shelved("BSC_Library_Book1").FormKey, MiniBooks.Record(1)], titles.Take(5));
        Assert.Equal([Shelved("BSC_Library_Book1").FormKey], List("BSC_Library_One_Uncounted").Items.Select(i => i.FormKey));
    }

    [Fact]
    public void A_place_shows_the_book_or_its_glass()
    {
        var (book, glass) = (Shelved("BSC_Library_Book0"), Shelved("BSC_Library_Book0Place"));
        Assert.Equal((book.FormKey, EnableParent.Flag.SetEnableStateToOppositeOfParent), (glass.EnableParent.Reference.FormKey, glass.EnableParent.Flags));
        Assert.Equal((book.Placement.Position, book.Placement.Rotation, book.Scale), (glass.Placement.Position, glass.Placement.Rotation, glass.Scale));
        Assert.Equal(("Read", "Place"), (Base("BSC_Library_Book0").ActivateTextOverride.String, Base("BSC_Library_Book0Place").ActivateTextOverride.String));
    }

    /// <summary>Opening it would learn the spell and use it up.</summary>
    [Fact]
    public void A_spell_tome_stays_closed()
    {
        Assert.Equal("Take", Base("BSC_Library_Book12").ActivateTextOverride.String);
        MiniCastle.Property<ScriptBoolProperty>(Base("BSC_Library_Book12"), "IsTome").Data = false;
        Finds("BSC_Library_Book12 teaches a spell, and opening it from its shelf uses it up");
    }

    [Fact]
    public void What_a_quest_marks_is_guarded_by_it()
    {
        Assert.Equal([MiniBooks.Record(2)], List("BSC_LibraryQuestItems").Items.Skip(1).Select(i => i.FormKey));
        List("BSC_LibraryQuestItems").Items.Clear();
        Finds("the register would take it");
    }

    /// <summary>A line is only said to who carries it. What is said to someone else, or to who does not have it, keeps nothing on the player.</summary>
    [Fact]
    public void What_a_quest_looks_for_is_guarded_by_it()
    {
        var guarded = List("BSC_LibraryCountedQuestItems").Items.Select(i => i.FormKey).ToList();
        Assert.Equal([MiniBooks.Record(3), MiniBooks.Letter], guarded.Skip(1));
        Assert.Equal([MiniCastle.OtherQuest], main.FormLists.Single(l => l.FormKey == guarded[0]).Items.Select(i => i.FormKey));
        List("BSC_LibraryCountedQuestItems").Items.RemoveAt(1);
        Finds($"{MiniBooks.Record(3)} is looked for on the player by {MiniCastle.OtherQuest}");
    }

    [Fact]
    public void The_place_of_a_tome_that_was_used_up_says_so() =>
        Assert.Contains("used it up", main.Messages.Single(m => m.EditorID == "BSC_LibrarySingle").Description.String);

    /// <summary>What a save holds in a chest would lie there for ever.</summary>
    [Fact]
    public void A_delivered_book_that_changes_chest()
    {
        var moved = MiniBooks.Delivered.ToDictionary(d => d.Key, d => d.Value.Where(r => r != MiniBooks.Record(0)).ToArray());
        moved["vault:two"] = [.. moved["vault:two"], MiniBooks.Record(0)];
        themed.DeliveredBooks = moved;
        Finds($"{MiniBooks.Record(0)} was delivered in BSC_Library_VaultTwoChest, and goes to BSC_Library_VaultOneChest now");
        moved["vault:two"] = [.. moved["vault:two"], MiniBooks.Record(99)];
        Finds($"{MiniBooks.Record(99)} was delivered in BSC_Library_VaultTwoChest, and goes to no place now");
        themed.DeliveredBooks = MiniBooks.Delivered.Where(d => d.Key != "archive:letters").ToDictionary();
        Finds($"{MiniBooks.Letter} goes to BSC_Library_ArchiveLettersChest, and deliveredbooks.json does not say so");
    }

    [Fact]
    public void A_record_that_the_scripts_would_not_find()
    {
        List("BSC_LibraryRoutes").EditorID = "BSC_Else";
        Finds("BSC_LibraryRoutes is not where BSC_Library looks for it");
    }

    [Fact]
    public void A_chest_that_nobody_counts()
    {
        List("BSC_LibraryVaults").Items.RemoveAt(0);
        Finds("BSC_LibraryVaults lists 1 chests");
    }

    [Fact]
    public void A_version_without_a_way_to_its_shelf()
    {
        List("BSC_Library_One_Titles").Items.RemoveAt(2);
        Finds("does not send to BSC_Library_VaultOneChest what its shelves show");
    }

    [Fact]
    public void A_title_that_nothing_fills()
    {
        List("BSC_Library_One_Titles").Items.RemoveAt(4);
        Finds("nothing fills the place of BSC_Library_Book1");
    }

    [Fact]
    public void A_book_with_two_places()
    {
        List("BSC_Library_One_Titles").Items.Add(MiniBooks.Record(0).ToLink<ISkyrimMajorRecordGetter>());
        Finds($"{MiniBooks.Record(0)} has two places");
    }

    [Fact]
    public void A_paper_that_is_on_a_shelf_too()
    {
        List("BSC_LibraryRoutes").Items.Add(MiniBooks.Record(0).ToLink<ISkyrimMajorRecordGetter>());
        Finds($"{MiniBooks.Record(0)} has two places");
        Finds("lists " + MiniBooks.Record(0) + " twice");
    }

    [Fact]
    public void What_is_no_book()
    {
        List("BSC_LibraryRoutes").Items.Add(MiniUniques.Rock.ToLink<ISkyrimMajorRecordGetter>());
        Finds($"{MiniUniques.Rock} is no book");
    }

    [Fact]
    public void A_section_that_starts_nowhere()
    {
        List("BSC_Library_One_Firsts").Items.RemoveAt(0);
        Finds("its first book opens no section");
        List("BSC_Library_One_Firsts").Items.Add(MiniBooks.Record(0).ToLink<ISkyrimMajorRecordGetter>());
        Finds("is no book of its shelves");
    }

    [Fact]
    public void A_book_that_shows_before_it_is_there()
    {
        Shelved("BSC_Library_Book0").MajorRecordFlagsRaw &= ~0x800;
        Finds("BSC_Library_Book0 must be persistent and hidden");
    }

    [Fact]
    public void A_book_of_another_chest()
    {
        MiniCastle.Give(Base("BSC_Library_Book0"), "Vault", Placed("BSC_Library_VaultTwoChest").FormKey);
        MiniCastle.Give(Base("BSC_Library_Book1Place"), "Vault", Placed("BSC_Library_VaultTwoChest").FormKey);
        Finds("BSC_Library_Book0 does not answer to BSC_Library_VaultOneChest");
        Finds("the glass of BSC_Library_Book1 does not answer to BSC_Library_VaultOneChest");
    }

    /// <summary>The model of the game falls off the shelf, and opens by itself.</summary>
    [Fact]
    public void A_book_with_the_model_of_the_game()
    {
        Base("BSC_Library_Book0").Model.File = "book0.nif";
        Base("BSC_Library_Book1Place").Model.File = @"BSC\Books\Solid0.nif";
        Finds("BSC_Library_Book0 is not one of the books of assets/meshes/BSC/Books");
        Finds("the glass of BSC_Library_Book1 is not one of assets/meshes/BSC/Books");
    }

    [Fact]
    public void Glass_that_stays_with_its_book()
    {
        Shelved("BSC_Library_Book0Place").EnableParent.Flags = 0;
        Finds("the glass of BSC_Library_Book0 does not go when the book comes");
        MiniCastle.Give(Base("BSC_Library_Book1Place"), "Shelved", MiniBooks.Record(0));
        Finds("BSC_Library_Book1 has 0 pieces of glass in its place");
        Finds("which stands on no shelf");
    }

    [Fact]
    public void Glass_that_stands_elsewhere()
    {
        var glass = Shelved("BSC_Library_Book0Place");
        glass.Placement.Position = new(glass.Placement.Position.X + 5, glass.Placement.Position.Y, glass.Placement.Position.Z);
        Finds("the glass of BSC_Library_Book0 stands elsewhere than the book");
    }

    [Fact]
    public void Two_books_in_one_place()
    {
        var (book, other) = (Shelved("BSC_Library_Book0"), Shelved("BSC_Library_Book1"));
        book.Placement.Position = new(other.Placement.Position.X + 3, other.Placement.Position.Y, other.Placement.Position.Z);
        book.Placement.Rotation = other.Placement.Rotation;
        Finds("stand in each other");
    }

    [Fact]
    public void A_keepsake_in_front_of_a_book()
    {
        var keepsake = main.EnumerateMajorRecords<PlacedObject>().First(p => p.Base.FormKey == main.Statics.Single(s => s.EditorID == "BSC_Library_KeepsakeSkull").FormKey);
        keepsake.Placement.Position = Shelved("BSC_Library_Book1").Placement.Position;
        Finds("BSC_Library_Book1 and BSC_Library_KeepsakeSkull stand in each other");
    }

    [Fact]
    public void A_register_that_tells_other_numbers()
    {
        var page = main.Messages.Single(m => m.EditorID == "BSC_LibraryBooksPage");
        page.Description = page.Description.String.Replace("of 1", "of 7");
        Finds("the register speaks of 7");
        var last = main.Messages.Single(m => m.EditorID == "BSC_LibraryTomesPage");
        last.Description = last.Description.String[..last.Description.String.IndexOf("Papers")];
        Finds("the last page of the register tells its sections, then the papers");
    }

    /// <summary>The script only hears the number of the button.</summary>
    [Theory, InlineData("BSC_LibraryMenu", "Menu"), InlineData("BSC_LibraryMore", "MoreMenu")]
    public void A_register_whose_buttons_moved(string record, string menu)
    {
        var buttons = main.Messages.Single(m => m.EditorID == record).MenuButtons;
        Assert.Equal("Leave", buttons[^1].Text.String);
        buttons.Reverse(0, 2);
        Finds($"BSC_LibraryRegister.{menu} shows ");
        buttons.Clear();
        Finds($"BSC_LibraryRegister.{menu} shows no button");
    }

    /// <summary>In a corner of the screen, for two seconds: what is longer needs a box.</summary>
    [Fact]
    public void What_the_library_says_in_passing_is_short() =>
        Assert.All(main.Messages.Where(m => m.EditorID.StartsWith("BSC_Library") && m.MenuButtons.Count == 0), m => Assert.InRange(m.Description.String.Length, 1, 130));

    [Fact]
    public void A_register_that_does_not_know_the_crafting_wing()
    {
        List("BSC_LibraryWorkshopTomes").Items.RemoveAt(5);
        Finds("the register does not look at BSC_BinTomesOther");
        List("BSC_LibraryWorkshopTomes").Items.Add(MiniBooks.Record(0).ToLink<ISkyrimMajorRecordGetter>());
        Finds($"the register looks for books in {MiniBooks.Record(0)}");
        List("BSC_LibraryWorkshop").Items.Clear();
        Finds("the register brings nothing from the crafting wing");
        Placed("BSC_LibraryRegister").VirtualMachineAdapter = null;
        Finds("the library has 0 registers");
    }

    /// <summary>The Deep Armory shows a book: the return hands it back.</summary>
    [Fact]
    public void A_book_of_the_deep_armory_is_handed_back()
    {
        Assert.Equal(MiniBooks.Unique, List("BSC_LibraryRoutes").Items[0].FormKey);
        List("BSC_LibraryRoutes").Items.RemoveAt(0);
        Finds($"{MiniBooks.Unique} is shown in the Deep Armory");
    }

    [Fact]
    public void A_catalogue_that_the_register_cannot_tell()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => MiniBooks.Write(new MiniThemeAudit().Castle, sections: 12));
        Assert.Contains("the register and its script tell 13 sections", refused.Message);
    }
}

/// <summary>Fourteen books of the small game in thirteen bookcases of the hall of the small castle, in two chests, a cabinet of two papers, and a book that the Deep Armory shows.</summary>
static class MiniBooks
{
    public static FormKey Record(int number) => FormKey.Factory($"{0x000B00 + number:X6}:Skyrim.esm");
    public static readonly FormKey Second = Record(0x20), Unique = Record(0x21), Letter = Record(0x22), Note = Record(0x23), Spell = Record(0x24);

    static readonly Vector3[] Volume = [.. Solid.Box(new(-9, -12, 0), new(9, 12, 4))], Case = [.. Solid.Box(new(-40, -18, 0), new(40, 18, 60))];

    /// <summary>In the game, before anything reads it.</summary>
    public static void AddBooks(SkyrimMod game)
    {
        game.Spells.Add(new Spell(Spell, SkyrimRelease.SkyrimSE) { EditorID = "Flames" });
        foreach (var key in Enumerable.Range(0, 14).Select(Record).Concat([Second, Unique, Letter, Note]))
            game.Books.Add(new Book(key, SkyrimRelease.SkyrimSE) { EditorID = $"Book{key.ID:X}", Name = $"Book {key.ID:X}", Model = new() { File = "book0.nif" } });
        game.Books.Single(b => b.FormKey == Record(13)).Teaches = new BookSpell { Spell = Spell.ToLink<ISpellGetter>() };
        // A quest holds the third book while it runs.
        var held = new QuestAlias { Flags = QuestAlias.Flag.QuestObject, CreateReferenceToObject = new() };
        held.CreateReferenceToObject.Object.SetTo(Record(2));
        var quest = game.Quests.Single(q => q.FormKey == MiniCastle.OtherQuest);
        quest.Aliases.Add(held);
        // It also asks for two of them, and marks neither.
        var topic = new DialogTopic(new(game.ModKey, 0x000B40), SkyrimRelease.SkyrimSE) { Quest = quest.ToNullableLink<IQuestGetter>() };
        var player = FormKey.Factory("000014:Skyrim.esm");
        Say(Record(3), CompareOperator.GreaterThanOrEqualTo, 1, Condition.RunOnType.Reference, player);
        Say(Letter, CompareOperator.GreaterThan, 0, Condition.RunOnType.Target, FormKey.Null);
        Say(Record(4), CompareOperator.EqualTo, 0, Condition.RunOnType.Reference, player);
        Say(Record(5), CompareOperator.EqualTo, 1, Condition.RunOnType.Subject, FormKey.Null);
        game.DialogTopics.Add(topic);

        void Say(FormKey item, CompareOperator how, float count, Condition.RunOnType who, FormKey whom)
        {
            var data = new GetItemCountConditionData { RunOnType = who };
            data.ItemOrList.Link.SetTo(item);
            data.Reference.SetTo(whom);
            var line = new DialogResponses(new(game.ModKey, 0x000B41 + (uint)topic.Responses.Count), SkyrimRelease.SkyrimSE);
            line.Conditions.Add(new ConditionFloat { CompareOperator = how, ComparisonValue = count, Data = data });
            topic.Responses.Add(line);
        }
    }

    /// <summary>What a save of this library holds, chest by chest.</summary>
    public static IReadOnlyDictionary<string, FormKey[]> Delivered => new Dictionary<string, FormKey[]>
    {
        ["vault:one"] = [.. Enumerable.Range(0, 9).Select(Record), Second], ["vault:two"] = [.. Enumerable.Range(9, 5).Select(Record)], ["archive:letters"] = [Letter, Note],
    };

    public static void Write(MiniCastle castle, bool enabled = true, int sections = 13)
    {
        // The Deep Armory shows a book, in the place of the blade.
        MiniUniques.Write(castle);
        foreach (string list in new[] { "BSC_UniqueRecords_Blade", UniqueWriter.EveryRecord, "BSC_Section_war_Records" }) castle.Main.FormLists.Single(l => l.EditorID == list).Items.Add(Unique.ToLink<ISkyrimMajorRecordGetter>());
        castle.Main.FormLists.Single(l => l.EditorID == "BSC_Unique_men_Variants").Items.Insert(3, Unique.ToLink<ISkyrimMajorRecordGetter>());
        foreach (var (name, i) in new[] { "Books", "Recipes", "TomesAlteration", "TomesConjuration", "TomesDestruction", "TomesIllusion", "TomesRestoration", "TomesOther" }.Select((n, i) => (n, i)))
        {
            var bin = new Container(new(castle.Main.ModKey, 0x001180 + (uint)i), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Bin" + name, Name = name, Model = new() { File = "chest.nif" } };
            castle.Main.Containers.Add(bin);
            castle.Builder.Place(castle.Hall, "test:bin:" + name, bin.FormKey, MiniCastle.Here + new P3Float(200 * i, -900, 0), default, editorId: $"BSC_Test{name}", persistent: true);
        }

        // The first section has two books, the last one is a spell tome.
        var books = Enumerable.Range(0, 14).Select(i => new Books.Book($"book{(i == 13 ? 12 : i == 12 ? 13 : i)}", $"Title {i}", $"s{Math.Max(0, i - 1)}", i == 0 ? [Record(0).ToString(), Second.ToString()] : [Record(i).ToString()],
            Uncounted: i == 1, Doubt: i == 1 ? "One, used up once read." : null, Single: i == 1)).ToArray();
        var catalogue = new Books.Catalogue(enabled, new() { ["book0.nif"] = new("Solid0", "Glass0") }, [new("one", "One"), new("two", "Two")],
            [.. Enumerable.Range(0, sections).Select(i => new Books.Section($"s{i}", $"Section {i}", i < 8 ? "one" : "two"))], [new("letters", "Letters")], books,
            [new("letters", "A letter", Letter.ToString()), new("letters", "A note", Note.ToString())], new() { ["KeepsakeSkull"] = 0 });
        if (sections == 13) catalogue.Checked([Unique]);
        var models = MiniModels.Of([("book0.nif", Volume, null), (@"BSC\Books\KeepsakeSkull.nif", [.. Solid.Box(new(-7, -9, 0), new(7, 9, 15))], null), .. new[] { "Letters", "Spare", "Return" }.Select(n => ($@"BSC\Containers\Library{n}.nif", Case, (Review)null))]);
        var shelves = Enumerable.Range(0, 13).Select(i => new BookPacker.Shelf($"b{i}", $"b{i}", 0, [200 * i, 1500, 40], null, 85, 50, 27)).ToList();
        BookWriter.Write(castle.Builder, castle.Hall, MiniCastle.Here, shelves,
            [new("vault", "vault", [0, 0, -400], null), new("a", "archive", [600, 0, 0], null), new("spare", "spare", [800, 0, 0], null), new("drop", "drop", [1000, 0, 0], null), new("desk", "register", [1200, 0, 60], null)],
            catalogue, [Unique, MiniUniques.Rock], models, castle.Plugins.Take(2).ToList());
    }
}
