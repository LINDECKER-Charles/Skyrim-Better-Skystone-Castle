using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The walls outside that a theme dresses again, as the writers make them.</summary>
public class FacadeTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Persistent = 0x400;
    static readonly FormKey Stone = MiniThemes.Floor, Door = FormKey.Factory("900022:SkystoneCastle.esp");
    static readonly P3Float Beside = MiniWorld.Court + new P3Float(256, 0, 0), Far = MiniWorld.Court + new P3Float(900, 0, 0);

    const string Facade = "\"facade\": {\"palettes\": [\"Slate\"]},";

    static string Theme(string rule = Facade, string key = "Skyline") => """
        {"key": "Hunters", "number": 1, "title": "Hunters", "text": "Trophies.", "palettes": {"Slate": {"*": {"dfloor01": "keep\\boards.dds"}}}, "elements": [
          {"key": "KEY", "title": "Walls", "price": 1000, "text": "Slate.", RULE
           "pieces": [{"key": "statue", "base": "000801:Skyrim.esm", "at": [-12110, -25200, -5189], "zone": "Courtyard"}]}]}
        """.Replace("KEY", key).Replace("RULE", rule);

    readonly MiniWorld world = new();
    readonly PlacedObject tower, floor, second, third, door;
    readonly ThemePlanner planner;
    readonly ThemeWriter writer;

    public FacadeTests() : this(true) { }

    FacadeTests(bool dresses)
    {
        MiniThemes.AddBases(world.Game, world.Castle);
        world.Castle.Doors.Add(new Door(Door, Release) { EditorID = "Gate", Model = new Model { File = @"Keep\Floor.nif" } });
        var persistent = world.Castle.Worldspaces.Single().TopCell;
        var court = world.Castle.EnumerateMajorRecords<ICell>().Single(c => c.FormKey == Exterior.CastleCells[Exterior.GridOf(MiniWorld.Court)]);
        tower = Put(persistent.Persistent, 0x000B01, Stone, MiniWorld.Roof, Persistent | Exterior.FullLod | Exterior.VisibleWhenDistant);
        tower.Scale = 1.5f;
        tower.Placement.Rotation = new(0, 0, 1);
        (floor, second, third) = (Put(court.Temporary, 0x000B02, Stone, MiniWorld.Court), Put(court.Temporary, 0x000B03, Stone, Beside), Put(court.Temporary, 0x000B04, Stone, Far));
        door = Put(persistent.Persistent, 0x000B05, Door, MiniWorld.Court, Persistent);

        var cache = world.Masters.Append(world.Main).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var like = new Cell(new FormKey(world.Main.ModKey, 0x000800), Release) { EditorID = "Hall", Flags = Cell.Flag.IsInteriorCell };
        // What the showroom makes its glass from.
        world.Main.TextureSets.Add(new TextureSet(new FormKey(world.Main.ModKey, 0x000820), Release) { EditorID = "BSC_CastStone" });
        foreach (var (id, name) in new[] { (0x000822u, "BSC_PlainTemplate"), (0x000824u, "BSC_GlassTemplate") })
            world.Main.Statics.Add(new Static(new FormKey(world.Main.ModKey, id), Release) { EditorID = name });
        var layout = Showroom.Parse(MiniThemes.ShowroomJson) with { Models = MiniThemes.Models };
        var showroom = new ShowroomWriter(world.Builder, like, layout);
        showroom.Write();
        var decor = new CastleDecorWriter(world.Builder, world.Keys, cache, world.Castle, Layout.Zones(), (name, id, disabled) => showroom.PlaceHidden(name, id, disabled), [], [], shells: MiniThemes.Walls);
        decor.Write();
        planner = new(decor, Layout.Zones(), cache, layout, _ => true, 1, dresses);
        writer = new(world.Builder, decor, showroom, planner, _ => throw new InvalidOperationException("no section"));
    }

    void Write(string theme = null) => writer.Write([Themes.Parse(theme ?? Theme())], world.Keys.Fixed(Themes.ControllerKey, Themes.ControllerId));

    ThemeStates States => ThemeStates.Read(world.Main);
    FormKey Bare(string zone) => States.Fixtures.Single(f => f.Value == new ThemeStates.Fixture("Shell", zone)).Key;
    FormKey Dressed(string zone) => States.Shells.Single(s => s.Value.Zone == zone).Key;
    List<PlacedObject> Following(FormKey marker) => world.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EnableParent?.Reference.FormKey == marker).ToList();
    IReadOnlyList<FormKey> List(string editorId) => world.Main.FormLists.Single(l => l.EditorID == editorId).Items.Select(i => i.FormKey).ToList();

    [Fact]
    public void One_element_dresses_both_zones_and_hides_the_grey_walls_of_both()
    {
        Write();
        var element = States.Themes[0].Elements[0];
        Assert.Equal(new[] { Dressed("Courtyard"), Dressed("Skyline") }.Order(), element.Carries.Order());
        Assert.Equal(new[] { Bare("Courtyard"), Bare("Skyline") }.Order(), element.Replaces.Order());
        Assert.Empty(element.Needs);
    }

    /// <summary>A tower stays drawn from afar; the floor of the courtyard stays in the cell it loads with.</summary>
    [Fact]
    public void A_copy_keeps_the_place_the_cell_and_the_distance_of_its_original()
    {
        Write();
        var copy = Assert.Single(Following(Dressed("Skyline")));
        Assert.Equal((tower.Placement.Position, tower.Placement.Rotation, tower.Scale, tower.MajorRecordFlagsRaw, Exterior.PersistentCell),
            (copy.Placement.Position, copy.Placement.Rotation, copy.Scale, copy.MajorRecordFlagsRaw, world.HomeOf(copy)));
        var floors = Following(Dressed("Courtyard"));
        Assert.Equal(3, floors.Count);
        Assert.All(floors, f => Assert.Equal(0, f.MajorRecordFlagsRaw & Exterior.FullLod));
        var plain = Assert.Single(floors, f => f.MajorRecordFlagsRaw == 0);
        Assert.Equal(Exterior.CastleCells[Exterior.GridOf(MiniWorld.Court)], world.HomeOf(plain));
    }

    [Fact]
    public void The_grey_walls_only_gain_a_marker_and_the_door_is_left_alone()
    {
        Write();
        var borrowed = Assert.Single(Following(Bare("Skyline")));
        Assert.Equal((tower.FormKey, tower.MajorRecordFlagsRaw), (borrowed.FormKey, borrowed.MajorRecordFlagsRaw));
        Assert.DoesNotContain(world.Main.EnumerateMajorRecords<PlacedObject>(), p => p.FormKey == door.FormKey);
    }

    /// <summary>The script compares them piece by piece: the tower itself, and two floors of the courtyard, as far from one another as can be.</summary>
    [Fact]
    public void Witnesses_go_one_by_one()
    {
        Write();
        Assert.Equal([tower.FormKey], List("BSC_ShellWitnesses_Skyline"));
        var (stand, copies) = (List("BSC_ShellWitnesses_Courtyard"), List("BSC_ThemeHuntersShellWitnesses_Courtyard"));
        Assert.Equal((2, 2), (stand.Count, copies.Count));
        var placed = world.Main.EnumerateMajorRecords<PlacedObject>().ToDictionary(p => p.FormKey);
        Assert.Equal(stand.Select(s => placed[s].Placement.Position), copies.Select(c => placed[c].Placement.Position));
        Assert.All(stand.Concat(copies), w => Assert.Equal((Persistent, Exterior.PersistentCell), (placed[w].MajorRecordFlagsRaw, world.HomeOf(placed[w]))));
        Assert.Contains(Far, stand.Select(s => placed[s].Placement.Position));
    }

    [Fact]
    public void The_script_knows_what_stands_outside()
    {
        Write();
        Assert.Equal(new[] { Bare("Courtyard"), Bare("Skyline") }.Order(), List("BSC_ShellsOutside").Order());
        Assert.Equal(List("BSC_ShellMarkers").Select(m => m == Dressed("Skyline") ? Bare("Skyline") : m == Dressed("Courtyard") ? Bare("Courtyard") : m), List("BSC_ShellZones"));
    }

    /// <summary>People walked around the grey walls already: only the statue cuts their way.</summary>
    [Fact]
    public void The_copies_cut_no_way()
    {
        Write();
        Assert.Equal((0, 1), world.Builder.CutWays());
    }

    /// <summary>The gate block of the castle leaves out a door of its model with a set that only the game knows.</summary>
    [Fact]
    public void A_shape_that_the_castle_leaves_out_stays_out()
    {
        world.Castle.Statics[Stone].Model.AlternateTextures = [new AlternateTexture { Name = "Joints", Index = 1, NewTexture = ThemePlanner.NoTexture.ToLink<ITextureSetGetter>() }];
        Write(Theme().Replace("\"dfloor01\"", "\"*\""));
        var slate = world.Main.Statics.Single(s => s.EditorID.StartsWith("BSC_Wall_Hunters")).Model.AlternateTextures;
        Assert.Equal([0, 1], slate.Select(t => t.Index));
        Assert.Equal(ThemePlanner.NoTexture, slate[1].NewTexture.FormKey);
        Assert.NotEqual(ThemePlanner.NoTexture, slate[0].NewTexture.FormKey);
    }

    [Fact]
    public void One_switch_leaves_every_facade_out_and_the_rest_in()
    {
        var off = new FacadeTests(false);
        off.Write();
        Assert.Empty(off.States.Shells);
        Assert.DoesNotContain(off.States.Fixtures.Values, f => f.Part == "Shell");
        Assert.Single(off.Following(off.States.Themes[0].Elements[0].Marker));
        Assert.Empty(off.List("BSC_ShellsOutside"));
    }

    [Theory]
    [InlineData("Skyline")]
    [InlineData("#Outside")]
    [InlineData("Tamriel")]
    public void A_reshell_never_names_the_outside(string zones) =>
        Assert.Contains($"dresses {zones}, which lies outside", Assert.Throws<InvalidOperationException>(() => planner.Plan([Themes.Parse(Theme($"\"reshell\": [{{\"zones\": [\"{zones}\"], \"palettes\": [\"Slate\"]}}],"))])).Message);

    [Fact]
    public void A_palette_that_changes_nothing_outside_is_refused() =>
        Assert.Contains("changes nothing on the walls of Skyline", Assert.Throws<InvalidOperationException>(() => planner.Plan([Themes.Parse(Theme().Replace("dfloor01", "dtrim01").Replace("\"keep\\\\boards.dds\"", "null"))])).Message);

    [Theory]
    [InlineData(Facade, "Courtyard", "only the element Skyline has a facade")]
    [InlineData("\"facade\": {\"palettes\": []},", "Skyline", "only the element Skyline has a facade, with palettes")]
    [InlineData("\"facade\": {\"palettes\": [\"Wood\"]},", "Skyline", "there is no palette Wood")]
    public void A_facade_of_the_wrong_shape_is_refused(string rule, string key, string problem) =>
        Assert.Contains(problem, Assert.Throws<InvalidOperationException>(() => Themes.Parse(Theme(rule, key))).Message);

    PlacedObject Put(ICollection<IPlaced> group, uint id, FormKey piece, P3Float at, int flags = 0)
    {
        var placed = new PlacedObject(new FormKey(world.Castle.ModKey, id), Release) { Placement = new Placement { Position = at }, MajorRecordFlagsRaw = flags };
        placed.Base.SetTo(piece);
        group.Add(placed);
        return placed;
    }
}
