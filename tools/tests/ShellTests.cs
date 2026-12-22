using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The walls that a delivered theme had hidden, as the works bring them back.</summary>
public class ShellWriterTests
{
    readonly MiniCastle castle = new();
    readonly MiniThemes themes;

    public ShellWriterTests() => themes = castle.AddThemes();

    ThemeStates States => ThemeStates.Read(castle.Main);
    List<PlacedObject> Following(FormKey marker) => castle.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EnableParent?.Reference.FormKey == marker).ToList();
    IReadOnlyList<FormKey> List(uint id) => castle.Main.FormLists[new FormKey(castle.Main.ModKey, id)].Items.Select(i => i.FormKey).ToList();
    FormKey Own => Assert.Single(States.Walls, w => w.Value == "KeepWest").Key;
    FormKey Spare => Assert.Single(States.Spares, w => w.Value == "KeepWest").Key;

    /// <summary>Nothing of the themes names either: whatever the player buys, both keep the state that the plugin or the script gives them.</summary>
    [Fact]
    public void Both_markers_start_on_and_no_theme_knows_them()
    {
        foreach (var marker in new[] { Own, Spare })
        {
            Assert.Equal(0x400, castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == marker).MajorRecordFlagsRaw & 0xC00);
            Assert.DoesNotContain(marker, States.Themes.SelectMany(t => t.Elements).SelectMany(e => e.Carries.Concat(e.Replaces)));
            foreach (string list in new[] { "BSC_ThemeMarkers", "BSC_ThemeFixtures", "BSC_ThemeStartsOn", "BSC_ThemeIdleMarkers" })
                Assert.DoesNotContain(marker, castle.Main.FormLists.Single(l => l.EditorID == list).Items.Select(i => i.FormKey));
        }
    }

    [Fact]
    public void The_walls_of_the_castle_show_in_every_state_and_the_spare_ones_in_none()
    {
        foreach (var state in States.Judged.Concat(States.Alone).Append(new ThemeState.AsBuilt()))
        {
            Assert.Contains(Own, States.On(state));
            Assert.DoesNotContain(Spare, States.On(state));
        }
    }

    /// <summary>The very same static, hence the same textures: nobody sees the change. The walls of the other zone are left alone.</summary>
    [Fact]
    public void Each_wall_has_a_spare_one_on_its_spot()
    {
        var walls = themes.Floors.Take(4).ToList();
        Assert.Equal(walls.Select(f => f.FormKey).Order(), Following(Own).Select(f => f.FormKey).Where(k => k.ModKey != castle.Main.ModKey).Order());
        var spares = Following(Spare);
        Assert.Equal(4, spares.Count);
        foreach (var wall in walls)
            Assert.Single(spares, s => s.Base.FormKey == wall.Base.FormKey && s.Placement.Position == wall.Placement.Position && s.Placement.Rotation == wall.Placement.Rotation && (s.Scale ?? 1) == (wall.Scale ?? 1));
        Assert.All(spares, s => Assert.Equal(0, FormKeyStore.ThemeOf(s.FormKey.ID)));
    }

    /// <summary>The originals are not persistent: second ones of some of them answer for all, and the script compares them with the spare ones.</summary>
    [Fact]
    public void Persistent_pieces_answer_for_each_marker_on_the_same_spots()
    {
        var placed = castle.Main.EnumerateMajorRecords<PlacedObject>().ToDictionary(p => p.FormKey);
        var reference = placed[new FormKey(castle.Main.ModKey, ShellWriter.ReferenceId)];
        IReadOnlyList<FormKey> Told(FormKey list) => castle.Main.FormLists[list].Items.Select(i => i.FormKey).ToList();
        var own = Told(Told(((ScriptObjectProperty)reference.VirtualMachineAdapter.Scripts.Single().Properties.Single(p => p.Name == "Witnesses")).Object.FormKey).Single());
        var spare = Told(List(ShellWriter.SpareWitnessesId).Single());
        Assert.Equal(ShellWriter.Witnesses, own.Count);
        Assert.Equal(own.Select(w => placed[w].Placement.Position), spare.Select(w => placed[w].Placement.Position));
        Assert.All(own.Concat(spare), w => Assert.NotEqual(0, placed[w].MajorRecordFlagsRaw & 0x400));
        Assert.All(own, w => Assert.Equal(Own, placed[w].EnableParent.Reference.FormKey));
        Assert.All(spare, w => Assert.Equal(Spare, placed[w].EnableParent.Reference.FormKey));
        Assert.Equal([Spare], List(ShellWriter.SparesId));
    }

    /// <summary>The lights of the east are relit still, so they follow the marker of the relight. Nothing hides the lamp of the west any more.</summary>
    [Fact]
    public void What_no_theme_hides_any_more_follows_a_marker_that_stays_on()
    {
        var fixtures = States.Fixtures;
        var kept = Assert.Single(fixtures, f => f.Value.Part == "Hidden").Key;
        Assert.Equal([themes.WestLamp.FormKey], Following(kept).Select(p => p.FormKey));
        Assert.All(States.Judged, s => Assert.Contains(kept, States.On(s)));
        Assert.Contains(kept, castle.Main.FormLists.Single(l => l.EditorID == "BSC_ThemeStartsOn").Items.Select(i => i.FormKey));
        Assert.Equal(themes.EastLamps.Select(l => l.FormKey).Order(), Following(fixtures.Single(f => f.Value.Part == "Lights").Key).Select(p => p.FormKey).Order());
    }

    /// <summary>A theme file that no longer relights anything: its lights would stay off for ever in a save that has them so.</summary>
    [Fact]
    public void Lights_that_no_theme_relights_any_more_come_back()
    {
        var made = new MiniCastle();
        var without = made.AddThemes(MiniThemes.HuntersJson.Replace("\"relight\": [{\"to\": \"0C82C7:Skyrim.esm\", \"base\": \"900010:SkystoneCastle.esp\", \"zones\": \"KeepEast\"}]", "\"castle\": [\"Carpets@KeepEast\"]"));
        var states = ThemeStates.Read(made.Main);
        var kept = states.Fixtures.Single(f => f.Value == new ThemeStates.Fixture("Lights", "KeepEast")).Key;
        Assert.All(states.Judged, s => Assert.Contains(kept, states.On(s)));
        Assert.Equal(without.EastLamps.Select(l => l.FormKey).Order(), made.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EnableParent?.Reference.FormKey == kept).Select(p => p.FormKey).Order());
    }

    /// <summary>One lamp of two is relit now: the other keeps its marker, goes off with the first, and shows as it is among the lights of the theme.</summary>
    [Fact]
    public void A_light_that_a_theme_forgets_stays_lit()
    {
        var made = new MiniCastle();
        var now = made.AddThemes(MiniThemes.HuntersJson.Replace("\"base\": \"900010:SkystoneCastle.esp\", \"zones\": \"KeepEast\"", $"\"refs\": [\"{themes.EastLamps[0].FormKey}\"]"));
        var placed = made.Main.EnumerateMajorRecords<PlacedObject>().ToList();
        var lights = ThemeStates.Read(made.Main).Fixtures.Single(f => f.Value.Part == "Lights").Key;
        Assert.Equal(now.EastLamps.Select(l => l.FormKey).Order(), placed.Where(p => p.EnableParent?.Reference.FormKey == lights).Select(p => p.FormKey).Order());
        var twin = Assert.Single(placed, p => p.FormKey.ModKey == made.Main.ModKey && p.Placement.Position == now.EastLamps[1].Placement.Position && p.Base.FormKey == MiniThemes.Lamp);
        Assert.StartsWith("BSC_ThemeHunters", placed.Single(p => p.FormKey == twin.EnableParent.Reference.FormKey).EditorID);
    }

    /// <summary>The list that the game's castle is written from: every zone that was delivered, and nothing named twice.</summary>
    [Fact]
    public void The_delivered_list_names_each_reference_once()
    {
        var delivered = Delivered.Read();
        int Of(string start) => delivered.Count(g => g.Marker.StartsWith(start));
        Assert.Equal((32, 24, 7, 414), (Of("BSC_Shell_"), Of("BSC_Lights_"), Of("BSC_Hidden_"), delivered.Count));
        Assert.Distinct(delivered.SelectMany(g => g.References));
        Assert.Distinct(delivered.Select(g => g.Id));
        var zones = Layout.Zones();
        Assert.All(delivered.Where(g => g.Fixture != null), g => Assert.True(zones.Contains(g.Fixture.Value.Zone) && g.Fixture.Value.EditorId == g.Marker));
        // The pedestals of the six collections hold their cups, eggs and dolls.
        Assert.Equal(291, delivered.Single(g => g.Marker == "BSC_Shell_CollectionHall").References.Count(r => r.ModKey.Name.StartsWith("BetterSkystoneCastle-")));
    }
}

/// <summary>The things of the bare castle that an element hides one at a time.</summary>
public class HiddenThingTests
{
    const string Banners = "\"replaces\": [\"Fixture.Built@KeepWest\"],", Lights = "\"key\": \"Lights\", \"title\": \"Lights\",";

    readonly MiniCastle castle = new();
    readonly MiniThemes themes;

    public HiddenThingTests() => themes = castle.AddThemes(hidden: false);

    PlacedObject Floor => themes.Floors[0];

    /// <summary>A lamp that a save holds as put out with the lights of its room would never come back with a marker of its own.</summary>
    [Fact]
    public void A_thing_hidden_before_with_another_marker_is_refused()
    {
        var lamp = themes.WestLamp;
        var hiding = Themes.Parse(Hiding(lamp));
        var refused = Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([hiding, themes.Themes[1]], [new("BSC_Lights_KeepWest", 0, [lamp.FormKey])]));
        Assert.Contains("which a save may hold as hidden behind BSC_Lights_KeepWest", refused.Message);
        themes.Planner.Plan([hiding, themes.Themes[1]]);
    }

    static string Hiding(params IPlacedObjectGetter[] things) => MiniThemes.HuntersJson.Replace(Banners, $"{Banners} \"hides\": [{string.Join(", ", things.Select(t => $"\"{t.FormKey}\""))}],");

    /// <summary>A thing follows its own marker, which the element replaces; the bare castle shows it, and no other thing goes with it.</summary>
    [Fact]
    public void A_thing_goes_with_its_own_marker()
    {
        var made = new MiniCastle();
        made.AddThemes(Hiding(Floor, themes.WestLamp), hidden: false);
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

    /// <summary>A reference follows one marker, and a wall that a save may hold as hidden keeps that of its walls.</summary>
    [Fact]
    public void A_wall_that_was_hidden_with_its_zone_is_not_hidden_alone() =>
        Assert.Contains("behind BSC_Shell_KeepWest", Assert.Throws<InvalidOperationException>(() => new MiniCastle().AddThemes(Hiding(Floor))).Message);

    [Fact]
    public void Two_elements_may_hide_the_same_thing()
    {
        var made = new MiniCastle();
        made.AddThemes(Hiding(Floor).Replace(Lights, $"{Lights} \"hides\": [\"{Floor.FormKey}\"],"), hidden: false);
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
