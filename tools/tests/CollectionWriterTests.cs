using System.Text;
using CastleAudit;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>What the works write for a collection mod passes the audit, and a defect in any of it is found. The places are made up; the pieces are some of those that were measured.</summary>
public sealed class CollectionWriterTests : IDisposable
{
    const string Skulls = "DemonSkulls", Stolen = "StolenGoods", Gremlins = "BadGremlins", Cheese = "AdditionalCheese";

    readonly string folder = Directory.CreateTempSubdirectory("collection-").FullName;
    public void Dispose() => Directory.Delete(folder, true);

    string Keys => Path.Combine(folder, "keys", "patch.json");
    MiniCollection Write(string patch, Func<CollectionLayout, CollectionLayout> change = null, Action<MiniCastle> before = null) => new(patch, Keys, change, before);

    [Theory]
    [InlineData(Skulls)]
    [InlineData(Stolen)]
    [InlineData(Gremlins)]
    [InlineData(Cheese)]
    public void What_the_works_write_has_no_problem(string patch) => Assert.Empty(Write(patch).Problems());

    /// <summary>The cheese cellar of the crafting wing: outside the hall, the empty places copy the glass templates of their own room, those of the
    /// hall not being loaded there.</summary>
    [Fact]
    public void Empty_places_outside_the_hall_copy_the_templates_of_their_room()
    {
        PlacedObject plain = null, glass = null;
        var made = Write(Skulls, l => l with { Room = Library }, castle =>
        {
            plain = Exhibits.Template(castle.Builder, castle.Library, Exhibits.PlainTemplate, "BSC_LibraryPlainTemplateRef", new(0, 0, 8192));
            glass = Exhibits.Template(castle.Builder, castle.Library, Exhibits.GlassTemplate, "BSC_LibraryGlassTemplateRef", new(160, 0, 8192));
        });
        var casts = Casts(made);
        Assert.Equal(made.Mod.Items.Length, casts.Count);
        Assert.All(casts, c => Assert.Equal((plain.FormKey, glass.FormKey), (c.One("PlainTemplate"), c.One("GlassTemplate"))));
        Assert.Empty(made.Problems());
    }

    [Fact]
    public void A_room_without_glass_templates_is_refused() =>
        Assert.Contains($"{Library} has no BSC_PlainTemplate of its own", Assert.Throws<InvalidOperationException>(() => Write(Skulls, l => l with { Room = Library })).Message);

    /// <summary>Those of the hall take the templates of the hall, which the script finds by itself: the patches made before keep their records.</summary>
    [Fact]
    public void Empty_places_of_the_hall_are_given_no_templates() =>
        Assert.All(Casts(Write(Skulls)), c => Assert.True(c.One("PlainTemplate").IsNull && c.One("GlassTemplate").IsNull));

    const string Library = "BSC_GreatLibrary";

    static List<IScriptEntryGetter> Casts(MiniCollection made) => [.. made.Patch.Activators.Select(a => a.Script("BSC_CollectionSpot")).Where(s => s != null)];

    [Theory]
    [InlineData(Skulls)]
    [InlineData(Stolen)]
    [InlineData(Gremlins)]
    public void The_two_lists_go_in_the_order_of_the_layout(string patch)
    {
        var made = Write(patch);
        var items = made.List("Items").Items.Select(i => i.FormKey).ToList();
        Assert.Equal(made.Layout.Pieces.Select(p => made.Layout.Item(p, made.Mod.Plugin)), items);
        Assert.Equal(items, made.List("Pieces").Items.Select(p => MiniCastle.Property<ScriptObjectProperty>(made.Shown(p.FormKey), "Item").Object.FormKey));
    }

    [Theory]
    [InlineData(Skulls)]
    [InlineData(Stolen)]
    [InlineData(Gremlins)]
    public void The_chest_is_where_the_scripts_look_for_it(string patch)
    {
        var chest = Write(patch).Placed("Chest");
        Assert.Equal((0x800u, "BSC_CollectionVault"), (chest.FormKey.ID, chest.VirtualMachineAdapter.Scripts.Single().Name));
    }

    /// <summary>A game older than 1.6.1130 refuses a later header.</summary>
    [Fact]
    public void The_header_is_the_one_of_our_other_plugins()
    {
        var made = Write(Skulls);
        Assert.True(made.Patch.IsSmallMaster);
        Assert.Equal(1.7f, made.Patch.ModHeader.Stats.Version);
    }

    /// <summary>A light plugin holds no other number, and a save knows each record by its own.</summary>
    [Fact]
    public void Written_again_in_another_order_every_record_keeps_its_number()
    {
        var first = Write(Stolen);
        Assert.All(first.Patch.EnumerateMajorRecords().Where(r => r.FormKey.ModKey == first.Patch.ModKey), r => Assert.InRange(r.FormKey.ID, 0x800u, 0xFFFu));
        first.Keys.Save();
        var second = Write(Stolen, l => l with { Pieces = [.. l.Pieces.Reverse()] });
        Assert.Equal(Named(first), Named(second));

        static IEnumerable<(string, FormKey)> Named(MiniCollection made) => made.Patch.EnumerateMajorRecords().Where(r => r.EditorID != null).Select(r => (r.EditorID, r.FormKey)).Order();
    }

    [Fact]
    public void An_item_has_one_place_and_one_only()
    {
        Assert.Contains("has no place for", Assert.Throws<InvalidOperationException>(() => Write(Skulls, l => l with { Pieces = l.Pieces[1..] })).Message);
        Assert.Contains("has two places for", Assert.Throws<InvalidOperationException>(() => Write(Skulls, l => l with { Pieces = [.. l.Pieces, l.Pieces[0]] })).Message);
        Assert.Contains("does not know", Assert.Throws<InvalidOperationException>(() => Write(Skulls, l => l with { Pieces = [.. l.Pieces, l.Pieces[0] with { Item = "0FFFFF" }] })).Message);
    }

    // ---- Skulls: one model, other textures

    [Fact]
    public void Each_skull_wears_the_textures_of_its_item_and_its_cast_ours()
    {
        var made = Write(Skulls);
        var worn = made.Mod.Items.Select(i => made.Activator(i).Model.AlternateTextures.Select(t => (t.Name, t.Index, t.NewTexture.FormKey.ToString())).ToList()).ToList();
        Assert.Equal(made.Mod.Items.Select(i => i.Skins.Select(s => (s.Shape, s.Index, s.Texture)).ToList()), worn);
        Assert.Equal(worn.Count, worn.Select(w => w[0].Item3).Distinct().Count());
        Assert.All(made.Mod.Items, i => Assert.Equal([("Jaw:0", 0, "BSC_CastStone"), ("Skull:0", 1, "BSC_CastStone")], made.Cast(i)));
    }

    [Fact]
    public void A_skull_in_the_textures_of_another_is_found()
    {
        var made = Write(Skulls);
        made.Activator(made.Mod.Items[0]).Model.AlternateTextures[0].NewTexture.SetTo(FormKey.Factory(made.Mod.Items[1].Skins[0].Texture));
        made.Finds("does not look like its item");
    }

    [Fact]
    public void A_skull_without_textures_is_found()
    {
        var made = Write(Skulls);
        made.Activator(made.Mod.Items[0]).Model.AlternateTextures = null;
        made.Finds("does not look like its item");
    }

    // ---- Jars: glass, water, and what no script turns to glass

    [Fact]
    public void A_cast_keeps_its_glass_loses_its_leaves_and_hides_what_stays_opaque()
    {
        var made = Write(Gremlins);
        foreach (var item in made.Mod.Items)
            Assert.Equal(item.Shapes.Select((s, i) => (s.Name, i, Skin: s.Goes ? "BSC_CastClear" : "BSC_CastStone", s.Kind)).Where(s => s.Kind != Collectibles.Kind.Wall).Select(s => (s.Name, s.i, s.Skin)), made.Cast(item));
        Assert.Contains(made.Mod.Items.SelectMany(i => i.Shapes), s => s.Kind == Collectibles.Kind.Wall);
        var hidden = made.Placed("HiddenShapes");
        Assert.Equal(made.Mod.Items.SelectMany(i => i.Hide ?? []), MiniCastle.Property<ScriptStringListProperty>(hidden, "Shapes").Data);
        Assert.Equal(hidden.FormKey, made.Placed("ChestSpot").LinkedReferences.Single(l => l.KeywordOrReference.IsNull).Reference.FormKey);
        Assert.Equal(made.Placed("ChestSpot").FormKey, made.Placed("Chest").LinkedReferences.Single().Reference.FormKey);
    }

    /// <summary>A save keeps the lists of the marker that it met: other lists need another marker.</summary>
    [Fact]
    public void Other_shapes_to_hide_take_another_marker()
    {
        var first = Write(Gremlins);
        first.Keys.Save();
        var second = Write(Gremlins, l => l with { Pieces = [.. l.Pieces.Reverse()] });
        Assert.NotEqual(first.Placed("HiddenShapes").FormKey, second.Placed("HiddenShapes").FormKey);
        Assert.Equal(first.Placed("Chest").FormKey, second.Placed("Chest").FormKey);
    }

    // ---- The odd ones

    /// <summary>The plugin of the mod writes that sign as one byte, and the game compares bytes.</summary>
    [Fact]
    public void A_path_with_a_degree_sign_survives_the_file()
    {
        var made = Write(Stolen);
        var item = made.Mod.Items.Single(i => i.EditorId == "ISG_DancingSprigganStatue");
        Assert.EndsWith("StatueSpriggan_Gold°.nif", item.Mesh);
        string file = Path.Combine(folder, made.Patch.ModKey.FileName);
        made.Save(file);

        byte[] wanted = [.. Encoding.Latin1.GetBytes(item.Mesh), 0];
        Assert.Contains((byte)0xB0, wanted);
        var bytes = File.ReadAllBytes(file);
        Assert.Equal(2, Enumerable.Range(0, bytes.Length - wanted.Length).Count(i => bytes.AsSpan(i, wanted.Length).SequenceEqual(wanted))); // the piece and its cast
        using var back = SkyrimMod.CreateFromBinaryOverlay(file, SkyrimRelease.SkyrimSE);
        Assert.Equal(2, back.Activators.Count(a => a.Model.File.GivenPath == item.Mesh));
    }

    /// <summary>Its record has empty bounds and its model the size of a real ship: what was measured counts, and the smallest scale that the game keeps.</summary>
    [Fact]
    public void The_ship_in_its_bottle_stands_on_its_foot()
    {
        var made = Write(Stolen);
        var item = made.Mod.Items.Single(i => i.EditorId == "ISG_Bottleship");
        var bounds = made.Activator(item).ObjectBounds;
        Assert.True(bounds.Second.X - bounds.First.X > 4000 && bounds.Second.Z - bounds.First.Z > 5000);
        var (ship, place) = made.Place(item);
        Assert.Equal(.01f, ship.Scale);
        Assert.Equal(made.Layout.From.Z + place.At[2], ship.Placement.Position.Z + item.Low[2] * .01f, 2);
        Assert.Equal(made.Layout.From.Z + place.At[2] + 51, ship.Placement.Position.Z + item.High[2] * .01f, .5f);
    }

    /// <summary>The middle of the foot goes where the layout says, whatever the turn and however far the model is from its own origin.</summary>
    [Theory]
    [InlineData("ISG_RearingHorse", 252)]
    [InlineData("ISG_CopperDeer", 238.8f)]
    public void A_tall_piece_stands_on_its_foot_at_full_size(string name, float height)
    {
        var made = Write(Stolen, l => l with { Pieces = [.. l.Pieces.Select(p => p with { Scale = 1, Turn = 90 })] });
        var item = made.Mod.Items.Single(i => i.EditorId == name);
        var (piece, place) = made.Place(item);
        float foot = piece.Placement.Position.Z + item.Low[2];
        Assert.Equal(made.Layout.From.Z + place.At[2], foot, 2);
        Assert.Equal(height, piece.Placement.Position.Z + item.High[2] - foot, .5f);
        // Turned a quarter clockwise, its own right looks to -Y.
        float middleX = (item.Low[0] + item.High[0]) / 2, middleY = (item.Low[1] + item.High[1]) / 2;
        Assert.Equal(made.Layout.From.X + place.At[0], piece.Placement.Position.X + middleY, 2);
        Assert.Equal(made.Layout.From.Y + place.At[1], piece.Placement.Position.Y - middleX, 2);
    }

    [Fact]
    public void A_chime_hangs_by_its_top()
    {
        var made = Write(Stolen);
        var item = made.Mod.Items.Single(i => i.EditorId == "ISG_Windchimes");
        var (chime, place) = made.Place(item);
        Assert.True(place.Hangs);
        Assert.Equal(made.Layout.From.Z + place.At[2], chime.Placement.Position.Z + item.High[2], 2);
    }

    /// <summary>A save keeps a piece where it met it, unless a marker says otherwise.</summary>
    [Fact]
    public void A_piece_that_moved_leads_to_its_new_place()
    {
        var made = Write(Skulls, l => l with { Pieces = [l.Pieces[0] with { Moved = true }, .. l.Pieces[1..]] });
        var (piece, _) = made.Place(made.Mod.Items[0]);
        Assert.Contains(piece.VirtualMachineAdapter.Scripts, s => s.Name == "BSC_Fixture");
        Assert.Equal(piece.Placement.Position, made.Resolve(piece.LinkedReferences.Single().Reference.FormKey).Placement.Position);
        var cast = made.Patch.EnumerateMajorRecords<PlacedObject>().Single(p => p.EnableParent?.Reference.FormKey == piece.FormKey);
        Assert.Equal(piece.LinkedReferences.Single().Reference.FormKey, cast.LinkedReferences.Single().Reference.FormKey);
        Assert.Empty(made.Problems());

        // A patch made by hand: the works tell the cast, once.
        cast.LinkedReferences.Clear();
        Assert.Equal((1, 0), (Exhibits.LeadAll(made.Patch), Exhibits.LeadAll(made.Patch)));
        Assert.Equal(piece.LinkedReferences.Single().Reference.FormKey, cast.LinkedReferences.Single().Reference.FormKey);
    }

    /// <summary>So does its register, that lies on a lectern without a script.</summary>
    [Fact]
    public void A_register_that_moved_leads_to_its_new_place()
    {
        var made = Write(Skulls, l => l with { Lectern = l.Lectern with { Moved = true } });
        var register = made.Patch.EnumerateMajorRecords<PlacedObject>().Single(p => p.EditorID == "BSC_DSK_Register");
        Assert.Contains(register.VirtualMachineAdapter.Scripts, s => s.Name == "BSC_Fixture");
        Assert.Contains(register.VirtualMachineAdapter.Scripts, s => s.Name == "BSC_CollectionLedger");
        Assert.Equal(register.Placement.Position, made.Resolve(register.LinkedReferences.Single().Reference.FormKey).Placement.Position);
        Assert.Empty(made.Problems());
    }

    /// <summary>A save keeps the marker of the chest as well: a second place needs a second one.</summary>
    [Fact]
    public void A_chest_that_moved_has_another_marker()
    {
        FormKey Spot(bool moved)
        {
            var made = Write(Gremlins, l => l with { Chest = l.Chest with { Moved = moved } });
            Assert.Equal((made.Placed("Chest").Placement.Position, made.Placed("Chest").Placement.Rotation), (made.Placed("ChestSpot").Placement.Position, made.Placed("ChestSpot").Placement.Rotation));
            made.Keys.Save();
            return made.Placed("ChestSpot").FormKey;
        }
        Assert.NotEqual(Spot(false), Spot(true));
    }

    /// <summary>The first bottled ship has sails 21 units under its bottle: the bottle rests on the pedestal, and they go into it.</summary>
    [Fact]
    public void A_piece_stands_on_its_foot_and_not_on_what_was_left_under_it()
    {
        var ship = Collectibles.Read(Gremlins).Items.Single(i => i.EditorId == "1aship1");
        Assert.True(ship.Foot - ship.Low[2] > 20);
        Assert.Equal(80, CollectionWriter.Seat(new("00080D", [0, 0, 80], 0, 2), ship).Z + 2 * ship.Foot.Value, .001f);
        Assert.Equal(80, CollectionWriter.Seat(new("00080D", [0, 0, 80], 0, 2), ship with { Foot = null }).Z + 2 * ship.Low[2], .001f);
    }

    /// <summary>The phials of the crate of poisons are painted by their points, and no script takes that away: a crate of ours, without colours, stands for it.</summary>
    [Fact]
    public void A_model_of_ours_may_stand_for_a_piece_that_is_not_there()
    {
        var made = Write(Stolen, l => l with { Pieces = [l.Pieces[0] with { Cast = new(@"BSC\Casts\Poisons.nif", ["Phials", "Crate"]) }, .. l.Pieces[1..]] });
        var item = made.Mod.Items.Single(i => i.Id == made.Layout.Pieces[0].Item);
        Assert.Equal([("Phials", 0, "BSC_CastStone"), ("Crate", 1, "BSC_CastStone")], made.Cast(item));
        Assert.Equal(item.Mesh, made.Activator(item).Model.File.GivenPath);
        made.Finds("is not a cast of its piece"); // the audit wants its name
    }

    [Fact]
    public void The_pedestals_follow_the_walls_of_the_hall()
    {
        var made = Write(Skulls);
        var pedestals = made.Patch.EnumerateMajorRecords<PlacedObject>().Where(p => p.Base.FormKey == FormKey.Factory(Supports.Square)).ToList();
        Assert.Equal(made.Layout.Supports.Length, pedestals.Count);
        Assert.All(pedestals, p => Assert.Equal(Supports.Marker, p.EnableParent.Reference.FormKey.ToString()));
    }

    // ---- The audit

    [Fact]
    public void A_chest_at_another_number_is_found()
    {
        var castle = new MiniCastle();
        var hall = castle.Patch.EnumerateMajorRecords<Cell>().Single(c => c.FormKey == castle.Hall.FormKey);
        var twin = new PlacedObject(new FormKey(castle.Patch.ModKey, 0x0009F0), SkyrimRelease.SkyrimSE) { MajorRecordFlagsRaw = 0x400, Placement = new Placement { Position = MiniCastle.Here } };
        twin.Base.SetTo(castle.Placed("BSC_DUCK_Chest").Base.FormKey);
        twin.VirtualMachineAdapter = castle.Placed("BSC_DUCK_Chest").VirtualMachineAdapter.DeepCopy();
        hall.Persistent.Add(twin);
        Assert.Contains(castle.Problems(), p => p.Contains("is the chest of a patch"));
    }

    /// <summary>A mod of food has no misc item: the measuring step takes the food that its pattern names, and only that.</summary>
    [Fact]
    public void Food_is_measured_only_when_named()
    {
        var mod = new SkyrimMod(ModKey.FromFileName("Cheeses.esp"), SkyrimRelease.SkyrimSE);
        mod.MiscItems.Add(new MiscItem(mod, "Knife"));
        foreach (string name in new[] { "ACE_Cheese_brie", "ACE_Cheese_brie_cut", "ACE_Cheese_brie_piece", "ACE_Cheese_comte", "FoodApple" }) mod.Ingestibles.Add(new Ingestible(mod, name));
        Assert.Equal(["Knife"], Collectibles.Chosen(mod).Select(i => i.EditorID));
        Assert.Equal(["ACE_Cheese_brie", "ACE_Cheese_comte"], Collectibles.Chosen(mod, @"ACE_Cheese_[a-z_]+?(?<!_cut)(?<!_piece)").Select(i => i.EditorID));
    }

    /// <summary>The cheeses are shelved in the cellar of the crafting wing, every one of them, and the description of the patch says so.</summary>
    [Fact]
    public void The_cheeses_go_to_the_cellar_of_the_wing()
    {
        var layout = CollectionLayout.ReadAll().Single(l => l.Patch == Cheese);
        Assert.Equal(("BSC_CraftingWing", "CHE"), (layout.Room, layout.Tag));
        Assert.Contains("cellar", layout.Where);
        Assert.Equal(Collectibles.Read(Cheese).Items.Select(i => i.Id).Order(), layout.Pieces.Select(p => p.Item).Order());
        var cellar = WingWriter.Shell.Read().Rooms["cheese"];
        Assert.All(layout.Pieces, p => Assert.True(p.At[0] > (cellar[0] - .5f) * 512 && p.At[0] < (cellar[2] + .5f) * 512 && p.At[1] > (cellar[1] - .5f) * 512 && p.At[1] < (cellar[3] + .5f) * 512, $"{p.Item} is out of the cellar"));
    }

    /// <summary>What was measured holds together: every item once, a size, numbered textures on shapes that are there, and nothing that would stay opaque on a cast.</summary>
    [Theory]
    [InlineData(Skulls, 100)]
    [InlineData(Stolen, 33)]
    [InlineData(Gremlins, 78)]
    [InlineData(Cheese, 100)]
    public void What_was_measured_holds_together(string patch, int count)
    {
        var items = Collectibles.Read(patch).Items;
        Assert.Equal((count, count), (items.Length, items.Select(i => i.Id).Distinct().Count()));
        Assert.All(items, i =>
        {
            Assert.True(i.Size is { X: > 0, Y: > 0, Z: > 0 } && i.Shapes.Length > 0, i.EditorId);
            Assert.All(i.Skins ?? [], s => Assert.Equal(s.Shape, i.Shapes[s.Index].Name));
            // Two lanterns have two such shapes of one name, and only the first is found: docs/mods/collections.md says so.
            Assert.True(i.Left == null || i.EditorId is "1aBGfairyLantern02" or "1aBGfairyLantern06" or "ISG_GemboxLarge", $"{i.EditorId} keeps {string.Join(", ", i.Left ?? [])}");
            Assert.Contains(i.Shapes, s => s.Kind is Collectibles.Kind.Solid or Collectibles.Kind.Glass); // something to click, and to see
        });
        Assert.InRange(items.Sum(i => i.Hide?.Length ?? 0), 0, Exhibits.MostHidden);
    }
}

/// <summary>A collection mod of a few pieces, and its patch by the real writer: rows on pedestals, in the hall of <see cref="MiniCastle"/>.</summary>
sealed class MiniCollection
{
    static readonly Dictionary<string, (string Tag, string Title, string[] Pieces)> Chosen = new()
    {
        ["DemonSkulls"] = ("DSK", "100 Demon Skulls", ["BoneHumanSkullFull_DW_001", "BoneHumanSkullFull_DW_002", "BoneHumanSkullFull_DW_003"]),
        ["StolenGoods"] = ("ISG", "Immersive Stolen Goods", ["ISG_DancingSprigganStatue", "ISG_CopperDeer", "ISG_RearingHorse", "ISG_Bottleship", "ISG_Windchimes"]),
        ["BadGremlins"] = ("BGC", "BadGremlins Collection", ["1acrab", "1akilltree", "1adeadfairy", "1ascarecrow"]),
        ["AdditionalCheese"] = ("CHE", "Additional Cheese", ["ACE_Cheese_neufchatel", "ACE_Cheese_livarot", "ACE_Cheese_pont_leveque"]),
    };

    readonly MiniCastle castle = new();
    readonly SkyrimMod other;

    /// <param name="before">What the castle gets before the patch is written.</param>
    public MiniCollection(string patch, string keyFile, Func<CollectionLayout, CollectionLayout> change = null, Action<MiniCastle> before = null)
    {
        var (tag, title, chosen) = Chosen[patch];
        var all = Collectibles.Read(patch);
        Mod = all with { Items = [.. chosen.Select(name => all.Items.Single(i => i.EditorId == name))] };
        Layout = Parse(patch, tag, title);
        if (change != null) Layout = change(Layout);
        other = Original();
        AddToMain();
        before?.Invoke(castle);
        Keys = FormKeyStore.OfPatch(keyFile, ModKey.FromFileName(Layout.Plugin));
        Patch = CollectionWriter.Write(Layout, Mod, Before, Keys);
        var hints = Layout.Pieces.Select(p => Layout.Item(p, Mod.Plugin).IDString()).Order().Select((id, i) => (Id: id, Hint: new Hints.Hint("Behind the barn.", "the barn", i)));
        Hints.WriteCollection(Patch, new(patch, hints.ToDictionary(h => h.Id, h => h.Hint), "E00"), new(castle.Main.ModKey, Hints.LinkId));
    }

    public Collectibles Mod { get; }
    public CollectionLayout Layout { get; }
    public FormKeyStore Keys { get; }
    public SkyrimMod Patch { get; }

    IReadOnlyList<SkyrimMod> Before => [castle.Plugins[0], castle.Plugins[1], castle.Main];

    /// <summary>What the audit finds in the patch: the small castle has none of the walls that go with the marker of the pedestals, and that is no fault of the patch.</summary>
    public IReadOnlyList<string> Problems()
    {
        castle.AddShows();
        return Of(castle.Main, castle.Patch, Patch).Except(Of(castle.Main, castle.Patch)).ToList();

        IReadOnlyList<string> Of(params SkyrimMod[] ours) => Audit.Run(new PluginSet([castle.Plugins[0], castle.Plugins[1], other], ours, new ScriptSources(Repository.Scripts)), MiniCastle.Sorted).Problems;
    }

    public void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));
    public FormList List(string name) => Patch.FormLists.Single(l => l.EditorID == $"BSC_{Layout.Tag}_{name}");
    public PlacedObject Placed(string name) => Patch.EnumerateMajorRecords<PlacedObject>().Single(r => r.EditorID == $"BSC_{Layout.Tag}_{name}");
    public PlacedObject Resolve(FormKey key) => Patch.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey == key);
    public Activator Shown(FormKey placed) => Patch.Activators.Single(a => a.FormKey == Resolve(placed).Base.FormKey);
    public Activator Activator(Collectibles.Item item) => Patch.Activators.Single(a => a.EditorID == $"BSC_{Layout.Tag}_{item.EditorId}");

    public (PlacedObject Piece, CollectionLayout.Stand Place) Place(Collectibles.Item item) =>
        (Patch.EnumerateMajorRecords<PlacedObject>().Single(r => r.Base.FormKey == Activator(item).FormKey), Layout.Pieces.Single(p => p.Item == item.Id));

    /// <summary>Name, number and texture set of each shape of a cast.</summary>
    public IEnumerable<(string, int, string)> Cast(Collectibles.Item item) =>
        Patch.Activators.Single(a => a.EditorID == $"BSC_{Layout.Tag}_{item.EditorId}Spot").Model.AlternateTextures.Select(t => (t.Name, t.Index, castle.Main.TextureSets.Single(s => s.FormKey == t.NewTexture.FormKey).EditorID));

    public void Save(string file) => Patch.WriteToBinary(file, new BinaryWriteParameters { MastersListOrdering = new MastersListOrderingByLoadOrder([.. Before.Select(m => m.ModKey), other.ModKey]), NextFormID = NextFormIDOption.NoCheck });

    /// A row on square pedestals, as a file would say it.
    CollectionLayout Parse(string patch, string tag, string title)
    {
        string At(int i, float z) => FormattableString.Invariant($"[{i * 150}, 300, {z}]");
        var pieces = Mod.Items.Select((item, i) => FormattableString.Invariant($$"""{"item": "{{item.Id}}", "at": {{At(i, 60)}}, "turn": 180, "scale": {{item.Shown?.Min() ?? 1}}, "hangs": {{(item.EditorId == "ISG_Windchimes" ? "true" : "false")}}}"""));
        var supports = Mod.Items.Select((_, i) => $$"""{"key": "pedestal:{{i}}", "base": "{{Supports.Square}}", "at": {{At(i, 0)}}}""");
        return CollectionLayout.Parse(new MemoryStream(Encoding.UTF8.GetBytes($$"""
            {"patch": "{{patch}}", "tag": "{{tag}}", "title": "{{title}}", "chest": {"at": [0, 0, 0], "turn": 180}, "lectern": {"at": [200, 0, 0], "turn": 90},
             "supports": [{{string.Join(", ", supports)}}],
             "pieces": [{{string.Join(", ", pieces)}}]}
            """)));
    }

    /// The items of the mod, as its own plugin has them.
    SkyrimMod Original()
    {
        var mod = new SkyrimMod(ModKey.FromFileName(Mod.Plugin), SkyrimRelease.SkyrimSE);
        foreach (string set in Mod.Items.SelectMany(i => i.Skins ?? []).Select(s => s.Texture).Distinct()) mod.TextureSets.Add(new TextureSet(FormKey.Factory(set), SkyrimRelease.SkyrimSE) { Diffuse = set[..6] + ".dds" });
        foreach (var item in Mod.Items)
        {
            var model = new Model { File = item.Mesh };
            if (item.Skins != null) model.AlternateTextures = new(item.Skins.Select(s => Exhibits.Skin(s.Shape, s.Index, FormKey.Factory(s.Texture))));
            var key = new FormKey(mod.ModKey, Convert.ToUInt32(item.Id, 16));
            // The cheeses are food: a collection is not made of misc items only.
            if (Layout.Patch == "AdditionalCheese") mod.Ingestibles.Add(new Ingestible(key, SkyrimRelease.SkyrimSE) { EditorID = item.EditorId, Name = item.Name, Model = model });
            else mod.MiscItems.Add(new MiscItem(key, SkyrimRelease.SkyrimSE) { EditorID = item.EditorId, Name = item.Name, Model = model });
        }
        return mod;
    }

    /// What the hall has for its collections, made by hand in the real plugin.
    void AddToMain()
    {
        var main = castle.Main;
        MiniUniques.AddMessages(castle);
        main.Messages.Add(new Message(new(main.ModKey, 0x001120), SkyrimRelease.SkyrimSE) { EditorID = "BSC_CollectionMenu", Description = "What now?" });
        main.Containers.Add(new Container(new(main.ModKey, 0x001121), SkyrimRelease.SkyrimSE) { EditorID = "BSC_CollectionChest", Model = new() { File = "chest.nif" } });
        main.Statics.Add(new Static(FormKey.Factory(Supports.Square), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Pedestal01Bare" });
        castle.Hall.Persistent.Add(new PlacedObject(FormKey.Factory(Supports.Marker), SkyrimRelease.SkyrimSE) { EditorID = Supports.MarkerName, Placement = new Placement() });
    }
}
