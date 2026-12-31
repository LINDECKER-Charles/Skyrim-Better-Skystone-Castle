using System.Text.Json;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The fence of the sorting hall as the works write him, and where <c>layouts/wing/fence.json</c> puts him.</summary>
public class FenceWriterTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Persistent = 0x400, Disabled = 0x800;

    static readonly FenceWriter.Post Post = FenceWriter.Post.Read();
    static readonly FormKey Servant = FormKey.Factory("6C920B:SkystoneCastle.esp");

    readonly SkyrimMod game = new(ModKey.FromFileName("Skyrim.esm"), Release);
    readonly SkyrimMod castle = new(ModKey.FromFileName("SkystoneCastle.esp"), Release);
    readonly SkyrimMod main = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    readonly Npc face;
    readonly Cell wing;
    readonly PlacedObject cart;

    public FenceWriterTests()
    {
        face = new Npc(GoodsFactory.Vanilla(Post.Face), Release) { EditorID = "Face", Height = 1.03f, Weight = 40 };
        face.Race.SetTo(FormKey.Factory("013745:Skyrim.esm"));
        face.Voice.SetTo(FormKey.Factory("013AEC:Skyrim.esm"));
        game.Npcs.Add(face);
        game.MiscItems.Add(new MiscItem(GoodsFactory.Vanilla("00000F"), Release) { EditorID = "Gold001" });
        castle.Npcs.Add(new Npc(Servant, Release) { EditorID = "Servant", ObjectBounds = new(), AIData = new(), PlayerSkills = new() });
        wing = MiniCastle.AddCell(main, new Cell(new FormKey(main.ModKey, 0x010000), Release) { EditorID = "BSC_CraftingWing", Flags = Cell.Flag.IsInteriorCell });
        cart = new PlacedObject(new FormKey(main.ModKey, 0x0101BD), Release) { EditorID = FenceWriter.Cart, Placement = new Placement(), MajorRecordFlagsRaw = Persistent };
        wing.Persistent.Add(cart);
    }

    PlacedNpc Write() =>
        new FenceWriter(new PluginBuilder(main, new FormKeyStore("no such file", main.ModKey), new ISkyrimModGetter[] { game, castle }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>()), wing).Write(Post);

    T Ref<T>(string editorId) where T : class, IPlacedGetter => Assert.Single(wing.Persistent.OfType<T>(), r => r.EditorID == editorId);

    static T Property<T>(PlacedNpc person, string name) where T : ScriptProperty => Assert.IsType<T>(Assert.Single(Assert.Single(person.VirtualMachineAdapter.Scripts).Properties, p => p.Name == name));

    [Fact]
    public void He_borrows_a_face_of_the_game_and_waits_for_his_post()
    {
        var npc = main.Npcs[Write().Base.FormKey];
        Assert.Equal("BSC_NpcFence", npc.EditorID);
        Assert.Equal(Post.Name, npc.Name?.String);
        Assert.Equal(face.FormKey, npc.Template.FormKey);
        Assert.Equal(face.Race.FormKey, npc.Race.FormKey);
        Assert.Equal(face.Voice.FormKey, npc.Voice.FormKey);
        Assert.Equal(GoodsFactory.Vanilla(Post.Outfit), npc.DefaultOutfit.FormKey);
        Assert.True(npc.Configuration.Flags.HasFlag(NpcConfiguration.Flag.Essential));
        Assert.Empty(npc.Packages);
        Assert.Contains(npc.Factions, f => f.Faction.FormKey == RoomWriter.Residents);
    }

    /// <summary>Hired as the merchants are: absent until the contract on his table is signed (<c>BSC_Merchant</c>).</summary>
    [Fact]
    public void He_waits_to_be_hired_where_the_layout_puts_him()
    {
        var person = Write();
        Assert.Same(person, Ref<PlacedNpc>(FenceWriter.PersonId));
        Assert.Equal(Persistent | Disabled, person.MajorRecordFlagsRaw & (Persistent | Disabled));
        Assert.Equal(new P3Float(Post.Stand[0], Post.Stand[1], Post.Stand[2]), person.Placement.Position);
        Assert.Equal(Post.Turn * Geometry.Degree, person.Placement.Rotation.Z, 4);
    }

    /// <summary>The catalog hires him under the name that his layout gives him, the last of the merchants, as BSC_WingMove looks the keepers up.</summary>
    [Fact]
    public void The_catalog_hires_him_under_his_name()
    {
        var hire = Catalog.Merchants[^1];
        Assert.Equal((FenceWriter.PersonId, FenceWriter.Register, true), (hire.Keeper, hire.Register, hire.Later));
        Assert.Equal(($"{Post.Name} the Fence", $"Fence ({Post.Name})"), (hire.Name, hire.Title));
        Assert.StartsWith(Post.Name + " offers", hire.Text);
        Assert.Single(Catalog.Merchants, m => m.Later);
    }

    [Fact]
    public void His_script_knows_the_cart_his_hold_and_his_price()
    {
        var person = Write();
        var hold = Ref<PlacedObject>(FenceWriter.HoldId);
        Assert.Equal(FenceWriter.Script, Assert.Single(person.VirtualMachineAdapter.Scripts).Name);
        Assert.Equal(cart.FormKey, Property<ScriptObjectProperty>(person, "SortChest").Object.FormKey);
        Assert.Equal(hold.FormKey, Property<ScriptObjectProperty>(person, "Hold").Object.FormKey);
        Assert.Equal(Post.Fee, Property<ScriptIntProperty>(person, "Fee").Data);
        var menu = main.Messages[Property<ScriptObjectProperty>(person, "Menu").Object.FormKey];
        Assert.Equal(2, menu.MenuButtons.Count);
        Assert.Contains("%.0f", menu.Description.String);
        foreach (var name in new[] { "WorkingMessage", "NothingStolenMessage", "TooPoorMessage", "CleanedMessage", "KeptMessage", "CartBusyMessage" })
            Assert.Empty(main.Messages[Property<ScriptObjectProperty>(person, name).Object.FormKey].MenuButtons);
    }

    [Fact]
    public void His_hold_is_a_chest_under_the_floor()
    {
        Write();
        var hold = Ref<PlacedObject>(FenceWriter.HoldId);
        Assert.Equal(Persistent, hold.MajorRecordFlagsRaw & (Persistent | Disabled));
        Assert.True(hold.Placement.Position.Z < 0);
        var chest = main.Containers[hold.Base.FormKey];
        Assert.Equal("BSC_FenceHold", chest.EditorID);
        Assert.Equal(FenceWriter.HoldModel, chest.Model.File.GivenPath);
    }

    [Fact]
    public void Without_the_cart_he_is_not_written()
    {
        wing.Persistent.Remove(cart);
        Assert.Contains(FenceWriter.Cart, Assert.Throws<InvalidOperationException>(Write).Message);
    }

    // ---- His place in the sorting rotunda

    static readonly WingWriter.Shell Shell = WingWriter.Shell.Read();

    /// Middle of the rotunda, and the inside of its wall.
    static readonly (float X, float Y) Middle = (8192, 8704);
    const float Wall = 695, Body = 30;

    [Fact]
    public void He_stands_inside_the_rotunda_and_faces_its_middle()
    {
        var (dx, dy) = (Middle.X - Post.Stand[0], Middle.Y - Post.Stand[1]);
        Assert.InRange(MathF.Sqrt(dx * dx + dy * dy), 0, Wall - 2 * Body);
        Assert.Equal(0, Post.Stand[2]);
        float towards = MathF.Atan2(dx, dy) / Geometry.Degree;
        Assert.InRange(MathF.Abs(MathF.IEEERemainder(towards - Post.Turn, 360)), 0, 10);
    }

    /// <summary>Out of the squares where <c>BSC_WingMove</c> lays things, the one asked for first included, and away from the cart.</summary>
    [Fact]
    public void He_keeps_out_of_the_squares_of_the_move_and_of_the_cart()
    {
        var laid = Shell.Move.Laid;
        foreach (var (x0, y0, x1, y1) in new[] { (laid[0], laid[1], laid[0] + WingMoveWriter.Box, laid[1] + WingMoveWriter.Box), (7700f, 8150f, 8000f, 8450f), (7941f, 8675f, 8443f, 9245f) })
            foreach (var at in new[] { Post.Stand, Post.Hold })
                Assert.False(at[0] > x0 - Body && at[0] < x1 + Body && at[1] > y0 - Body && at[1] < y1 + Body, $"({at[0]}, {at[1]}) is in ({x0}, {y0}) - ({x1}, {y1})");
    }

    /// <summary>Clear of every solid piece on the floor of the rotunda, by the width of a body.</summary>
    [Fact]
    public void He_stands_clear_of_the_dressing()
    {
        using var file = typeof(Solids).Assembly.GetManifestResourceStream("solids.json")!;
        var solids = JsonSerializer.Deserialize<Dictionary<string, float[]>>(file)!;
        var models = new Dictionary<string, float[]>(solids, StringComparer.OrdinalIgnoreCase);
        var near = 0;
        foreach (var piece in WingWriter.ReadRooms().Single(r => r.Key == "sorting").Pieces.Where(p => p.At[2] < 100))
        {
            // The clerk's table is a record of the game, for its bounds: the contract that hires him lies on it (CounterChecks).
            string model = piece.Base == "070BBC:Skyrim.esm" ? @"meshes\clutter\civilwar\civilwartable01.nif" : piece.Base;
            if (!models.TryGetValue(Solids.PathOf(model), out var corners) || corners == null) continue;
            float turn = (piece.Turn?[2] ?? 0) * Geometry.Degree;
            var (dx, dy) = (Post.Stand[0] - piece.At[0], Post.Stand[1] - piece.At[1]);
            var (x, y) = ((dx * MathF.Cos(turn) - dy * MathF.Sin(turn)) / piece.Scale, (dx * MathF.Sin(turn) + dy * MathF.Cos(turn)) / piece.Scale);
            foreach (var c in corners.Chunk(6))
                Assert.False(x > c[0] - Body && x < c[3] + Body && y > c[1] - Body && y < c[4] + Body, $"he stands in {piece.Key}");
            if (dx * dx + dy * dy < 200 * 200) near++;
        }
        Assert.True(near > 0, "nothing solid near him: is the clerk's table still there?");
    }
}
