using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What goes at each level of detail, and the plugin that says so: <see cref="MiniLevels"/>.</summary>
public class DetailTests
{
    static readonly IReadOnlyDictionary<int, double> Shares = new Dictionary<int, double> { [2] = .5, [3] = .25 };

    static DetailPlan.Piece Piece(uint id, float x, float z = 0, string group = "Books", bool goes = true, int? last = null, float wide = 10, float high = 10, float y = 0, int shapes = 1) =>
        new(new FormKey("a.esp", id), new(new(x, y, z), new(x + wide, y + wide, z + high)), shapes, group, goes, last);

    static IReadOnlyDictionary<uint, int> Last(params DetailPlan.Piece[] pieces) => DetailPlan.Of(pieces, Shares).ToDictionary(p => p.Key.ID, p => p.Value);

    [Fact]
    public void Each_level_keeps_its_share()
    {
        var last = Last(Enumerable.Range(0, 8).Select(i => Piece((uint)i + 1, 40 * i)).ToArray());
        Assert.Equal((4, 2), (last.Count(l => l.Value == 1), last.Count(l => l.Value == 2)));
    }

    [Fact]
    public void What_touches_goes_or_stays_together()
    {
        // Two rows of four books.
        var last = Last(Enumerable.Range(0, 8).Select(i => Piece((uint)i + 1, 10 * i + (i < 4 ? 0 : 100))).ToArray());
        Assert.Equal(4, last.Count);
        Assert.True(last.Keys.All(k => k <= 4) || last.Keys.All(k => k > 4));
    }

    /// On it, sunk into it, or among a row.
    [Theory]
    [InlineData(10)]
    [InlineData(4)]
    [InlineData(-5)]
    public void What_carries_something_that_stays_stays(float height) =>
        Assert.DoesNotContain(1u, Last(Piece(1, 0), Piece(9, 2, z: height, group: null, goes: false, wide: 4), Piece(2, 40), Piece(3, 80), Piece(4, 120)).Keys);

    /// Its leaves hang lower than its pot, and beside it.
    [Fact]
    public void The_pot_of_a_plant_that_stays_stays() =>
        Assert.DoesNotContain(1u, Last(Piece(1, 0), Piece(9, 7, z: -20, group: null, goes: false, wide: 120, high: 90) with { Root = new(5, 5, 8) }, Piece(2, 200), Piece(3, 240), Piece(4, 280)).Keys);

    [Fact]
    public void A_case_is_never_emptied()
    {
        // Two cases of the same size, five shelves each, one pile a shelf; the second one is dearer.
        DetailPlan.Piece Case(uint id, float x) => Piece(id, x, group: null, goes: false, wide: 60, high: 200, y: -20) with { Holds = true };
        var books = Enumerable.Range(0, 10).Select(i => Piece((uint)i + 1, i < 5 ? 20 : 120, z: 10 + 35 * (i % 5), shapes: i < 5 ? 1 : 9)).ToArray();
        var last = Last([Case(20, 0), Case(21, 100), .. books]);
        // The shelf nearest the eyes, in both.
        Assert.DoesNotContain(3u, last.Keys);
        Assert.DoesNotContain(8u, last.Keys);
    }

    /// Books as high as their shelf: the rows touch, and each goes by itself.
    [Fact]
    public void The_shelves_of_a_full_case_are_not_one_pile()
    {
        var shelves = Enumerable.Range(0, 4).Select(i => Piece((uint)i + 1, 20, z: 5 + 35 * i, high: 35)).ToArray();
        Assert.Equal([1u, 2u, 4u], Last([Piece(20, 0, group: null, goes: false, wide: 60, high: 200, y: -20) with { Holds = true }, .. shelves]).Keys.Order());
    }

    [Fact]
    public void A_shelf_keeps_its_whole_row()
    {
        // Six bottles that do not touch, on two shelves.
        var bottles = Enumerable.Range(0, 6).Select(i => Piece((uint)i + 1, 5 + 20 * (i % 3), z: i < 3 ? 10 : 80)).ToArray();
        Assert.Equal([1u, 2u, 3u], Last([Piece(20, 0, group: null, goes: false, wide: 70, high: 150, y: -20) with { Holds = true }, .. bottles]).Keys.Order());
    }

    [Fact]
    public void A_shelf_on_a_wall_is_not_left_empty()
    {
        var wall = Piece(20, 0, group: null, goes: false, wide: 60, high: 20, y: -20) with { Holds = true };
        // Dearer than all the others, which is what makes it go first.
        var last = Last([wall, Piece(1, 20, z: 20, shapes: 50), .. Enumerable.Range(2, 8).Select(i => Piece((uint)i, 200 * i))]);
        Assert.DoesNotContain(1u, last.Keys);
        Assert.Contains(1u, Last([wall with { Holds = false }, Piece(1, 20, z: 20, shapes: 50), .. Enumerable.Range(2, 8).Select(i => Piece((uint)i, 200 * i))]).Keys);
    }

    [Fact]
    public void A_dish_goes_with_all_it_holds_or_stays_full()
    {
        var dish = Piece(20, 0, group: null, goes: false, wide: 80, high: 5, y: -30);
        var last = Last([dish, .. Enumerable.Range(0, 3).Select(i => Piece((uint)i + 1, 5 + 25 * i, z: 2)), Piece(9, 300), Piece(10, 400), Piece(11, 500)]);
        Assert.Contains(last.Keys.Count(k => k <= 3), new[] { 0, 3 });
    }

    /// The tray is too large to go: the roll in its middle does not hold it, and goes with the others.
    [Fact]
    public void A_tray_does_not_lie_on_its_roll()
    {
        var last = Last([Piece(20, 0, group: null, goes: false, wide: 95, high: 5, y: -45), Piece(1, 42, z: 3, y: -3, shapes: 9), Piece(2, 300), Piece(3, 400), Piece(4, 500)]);
        Assert.Contains(1u, last.Keys);
    }

    /// Too large to go, but a part of the tableware: a bare tray on a table looks forgotten.
    [Fact]
    public void A_tray_that_stays_is_not_left_empty()
    {
        var last = Last([Piece(20, 0, goes: false, wide: 95, high: 5, y: -45), Piece(1, 42, z: 3, y: -3, shapes: 9), Piece(2, 300), Piece(3, 400), Piece(4, 500)]);
        Assert.DoesNotContain(1u, last.Keys);
    }

    /// Its brackets make it as high as a small case, and its top is all there is of it.
    [Fact]
    public void A_shelf_on_high_brackets_is_not_left_empty()
    {
        var shelf = Piece(20, 0, group: null, goes: false, wide: 60, high: 65, y: -20) with { Holds = true };
        Assert.DoesNotContain(1u, Last([shelf, Piece(1, 20, z: 65, shapes: 50), .. Enumerable.Range(2, 8).Select(i => Piece((uint)i, 200 * i))]).Keys);
    }

    [Fact]
    public void What_lies_on_top_of_a_case_does_not_fill_it()
    {
        var last = Last([Piece(20, 0, group: null, goes: false, wide: 60, high: 100, y: -20) with { Holds = true }, Piece(1, 20, z: 100), Piece(2, 20, z: 60, shapes: 9), Piece(3, 300), Piece(4, 400), Piece(5, 500), Piece(6, 600)]);
        Assert.DoesNotContain(2u, last.Keys);
    }

    [Fact]
    public void Someone_may_decide_before_the_plan()
    {
        var last = Last(Piece(1, 0, last: 3), Piece(2, 40, last: 1), Piece(3, 80, last: 2));
        Assert.Equal(new Dictionary<uint, int> { [2] = 1, [3] = 2 }, last);
    }

    [Fact]
    public void The_others_make_up_for_what_cannot_be_copied()
    {
        var pieces = Enumerable.Range(0, 8).Select(i => Piece((uint)i + 1, 40 * i) with { Lost = i < 2 }).ToArray();
        // Two of the eight at level 3, two more at level 2, and the last two at level 1 only.
        Assert.Equal((2, 2), (Last(pieces).Count(l => l.Value == 1), Last(pieces).Count(l => l.Value == 2)));
    }

    [Fact]
    public void The_order_of_the_pieces_changes_nothing()
    {
        var pieces = Enumerable.Range(0, 20).Select(i => Piece((uint)i + 1, 37 * i, shapes: i % 3 + 1)).ToArray();
        Assert.Equal(Last(pieces).OrderBy(l => l.Key), Last(pieces.Reverse().ToArray()).OrderBy(l => l.Key));
    }

    // ---- The plugin

    /// Two quarters, a half and the rest: each set holds what the plan gives it, not one piece more.
    [Theory]
    [InlineData("Theme1", 8, 0, 8, 1, 1, 0)]
    [InlineData("Theme1@1", 0, 8, 8, 0, 1, 0)]
    [InlineData("Theme1@2", 0, 4, 4, 0, 0, 1)]
    [InlineData("Theme1@3", 0, 2, 2, 0, 0, 1)]
    [InlineData("Theme2@3", 0, 0, 2, 0, 0, 1)]
    [InlineData("Bare", 0, 0, 8, 1, 1, 0)]
    public void A_level_shows_its_part(string state, int big, int small, int cups, int dust, int shadows, int plain) =>
        Assert.Equal((big, small, cups, dust, shadows, plain), new MiniLevels().Shown(state));

    [Fact]
    public void A_lighter_book_stands_where_the_big_one_stood()
    {
        var levels = new MiniLevels();
        var copy = levels.Followers(levels.Marker(Detail.First, 0))[0];
        Assert.Equal(.5f, copy.Scale);
        Assert.Contains(levels.Books, b => b.Placement.Position == copy.Placement.Position);
    }

    [Fact]
    public void What_was_published_behind_a_marker_stays_there()
    {
        var levels = new MiniLevels(cups => new Dictionary<FormKey, int> { [cups[0].FormKey] = 2, [cups[1].FormKey] = 1 });
        Assert.Equal(levels.Marker(Detail.Always, 1).FormKey, levels.Cups[0].EnableParent.Reference.FormKey);
        Assert.Equal(levels.Marker(Detail.Always, 0).FormKey, levels.Cups[1].EnableParent.Reference.FormKey);
        Assert.Empty(levels.Themes.Problems());
    }

    /// The list of a version is filled when it is published: the next one starts from it. It neither thins what was left, nor puts a light out for good.
    [Fact]
    public void A_version_made_from_its_own_list_is_the_same()
    {
        var first = new MiniLevels();
        var published = Detail.Published(first.Themes.Main);
        var next = new MiniLevels(_ => published);
        Assert.Contains(first.Fire.FormKey, published.Keys);
        Assert.Equal(published.OrderBy(p => p.Key.ToString()), Detail.Published(next.Themes.Main).OrderBy(p => p.Key.ToString()));
        Assert.All(["Bare", "Bare@3", "Theme1", "Theme1@1", "Theme1@2", "Theme1@3", "Theme2@2"], state => Assert.Equal(first.Shown(state), next.Shown(state)));
        Assert.Empty(next.Themes.Problems());
    }

    [Theory]
    [InlineData("""{ "3": 0.25 }""", "{}", "a share for the level 2")]
    [InlineData("""{ "2": 0.2, "3": 0.25 }""", "{}", "a share for the level 2")]
    [InlineData("""{ "2": 0.5, "3": 0.25 }""", """{ "a": 4 }""", "a is given a level that is not 1 to 3")]
    public void Wrong_rules_are_refused(string shares, string last, string text) => Assert.Contains(text, Assert.Throws<InvalidOperationException>(() => Detail.Rules.Parse(
        $$"""{ "shares": {{shares}}, "kinds": [], "least": 1, "largest": 9, "whole": [], "stays": [], "holders": [], "air": {}, "last": {{last}}, "lights": [], "twins": {} }""")).Message);

    // ---- The states

    [Fact]
    public void A_state_is_written_with_its_level()
    {
        Assert.Equal(new ThemeState.Theme(1) { Level = 3 }, ThemeState.Parse("Theme1@3"));
        Assert.Equal("Owned:2:A,B@1", ThemeState.Parse("Owned:2:A,B@1").ToString());
        Assert.Equal(ThemeState.Parse("Bare"), ThemeState.Parse("Bare@0"));
        Assert.Throws<InvalidOperationException>(() => ThemeState.Parse("Bare@4"));
        Assert.Throws<InvalidOperationException>(() => ThemeState.Parse("Bare@"));
    }

    [Fact]
    public void The_states_to_thin_are_those_of_the_themes() =>
        Assert.Equal(["Bare@3", "Theme1@1", "Theme1@2", "Theme1@3", "Theme2@1", "Theme2@2", "Theme2@3"], ThemeStates.Read(new MiniLevels().Themes.Main).Thinned.Select(s => s.ToString()));

    [Fact]
    public void A_plugin_without_levels_shows_the_same_at_every_level()
    {
        var states = ThemeStates.Read(new MiniThemeAudit().Main);
        Assert.Empty(states.Thinned);
        Assert.Equal(states.On(ThemeState.Parse("Theme1")), states.On(ThemeState.Parse("Theme1@3")));
    }

    [Fact]
    public void Lists_that_do_not_go_side_by_side_are_refused()
    {
        var levels = new MiniLevels();
        levels.List(Detail.Half).Items.Clear();
        Assert.Contains("do not go side by side", Assert.Throws<InvalidOperationException>(() => ThemeStates.Read(levels.Themes.Main)).Message);
    }
}
