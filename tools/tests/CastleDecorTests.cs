using System.Text.Json;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>Lazz's decoration as the themes see it: its kinds, the groups and fixtures it falls into, and the room pieces that join it.</summary>
public class CastleDecorTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;

    /// <summary>Until <c>Decorations.cs</c> goes with the kinds for sale, the two must classify alike. Delete this test with it.</summary>
    [Fact]
    public void The_kinds_are_those_that_were_for_sale()
    {
        Assert.Equal(Decorations.All.Select(k => k.Key), CastleDecor.All.Select(k => k.Key));
        foreach (var (old, now) in Decorations.All.Zip(CastleDecor.All))
        {
            Assert.Equal(old.Models, now.Models);
            Assert.Equal(old.Except, now.Except);
            Assert.Equal(old.Families, now.Families);
            Assert.Equal(old.Heights, now.Heights);
            Assert.Equal(old.InOurRooms, now.InOurRooms);
            Assert.Equal(old.Styles.Select(s => (s.Key, s.Pieces)), now.Variants.Select(v => (v.Key, v.Pieces)));
            Assert.Equal(old.BuiltIn, now.IsFixture);
        }
        Assert.Equal(Decorations.Pots, CastleDecor.Pots);
    }

    [Theory]
    [InlineData(@"Clutter\Books\Book01.nif", "Books")]
    [InlineData(@"meshes\lazz\booksets\maps\map01.nif", "Paintings")]
    [InlineData(@"clutter\silver\silvercandlestick01.nif", "Candles")]
    [InlineData(@"furniture\noble\nobledesk01.nif", null)]
    [InlineData(@"architecture\winterhold\winterholdbannerpost01.nif", "Heraldry")]
    [InlineData(@"dlc01\architecture\snowelfruins\seruinschandelier01.nif", "Chandeliers")]
    public void A_model_tells_the_kind(string model, string kind) => Assert.Equal(kind, CastleDecor.Of(model)?.Key);

    [Fact]
    public void A_piece_belongs_to_one_family()
    {
        var pieces = CastleDecor.All.SelectMany(k => k.Families).SelectMany(f => f).ToList();
        Assert.Equal(pieces.Count, pieces.Distinct().Count());
    }

    [Fact]
    public void A_variant_says_what_takes_the_place_of_each_family() =>
        Assert.All(CastleDecor.All, kind => Assert.All(kind.Variants, v => Assert.Equal(kind.Families.Length, v.Pieces.Length)));

    [Fact]
    public void Only_the_chandeliers_are_fixtures() => Assert.Equal(new[] { "Chandeliers" }, CastleDecor.All.Where(k => k.IsFixture).Select(k => k.Key));

    [Fact]
    public void Posts_are_a_style_of_heraldry_only()
    {
        Assert.Contains(CastleDecor.Posts, CastleDecor.ByKey("Heraldry").Styles);
        Assert.DoesNotContain(CastleDecor.Posts, CastleDecor.ByKey("Carpets").Styles);
        Assert.Equal(new[] { "Common", "Built", "Red", "Blue", "Green" }, CastleDecor.ByKey("Carpets").Styles);
    }

    [Fact]
    public void A_group_names_its_layer()
    {
        var group = new CastleDecor.Group("Heraldry", "Posts", "ThroneRoom");
        Assert.Equal("Heraldry.Posts@ThroneRoom", group.Name);
        Assert.Equal("marker:Layer:Heraldry.Posts@ThroneRoom", group.Key);
        Assert.Equal("BSC_Layer_Heraldry_Posts_ThroneRoom", group.EditorId);
        Assert.True(group.IsOriginal);
        Assert.False((group with { Style = "Red" }).IsOriginal);
        Assert.True(CastleDecor.Group.TryParseEditorId(group.EditorId, out var back));
        Assert.Equal(group, back);
        Assert.False(CastleDecor.Group.TryParseEditorId("BSC_Layer_Heraldry_Posts", out _));
        Assert.False(CastleDecor.Group.TryParseEditorId("BSC_Fixture_Built_ThroneNave", out _));
    }

    [Theory]
    [InlineData("Built", "Fixture.Built@ThroneNave", "marker:Fixture:Built:ThroneNave", "BSC_Fixture_Built_ThroneNave")]
    [InlineData("Common", "Fixture.Common@ThroneNave", "marker:Fixture:Common:ThroneNave", "BSC_Fixture_Common_ThroneNave")]
    [InlineData("Lights", "Lights@ThroneNave", "marker:Lights:ThroneNave", "BSC_Lights_ThroneNave")]
    public void A_fixture_names_its_marker(string part, string name, string key, string editorId)
    {
        var fixture = new CastleDecor.Fixture(Enum.Parse<CastleDecor.FixturePart>(part), "ThroneNave");
        Assert.Equal((name, key, editorId), (fixture.Name, fixture.Key, fixture.EditorId));
        Assert.True(CastleDecor.Fixture.TryParseEditorId(editorId, out var back));
        Assert.Equal(fixture, back);
    }

    [Theory]
    [InlineData("BSC_Fixture")] // The script of the click triggers, not a marker.
    [InlineData("BSC_FixtureRef")]
    [InlineData("BSC_Fixture_Built_")]
    [InlineData("BSC_Layer_Carpets_Built_ThroneRoom")]
    public void Other_names_are_no_fixture(string editorId) => Assert.False(CastleDecor.Fixture.TryParseEditorId(editorId, out _));

    [Theory]
    [InlineData("Carpets@#Hall", "Carpets", null, "#Hall", "Common,Built,Posts")]
    [InlineData("Chandeliers.Horn@*", "Chandeliers", "Horn", "*", "Horn")]
    [InlineData("Heraldry.Posts@#Wings", "Heraldry", "Posts", "#Wings", "Posts")]
    [InlineData("Fixture@ThroneNave", "Fixture", null, "ThroneNave", "Built,Common")]
    [InlineData("Fixture.Built@00Skystone", "Fixture", "Built", "00Skystone", "Built")]
    public void A_selector_names_kind_style_and_zones(string text, string kind, string style, string zones, string styles)
    {
        var selector = CastleDecor.Selector.Parse(text);
        Assert.Equal((kind, style, zones), (selector.Kind, selector.Style, selector.Zones));
        Assert.Equal(styles.Split(','), selector.Styles);
        Assert.Equal(text, selector.ToString());
    }

    [Theory]
    [InlineData("Carpets")]
    [InlineData("Carpets@")]
    [InlineData("@ThroneRoom")]
    [InlineData("Carpets.Purple@ThroneRoom")]
    [InlineData("Carpets.Posts@ThroneRoom")]
    [InlineData("Statues@ThroneRoom")]
    [InlineData("Fixture.Red@ThroneRoom")]
    [InlineData("Carpets.Red.Blue@ThroneRoom")]
    public void A_wrong_selector_is_refused(string text) => Assert.Throws<InvalidOperationException>(() => CastleDecor.Selector.Parse(text));

    /// The rooms place much that looks like decoration, but is part of what they do: only the armory alcove heraldry joins the themes.
    [Fact]
    public void Only_the_armory_heraldry_of_the_rooms_is_decoration()
    {
        using var file = File.OpenRead(Path.Combine(Repository.Tools, "works", "layouts", "rooms.json"));
        var rooms = JsonSerializer.Deserialize<Layout.Room[]>(file, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        var decor = rooms.SelectMany(r => (r.Pieces ?? []).Select(p => (r.Key, p.Key))).Where(p => CastleDecor.IsRoomDecor(p.Item1, p.Item2)).Select(p => $"{p.Item1}:{p.Item2}");
        Assert.Equal(new[]
        {
            "ArmoryWorkshop:post:west", "ArmoryWorkshop:banner:west", "ArmoryWorkshop:shield:west",
            "ArmoryWorkshop:post:east", "ArmoryWorkshop:banner:east", "ArmoryWorkshop:shield:east",
        }, decor);
        Assert.False(CastleDecor.IsRoomDecor("ArmoryWorkshop", "candle:west:1"));
    }

    // ---- Classifying a cell

    readonly SkyrimMod game = new(ModKey.FromFileName("Skyrim.esm"), Release);
    readonly SkyrimMod castle = new(ModKey.FromFileName("SkystoneCastle.esp"), Release);
    readonly SkyrimMod ours = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    readonly List<IPlacedObjectGetter> cell = new();
    uint next = 0x900;

    FormKey Base(SkyrimMod mod, uint id, string model)
    {
        var key = new FormKey(mod.ModKey, id);
        mod.Statics.Add(new Static(key, Release) { Model = new Model { File = model }, ObjectBounds = new ObjectBounds { First = new P3Int16(-20, -20, 0), Second = new P3Int16(20, 20, 30) } });
        return key;
    }

    PlacedObject Place(FormKey piece, P3Float at, SkyrimMod mod = null)
    {
        var placed = new PlacedObject(new FormKey((mod ?? castle).ModKey, next++), Release) { Placement = new Placement { Position = at } };
        placed.Base.SetTo(piece);
        if (mod == null) cell.Add(placed);
        return placed;
    }

    CastleDecor.Classifier Classifier() => new(new ISkyrimModGetter[] { game, castle, ours }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>(),
        (name, at) => at.X < 1000 ? $"{name}West" : $"{name}East");

    [Fact]
    public void Each_piece_falls_into_the_group_of_its_kind_style_and_zone()
    {
        var banner = Place(Base(castle, 0x812C43, @"lazz\castle\la_bannerskystonered.nif"), new(0, 0, 300));
        var post = Place(Base(game, 0x10967C, @"architecture\winterhold\winterholdbannerpost01.nif"), new(0, 4, 300));
        var lonePost = Place(post.Base.FormKey, new(0, 400, 300));
        var shield = Place(Base(castle, 0x817D55, @"lazz\castle\la_shieldskystonered.nif"), new(2000, 0, 300));
        var rug = Place(Base(castle, 0x900001, @"lazz\rugs\la_rugbig.nif"), new(2000, 0, 0));
        var desk = Place(Base(game, 0x0D70ED, @"furniture\noble\nobledesk01.nif"), new(0, 0, 0));

        var decor = Classifier().Castle("Keep", cell, _ => false);
        var groups = decor.Pieces.ToDictionary(p => p.Placed.FormKey, p => p.Group?.Name);
        Assert.Equal("Heraldry.Built@KeepWest", groups[banner.FormKey]);
        Assert.Equal("Heraldry.Posts@KeepWest", groups[post.FormKey]);
        Assert.Equal("Heraldry.Common@KeepWest", groups[lonePost.FormKey]);
        Assert.Equal("Heraldry.Built@KeepEast", groups[shield.FormKey]);
        Assert.Equal("Carpets.Common@KeepEast", groups[rug.FormKey]);
        Assert.False(groups.ContainsKey(desk.FormKey));
    }

    [Fact]
    public void Chandeliers_and_their_glows_are_fixtures()
    {
        var horn = Place(Base(game, 0x024F20, @"clutter\candles\candlehornchandelier01.nif"), new(0, 0, 450));
        var other = Place(Base(castle, 0x900002, @"dlc01\architecture\snowelfruins\seruinschandelier01.nif"), new(2000, 0, 450));
        var glow = Base(game, 0x900003, @"effects\ambient\fxglowfillrndlitmid.nif");
        var hanging = Place(glow, new(1, 0, 438));
        var away = Place(glow, new(500, 0, 438));

        var decor = Classifier().Castle("Keep", cell, _ => false);
        Assert.Equal("Fixture.Built@KeepWest", decor.Pieces.Single(p => p.Placed == horn).Fixture?.Name);
        Assert.Null(decor.Pieces.Single(p => p.Placed == horn).Group);
        Assert.Equal("Fixture.Common@KeepEast", decor.Pieces.Single(p => p.Placed == other).Fixture?.Name);
        Assert.Equal("Fixture.Built@KeepWest", Assert.Single(decor.Glows).Fixture.Name);
        Assert.Same(hanging, decor.Glows[0].Placed);
        Assert.DoesNotContain(decor.Pieces, p => p.Placed == away);
    }

    [Fact]
    public void What_something_else_decides_stays_out()
    {
        var rug = Base(castle, 0x900001, @"lazz\rugs\la_rugbig.nif");
        var hidden = Place(rug, new(0, 0, 0));
        hidden.MajorRecordFlagsRaw |= 0x800;
        var follower = Place(rug, new(0, 0, 0));
        follower.EnableParent = PluginBuilder.Follow(FormKey.Factory("000800:BetterSkystoneCastle.esp"));
        var taken = Place(rug, new(0, 0, 0));
        var free = Place(rug, new(0, 0, 0));

        var decor = Classifier().Castle("Keep", cell, k => k == taken.FormKey);
        Assert.Same(free, Assert.Single(decor.Pieces).Placed);
    }

    [Fact]
    public void Room_decoration_joins_the_cell_after_its_own_pieces()
    {
        var banner = Base(castle, 0x812C43, @"lazz\castle\la_bannerskystonered.nif");
        var post = Base(game, 0x10967C, @"architecture\winterhold\winterholdbannerpost01.nif");
        var lazz = Place(banner, new(2000, 0, 300));
        var roomBanner = Place(banner, new(0, 1229, 264), ours);
        var roomPost = Place(post, new(0, 1225, 264), ours);

        var decor = Classifier().Castle("Keep", cell, _ => false, [roomPost, roomBanner]);
        Assert.Equal(new[] { lazz.FormKey, roomBanner.FormKey, roomPost.FormKey }, decor.Pieces.Select(p => p.Placed.FormKey));
        Assert.Equal(new[] { 0, 1, 2 }, decor.Pieces.Select(p => p.Turn));
        Assert.Equal("Heraldry.Posts@KeepWest", decor.Pieces.Single(p => p.Placed == roomPost).Group?.Name);
    }

    [Fact]
    public void A_variant_copy_keeps_the_key_base_and_scale_of_the_style_copies()
    {
        var dawnguard = new SkyrimMod(ModKey.FromFileName("Dawnguard.esm"), Release);
        var elven = Place(Base(dawnguard, 0x012DBF, @"dlc01\clutter\snowelfchandelier01.nif"), new(0, 0, 450));
        var paintings = Base(castle, 0x72E820, @"lazz\paintings\a.nif");
        var first = Place(paintings, new(0, 0, 200));
        var second = Place(paintings, new(0, 50, 200));
        var classifier = new CastleDecor.Classifier(new ISkyrimModGetter[] { game, dawnguard, castle }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>(), (_, _) => "Z");

        var decor = classifier.Castle("Keep", cell, _ => false);
        var chandelier = decor.Pieces.Single(p => p.Placed == elven);
        Assert.Equal($"kind:Chandeliers:Horn:{elven.FormKey.ID:X6}", chandelier.VariantKey("Horn"));
        Assert.Equal((FormKey.Factory("024F20:Skyrim.esm"), MathF.Round(280.7f / 220.5f, 3)), chandelier.Variant("Horn"));
        // The Wilderness paintings take turns by the number of the piece in its kind.
        Assert.Equal(FormKey.Factory("72E820:SkystoneCastle.esp"), decor.Pieces.Single(p => p.Placed == first).Variant("Wilderness")?.Base);
        Assert.Equal(FormKey.Factory("72E81E:SkystoneCastle.esp"), decor.Pieces.Single(p => p.Placed == second).Variant("Wilderness")?.Base);
        Assert.Equal(2, classifier.Counts[CastleDecor.ByKey("Paintings")]);
    }

    [Fact]
    public void Plants_follow_their_pot()
    {
        var pot = Place(Base(castle, 0x900004, @"clutter\glazedpot01.nif"), new(0, 0, 0));
        var fern = new FormKey(game.ModKey, 0x900005);
        game.Trees.Add(new Tree(fern, Release));
        var inside = Place(fern, new(0, 0, 10));
        var outside = Place(fern, new(300, 0, 10));

        var decor = Classifier().Castle("Keep", cell, _ => false);
        Assert.Equal(new[] { inside }, decor.Pieces.Single(p => p.Placed == pot).Plants);
        Assert.Single(decor.Pieces);
        Assert.DoesNotContain(decor.Pieces, p => p.Plants.Contains(outside));
    }

    [Fact]
    public void Our_rooms_show_only_their_kinds_and_floor_plants()
    {
        var rug = Place(Base(castle, 0x900001, @"lazz\rugs\la_rugbig.nif"), new(0, 0, 0));
        var book = Place(Base(game, 0x900006, @"clutter\books\book01.nif"), new(0, 0, 0));
        var planter = Base(castle, 0x900007, @"lazz\planters\planter01.nif");
        var floorPlant = Place(planter, new(0, 0, 5));
        var shelfPlant = Place(planter, new(0, 0, 80));

        var decor = Classifier().OurRoom("Hall", cell, 0);
        Assert.Equal(new[] { rug.FormKey, floorPlant.FormKey }, decor.Pieces.Select(p => p.Placed.FormKey));
        Assert.DoesNotContain(decor.Pieces, p => p.Placed == book || p.Placed == shelfPlant);
    }
}
