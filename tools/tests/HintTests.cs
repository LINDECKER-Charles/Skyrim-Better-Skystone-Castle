using System.Text.RegularExpressions;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>Where to find each piece: the files say it of every piece and of nothing else, the works write it, and the audit finds what would leave a place silent.</summary>
public class HintTests
{
    static string Plugins => Path.Combine(Path.GetDirectoryName(Repository.Tools), "plugins");

    // ---- The files

    [Fact]
    public void Every_unique_item_says_where_it_is()
    {
        var items = Uniques.Read().Items;
        var hints = Hints.Read(Hints.Uniques);
        Same(items.Select(i => i.Key), hints);
        foreach (var item in items) Assert.InRange(Hints.TextOf(item, hints.Of(item.Key)).Length, 40, 512);
    }

    static IEnumerable<string> Named => Directory.GetDirectories(Plugins, "BetterSkystoneCastle-*").Where(d => ListIn(d, "_Items") != null || ListIn(d, "_Shards") != null).Select(d => Path.GetFileName(d)["BetterSkystoneCastle-".Length..]);

    public static TheoryData<string> Patches => [.. Named];

    /// <summary>What the patch shows, read in its records: a piece added to it asks for its hint.</summary>
    [Theory, MemberData(nameof(Patches))]
    public void Every_piece_of_a_patch_says_where_it_is(string patch)
    {
        string folder = Path.Combine(Plugins, "BetterSkystoneCastle-" + patch);
        if (patch == ShardMapWriter.PatchKey) Same(Directory.GetFiles(Path.Combine(folder, "Activators"), ShardMapWriter.Missing + "*").Select(f => Path.GetFileName(f)[ShardMapWriter.Missing.Length..].Split(' ')[0]), Hints.Read(patch));
        else Same(Regex.Matches(File.ReadAllText(ListIn(folder, "_Items")), @"(?m)^- ([0-9A-F]{6}):").Select(m => m.Groups[1].Value), Hints.Read(patch));
    }

    [Fact]
    public void Every_file_is_of_something() => Assert.Equal(Named.Append(Hints.Uniques).Order(), Hints.ReadAll().Select(h => h.Patch).Order());

    static void Same(IEnumerable<string> pieces, Hints.Book hints)
    {
        var known = pieces.ToList();
        Assert.NotEmpty(known);
        Assert.Empty(known.Except(hints.Items.Keys));
        Assert.Empty(hints.Items.Keys.Except(known));
    }

    static string ListIn(string patch, string end) => Directory.Exists(Path.Combine(patch, "FormLists")) ? Directory.GetFiles(Path.Combine(patch, "FormLists"), $"*{end} - *").SingleOrDefault() : null;

    /// <summary>A FormID that the records of the patch use for something else would be overwritten.</summary>
    [Theory, MemberData(nameof(Patches))]
    public void No_hint_takes_the_number_of_something_else(string patch)
    {
        string own = $"_BetterSkystoneCastle-{patch}.esp";
        var hints = Hints.Read(patch);
        var ids = Hints.IdsOf(hints).Select(i => i.Id).Concat(patch == ShardMapWriter.PatchKey ? [Hints.ShardPlacesId, Hints.ShardHintsId] : []).ToHashSet();
        var others = Directory.EnumerateFiles(Path.Combine(Plugins, "BetterSkystoneCastle-" + patch), "*", SearchOption.AllDirectories).Select(Path.GetFileName)
            .Where(f => f.Contains(own) && !f.Contains("Hint") && !f.StartsWith("BSC_SKY_MissingPlaces", StringComparison.Ordinal)).Select(f => Regex.Match(f, "([0-9A-F]{6})" + Regex.Escape(own))).Where(m => m.Success)
            .Select(m => Convert.ToUInt32(m.Groups[1].Value, 16));
        Assert.Empty(ids.Intersect(others).Select(i => i.ToString("X6")));
    }

    [Theory]
    [InlineData("", "a book", 0, "0 characters")]
    [InlineData("At 50% of the way.", "a book", 0, "a message cannot show")]
    [InlineData("In the caf\u00e9.", "a book", 0, "a message cannot show")]
    [InlineData("In the cellar", "a book", 0, "is not a sentence")]
    [InlineData("In the cellar.", "", 0, "does not say where that was read")]
    [InlineData("In the cellar.", "a book", null, "have the number")]
    [InlineData("In the cellar.", "a book", 1, "have the number 1")]
    [InlineData("In the cellar.", "a book", 0x400, "the numbers do not fit")]
    public void A_hint_that_cannot_be(string text, string from, int? number, string refusal)
    {
        var items = new Dictionary<string, Hints.Hint> { ["000805"] = new(text, from, number), ["000806"] = new("On the pond.", "a duck", 1) };
        if (number == null) items["000806"] = new("On the pond.", "a duck", null);
        Assert.Contains(refusal, Assert.Throws<InvalidOperationException>(() => new Hints.Book("Ducks", items, "C00").Checked()).Message);
    }

    [Fact]
    public void A_hint_that_is_too_long() =>
        Assert.Contains($"{Hints.Longest} at most", Assert.Throws<InvalidOperationException>(() => new Hints.Book(Hints.Uniques, new() { ["duck"] = new(new string('a', Hints.Longest) + ".", "a duck") }).Checked()).Message);

    // ---- What the works write

    readonly MiniCastle castle = new();
    SkyrimMod Patch => castle.Patch;
    FormList Told => Patch.FormLists[new FormKey(Patch.ModKey, 0xC00)];
    Message Duck => Patch.Messages[new FormKey(Patch.ModKey, 0xC02)];
    PlacedObject Holder => castle.Placed("BSC_DUCK_HintList");
    void Finds(string text) => Assert.Contains(castle.Problems(), p => p.Contains(text));

    [Fact]
    public void The_chest_leads_to_what_its_places_say()
    {
        Assert.Equal((Hints.Lacking + " On the pond.", Message.Flag.MessageBox), (Duck.Description.String, Duck.Flags));
        Assert.Equal([Duck.FormKey], Told.Items.Select(i => i.FormKey));
        Assert.Contains(castle.ChestMarker.LinkedReferences, l => l.KeywordOrReference.FormKey.ID == Hints.LinkId && l.Reference.FormKey == Holder.FormKey);
        // The way of BSC_HiddenShapes stays as it was.
        Assert.Contains(castle.ChestMarker.LinkedReferences, l => l.KeywordOrReference.IsNull && l.Reference.FormKey == castle.HiddenShapes.FormKey);
        Assert.DoesNotContain(castle.Problems(), p => p.Contains("int") && p.Contains("DUCK"));
    }

    /// <summary>xEdit refuses a message without the four bytes of its icon, which the game does not use.</summary>
    [Fact]
    public void Its_message_is_whole() => Assert.Equal(4, Duck.INAM?.Length);

    /// <summary>A replay on a patch that has its hints already.</summary>
    [Fact]
    public void Written_again_nothing_changes()
    {
        var link = new FormKey(castle.Main.ModKey, Hints.LinkId);
        Assert.False(Hints.WriteCollection(Patch, MiniCastle.DuckHints, link));
        Assert.False(Hints.WriteShards(Patch, MiniCastle.YardHints));
        var other = new Hints.Book("Ducks", new() { ["000805"] = new("Under the pond.", "the mud", 0) }, "C00");
        Assert.True(Hints.WriteCollection(Patch, other, link));
        Assert.Equal(Hints.Lacking + " Under the pond.", Duck.Description.String);
        Assert.Single(Patch.EnumerateMajorRecords<IPlacedObjectGetter>(), p => p.EditorID == "BSC_DUCK_HintList");
        Assert.Equal(2, castle.ChestMarker.LinkedReferences.Count);
    }

    [Fact]
    public void A_piece_without_a_hint_stops_the_works() =>
        Assert.Contains("nothing says where to find 000805", Assert.Throws<InvalidOperationException>(() => Hints.WriteCollection(Patch, new("Ducks", [], "C00"), new(castle.Main.ModKey, Hints.LinkId))).Message);

    // ---- Defects

    [Fact]
    public void A_chest_that_leads_nowhere()
    {
        castle.ChestMarker.LinkedReferences.RemoveAll(l => l.KeywordOrReference.FormKey.ID == Hints.LinkId);
        Finds("BSC_DUCK_Chest does not lead to its hints");
    }

    [Fact]
    public void A_piece_added_without_its_hint()
    {
        castle.Items.Items.Add(FormKey.Factory("000804:Skyrim.esm").ToLink<ISkyrimMajorRecordGetter>());
        Finds("BSC_DUCK_Chest has 2 pieces and 1 hints");
    }

    [Fact]
    public void A_hint_that_is_gone_before_it_is_read()
    {
        Duck.Flags = 0;
        Finds("BSC_DUCK_Hint_000805 is a line in the corner");
    }

    [Fact]
    public void A_hint_that_says_nothing()
    {
        Duck.Description = "";
        Finds("BSC_DUCK_Hint_000805 has 0 characters");
    }

    [Fact]
    public void A_hint_with_a_number_that_nobody_gives()
    {
        Duck.Description = "At 50% of the way.";
        Finds("BSC_DUCK_Hint_000805 has a percent sign");
    }

    [Fact]
    public void Two_pieces_with_the_same_hint()
    {
        var hints = Patch.FormLists[new FormKey(Patch.ModKey, Hints.ShardHintsId)];
        hints.Items[1] = hints.Items[0];
        Finds("BSC_SKY_HintYard01 tells of 2 pieces");
    }

    [Fact]
    public void A_skyshard_that_nothing_tells_of()
    {
        Patch.FormLists[new FormKey(Patch.ModKey, Hints.ShardPlacesId)].Items.RemoveAt(1);
        Finds("BSC_SKY_MissingYard02 does not say where its Skyshard is");
    }

    [Fact]
    public void A_list_that_is_only_there_with_its_cell()
    {
        Holder.MajorRecordFlagsRaw = 0;
        Finds("BSC_DUCK_HintList is not persistent");
    }
}
