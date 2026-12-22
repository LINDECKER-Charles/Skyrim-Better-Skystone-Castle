using System.Text.Json;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>FormIDs of the works: a save knows a record by its number, so a number never moves and is never given twice.</summary>
public sealed class FormKeyStoreTests : IDisposable
{
    static readonly ModKey Mod = ModKey.FromFileName("BetterSkystoneCastle.esp");
    readonly string file = Path.GetTempFileName();

    public FormKeyStoreTests() => File.Delete(file);
    public void Dispose() => File.Delete(file);

    [Fact]
    public void Numbers_follow_one_another_from_the_first()
    {
        var keys = new FormKeyStore(file, Mod);
        Assert.Equal(FormKeyStore.First, keys["quest"].ID);
        Assert.Equal(FormKeyStore.First + 1, keys["other"].ID);
        Assert.Equal(FormKeyStore.First + 2, keys.Next);
    }

    [Fact]
    public void A_name_keeps_its_number_whatever_the_order()
    {
        var first = new FormKeyStore(file, Mod);
        var (a, b) = (first["a"], first["b"]);
        first.Save();

        var next = new FormKeyStore(file, Mod);
        Assert.Equal(b, next["b"]);
        Assert.Equal(a, next["a"]);
    }

    [Fact]
    public void The_number_of_a_removed_record_is_not_given_again()
    {
        var first = new FormKeyStore(file, Mod);
        var gone = first["gone"];
        first.Save();

        var next = new FormKeyStore(file, Mod);
        Assert.NotEqual(gone, next["new"]);
        Assert.Equal(new[] { "gone" }, next.Unused);
        next.Save();
        Assert.Equal(gone, new FormKeyStore(file, Mod)["gone"]);
    }

    [Fact]
    public void Two_records_cannot_share_a_name()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys["a"];
        Assert.Throws<InvalidOperationException>(() => keys["a"]);
    }

    [Fact]
    public void A_number_that_scripts_look_up_does_not_move_the_others()
    {
        var keys = new FormKeyStore(file, Mod);
        var first = keys["first"];
        Assert.Equal(FormKeyStore.LookedUp, keys.Fixed("looked up", FormKeyStore.LookedUp).ID);
        Assert.Equal(first.ID + 1, keys["next"].ID);
        Assert.InRange(keys.Next, FormKeyStore.First, FormKeyStore.LookedUp - 1);
    }

    [Fact]
    public void A_number_that_scripts_look_up_is_kept_from_one_run_to_the_next()
    {
        var first = new FormKeyStore(file, Mod);
        _ = first.Fixed("looked up", FormKeyStore.LookedUp);
        first.Save();

        var next = new FormKeyStore(file, Mod);
        Assert.Equal(FormKeyStore.LookedUp, next.Fixed("looked up", FormKeyStore.LookedUp).ID);
        Assert.Equal(FormKeyStore.First, next["new"].ID);
    }

    [Fact]
    public void A_number_that_scripts_look_up_is_never_below_their_range() =>
        Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod).Fixed("looked up", FormKeyStore.LookedUp - 1));

    [Fact]
    public void A_number_that_scripts_look_up_belongs_to_one_record()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys.Fixed("one", FormKeyStore.LookedUp);
        Assert.Contains("belongs to one", Assert.Throws<InvalidOperationException>(() => keys.Fixed("other", FormKeyStore.LookedUp)).Message);
    }

    [Fact]
    public void A_record_that_scripts_look_up_keeps_its_number()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys.Fixed("one", FormKeyStore.LookedUp);
        Assert.Contains("already has", Assert.Throws<InvalidOperationException>(() => keys.Fixed("one", FormKeyStore.LookedUp + 1)).Message);
    }

    [Fact]
    public void The_versioned_file_gives_each_number_once()
    {
        var ids = JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(Path.Combine(Repository.Tools, "works", "formkeys.json")));
        Assert.Equal(FormKeyStore.First, ids["quest"]);
        Assert.Equal(ids.Count, ids.Values.Distinct().Count());
        Assert.All(ids.Values, id => Assert.InRange(id, FormKeyStore.First, 0xFFFFFFu));
    }
}

/// <summary>Replaying the works starts by taking the previous ones out: nothing of them may stay, and nothing else may go.</summary>
public class WorksRemoverTests
{
    readonly MiniCastle castle = new();

    [Fact]
    public void Nothing_of_the_works_stays()
    {
        Assert.NotEqual(0, WorksRemover.Remove(castle.Main));
        Assert.DoesNotContain(castle.Main.EnumerateMajorRecords(), r => WorksRemover.IsWork(r.FormKey, castle.Main.ModKey));
        Assert.Equal(0, WorksRemover.Remove(castle.Main));
    }

    [Fact]
    public void The_rest_of_the_plugin_stays()
    {
        var others = Others();
        WorksRemover.Remove(castle.Main);
        Assert.Equal(others, Others());
        Assert.NotEmpty(others);

        List<FormKey> Others() => castle.Main.EnumerateMajorRecords().Select(r => r.FormKey).Where(k => !WorksRemover.IsWork(k, castle.Main.ModKey)).Order().ToList();
    }

    [Fact]
    public void Furniture_that_followed_a_marker_stands_on_its_own_again()
    {
        castle.SortChest.EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey);
        WorksRemover.Remove(castle.Main);
        Assert.Null(castle.SortChest.EnableParent);
    }

    [Fact]
    public void Furniture_that_follows_something_else_keeps_following_it()
    {
        castle.SortChest.EnableParent = PluginBuilder.Follow(castle.DoorInside.FormKey);
        WorksRemover.Remove(castle.Main);
        Assert.Equal(castle.DoorInside.FormKey, castle.SortChest.EnableParent.Reference.FormKey);
    }

    [Fact]
    public void Meshes_that_lead_to_a_door_of_the_works_go_and_the_others_stay()
    {
        var keep = castle.Main.EnumerateMajorRecords<ICell>().Single(c => c.EditorID == "00Skystone");
        var (ours, hall) = (castle.SectionMarker.FormKey, castle.DoorInside.FormKey);
        var (toWorks, toHall) = (Mesh("000B01", ours), Mesh("000B02", hall));
        var map = new NavigationMeshInfoMap(FormKey.Factory("012FB4:Skyrim.esm"), SkyrimRelease.SkyrimSE);
        map.MapInfos.Add(new NavigationMapInfo { NavigationMesh = { FormKey = ours } });
        castle.Main.NavigationMeshInfoMaps.Add(map);

        WorksRemover.Remove(castle.Main);
        Assert.Equal(toHall.FormKey, Assert.Single(keep.NavigationMeshes).FormKey);
        Assert.Empty(castle.Main.NavigationMeshInfoMaps);

        NavigationMesh Mesh(string id, FormKey door)
        {
            var mesh = new NavigationMesh(FormKey.Factory(id + ":SkystoneCastle.esp"), SkyrimRelease.SkyrimSE) { Data = new NavigationMeshData() };
            mesh.Data.DoorTriangles.Add(new DoorTriangle { Door = { FormKey = door } });
            keep.NavigationMeshes.Add(mesh);
            return mesh;
        }
    }

    [Fact]
    public void A_door_forgets_a_mesh_that_goes()
    {
        castle.DoorInside.NavigationDoorLink = new() { NavMesh = { FormKey = castle.SectionMarker.FormKey } };
        WorksRemover.Remove(castle.Main);
        Assert.Null(castle.DoorInside.NavigationDoorLink);
    }

    [Fact]
    public void A_cell_of_the_castle_goes_only_when_the_works_were_alone_in_it()
    {
        var keep = castle.Main.EnumerateMajorRecords<ICell>().Single(c => c.EditorID == "00Skystone");
        var borrowed = new Cell(FormKey.Factory("000902:SkystoneCastle.esp"), SkyrimRelease.SkyrimSE) { EditorID = "Cellar" };
        borrowed.Temporary.Add(new PlacedObject(new FormKey(castle.Main.ModKey, FormKeyStore.First + 0x1000), SkyrimRelease.SkyrimSE));
        castle.Main.Cells.Records[0].SubBlocks[0].Cells.Add(borrowed);

        WorksRemover.Remove(castle.Main);
        var left = castle.Main.EnumerateMajorRecords<ICellGetter>().Select(c => c.EditorID).ToList();
        Assert.Contains(keep.EditorID, left);
        Assert.DoesNotContain("Cellar", left);
    }
}

/// <summary>Things of the castle that the works change: they follow another marker, or carry a name that tells what else may change.</summary>
public class CastleReferenceTests
{
    readonly MiniCastle castle = new();

    static readonly FormKey Household = FormKey.Factory("000999:SkystoneCastle.esp");

    FormKey Marker => castle.SectionMarker.FormKey;

    IReadOnlyList<string> Compare(Action change)
    {
        var before = (SkyrimMod)castle.Main.DeepCopy();
        change();
        return WorksComparison.Run(castle.Set().Masters, before, castle.Main);
    }

    [Fact]
    public void A_lamp_and_a_guard_may_follow_a_marker() => Assert.Empty(Compare(() =>
    {
        castle.Builder.Borrow(castle.Lamp, Marker);
        castle.Builder.Borrow(castle.Guard, Marker, opposite: true);
    }));

    [Fact]
    public void The_case_of_a_plugin_name_is_no_change() => Assert.Empty(Compare(() =>
    {
        castle.Builder.Borrow(castle.Lamp, Marker);
        var lamp = castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == castle.Lamp);
        var model = lamp.Base.FormKey;
        lamp.Base.SetTo(new FormKey(ModKey.FromFileName(model.ModKey.FileName.String.ToUpperInvariant()), model.ID));
    }));

    [Fact]
    public void They_are_given_back_with_their_cell()
    {
        castle.Builder.Borrow(castle.Guard, Marker);
        Assert.Contains(castle.Main.EnumerateMajorRecords(), r => r.FormKey == castle.Guard);
        WorksRemover.Remove(castle.Main);
        Assert.DoesNotContain(castle.Main.EnumerateMajorRecords(), r => r.FormKey == castle.Guard || r.EditorID == "Cellar");
    }

    [Fact]
    public void Nothing_follows_two_markers()
    {
        castle.Builder.Borrow(castle.Lamp, Marker);
        Assert.Throws<InvalidOperationException>(() => castle.Builder.Borrow(castle.Lamp, Marker, opposite: true));
    }

    [Fact]
    public void What_the_plugin_already_changed_is_left_alone()
    {
        var masters = castle.Plugins.Take(2).Cast<ISkyrimModGetter>().ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var plugin = new SkyrimMod(castle.Main.ModKey, SkyrimRelease.SkyrimSE);
        masters.ResolveContext<IPlacedObject, IPlacedObjectGetter>(castle.Lamp).GetOrAddAsOverride(plugin);
        var builder = new PluginBuilder(plugin, new FormKeyStore("no such file", plugin.ModKey), masters);
        Assert.True(builder.IsTaken(castle.Lamp));
        Assert.Throws<InvalidOperationException>(() => builder.Borrow(castle.Lamp, Marker));
    }

    [Fact]
    public void People_can_be_shown_by_a_script_wherever_they_stand() => Assert.Empty(Compare(() =>
    {
        castle.Builder.Promote(castle.Guard, "Guard");
        castle.Builder.Promote(castle.Sentry, "Sentry");
    }));

    [Fact]
    public void Someone_shown_by_a_script_is_persistent_and_starts_hidden()
    {
        var guard = castle.Builder.Promote(castle.Guard, "Guard");
        Assert.Equal(0xC00, guard.MajorRecordFlagsRaw & 0xC00);
        Assert.Null(guard.EnableParent);
        var follower = castle.Builder.Promote(castle.Sentry, "Sentry", Marker);
        Assert.Equal((0x400, Marker), (follower.MajorRecordFlagsRaw & 0xC00, follower.EnableParent.Reference.FormKey));
    }

    [Fact]
    public void Outside_they_move_to_the_persistent_cell_of_the_world()
    {
        castle.Builder.Promote(castle.Sentry, "Sentry");
        var world = Assert.Single(castle.Main.Worldspaces);
        Assert.Equal(castle.Sentry, Assert.Single(world.TopCell.Persistent).FormKey);
        Assert.Empty(world.SubCells);
    }

    [Fact]
    public void A_bed_may_be_reserved_and_a_marker_moved() => Assert.Empty(Compare(() =>
    {
        castle.Builder.Reserve(castle.Bed, "Cellar", Household);
        castle.Builder.Move(castle.Lamp, "Lamp", default, default);
    }));

    [Fact]
    public void Everything_is_given_back()
    {
        castle.Builder.Promote(castle.Guard, "Guard");
        castle.Builder.Promote(castle.Sentry, "Sentry");
        castle.Builder.Reserve(castle.Bed, "Cellar", Household);
        castle.Builder.Move(castle.Lamp, "Lamp", default, default);
        WorksRemover.Remove(castle.Main);
        Assert.DoesNotContain(castle.Main.EnumerateMajorRecords<IPlacedGetter>(), p => p.FormKey.ModKey == castle.Plugins[1].ModKey);
        Assert.Empty(castle.Main.Worldspaces);
    }

    [Fact]
    public void A_name_only_allows_what_it_tells()
    {
        Assert.Contains(Compare(() => castle.Builder.Promote(castle.Guard, "Guard").Placement = new Placement()), Changed);
        Assert.Contains(Compare(() => { castle.Builder.Reserve(castle.Bed, "Cellar", Household); Named(castle.Bed).Placement = new Placement(); }), Changed);
        Assert.Contains(Compare(() => { castle.Builder.Move(castle.Lamp, "Lamp", default, default); Named(castle.Lamp).Owner.SetTo(Household); }), Changed);

        PlacedObject Named(FormKey key) => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == key);
    }

    static bool Changed(string problem) => problem.Contains("belongs to the castle and changed");

    [Fact]
    public void A_package_of_the_castle_may_wait_for_a_section() => Assert.Empty(Compare(Restrict));

    [Fact]
    public void A_package_is_given_back()
    {
        Restrict();
        Assert.Contains(castle.Main.Packages, p => p.FormKey == castle.Habit);
        WorksRemover.Remove(castle.Main);
        Assert.DoesNotContain(castle.Main.Packages, p => p.FormKey == castle.Habit);
    }

    [Fact]
    public void Another_change_to_a_package_is_reported()
    {
        Assert.Contains(Compare(() => { Restrict(); castle.Main.Packages.Single(p => p.FormKey == castle.Habit).ScheduleHour = 3; }), Changed);
        Assert.Contains(Compare(() => castle.Main.Packages.Single(p => p.FormKey == castle.Habit).Conditions.RemoveAt(0)), Changed);
    }

    void Restrict() => castle.Builder.Restrict(castle.Habit, castle.Builder.WhenOwned("SectionCellar"));

    [Fact]
    public void Moving_it_is_reported() =>
        Assert.Contains(Compare(() => ((PlacedObject)castle.Builder.Borrow(castle.Lamp, Marker)).Placement.Position = default), Changed);

    [Fact]
    public void Following_something_else_is_reported() =>
        Assert.Contains(Compare(() => castle.Builder.Borrow(castle.Lamp, castle.DoorInside.FormKey)), p => p.Contains("follows no marker of the works"));
}

/// <summary>Writing the works may only add records, and make existing furniture follow a marker.</summary>
public class WorksComparisonTests
{
    readonly MiniCastle castle = new();

    IReadOnlyList<string> Compare(Action<SkyrimMod> change)
    {
        var before = (SkyrimMod)castle.Main.DeepCopy();
        change(castle.Main);
        return WorksComparison.Run(castle.Set().Masters, before, castle.Main);
    }

    [Fact]
    public void The_works_alone_are_no_problem() => Assert.Empty(Compare(_ => { }));

    [Fact]
    public void Furniture_may_follow_a_marker() => Assert.Empty(Compare(_ => castle.SortChest.EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey)));

    [Fact]
    public void A_record_that_changed_is_reported() => Assert.Contains(Compare(_ => castle.SortChest.Placement.Position = default), p => p.StartsWith("changed"));

    [Fact]
    public void A_record_that_disappeared_is_reported() => Assert.Contains(Compare(m => m.TextureSets.Clear()), p => p.StartsWith("lost"));

    [Fact]
    public void A_new_record_below_the_range_of_the_works_is_reported() => Assert.Contains(
        Compare(m => m.TextureSets.Add(new TextureSet(new FormKey(m.ModKey, 0x000FFF), SkyrimRelease.SkyrimSE))), p => p.Contains("has a FormID below 020000"));

    [Fact]
    public void A_cell_of_the_castle_may_be_borrowed_as_it_is() => Assert.Empty(Compare(m => Borrow(m)));

    [Fact]
    public void A_borrowed_cell_that_changed_is_reported() => Assert.Contains(Compare(m => Borrow(m).Name = "Wine cellar"), p => p.Contains("is not a copy of its master"));

    Cell Borrow(SkyrimMod mod)
    {
        var cell = (Cell)castle.Plugins[1].EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "Cellar").DeepCopy();
        cell.Persistent.Clear();
        cell.Temporary.Clear();
        mod.Cells.Records[0].SubBlocks[0].Cells.Add(cell);
        return cell;
    }
}

public class PluginBuilderTests
{
    readonly SkyrimMod mod = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);

    PluginBuilder New() => new(mod, new FormKeyStore("no such file", mod.ModKey), null);

    [Fact]
    public void A_message_box_holds_ten_buttons() =>
        Assert.Throws<InvalidOperationException>(() => New().Message("BSC_Menu", "Which?", "Menu", Enumerable.Repeat("Yes", 11).ToArray()));

    [Fact]
    public void A_persistent_reference_has_the_flag_and_the_group()
    {
        var cell = new Cell(new FormKey(mod.ModKey, 0x800), SkyrimRelease.SkyrimSE);
        var plugin = New();
        var kept = plugin.Place(cell, "kept", PluginBuilder.Marker, default, default, persistent: true);
        var plain = plugin.Place(cell, "plain", PluginBuilder.Marker, default, default);
        Assert.Same(kept, Assert.Single(cell.Persistent));
        Assert.Same(plain, Assert.Single(cell.Temporary));
        Assert.Equal((0x400, 0), (kept.MajorRecordFlagsRaw, plain.MajorRecordFlagsRaw));
    }

    [Fact]
    public void Markers_do_not_share_a_place()
    {
        var cell = new Cell(new FormKey(mod.ModKey, 0x800), SkyrimRelease.SkyrimSE);
        var plugin = New();
        var places = Enumerable.Range(0, 40).Select(i => plugin.PlaceHidden(cell, default, $"marker{i}", null).Placement.Position).ToList();
        Assert.Equal(40, places.Distinct().Count());
    }
}

public class GeometryTests
{
    static Geometry.Footprint Box(float x, float y, float size) => new(new(x, y, 0), new(x + size, y + size, size));

    [Fact]
    public void Turning_a_quarter_brings_north_to_east()
    {
        var turned = Geometry.Turned(0, 1, 90 * Geometry.Degree);
        Assert.Equal(1, turned.X, 4);
        Assert.Equal(0, turned.Y, 4);
    }

    [Theory]
    [InlineData(-90, 270)]
    [InlineData(450, 90)]
    public void Angles_stay_within_a_turn(float given, float kept) => Assert.Equal(kept * Geometry.Degree, Geometry.Wrapped(given * Geometry.Degree), 4);

    [Fact]
    public void Things_that_touch_do_not_overlap()
    {
        Assert.False(Box(0, 0, 10).Overlaps(Box(10, 0, 10)));
        Assert.True(Box(0, 0, 10).Overlaps(Box(9, 0, 10)));
    }
}

/// <summary>What is for sale, and the rooms it goes to.</summary>
public class CatalogTests
{
    const int MostButtons = 10;

    [Fact]
    public void Everything_has_a_name_of_its_own_and_a_price()
    {
        var sold = Catalog.Sections.Select(s => (s.Key, s.Price)).Concat(People.All.Select(p => (p.Key, p.Price))).Concat(Catalog.Merchants.Select(m => (m.Key, m.Price)))
            .Concat(Decorations.All.Select(k => (k.Key, k.Price))).ToList();
        Assert.Equal(sold.Count, sold.Select(s => s.Key).Distinct().Count());
        Assert.All(sold, s => Assert.True(s.Price > 0, s.Key));
    }

    [Fact]
    public void A_door_belongs_to_one_section()
    {
        var doors = Catalog.Sections.SelectMany(s => s.Gates).Select(g => g.Door).ToList();
        Assert.Equal(doors.Count, doors.Distinct().Count());
    }

    [Fact]
    public void Everyone_for_hire_waits_for_a_section_that_exists()
    {
        var sections = Catalog.Sections.Select(s => s.Key).ToHashSet();
        Assert.All(People.All.Where(p => p.Quarters != null), p => Assert.Contains(p.Quarters, sections));
        Assert.All(People.Adventurers, p => Assert.Contains(p.Home, sections));
        Assert.Equal(People.All.Where(p => p.Reference == null).Select(p => p.Key).Order(), People.Newcomers.Select(p => p.Key).Order());
    }

    [Fact]
    public void Everyone_for_hire_has_a_page_on_the_boards()
    {
        var hall = Layout.Read<Layout.Room[]>("rooms").Single(r => r.Key == "CompanyHall");
        Assert.Equal(People.All.Select(p => "page:" + p.Key).Order(), hall.Uses.Select(u => u.Key).Where(k => k.StartsWith("page:")).Order());
    }

    [Fact]
    public void A_guest_room_has_a_section_and_several_guests_to_choose_from()
    {
        var rooms = Layout.Read<Layout.GuestRoom[]>("guests");
        Assert.All(rooms, r => Assert.Contains(r.Section, Catalog.Sections.Select(s => s.Key)));
        Assert.All(rooms, r => Assert.InRange(r.Guests.Length, 2, MostButtons - 2));
        var names = rooms.SelectMany(r => r.Guests).Select(g => g.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(rooms.SelectMany(r => r.Guests), g => Assert.True(g.Rent > 0 && g.Spending > 0 && g.Tip >= 0 && g.GiftCount > 0, g.Name));
        Assert.Contains(rooms.SelectMany(r => r.Guests), g => g.Tip > 0);
    }

    [Fact]
    public void Every_choice_of_a_service_fits_in_a_message_box()
    {
        Assert.All(new[] { Services.Dishes.Length, Services.Crops.Length, Services.Holds.Length, Services.Expeditions.Length, Services.Schools.Length }, n => Assert.InRange(n, 1, MostButtons - 1));
        Assert.All(Services.Schools, s => Assert.Equal(Services.Combat.Skills.Length, s.Skills.Length));
        Assert.All(Services.Expeditions, e => Assert.InRange(e.Needed, 1, People.Adventurers.Length));
    }

    /// As built, each style, none, and a button to leave.
    [Fact]
    public void Every_style_fits_in_a_message_box() => Assert.All(Decorations.All, k => Assert.True(k.Styles.Length + 3 <= MostButtons, k.Key));

    [Fact]
    public void A_style_says_what_takes_the_place_of_each_family() =>
        Assert.All(Decorations.All, kind => Assert.All(kind.Styles, style => Assert.Equal(kind.Families.Length, style.Pieces.Length)));

    [Fact]
    public void A_piece_belongs_to_one_family()
    {
        var pieces = Decorations.All.SelectMany(k => k.Families).SelectMany(f => f).ToList();
        Assert.Equal(pieces.Count, pieces.Distinct().Count());
    }

    [Theory]
    [InlineData(@"Clutter\Books\Book01.nif", "Books")]
    [InlineData(@"meshes\lazz\booksets\maps\map01.nif", "Paintings")]
    [InlineData(@"clutter\silver\silvercandlestick01.nif", "Candles")]
    [InlineData(@"furniture\noble\nobledesk01.nif", null)]
    public void A_model_tells_the_kind(string model, string kind) => Assert.Equal(kind, Decorations.Of(model)?.Key);

    [Fact]
    public void Every_kind_has_a_stand_with_a_ledger()
    {
        var pieces = Layout.Read<Layout.Piece[]>("showroom");
        Assert.Equal(pieces.Length, pieces.Select(p => p.Key).Distinct().Count());
        Assert.Equal(Decorations.All.Select(k => k.Key + ":ledger").Order(), pieces.Select(p => p.Key).Where(k => k.EndsWith(":ledger")).Order());
    }
}
