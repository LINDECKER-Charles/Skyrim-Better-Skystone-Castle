using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>Which marker of the themes is on in each state, worked out from a small hand-made plugin: two themes, a fixture replaced, a layer
/// carried in both themes, a variant, an idle layer.</summary>
public class ThemeStatesTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    readonly SkyrimMod mod = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    readonly Cell cell = new(new FormKey(ModKey.FromFileName("BetterSkystoneCastle.esp"), 0x020001), Release) { EditorID = "BSC_Showroom" };
    uint next = 0x020100;

    readonly FormKey fixtureBuilt, fixtureCommon, lights, carpetsBuilt, carpetsRed, books, idle, set1, set2;
    readonly FormKey dragon, rug, court, controller;

    public ThemeStatesTests()
    {
        var block = new CellBlock { BlockNumber = 1, GroupType = GroupTypeEnum.InteriorCellBlock };
        block.SubBlocks.Add(new CellSubBlock { BlockNumber = 0, GroupType = GroupTypeEnum.InteriorCellSubBlock, Cells = { cell } });
        mod.Cells.Records.Add(block);

        fixtureBuilt = Marker(new CastleDecor.Fixture(CastleDecor.FixturePart.Built, "ThroneNave").EditorId);
        fixtureCommon = Marker(new CastleDecor.Fixture(CastleDecor.FixturePart.Common, "ThroneNave").EditorId);
        lights = Marker(new CastleDecor.Fixture(CastleDecor.FixturePart.Lights, "ThroneRoom").EditorId);
        carpetsBuilt = Marker(new CastleDecor.Group("Carpets", "Built", "ThroneRoom").EditorId);
        carpetsRed = Marker(new CastleDecor.Group("Carpets", "Red", "ThroneRoom").EditorId);
        books = Marker(new CastleDecor.Group("Books", "Common", "Library").EditorId);
        idle = Marker(new CastleDecor.Group("Pottery", "Common", "Library").EditorId);
        set1 = Marker("BSC_ThemeHuntersShowroomMarker");
        set2 = Marker("BSC_ThemeImperialShowroomMarker");

        dragon = Element("Hunters", "Dragon", 1, carries: [], replaces: [fixtureBuilt, fixtureCommon]);
        rug = Element("Hunters", "HallRug", 1, carries: [carpetsBuilt, books], replaces: [lights]);
        court = Element("Imperial", "Court", 2, carries: [carpetsRed, books], replaces: []);
        Theme("Hunters", 1, "Hall of the Dragon Hunters", set1, dragon, rug);
        Theme("Imperial", 2, "Imperial Court", set2, court);
        controller = Place("BSC_DecorThemesRef", Scripts.Attach(ThemeStates.ControllerScript));
    }

    FormKey Place(string editorId, VirtualMachineAdapter scripts = null)
    {
        var placed = new PlacedObject(new FormKey(mod.ModKey, next++), Release) { EditorID = editorId, VirtualMachineAdapter = scripts, Placement = new Placement() };
        placed.Base.SetTo(PluginBuilder.Marker);
        cell.Persistent.Add(placed);
        return placed.FormKey;
    }

    FormKey Marker(string editorId) => Place(editorId);

    FormKey List(string editorId, IEnumerable<FormKey> items)
    {
        var list = new FormList(new FormKey(mod.ModKey, next++), Release) { EditorID = editorId };
        list.Items.AddRange(items.Select(i => i.ToLink<ISkyrimMajorRecordGetter>()));
        mod.FormLists.Add(list);
        return list.FormKey;
    }

    FormKey Element(string theme, string key, int number, FormKey[] carries, FormKey[] replaces, string script = ThemeStates.ElementScript)
    {
        string name = $"BSC_Theme{theme}{key}";
        return Place(name + "Ref", Scripts.Attach(script, Scripts.Of("Theme", number), Scripts.Of("Marker", Marker(name + "Marker")),
            Scripts.Of("Carries", List(name + "Carries", carries)), Scripts.Of("Replaces", List(name + "Replaces", replaces)), Scripts.Of("Needs", List(name + "Needs", []))));
    }

    void Theme(string key, int number, string title, FormKey showroom, params FormKey[] elements) =>
        Place($"BSC_Theme{key}Ref", Scripts.Attach(ThemeStates.ThemeScript, Scripts.Of("Number", number), Scripts.Of("Title", title),
            Scripts.Of("Elements", List($"BSC_Theme{key}Elements", elements)), Scripts.Of("Showroom", showroom)));

    FormKey MarkerOf(FormKey element) => States.Themes.SelectMany(t => t.Elements).Single(e => e.Reference == element).Marker;

    ThemeStates States => ThemeStates.Read(mod);

    IReadOnlySet<FormKey> On(string state) => States.On(ThemeState.Parse(state));

    [Fact]
    public void The_themes_are_read_by_their_scripts()
    {
        var states = States;
        Assert.Equal(controller, states.Controller);
        Assert.Equal(new[] { ("Hunters", 1, "Hall of the Dragon Hunters"), ("Imperial", 2, "Imperial Court") }, states.Themes.Select(t => (t.Key, t.Number, t.Title)));
        Assert.Equal(new[] { "Dragon", "HallRug" }, states.Themes[0].Elements.Select(e => e.Key));
        Assert.Equal(new[] { carpetsBuilt, books }, states.Themes[0].Elements[1].Carries);
        Assert.Equal(new ThemeStates.Layer("Carpets", "Red", "ThroneRoom"), states.Layers[carpetsRed]);
        Assert.Equal(new ThemeStates.Fixture("Lights", "ThroneRoom"), states.Fixtures[lights]);
        Assert.Equal(new ThemeStates.Fixture("Built", "ThroneNave"), states.Fixtures[fixtureBuilt]);
        Assert.Contains(idle, states.Markers);
    }

    [Theory]
    [InlineData("NewGame")]
    [InlineData("Bare")]
    public void The_bare_castle_shows_its_fixtures_and_the_first_showroom_set(string state) =>
        Assert.Equal(new[] { fixtureBuilt, fixtureCommon, lights, set1 }.ToHashSet(), On(state));

    [Fact]
    public void As_built_shows_every_layer_of_originals_and_no_element() =>
        Assert.Equal(new[] { fixtureBuilt, fixtureCommon, lights, carpetsBuilt, books, idle, set1 }.ToHashSet(), On("AsBuilt"));

    [Fact]
    public void A_theme_shows_its_elements_what_they_carry_and_the_fixtures_they_leave()
    {
        Assert.Equal(new[] { MarkerOf(dragon), MarkerOf(rug), carpetsBuilt, books, set1 }.ToHashSet(), On("Theme1"));
        Assert.Equal(new[] { MarkerOf(court), carpetsRed, books, fixtureBuilt, fixtureCommon, lights, set2 }.ToHashSet(), On("Theme2"));
    }

    [Fact]
    public void An_element_alone_shows_only_itself_on_the_bare_castle()
    {
        Assert.Equal(new[] { MarkerOf(rug), carpetsBuilt, books, fixtureBuilt, fixtureCommon, set1 }.ToHashSet(), On("Alone:1:HallRug"));
        Assert.Equal(new[] { MarkerOf(dragon), lights, set1 }.ToHashSet(), On("Alone:1:Dragon"));
        Assert.Equal(On("Theme1"), On("Owned:1:Dragon,HallRug"));
        Assert.Equal(On("Alone:1:Dragon"), On("Owned:1:Dragon"));
    }

    [Fact]
    public void Every_state_decides_every_marker()
    {
        var states = States;
        foreach (var state in states.Judged.Append(new ThemeState.AsBuilt()).Concat(states.Alone))
            Assert.Equal(states.Markers.Order(), states.Of(state).Keys.Order());
        Assert.Equal(new[] { "NewGame", "Bare", "Theme1", "Theme2" }, states.Judged.Select(s => s.ToString()));
        Assert.Equal(new[] { "Alone:1:Dragon", "Alone:1:HallRug", "Alone:2:Court" }, states.Alone.Select(s => s.ToString()));
    }

    [Fact]
    public void An_unknown_element_or_theme_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => On("Alone:1:Court"));
        Assert.Throws<InvalidOperationException>(() => On("Theme3"));
    }

    [Fact]
    public void A_plugin_without_the_controller_has_no_theme()
    {
        var states = ThemeStates.Read(new SkyrimMod(mod.ModKey, Release));
        Assert.False(states.HasThemes);
        Assert.Empty(states.Of(new ThemeState.Theme(1)));
    }

    [Fact]
    public void A_renamed_element_script_fails_loudly()
    {
        var renamed = Element("Imperial", "Gallery", 2, [], [], "BSC_Elements");
        Theme("Dwemer", 3, "Dwemer Arcanum", Marker("BSC_ThemeDwemerShowroomMarker"), renamed);
        Assert.Contains("is not a BSC_ThemeElement", Assert.Throws<InvalidOperationException>(() => States).Message);
    }

    [Fact]
    public void Two_controllers_are_refused()
    {
        Place("Another", Scripts.Attach(ThemeStates.ControllerScript));
        Assert.Throws<InvalidOperationException>(() => States);
    }

    [Theory]
    [InlineData("NewGame", false)]
    [InlineData("Bare", true)]
    [InlineData("AsBuilt", true)]
    [InlineData("Theme3", true)]
    [InlineData("Alone:2:Court", true)]
    [InlineData("Owned:1:Dragon,HallRug", true)]
    [InlineData("Theme1@3", true)]
    [InlineData("Theme1~", true)]
    [InlineData("NewGame~west", false)]
    [InlineData("Theme2@1~banquet,treasury", true)]
    public void A_state_reads_from_its_text(string text, bool othersBought)
    {
        var state = ThemeState.Parse(text);
        Assert.Equal(text, state.ToString());
        Assert.Equal(othersBought, state.OthersBought);
        Assert.Equal(state, ThemeState.Parse(text));
    }

    [Theory]
    [InlineData("Theme")]
    [InlineData("Theme0")]
    [InlineData("Alone:1")]
    [InlineData("Owned:x:Dragon")]
    [InlineData("bare")]
    [InlineData("~west")]
    public void A_wrong_state_is_refused(string text) => Assert.Throws<InvalidOperationException>(() => ThemeState.Parse(text));
}
