using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What takes the place of a texture, by the palettes of a theme.</summary>
public class PalettesTests
{
    static Themes.Skin Skin(string name) => new(name + ".dds");

    static Dictionary<string, Dictionary<string, Themes.Skin>> Palette(params (string Family, string Old, string New)[] rules) =>
        rules.GroupBy(r => r.Family).ToDictionary(g => g.Key, g => g.ToDictionary(r => r.Old, r => r.New == null ? null : Skin(r.New)));

    static string Find(string texture, params Dictionary<string, Dictionary<string, Themes.Skin>>[] palettes) => Palettes.Find(palettes, @"keep\floor.nif", texture)?.Diffuse;

    [Fact]
    public void The_longest_family_that_names_the_texture_decides() =>
        Assert.Equal("near.dds", Find("slate", Palette(("*", "slate", "far"), (@"keep\*", "slate", "near"))));

    [Fact]
    public void A_name_comes_before_any_texture_even_in_a_shorter_family() =>
        Assert.Equal("named.dds", Find("slate", Palette(("*", "slate", "named"), (@"keep\*", "*", "any"))));

    [Fact]
    public void The_first_palette_that_says_something_decides()
    {
        var first = Palette(("*", "slate", "first"));
        var second = Palette((@"keep\floor.nif", "slate", "second"), ("*", "wood", "other"));
        Assert.Equal("first.dds", Find("slate", first, second));
        Assert.Equal("other.dds", Find("WOOD", first, second));
        Assert.Null(Find("glass", first, second));
    }

    [Fact]
    public void Null_keeps_the_texture_whatever_the_next_palette_says() => Assert.Null(Find("slate", Palette(("*", "slate", null)), Palette(("*", "*", "any"))));

    [Fact]
    public void A_family_is_a_whole_path()
    {
        Assert.True(Palettes.Matches(@"keep\fl*", @"keep\floor.nif"));
        Assert.False(Palettes.Matches("floor.nif", @"keep\floor.nif"));
        Assert.False(Palettes.Matches(@"keep\floor.nif", @"keep\floorznif"));
    }
}

/// <summary>The walls that an element dresses again, as the writers make them.</summary>
public class ShellWriterTests
{
    const string From = "\"replaces\": [\"Fixture.Built@KeepWest\"],";
    const string Reshell = From + " \"reshell\": [{\"zones\": [\"KeepWest\"], \"palettes\": [\"Wood\"]}],";

    static string Hunters(string palettes = "{\"Wood\": {\"*\": {\"dfloor01\": \"keep\\\\boards.dds\", \"dstonewall01\": \"keep\\\\logs.dds\"}}}", string reshell = Reshell) =>
        MiniThemes.HuntersJson.Replace("\"elements\": [", $"\"palettes\": {palettes}, \"elements\": [").Replace(From, reshell);

    readonly MiniCastle castle = new();
    readonly MiniThemes themes;

    public ShellWriterTests() => themes = castle.AddThemes(Hunters());

    ThemeStates States => ThemeStates.Read(castle.Main);
    List<PlacedObject> Following(FormKey marker) => castle.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EnableParent?.Reference.FormKey == marker).ToList();
    FormKey Bare => States.Fixtures.Single(f => f.Value.Part == "Shell").Key;
    FormKey Dressed => States.Shells.Single().Key;

    [Fact]
    public void The_castle_has_one_marker_of_walls_that_starts_on_and_the_theme_one_that_starts_off()
    {
        Assert.Equal(new ThemeStates.Fixture("Shell", "KeepWest"), States.Fixtures[Bare]);
        Assert.Equal(new ThemeStates.Shell("Hunters", "KeepWest"), States.Shells[Dressed]);
        var banners = States.Themes[0].Elements[0];
        Assert.Contains(Dressed, banners.Carries);
        Assert.Contains(Bare, banners.Replaces);
        Assert.Contains(Bare, States.On(new ThemeState.NewGame()));
        Assert.DoesNotContain(Dressed, States.On(new ThemeState.NewGame()));
        Assert.Contains(Dressed, States.On(new ThemeState.Theme(1)));
        Assert.DoesNotContain(Bare, States.On(new ThemeState.Theme(1)));
    }

    /// <summary>Same model, place, turn and scale. The walls of the other zone are left alone.</summary>
    [Fact]
    public void Each_wall_of_the_zone_has_a_copy_on_the_same_spot()
    {
        var copies = Following(Dressed);
        Assert.Equal(4, copies.Count);
        foreach (var wall in themes.Floors.Take(4))
            Assert.Single(copies, c => c.Placement.Position == wall.Placement.Position && c.Placement.Rotation == wall.Placement.Rotation && (c.Scale ?? 1) == (wall.Scale ?? 1));
        Assert.Equal(themes.Floors.Take(4).Select(f => f.FormKey).Order(), Following(Bare).Select(f => f.FormKey).Where(k => k.ModKey.Name == "SkystoneCastle").Order());
        Assert.All(copies, c => Assert.Equal(1, FormKeyStore.ThemeOf(c.FormKey.ID)));
    }

    /// <summary>A room of this mod is made of statics that the works have just written: the link cache does not know them.</summary>
    [Fact]
    public void A_wall_whose_model_is_ours_is_a_wall_too()
    {
        var made = new MiniCastle();
        var mini = made.AddThemes();
        var floor = made.Builder.Place(made.Keep, "room:logs", made.Builder.Add(new Static(made.Builder.Key("stat:Logs"), SkyrimRelease.SkyrimSE) { Model = new Model { File = @"Keep\Wall.nif" } }).FormKey, mini.Floors[2].Placement.Position, default);
        Assert.False(mini.Cache.TryResolve<IStaticGetter>(floor.Base.FormKey, out _));
        var decor = new CastleDecorWriter(made.Builder, made.Keys, mini.Cache, (ISkyrimModGetter)made.Plugins[1], mini.Zones, (_, _, _) => null, [], [], shells: MiniThemes.Walls);
        Assert.Contains(decor.WallsIn("KeepWest"), w => w.FormKey == floor.FormKey);
    }

    /// <summary>The number of a shape is its place among the shapes of its model, and a shape without a rule keeps its texture.</summary>
    [Fact]
    public void A_copy_wears_the_textures_of_the_palette_on_the_shapes_that_wore_the_old_ones()
    {
        var floor = Assert.Single(castle.Main.Statics, s => s.EditorID == "BSC_Wall_Hunters_Wood_Floor");
        Assert.Equal(@"Keep\Floor.nif", floor.Model.File.GivenPath);
        var slabs = Assert.Single(floor.Model.AlternateTextures);
        Assert.Equal(("Slabs", 0), (slabs.Name, slabs.Index));
        var skin = castle.Main.TextureSets.Single(t => t.FormKey == slabs.NewTexture.FormKey);
        Assert.Equal((@"keep\boards.dds", @"keep\boards_n.dds"), (skin.Diffuse?.GivenPath, skin.NormalOrGloss?.GivenPath));
        Assert.Null(skin.Environment);
    }

    /// <summary>A shape whose shader reflects keeps its cube map when the palette gives none.</summary>
    [Fact]
    public void A_shape_that_shines_keeps_a_cube_map()
    {
        var wall = castle.Main.Statics.Single(s => s.EditorID == "BSC_Wall_Hunters_Wood_Wall");
        var skin = castle.Main.TextureSets.Single(t => t.FormKey == wall.Model.AlternateTextures.Single().NewTexture.FormKey);
        Assert.Equal(@"cubemaps\stone_e.dds", skin.Environment?.GivenPath);
    }

    /// <summary>The originals are not persistent: persistent copies of some of them answer for all.</summary>
    [Fact]
    public void Persistent_pieces_answer_for_each_marker()
    {
        var witnesses = States.Witnesses;
        Assert.Equal(2 * ShellWriter.Witnesses, witnesses.Count);
        var placed = castle.Main.EnumerateMajorRecords<PlacedObject>().Where(p => witnesses.Contains(p.FormKey)).ToList();
        Assert.All(placed, p => Assert.NotEqual(0, p.MajorRecordFlagsRaw & 0x400));
        Assert.Equal(ShellWriter.Witnesses, placed.Count(p => p.EnableParent.Reference.FormKey == Bare));
        Assert.Equal(ShellWriter.Witnesses, placed.Count(p => p.EnableParent.Reference.FormKey == Dressed));
    }

    [Fact]
    public void The_script_finds_its_reference_at_its_number_even_without_walls()
    {
        foreach (var made in new[] { castle, WithThemes(null) })
            Assert.Equal("BSC_ThemeShellsRef", made.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey.ID == ShellWriter.ReferenceId).EditorID);
    }

    static MiniCastle WithThemes(string hunters)
    {
        var made = new MiniCastle();
        made.AddThemes(hunters);
        return made;
    }

    [Theory]
    [InlineData("{\"Wood\": {\"elsewhere\\\\*\": {\"dfloor01\": \"keep\\\\boards.dds\"}, \"*\": {\"dfloor01\": \"keep\\\\boards.dds\"}}}", "matches no model of the walls")]
    [InlineData("{\"Wood\": {\"*\": {\"dfloor01\": \"keep\\\\boards.dds\", \"dflor02\": \"keep\\\\boards.dds\"}}}", "no shape wears dflor02")]
    [InlineData("{\"Wood\": {\"*\": {\"dfloor01\": null}}}", "changes nothing on the walls of KeepWest")]
    public void A_palette_that_would_change_nothing_is_refused(string palettes, string problem) => Refuses(Hunters(palettes), problem);

    [Fact]
    public void Two_elements_of_a_theme_cannot_dress_one_zone() =>
        Refuses(Hunters().Replace("\"relight\": [{\"to\"", "\"reshell\": [{\"zones\": [\"KeepWest\"], \"palettes\": [\"Wood\"]}], \"relight\": [{\"to\""), "dresses the walls of KeepWest twice");

    /// The west holds two floors, then two walls 256 further.
    const string Coats = "{\"Wood\": {\"*\": {\"*\": \"keep\\\\boards.dds\"}}, \"Gold\": {\"*\": {\"*\": \"keep\\\\gold.dds\"}}}";

    static string TwoRules(string limits, string rest = "{\"zones\": [\"KeepWest\"], \"palettes\": [\"Wood\"]}") =>
        Hunters(Coats, From + $" \"reshell\": [{rest}, {{\"zones\": [\"KeepWest\"], \"palettes\": [\"Gold\"], {limits}}}],");

    static List<string> SkinsOf(MiniCastle made)
    {
        var marker = ThemeStates.Read(made.Main).Shells.Single().Key;
        return made.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EnableParent?.Reference.FormKey == marker).OrderBy(p => p.Placement.Position.Y).ThenBy(p => p.Placement.Position.X)
            .Select(p => made.Main.Statics.FirstOrDefault(s => s.FormKey == p.Base.FormKey)?.EditorID ?? "as it was").ToList();
    }

    /// <summary>One marker and one copy of each wall, whatever the number of rules; the rule without limits takes the rest, even written first.</summary>
    [Theory]
    [InlineData("\"box\": [-10, 200, -10, 1000, 300, 10]")]
    [InlineData("\"box\": [-10, 256, -10, 257, 257, 10], \"above\": 0, \"below\": 1")]
    public void A_rule_with_limits_dresses_the_walls_it_holds_and_the_other_one_the_rest(string limits) =>
        Assert.Equal(["BSC_Wall_Hunters_Wood_Floor", "BSC_Wall_Hunters_Wood_Floor", "BSC_Wall_Hunters_Gold_Wall", "BSC_Wall_Hunters_Gold_Wall"], SkinsOf(WithThemes(TwoRules(limits))));

    [Fact]
    public void Heights_hold_from_above_to_below()
    {
        var rule = new Themes.ReshellRule(["Forge"], ["Wood"], Above: 150, Below: 400);
        Assert.Equal(new[] { false, true, true, false }, new[] { 149.9f, 150, 399.9f, 400 }.Select(z => rule.Holds(new(0, 0, z))));
        Assert.True(new Themes.ReshellRule(["Forge"], ["Wood"]).Holds(default));
    }

    /// <summary>No theme changes the other walls: they stay where they are, without a marker nor a copy.</summary>
    [Fact]
    public void What_no_rule_holds_is_left_alone() =>
        Assert.Equal(["BSC_Wall_Hunters_Wood_Floor"], SkinsOf(WithThemes(Hunters(Coats, Reshell.Replace("[\"Wood\"]}", "[\"Wood\"], \"box\": [200, -10, -10, 300, 10, 10]}")))));

    [Theory]
    [InlineData("\"above\": 5000", "Gold: its limits leave it no wall of KeepWest")]
    [InlineData("\"note\": \"no limit\"", "only one of its rules may be without limits")]
    public void Rules_that_cannot_both_hold_are_refused(string limits, string problem) => Refuses(TwoRules(limits), problem);

    [Fact]
    public void A_zone_without_walls_is_refused() =>
        Refuses(Hunters(reshell: Reshell.Replace("[\"KeepWest\"]", "[\"Vault\"]")), "dresses the walls of Vault, which has none");

    [Fact]
    public void A_texture_that_no_archive_holds_is_refused_but_not_one_of_ours()
    {
        var planner = new ThemePlanner(themes.Decor, themes.Zones, themes.Cache, themes.Showroom, path => !path.StartsWith("textures"), MiniThemes.Elements);
        var refused = Assert.Throws<InvalidOperationException>(() => planner.Plan([Themes.Parse(Hunters()), themes.Themes[1]]));
        Assert.Contains(@"no archive holds textures\keep\boards_n.dds", refused.Message);
        planner.Plan([Themes.Parse(Hunters("{\"Wood\": {\"*\": {\"*\": \"BSC\\\\Boards.dds\"}}}")), themes.Themes[1]]);
    }

    void Refuses(string hunters, string problem)
    {
        Assert.NotEqual(Hunters(), hunters);
        Assert.Contains(problem, Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(hunters), themes.Themes[1]])).Message);
    }
}

/// <summary>The things of the bare castle that an element hides one at a time.</summary>
public class HiddenThingTests
{
    const string Banners = "\"replaces\": [\"Fixture.Built@KeepWest\"],", Lights = "\"key\": \"Lights\", \"title\": \"Lights\",";

    readonly MiniCastle castle = new();
    readonly MiniThemes themes;

    public HiddenThingTests() => themes = castle.AddThemes();

    PlacedObject Floor => themes.Floors[0];

    static string Hiding(params IPlacedObjectGetter[] things) => MiniThemes.HuntersJson.Replace(Banners, $"{Banners} \"hides\": [{string.Join(", ", things.Select(t => $"\"{t.FormKey}\""))}],");

    /// <summary>A thing follows its own marker, which the element replaces; the bare castle shows it, and no other thing goes with it.</summary>
    [Fact]
    public void A_thing_goes_with_its_own_marker()
    {
        var made = new MiniCastle();
        made.AddThemes(Hiding(Floor, themes.WestLamp));
        var states = ThemeStates.Read(made.Main);
        var hidden = states.Fixtures.Where(f => f.Value.Part == "Hidden").ToList();
        Assert.Equal(2, hidden.Count);
        Assert.All(hidden, h => Assert.Equal("KeepWest", h.Value.Zone));
        var (bare, dressed) = (states.On(new ThemeState.NewGame()), states.On(ThemeState.Parse("Alone:1:Banners")));
        foreach (var thing in new[] { Floor, themes.WestLamp })
        {
            var marker = made.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == thing.FormKey).EnableParent.Reference.FormKey;
            Assert.Contains(marker, hidden.Select(h => h.Key));
            Assert.Single(made.Main.EnumerateMajorRecords<PlacedObject>(), p => p.EnableParent?.Reference.FormKey == marker);
            Assert.Contains(marker, states.Themes[0].Elements[0].Replaces);
            Assert.Contains(marker, bare);
            Assert.DoesNotContain(marker, dressed);
        }
    }

    /// <summary>A reference follows one marker: what an element hides alone is no wall of its zone any more, for no theme.</summary>
    [Fact]
    public void A_hidden_wall_is_no_longer_dressed()
    {
        const string Wood = "\"palettes\": {\"Wood\": {\"*\": {\"*\": \"keep\\\\boards.dds\"}}}, \"elements\": [";
        var made = new MiniCastle();
        made.AddThemes(Hiding(Floor).Replace("\"elements\": [", Wood).Replace("\"hides\"", "\"reshell\": [{\"zones\": [\"KeepWest\"], \"palettes\": [\"Wood\"]}], \"hides\""));
        var shell = ThemeStates.Read(made.Main).Shells.Single().Key;
        var copies = made.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EnableParent?.Reference.FormKey == shell).ToList();
        Assert.Equal(3, copies.Count);
        Assert.DoesNotContain(copies, c => c.Placement.Position == Floor.Placement.Position);
    }

    [Fact]
    public void Two_elements_may_hide_the_same_thing()
    {
        var made = new MiniCastle();
        made.AddThemes(Hiding(Floor).Replace(Lights, $"{Lights} \"hides\": [\"{Floor.FormKey}\"],"));
        var states = ThemeStates.Read(made.Main);
        var marker = Assert.Single(states.Fixtures, f => f.Value.Part == "Hidden").Key;
        Assert.All(states.Themes[0].Elements, e => Assert.Contains(marker, e.Replaces));
    }

    [Fact]
    public void What_follows_a_marker_already_is_refused() => Refuses("it already follows a marker", castle.Main.EnumerateMajorRecords<PlacedObject>().First(p => p.Base.FormKey == MiniThemes.Banner && p.FormKey.ModKey != castle.Main.ModKey));

    [Fact]
    public void A_thing_that_the_game_keeps_in_mind_is_refused()
    {
        Floor.MajorRecordFlagsRaw |= 0x400;
        Refuses("another reference looks for it", Floor);
    }

    [Fact]
    public void A_thing_that_another_reference_names_is_refused()
    {
        themes.Floors[1].LinkedReferences.Add(new LinkedReferences { Reference = Floor.FormKey.ToLink<IPlacedGetter>() });
        Refuses("another reference looks for it", Floor);
    }

    [Fact]
    public void Ground_that_people_walk_on_is_refused()
    {
        castle.Keep.NavigationMeshes.Add(Mesh(100));
        Refuses("people walk on it", Floor);
    }

    /// <summary>An emblem high on a wall, of a model that also makes walls: nobody walks near it.</summary>
    [Fact]
    public void What_hangs_out_of_reach_may_go()
    {
        castle.Keep.NavigationMeshes.Add(Mesh(-400));
        themes.Planner.Plan([Themes.Parse(Hiding(Floor)), themes.Themes[1]]);
    }

    static readonly FormKey Platform = FormKey.Factory("900030:SkystoneCastle.esp");

    /// <summary>Not the model of a wall: a platform of 400 by 400, with the mesh of those who stand on it, or of those who walk around it.</summary>
    [Theory]
    [InlineData(20, false, true)]
    [InlineData(20, true, true)]
    [InlineData(0, false, false)]
    [InlineData(0, true, false)]
    public void Any_piece_that_people_stand_on_is_refused(float height, bool isMoveable, bool isRefused)
    {
        var made = new MiniCastle();
        var bounds = PluginBuilder.Bounds(-200, -200, 0, 200, 200, 20);
        var model = new Model { File = @"Clutter\Platform.nif" };
        if (isMoveable) made.Plugins[1].MoveableStatics.Add(new MoveableStatic(Platform, SkyrimRelease.SkyrimSE) { Model = model, ObjectBounds = bounds });
        else made.Plugins[1].Statics.Add(new Static(Platform, SkyrimRelease.SkyrimSE) { Model = model, ObjectBounds = bounds });
        var placed = Place(Platform, new(-1000, 0, 0), made);
        made.Keep.NavigationMeshes.Add(Mesh(height, -1000));
        var problem = Record.Exception(() => made.AddThemes(Hiding(placed)));
        if (isRefused) Assert.Contains("people stand on it", Assert.IsType<InvalidOperationException>(problem).Message);
        else Assert.Null(problem);
    }

    /// <summary>A box of collision has no model: it is there to carry somebody, or to stop them.</summary>
    [Fact]
    public void An_invisible_wall_is_refused()
    {
        var made = new MiniCastle();
        made.Plugins[1].Statics.Add(new Static(Platform, SkyrimRelease.SkyrimSE));
        var placed = Place(Platform, new(-1000, 0, 0), made);
        placed.Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = new(100, 100, 100) };
        Assert.Contains("people stand on it", Assert.Throws<InvalidOperationException>(() => made.AddThemes(Hiding(placed))).Message);
    }

    [Fact]
    public void What_holds_something_to_take_is_refused()
    {
        var rock = Place(castle.Plugins[0].MiscItems.Single(m => m.EditorID == "Rock").FormKey, new(0, 0, 20));
        Refuses($"{rock.FormKey} (Rock) stands on it", Floor);
        Refuses("only a STAT, MSTT, SOUN or LIGH may go", rock);
    }

    [Fact]
    public void A_light_that_a_theme_relights_is_refused() =>
        Assert.Contains("a light that a theme relights", Assert.Throws<InvalidOperationException>(() => new MiniCastle().AddThemes(Hiding(themes.EastLamps[0]))).Message);

    [Fact]
    public void A_thing_out_of_the_rooms_is_refused() =>
        Assert.Contains("stands in no room", Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(Hiding(castle.SectionMarker)), themes.Themes[1]])).Message);

    PlacedObject Place(FormKey item, P3Float at, MiniCastle made = null)
    {
        var placed = new PlacedObject(FormKey.Factory("000BF0:SkystoneCastle.esp"), SkyrimRelease.SkyrimSE) { Placement = new Placement { Position = at } };
        placed.Base.SetTo(item);
        (made ?? castle).Keep.Temporary.Add(placed);
        return placed;
    }

    static NavigationMesh Mesh(float height, float x = 0)
    {
        var data = new NavigationMeshData();
        foreach (var corner in new P3Float[] { new(x - 50, -50, height), new(x + 50, -50, height), new(x, 50, height) }) data.Vertices.Add(corner);
        data.Triangles.Add(new NavmeshTriangle { Vertices = new P3Int16(0, 1, 2) });
        return new(FormKey.Factory("000BF1:SkystoneCastle.esp"), SkyrimRelease.SkyrimSE) { Data = data };
    }

    void Refuses(string problem, IPlacedObjectGetter thing) =>
        Assert.Contains(problem, Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(Hiding(thing)), themes.Themes[1]])).Message);
}

/// <summary>Fog and light of the rooms, as the writers make them.</summary>
public class AirWriterTests
{
    const string From = "\"key\": \"Lights\", \"title\": \"Lights\",";
    static readonly FormKey Dim = FormKey.Factory("900030:SkystoneCastle.esp"), Golden = FormKey.Factory("900031:SkystoneCastle.esp");

    static string Hunters(string rules) => MiniThemes.HuntersJson.Replace(From, $"\"key\": \"Atmosphere\", \"title\": \"Air\", \"atmosphere\": [{rules}],");

    const string Fog = "{\"zones\": [\"00Skystone\"], \"fog\": {\"near\": 200, \"far\": 6000, \"color\": [90, 60, 30]}}";

    static (MiniCastle Castle, MiniThemes Themes) Made(string rules)
    {
        var castle = new MiniCastle();
        var masters = castle.Plugins[1];
        masters.LightingTemplates.Add(new LightingTemplate(Dim, SkyrimRelease.SkyrimSE) { FogNearColor = System.Drawing.Color.FromArgb(0, 10, 20, 30), FogFarColor = System.Drawing.Color.FromArgb(0, 40, 50, 60) });
        masters.LightingTemplates.Add(new LightingTemplate(Golden, SkyrimRelease.SkyrimSE));
        var room = Room(castle);
        room.LightingTemplate.SetTo(Dim);
        room.Lighting = new CellLighting { FogNear = 5, FogFar = 12000, FogPower = 0.7f, Inherits = CellLighting.Inherit.AmbientColor | CellLighting.Inherit.FogColor };
        return (castle, castle.AddThemes(Hunters(rules)));
    }

    static Cell Room(MiniCastle castle) => castle.Main.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "00Skystone");

    static IReadOnlyDictionary<string, ScriptProperty> Air(MiniCastle castle, string name) =>
        castle.Placed("BSC_Air_00Skystone_" + name).VirtualMachineAdapter.Scripts.Single().Properties.ToDictionary(p => p.Name);

    static float Number(ScriptProperty property) => ((ScriptFloatProperty)property).Data;
    static IEnumerable<int> Numbers(ScriptProperty property) => ((ScriptIntListProperty)property).Data;
    static FormKey Record(ScriptProperty property) => ((ScriptObjectProperty)property).Object.FormKey;

    /// <summary>The room takes the colours of its template as its own: it looks the same, and a script can then change them.</summary>
    [Fact]
    public void A_room_keeps_the_fog_of_its_template_as_its_own()
    {
        var (castle, _) = Made(Fog);
        var room = Room(castle);
        Assert.Equal(CellLighting.Inherit.AmbientColor, room.Lighting.Inherits);
        Assert.Equal((10, 60), (room.Lighting.FogNearColor.R, room.Lighting.FogFarColor.B));
        var bare = Air(castle, "Bare");
        Assert.Equal(new[] { 10, 20, 30, 40, 50, 60 }, Numbers(bare["FogColors"]));
        Assert.Equal((5f, 12000f, 0.7f), (Number(bare["FogNear"]), Number(bare["FogFar"]), Number(bare["FogPower"])));
        Assert.Equal(Dim, Record(bare["Template"]));
        Assert.DoesNotContain("Element", bare.Keys);
    }

    [Fact]
    public void An_air_is_whole_whatever_the_rule_leaves_out()
    {
        var fog = Air(Made(Fog).Castle, "Hunters");
        Assert.Equal(new[] { 90, 60, 30, 90, 60, 30 }, Numbers(fog["FogColors"]));
        Assert.Equal(Dim, Record(fog["Template"]));
        var light = Air(Made($"{{\"zones\": [\"KeepWest\", \"KeepEast\"], \"template\": \"{Golden}\"}}").Castle, "Hunters");
        Assert.Equal(new[] { 10, 20, 30, 40, 50, 60 }, Numbers(light["FogColors"]));
        Assert.Equal(Golden, Record(light["Template"]));
    }

    /// <summary>A save keeps the values of a reference it knows: other values come on another one.</summary>
    [Fact]
    public void New_values_come_on_a_new_reference()
    {
        var castle = Made(Fog).Castle;
        string key = Assert.Single(castle.Keys.MainIds.Keys, k => k.StartsWith("air:00Skystone:Hunters:"));
        Assert.Contains("200,6000,1,90,60,30", key);
    }

    [Theory]
    [InlineData("{\"zones\": [\"KeepWest\"], \"template\": \"900031:SkystoneCastle.esp\"}", "leaves out KeepEast")]
    [InlineData("{\"zones\": [\"Vault\"], \"template\": \"900010:SkystoneCastle.esp\"}", "is no lighting template")]
    [InlineData(Fog + ", " + Fog, "gives 00Skystone two atmospheres")]
    public void A_rule_that_cannot_hold_is_refused(string rules, string problem)
    {
        var themes = Made(Fog).Themes;
        Assert.Contains(problem, Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(Hunters(rules)), themes.Themes[1]])).Message);
    }

    [Fact]
    public void A_room_under_the_sky_is_refused()
    {
        var (castle, themes) = Made(Fog);
        Room(castle).Flags |= Cell.Flag.ShowSky;
        Assert.Contains("where the sky shows", Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan(themes.Themes)).Message);
    }
}
