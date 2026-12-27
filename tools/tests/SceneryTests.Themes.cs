using System.Numerics;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>The rooms judged in the states of the decoration themes, on a made-up room of our plugin.</summary>
public class SceneryThemeTests
{
    readonly ThemedRoom room = new();
    readonly FormKey shelf, table, vase;

    public SceneryThemeTests()
    {
        shelf = room.Block("shelf", new(-40, -15, 0), new(40, 15, 120));
        table = room.Block("table", new(-60, -60, 0), new(60, 60, 100));
        vase = room.Block("vase", new(-10, -10, 0), new(10, 10, 30));
    }

    IReadOnlyList<string> Judge(Func<Piece, bool> judged = null)
    {
        var reader = room.Reader();
        // The made-up room has no door: the walk of the reach check is not asked here.
        return new CellJudge(reader, ThemedRoom.Cell, ThemedRoom.Seen, CollisionLayers.Everything, judged).Problems().Where(p => !p.Contains("cannot walk")).ToList();
    }

    /// The vase stands inside the table: in two themes they never show together, in one they do.
    [Theory]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void Two_themes_may_share_a_place_two_elements_of_one_theme_may_not(int second, bool sunk)
    {
        var desk = room.Element("Hunters", 1, "Desk");
        var flowers = room.Element(second == 1 ? "Hunters" : "Imperial", second, "Flowers");
        room.Place(table, new(0, 0, 0), desk.Marker);
        room.Place(vase, new(0, 0, 0), flowers.Marker);
        if (second == 1) room.Theme("Hunters", 1, desk.Reference, flowers.Reference);
        else
        {
            room.Theme("Hunters", 1, desk.Reference);
            room.Theme("Imperial", 2, flowers.Reference);
        }
        room.Controller();
        Assert.Equal(sunk, Judge().Any(p => p.Contains("sunk")));
    }

    /// The vase stands on the table of another element: with the whole theme it rests, alone on the bare castle it floats.
    [Fact]
    public void A_piece_resting_on_the_piece_of_another_element_floats_when_its_element_stands_alone()
    {
        var (desk, flowers) = (room.Element("Hunters", 1, "Desk"), room.Element("Hunters", 1, "Flowers"));
        room.Place(table, new(0, 0, 0), desk.Marker);
        room.Place(vase, new(0, 0, 100), flowers.Marker);
        room.Theme("Hunters", 1, desk.Reference, flowers.Reference);
        room.Controller();
        Assert.Contains("vase", Assert.Single(Judge(), p => p.Contains("floats")));
    }

    [Fact]
    public void Only_the_pieces_of_the_themes_are_judged_when_asked()
    {
        room.Place(shelf, new(0, 0, 50)); // Ours, and floating: judged only in a full check.
        var floating = room.Element("Hunters", 1, "Shelf");
        room.Place(shelf, new(100, 0, 50), floating.Marker);
        room.Theme("Hunters", 1, floating.Reference);
        room.Controller();
        var reader = room.Reader();
        Assert.Equal(2, Judge().Count(p => p.Contains("floats")));
        Assert.Equal(2, Judge().Count(p => p.Contains("touches nothing")));
        var themed = Judge(reader.IsThemePiece);
        Assert.Equal(2, themed.Count); // It floats, and touches nothing.
        Assert.All(themed, p => Assert.Contains("(100, 0, 50)", p));
    }

    [Fact]
    public void Each_cell_counts_the_pieces_of_the_themes_that_it_judged()
    {
        var layer = room.Layer("Pottery", "Common", "Hall");
        room.Place(vase, new(200, 0, 0), layer); // Ours here, as in our own rooms.
        var pots = room.Element("Hunters", 1, "Pots", carries: [layer]);
        room.Place(vase, new(-200, 0, 0), pots.Marker);
        room.Theme("Hunters", 1, pots.Reference);
        room.Controller();
        var judge = new CellJudge(room.Reader(), ThemedRoom.Cell, ThemedRoom.Seen, CollisionLayers.Everything);
        judge.Problems();
        Assert.Equal(2, judge.ThemePieces);
    }

    [Fact]
    public void The_bare_castle_hides_the_layers_and_shows_the_fixtures()
    {
        var layer = room.Layer("Pottery", "Common", "Hall");
        var fixture = room.Fixture(CastleDecor.FixturePart.Built, "Hall");
        var pot = room.Place(vase, new(200, 0, 0), layer);
        var chandelier = room.Place(vase, new(-200, 0, 0), fixture);
        var pots = room.Element("Hunters", 1, "Pots", carries: [layer], replaces: [fixture]);
        room.Theme("Hunters", 1, pots.Reference);
        room.Controller();
        var reader = room.Reader();
        IReadOnlySet<FormKey> Shown(string state) => reader.Shown(ThemedRoom.Cell, ThemeState.Parse(state)).Select(r => r.FormKey).ToHashSet();
        Assert.True(Shown("Bare").Contains(chandelier) && !Shown("Bare").Contains(pot));
        Assert.True(Shown("NewGame").Contains(chandelier) && !Shown("NewGame").Contains(pot));
        Assert.True(Shown("Theme1").Contains(pot) && !Shown("Theme1").Contains(chandelier));
        Assert.True(Shown("AsBuilt").Contains(pot) && Shown("AsBuilt").Contains(chandelier));
    }

    [Fact]
    public void The_dump_of_some_elements_owned_holds_their_pieces_and_lights()
    {
        var (desk, lamp) = (room.Element("Hunters", 1, "Desk"), room.Element("Hunters", 1, "Lamp"));
        var deskPiece = room.Place(table, new(0, 0, 0), desk.Marker);
        var light = room.Place(room.Light("Candle", 300), new(0, 0, 150), lamp.Marker, radius: 100);
        room.Theme("Hunters", 1, desk.Reference, lamp.Reference);
        room.Controller();
        var reader = room.Reader();

        var entries = Dump.Of(reader, ThemedRoom.Cell, ThemeState.Parse("Owned:1:Lamp"));
        Assert.DoesNotContain(entries, e => e.Id == deskPiece.ToString());
        var lit = Assert.Single(entries, e => e.Id == light.ToString());
        Assert.Equal(new[] { 255, 200, 100 }, lit.Light.Color);
        Assert.Equal((300f, 100f), (lit.Light.Radius, lit.Light.ReferenceRadius));
        Assert.Contains(Dump.Of(reader, ThemedRoom.Cell, ThemeState.Parse("Theme1")), e => e.Id == deskPiece.ToString() && e.Model == ThemedRoom.Path("table"));
        Assert.Throws<InvalidOperationException>(() => reader.Themes.Of(ThemeState.Parse("Owned:1:Nothing")));
    }

    /// <summary>A picture of the dump shows what the shapes wear, not only the model.</summary>
    [Fact]
    public void The_dump_tells_the_textures_that_a_piece_wears()
    {
        var set = new TextureSet(new FormKey(room.Mod.ModKey, 0x020F00), SkyrimRelease.SkyrimSE) { Diffuse = @"keep\boards.dds", NormalOrGloss = @"keep\boards_n.dds" };
        room.Mod.TextureSets.Add(set);
        var worn = room.Block("worn", new(-10, -10, 0), new(10, 10, 20));
        room.Mod.Statics.Single(s => s.FormKey == worn).Model.AlternateTextures = [new AlternateTexture { Name = "Slabs", Index = 1, NewTexture = set.FormKey.ToLink<ITextureSetGetter>() }];
        var (dressed, plain) = (room.Place(worn, new(0, 0, 0)), room.Place(table, new(100, 0, 0)));
        var entries = Dump.Of(room.Reader(), ThemedRoom.Cell, new ThemeState.Bare());
        Assert.Equal(new Dump.SkinEntry(1, "Slabs", @"keep\boards.dds", @"keep\boards_n.dds", null, null, null), Assert.Single(entries.Single(e => e.Id == dressed.ToString()).Skins));
        Assert.Null(entries.Single(e => e.Id == plain.ToString()).Skins);
    }

    [Fact]
    public void A_plugin_with_elements_but_no_controller_is_refused()
    {
        var shelfElement = room.Element("Hunters", 1, "Shelf");
        room.Place(shelf, new(0, ThemedRoom.Half - 15, 0), shelfElement.Marker);
        room.Theme("Hunters", 1, shelfElement.Reference);
        room.Controller("BSC_Renamed");
        Assert.Contains("no BSC_DecorThemes", Assert.Single(ThemeCoverage.Problems(room.Reader(), room.Mod)));
    }

    [Fact]
    public void A_renamed_element_script_stops_the_check()
    {
        var renamed = room.Element("Hunters", 1, "Shelf", script: "BSC_Renamed");
        room.Theme("Hunters", 1, renamed.Reference);
        room.Controller();
        Assert.Contains("is not a BSC_ThemeElement", Assert.Throws<InvalidOperationException>(() => room.Reader()).Message);
    }

    [Fact]
    public void A_theme_that_shows_nothing_is_refused()
    {
        var (empty, other) = (room.Element("Hunters", 1, "Shelf"), room.Element("Imperial", 2, "Shelf"));
        room.Place(shelf, new(0, ThemedRoom.Half - 15, 0), other.Marker);
        room.Theme("Hunters", 1, empty.Reference);
        room.Theme("Imperial", 2, other.Reference);
        room.Controller();
        Assert.Contains("theme 1 (Hunters) with all its elements shows the same as the bare castle", Assert.Single(ThemeCoverage.Problems(room.Reader(), room.Mod)));
    }

    [Fact]
    public void No_theme_piece_at_all_is_refused()
    {
        var empty = room.Element("Hunters", 1, "Shelf");
        room.Theme("Hunters", 1, empty.Reference);
        room.Controller();
        Assert.Contains(ThemeCoverage.Problems(room.Reader(), room.Mod), p => p.StartsWith("no state shows a theme piece"));
    }

    [Fact]
    public void A_theme_within_its_budget_passes()
    {
        var budget = new Budget();
        budget.Cell("00Skystone", 1, new(180, 2000), new(100, 1000), [new("Candle", 512, 512, false, true)], 0);
        budget.Set(1, 600, 8);
        Assert.Empty(budget.Problems);
        Assert.Equal(2, budget.Lines.Count);
    }

    [Fact]
    public void A_theme_over_its_budget_is_refused()
    {
        var budget = new Budget();
        var lamps = Enumerable.Range(0, 10).Select(i => new Budget.Lamp($"Lamp{i}", 512, 0, false, false))
            .Append(new("Shadowed", 256, 0, true, true)).Append(new("Wide", 1000, 100, false, true)).ToList();
        budget.Cell("00Skystone", 2, new(181, 2001), new(100, 1000), lamps, 3);
        budget.Set(2, 601, 9);
        Assert.Equal(7, budget.Problems.Count);
        Assert.Contains(budget.Problems, p => p.Contains("9 new lights"));
        Assert.Contains(budget.Problems, p => p.Contains("Shadowed casts shadows"));
        Assert.Contains(budget.Problems, p => p.Contains("Wide reaches 1100"));
    }

    /// <summary>However large the cell already was.</summary>
    [Fact]
    public void A_theme_never_goes_over_the_triangles_of_a_cell()
    {
        var budget = new Budget();
        budget.Cell("00SkystoneDining", 1, new(100, Budget.MostTrianglesInCell + 1), new(100, 1_300_000), [], 0);
        Assert.Contains("triangles, more than 1450000", Assert.Single(budget.Problems));
    }

    /// <summary>A room of ours too: nothing else would tell that the largest one grew.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void A_room_of_ours_keeps_under_the_triangles_of_a_cell(int over, int problems)
    {
        // The faces are a glow around a vase: a glow has no body to place, which would take long with so many of them.
        var empty = room.Element("Hunters", 1, "Shelf");
        room.Theme("Hunters", 1, empty.Reference);
        room.Controller();
        var bare = Counted();
        long left = Budget.MostTrianglesInCell - long.Parse(System.Text.RegularExpressions.Regex.Match(Assert.Single(bare.Lines), @"triangles (\d+)/").Groups[1].Value);
        var solid = ThemedRoom.Mesh(Solid.Box(new(-10, -10, 0), new(10, 10, 30)).ToArray());
        var glow = new MeshPart("glow", new Vector3[3 * (left + over) - solid.Body.Count], [], [], "", false, true);
        room.Place(room.Static("vase", solid with { Parts = [.. solid.Parts, glow] }), Vector3.Zero);
        Assert.Equal(problems, Counted().Problems.Count(p => p.Contains("triangles, more than 1450000")));

        Budget Counted()
        {
            var judge = new CellJudge(room.Reader(), ThemedRoom.Cell, ThemedRoom.Seen, CollisionLayers.Everything, _ => false);
            judge.Problems();
            var budget = new Budget();
            judge.Count(budget);
            return budget;
        }
    }

    [Fact]
    public void A_plugin_without_themes_needs_no_theme_piece() => Assert.Empty(ThemeCoverage.Problems(room.Reader(), room.Mod));

    [Fact]
    public void A_plugin_without_themes_is_judged_as_a_new_game_then_bought()
    {
        var reader = room.Reader();
        Assert.False(reader.Themes.HasThemes);
        Assert.Equal(new[] { "NewGame", "Bare" }, reader.Judged.Select(s => s.ToString()));
    }
}

/// <summary>The states of the themes on the room of these tests: what hangs, and one room seen in two states.</summary>
public partial class SceneryTests
{
    const string Bone = @"meshes\bone.nif", Pipe = @"meshes\pipe.nif";

    /// The bone hangs under the chandelier, from 220 down to 180.
    static Piece Hung(string id, float top, string parent = "000100") =>
        Piece(Bone, new(0, 0, top)) with { Id = id, Parent = parent };

    static Piece HeldChandelier => Piece(Chandelier, new(0, 0, Ceiling)) with { Id = "000010", Parent = "000100" };

    static IReadOnlyList<string> Hanging(params Piece[] pieces) => new PlacementCheck(Room().Concat(pieces).ToList(), Seen).Problems().ToList();

    [Fact]
    public void A_bone_whose_chain_touches_the_chandelier_hangs() => Assert.Empty(Hanging(HeldChandelier, Hung("000011", Ceiling - 80)));

    /// <summary>Under a shelf: 20 units below the painting, or right under it, and only while the wall holds that painting.</summary>
    [Theory]
    [InlineData(Half - 2, 130, true)]
    [InlineData(Half - 2, 110, false)]
    [InlineData(0, 130, false)]
    public void A_bone_under_a_wall_piece_hangs(float wall, float top, bool held)
    {
        var problems = Hanging(Piece(Painting, new(0, wall, 150)) with { Id = "000010", Parent = "000100" }, Hung("000011", top) with { Position = new(0, wall - 9, top) });
        Assert.Equal(held, problems.All(p => !p.Contains("nothing of its own holds it")));
    }

    [Fact]
    public void A_bone_30_units_from_anything_hangs_in_the_air() =>
        Assert.Contains("hangs in the air: nothing of its own holds it", Assert.Single(Hanging(HeldChandelier, Hung("000011", Ceiling - 110))));

    /// <summary>The pot of the Crafting Wing hung from nothing, beside its fire: its line said that nothing had to hold it.</summary>
    [Theory]
    [InlineData(0, 0, 202, true)] // Its hook on the rod.
    [InlineData(0, 42, 202, false)] // The spit was put where the pot has its origin.
    [InlineData(30, 0, 232, false)] // The spit stands on nothing.
    public void A_pot_hangs_from_a_spit_that_stands(float foot, float aside, float top, bool held)
    {
        var problems = Hanging(Piece(Spit, new(0, aside, foot)) with { Id = "000010", Parent = "" }, Hung("000011", top, parent: ""));
        Assert.Equal(held, problems.All(p => !p.Contains("nothing of its own holds it")));
    }

    /// <summary>A chandelier that hangs low has a second length of chain above its own.</summary>
    [Fact]
    public void A_chandelier_may_hang_from_another_piece_that_the_ceiling_holds()
    {
        // Side by side, as two links are: nothing right above the lower one but the ceiling, 60 units up.
        Piece Low(float aside, string parent = "000100") => HeldChandelier with { Id = "000011", Parent = parent, Position = new(aside, 0, Ceiling - 60) };
        Assert.Empty(Hanging(HeldChandelier, Low(65)));
        Assert.Contains("hangs in the air", Assert.Single(Hanging(HeldChandelier, Low(90))));
        Assert.Contains("hangs in the air", Assert.Single(Hanging(HeldChandelier, Low(65, parent: "000200"))));
    }

    /// Taken off its chain, as on a stand of the showroom.
    [Fact]
    public void A_bone_may_lie_on_the_floor()
    {
        Assert.Empty(Hanging(Hung("000011", 40)));
        Assert.Contains("hangs in the air", Assert.Single(Hanging(Hung("000011", 70))));
    }

    /// A skull that stands on the end of its snout touches the floor, but nothing keeps it there. The same one lies well on its side.
    [Fact]
    public void A_bone_balanced_on_its_tip_does_not_lie()
    {
        var skull = ThemedRoom.Mesh([.. Solid.Box(new(-40, -30, 40), new(40, 30, 120)), .. Solid.Box(new(-6, -6, 0), new(6, 6, 40))]);
        Piece Laid(Mesh mesh, float height, float turn) => Hung("000011", height) with { Mesh = mesh, Turn = CastleScenery.Piece.Rotation(turn, 0, 0) };
        Assert.Contains("does not lie on what is below it", Assert.Single(Hanging(Laid(skull, 0, 0))));
        Assert.Empty(Hanging(Laid(skull, 30, MathF.PI / 2)));
        // One end alone on the floor: the middle of the bone is over nothing.
        var hook = ThemedRoom.Mesh([.. Solid.Box(new(0, -10, 60), new(200, 10, 80)), .. Solid.Box(new(0, -10, 0), new(70, 10, 60))]);
        Assert.Contains("does not lie on what is below it", Assert.Single(Hanging(Laid(hook, 0, 0))));
    }

    /// Two long bones made of many small blocks, as real models have many triangles, that touch only end to end. In both, the end that
    /// touches comes last: no even spread of the whole body would sample it.
    [Fact]
    public void Dense_bones_that_touch_only_at_their_ends_hang()
    {
        var upper = Dense("000011", Ceiling - 80, i => Solid.Box(new(-10, -10, -i - 1), new(10, 10, -i))); // 120..220, its bottom last.
        var lower = Dense("000012", Ceiling - 180, i => Solid.Box(new(-10, -10, i - 100), new(10, 10, i - 99))); // 20..120, its top last.
        Assert.Empty(Hanging(HeldChandelier, upper, lower));
    }

    static Piece Dense(string id, float top, Func<int, IEnumerable<Vector3>> block)
    {
        var corners = Enumerable.Range(0, 100).SelectMany(block).ToArray();
        return Hung(id, top) with { Mesh = new(new[] { new MeshPart("bone", corners, new Vector2[corners.Length], Enumerable.Repeat(Vector3.One, corners.Length).ToArray(), "", false, false) }, corners) };
    }

    [Fact]
    public void A_chain_of_hung_pieces_hangs() =>
        Assert.Empty(Hanging(HeldChandelier, Hung("000011", Ceiling - 80), Hung("000012", Ceiling - 120), Hung("000013", Ceiling - 160)));

    [Fact]
    public void A_bone_is_held_only_by_the_pieces_of_its_own_marker() =>
        Assert.Contains("nothing of its own holds it", Assert.Single(Hanging(HeldChandelier, Hung("000011", Ceiling - 80, parent: "000200"))));

    [Fact]
    public void A_chandelier_that_the_ceiling_does_not_hold_holds_no_bone()
    {
        var problems = Hanging(HeldChandelier with { Position = new(0, 0, Ceiling - 50) }, Hung("000011", Ceiling - 130));
        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("nothing of its own holds it"));
    }

    /// The pipe is 200 long, along X.
    static Piece Span(string id, float x, string parent = "000100") => Piece(Pipe, new(x, 0, 200)) with { Id = id, Parent = parent };

    [Fact]
    public void A_pipe_that_runs_into_a_wall_is_held_and_holds_the_next() =>
        Assert.Empty(Hanging(Span("000011", Half - 100), Span("000012", Half - 300)));

    [Fact]
    public void A_pipe_far_from_any_wall_hangs_in_the_air() =>
        Assert.Contains("no wall holds it", Assert.Single(Hanging(Span("000011", 0))));

    [Fact]
    public void A_pipe_is_held_only_by_the_pipes_of_its_own_marker() =>
        Assert.Contains("no wall holds it", Assert.Single(Hanging(Span("000011", Half - 100), Span("000012", Half - 300, parent: "000200"))));

    [Fact]
    public void A_bone_hangs_from_a_pipe_that_a_wall_holds()
    {
        var bone = Piece(Bone, new(Half - 100, 0, 188)) with { Id = "000012", Parent = "000100" };
        Assert.Empty(Hanging(Span("000011", Half - 100), bone));
        Assert.Equal(2, Hanging(Span("000011", 0), bone with { Position = new(0, 0, 188) }).Count);
    }

    /// A state made from another hides what it lacks and adds what it shows, without sorting the room again.
    [Fact]
    public void A_room_seen_in_another_state_hides_and_adds_pieces()
    {
        var table = Fixed(new(-60, -60, 0), new(60, 60, 100)) with { Id = "000020", Name = "table" };
        var shelf = Piece(Shelf, new(0, 0, 100)) with { Id = "000021" };
        var bare = new PlacementCheck(Room().Append(table).ToList(), Seen);
        Assert.Empty(bare.With(Room().Append(table).Append(shelf).ToList()).Problems());
        Assert.Contains("floats", Assert.Single(bare.With(Room().Append(shelf).ToList()).Problems()));
        Assert.Empty(bare.Problems());
    }

    [Fact]
    public void The_models_are_read_from_models_json_and_from_the_folder_beside_it()
    {
        string folder = Directory.CreateTempSubdirectory("bsc-models-").FullName;
        try
        {
            string file = Path.Combine(folder, "models.json");
            File.WriteAllText(file, """{ "meshes\\a.nif": { "mount": "Stands", "front": "-Y" } }""");
            Assert.Equal(Mount.Stands, Reviews.Load(file)[@"meshes\a.nif"].Mount);
            Directory.CreateDirectory(Path.Combine(folder, Reviews.Folder));
            File.WriteAllText(Path.Combine(folder, Reviews.Folder, "Hunters.json"), """{ "meshes\\b.nif": { "mount": "Hung", "up": null }, "meshes\\a.nif": { "mount": "Stands", "front": "-Y" } }""");
            var reviews = Reviews.Load(file);
            Assert.Equal((Mount.Stands, Mount.Hung), (reviews[@"meshes\a.nif"].Mount, reviews[@"meshes\b.nif"].Mount));
            Assert.Null(reviews[@"meshes\b.nif"].UpAxis);

            File.WriteAllText(Path.Combine(folder, Reviews.Folder, "Imperial.json"), """{ "meshes\\a.nif": { "mount": "Wall", "front": "-Y" } }""");
            Assert.Contains("two different lines", Assert.Throws<InvalidOperationException>(() => Reviews.Load(file)).Message);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
