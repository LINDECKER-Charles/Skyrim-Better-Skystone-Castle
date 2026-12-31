using CastleAudit;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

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
        // The copies of these cells of the castle only hold a box of the works, and what stands by the sign.
        Assert.True(others.Remove(castle.Bath.Cell) && others.Remove(castle.Yard.FormKey));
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
    public void Someone_may_be_given_another_place()
    {
        Assert.Empty(Compare(() => castle.Builder.Promote(castle.Guard, "Guard", stand: new P3Float(40, 50, 60))));
        var guard = castle.Main.EnumerateMajorRecords<PlacedNpc>().Single(p => p.FormKey == castle.Guard);
        Assert.Equal(new P3Float(40, 50, 60), guard.Placement.Position);
    }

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
        Assert.Contains(Compare(() => castle.Builder.Promote(castle.Sentry, "Sentry", stand: default(P3Float)).Base.SetTo(castle.Lamp)), Changed);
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

    /// <summary>What <see cref="AirWriter"/> does to a room whose air changes with the theme, and no more than that.</summary>
    [Fact]
    public void A_room_may_hold_the_fog_of_its_template_as_its_own()
    {
        var dim = new LightingTemplate(FormKey.Factory("900030:SkystoneCastle.esp"), SkyrimRelease.SkyrimSE) { FogFar = 9000 };
        var masters = castle.Plugins[1];
        masters.LightingTemplates.Add(dim);
        // A room that the plugin holds for the works alone: one with other pieces of ours is not compared with its master.
        castle.Builder.Borrow(castle.Guard, castle.SectionMarker.FormKey);
        var ours = castle.Main.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "Cellar");
        foreach (var room in masters.EnumerateMajorRecords<Cell>().Where(c => c.FormKey == ours.FormKey).Append(ours).ToList())
        {
            room.LightingTemplate.SetTo(dim);
            room.Lighting = new CellLighting { FogFar = 5, Inherits = CellLighting.Inherit.FogFar };
        }
        Assert.Empty(Compare(_ => AirWriter.GiveOwnFog(ours, dim)));
        Assert.Contains(Compare(_ => ours.Lighting.FogFar = 8000), p => p.Contains("is not a copy of its master"));
    }

    [Fact]
    public void Furniture_may_follow_a_marker() => Assert.Empty(Compare(_ => castle.SortChest.EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey)));

    /// <summary>A merchant of this plugin, whom the works keep at a post.</summary>
    Npc Merchant()
    {
        var npc = new Npc(new FormKey(castle.Main.ModKey, 0x0101C1), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Enchanter", Name = "Ilmarwen" };
        npc.Packages.Add(FormKey.Factory("025BFC:Skyrim.esm").ToLink<IPackageGetter>());
        castle.Main.Npcs.Add(npc);
        return npc;
    }

    Package Stay() => castle.Builder.Add(PackageFactory.Stay(castle.Builder.Key("pack:Stay"), "BSC_PackStay", PackageArea.Near(castle.SectionMarker.FormKey, 0)));

    [Fact]
    public void Someone_of_ours_may_be_given_a_post()
    {
        var (npc, stay) = (Merchant(), Stay());
        Assert.Empty(Compare(_ => castle.Builder.Occupy(npc.FormKey, stay)));
    }

    /// <summary>The works are written again on a plugin where he has his post already, and that post is one of the works taken out.</summary>
    [Fact]
    public void Someone_of_ours_keeps_his_post_when_the_works_are_written_again()
    {
        var (npc, stay) = (Merchant(), Stay());
        castle.Builder.Occupy(npc.FormKey, stay);
        Assert.Empty(Compare(_ => { }));
        Assert.Empty(Compare(_ => castle.Builder.Occupy(npc.FormKey, stay)));
        Assert.Contains(Compare(_ => npc.Packages.Add(FormKey.Factory("025BFC:Skyrim.esm").ToLink<IPackageGetter>())), p => p.StartsWith("changed"));
    }

    [Fact]
    public void Someone_of_ours_who_changed_with_his_post_is_reported()
    {
        var (npc, stay) = (Merchant(), Stay());
        Assert.Contains(Compare(_ => { castle.Builder.Occupy(npc.FormKey, stay); npc.Name = "Ilmarwen the Late"; }), p => p.StartsWith("changed"));
        Assert.Contains(Compare(_ => npc.Packages.Clear()), p => p.StartsWith("changed"));
    }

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
    /// The check of the rooms and the generator turn a leaning piece the same way, the one of the game.
    [Theory]
    [InlineData(-177.21, -28.48, 161.97)]
    [InlineData(20, 0, 90)]
    [InlineData(0, -35, 210)]
    public void A_leaning_piece_turns_as_in_the_game(double x, double y, double z)
    {
        var turn = new P3Float((float)x, (float)y, (float)z) * Geometry.Degree;
        var seen = System.Numerics.Vector3.Transform(new(12, -40, 300), CastleScenery.Piece.Rotation(turn.X, turn.Y, turn.Z));
        var made = Geometry.Rotated(new P3Float(12, -40, 300), turn);
        Assert.InRange(System.Numerics.Vector3.Distance(seen, new(made.X, made.Y, made.Z)), 0, 0.01f);
    }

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
            .ToList();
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

    /// The titles of the themes, and a button to leave.
    [Fact]
    public void Every_theme_fits_in_the_selector() => Assert.InRange(Themes.ReadAll().Count + 1, 2, MostButtons);
}

/// <summary>The room of <c>deeparmory.json</c> and its dressing. The walk itself is checked on the navigation mesh.</summary>
public class DeepArmoryLayoutTests
{
    /// Along the edge of the shaft.
    const float Step = 16, Pillar = 72, NorthWall = 200;

    readonly DeepArmoryWriter.Shaft shaft = DeepArmoryWriter.Read();

    IEnumerable<(string Key, P3Float At, float Height)> Used => new[]
    {
        (Pieces: shaft.Storage, Height: 170f), (shaft.Chests.Select(c => c.Piece).ToArray(), 80), (shaft.Racks, 0), (shaft.Plaques, 0), (shaft.Cases, 40), (shaft.Mannequins, 80), ([shaft.Register.Book], 0), (shaft.Desks.Select(d => new Layout.Piece(d.Section, null, d.At)).ToArray(), 84), (shaft.Coffers.Select(c => new Layout.Piece(c.Stratum, null, c.At)).ToArray(), 40),
    }.SelectMany(u => u.Pieces.Select(p => (p.Key, p.Position, u.Height))).Concat(shaft.Bays.Select(b => (b.Key, new P3Float(b.At[0], b.At[1], b.At[2]), b.From + b.Size[2] / 2)));

    [Fact]
    public void Everything_has_a_name_of_its_own()
    {
        var retired = shaft.Retired;
        var names = new[] { shaft.Pieces, shaft.Storage, shaft.Racks, shaft.Plaques, shaft.Cases, shaft.Mannequins, retired.Storage, retired.Racks, retired.Plaques, retired.Cases, retired.Mannequins, [shaft.MoveChest] }
            .SelectMany(p => p.Select(q => q.Key)).Concat(shaft.Chests.Concat(retired.Chests).Select(c => c.Key)).Concat(shaft.Walls.Select(w => "wall:" + w.Key)).ToList();
        Assert.Empty(names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Empty(shaft.Bays.GroupBy(b => b.Key).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Single(shaft.Pieces, p => p.Key == "door:inside");
    }

    /// <summary>A save knows a holder by its FormID, and the FormID comes from the key: each key that was ever given to one is still written, in use or retired.</summary>
    [Fact]
    public void Nothing_the_player_ever_filled_is_forgotten()
    {
        var holders = new DeepArmoryWriter.Holders([.. shaft.Storage, .. shaft.Retired.Storage], [.. shaft.Chests, .. shaft.Retired.Chests], [.. shaft.Racks, .. shaft.Retired.Racks],
            [.. shaft.Plaques, .. shaft.Retired.Plaques], [.. shaft.Cases, .. shaft.Retired.Cases], [.. shaft.Mannequins, .. shaft.Retired.Mannequins]);
        var written = holders.Racks.Select(r => "deep:handle:" + r.Key).Concat(holders.Plaques.SelectMany(p => DisplayWriter.PlaqueParts.Select(part => $"deep:handle:{p.Key}:{part.Part}")))
            .Concat(holders.Cases.Where(c => c.Base != DisplayWriter.FlatCase).Select(c => $"deep:handle:{c.Key}:rack")).Concat(holders.Mannequins.Select(m => "deep:marker:" + m.Key))
            .Concat(holders.Storage.Select(s => "deep:" + s.Key)).Concat(holders.Chests.Select(c => "deep:" + c.Key)).ToHashSet();
        using var file = File.OpenRead(Path.Combine(Repository.Tools, "works", "formkeys.json"));
        var given = System.Text.Json.JsonDocument.Parse(file).RootElement.EnumerateObject().Select(p => p.Name)
            .Where(n => System.Text.RegularExpressions.Regex.IsMatch(n, "^deep:(handle:|marker:stand:|chest:|books:|treasure:|[0-9][wen]:end:)")).ToList();
        Assert.True(given.Count >= 320, $"{given.Count}");
        Assert.Empty(given.Except(written));
    }

    /// <summary>Two pedestals of the game are made for one relic, that they hold: beside it, or over it, both look like the relic twice.</summary>
    /// <param name="off">From the pedestal to the middle of the back of the place, low, in the axes of the visitor: read on the model of the game that has the relic in it.</param>
    [Theory]
    [InlineData("axis:dawnbreaker", "axis:hands", 2.5f, 30.77f)]
    [InlineData("vaermina:skull", "vaermina:claw", 6.82f, 5.32f)]
    public void A_relic_stands_in_the_pedestal_that_holds_it(string place, string pedestal, float back, float off)
    {
        var bay = shaft.Bays.Single(b => b.Key == place);
        var holder = shaft.Pieces.Single(p => p.Key == pedestal);
        var turn = CastleScenery.Piece.Rotation(0, 0, (bay.Turn?[2] ?? 0) * MathF.PI / 180);
        var seat = new System.Numerics.Vector3(holder.At[0], holder.At[1], holder.At[2]) + System.Numerics.Vector3.Transform(new(0, back, off), turn);
        Assert.True((seat - new System.Numerics.Vector3(bay.At[0], bay.At[1], bay.At[2])).Length() < .1f, $"{seat}");
    }

    [Fact]
    public void The_displays_are_no_more_than_the_game_bears()
    {
        Assert.InRange(shaft.Mannequins.Length, 1, CastleAudit.DisplayChecks.MostMannequins);
        Assert.InRange(shaft.Racks.Length + 3 * shaft.Plaques.Length + shaft.Cases.Count(c => c.Base != DisplayWriter.FlatCase), 1, CastleAudit.DisplayChecks.MostRacks);
        Assert.All(shaft.Mannequins, m => Assert.Equal("089A85:Skyrim.esm", m.Base));
    }

    /// <summary>What the player uses or looks at stands within reach of a lamp: the ambient light alone shows nothing well.</summary>
    [Fact]
    public void Everything_that_the_player_uses_is_lit()
    {
        // The radius that every lamp of this room has by itself: the reference adds its own.
        const float LampRadius = 256, Most = 1024;
        string[] known =
        [
            "02EDF5:Skyrim.esm", "02EE00:Skyrim.esm", "02EE05:Skyrim.esm", "036365:Skyrim.esm", "0655EC:Skyrim.esm", "088238:Skyrim.esm", "088249:Skyrim.esm", "088252:Skyrim.esm", "08E7A0:Skyrim.esm",
            "090007:Skyrim.esm", "0B33EA:Skyrim.esm", "0B345B:Skyrim.esm", "0C812D:Skyrim.esm", "0DB9D2:Skyrim.esm", "0E2044:Skyrim.esm", "0E2173:Skyrim.esm", "0F7CC1:Skyrim.esm", "0F7CC2:Skyrim.esm",
            "106910:Skyrim.esm", "0059C2:Dawnguard.esm", "01DBC2:Dragonborn.esm",
        ];
        var lamps = shaft.Pieces.Where(p => p.Key.StartsWith("light:")).ToList();
        Assert.All(lamps, l => Assert.Contains(l.Base, known));
        Assert.All(lamps, l => Assert.InRange(LampRadius + (l.Radius ?? 0), LampRadius, Most));
        Assert.Empty(Used.Where(p => !lamps.Any(l => (l.Position - p.At - new P3Float(0, 0, p.Height)).Magnitude < LampRadius + (l.Radius ?? 0))).Select(p => p.Key));
    }

    /// <summary>One kind of chest is one record: its name and its model go together.</summary>
    [Fact]
    public void A_kind_of_chest_has_one_name_and_one_model() =>
        Assert.All(shaft.Chests.Concat(shaft.Retired.Chests).GroupBy(c => c.Kind), kind => Assert.Single(kind.Select(c => (c.Name, c.Model, string.Join(' ', c.Bounds))).Distinct()));

    /// <summary>Every step along the edge of the shaft, on each storey, along the slabs that go over it and along both sides of a stair, is behind an invisible wall or a pillar, but for the head
    /// and the foot of a stair and where a slab goes on over the void. And each of these walls stands on a railing.</summary>
    [Fact]
    public void Nobody_falls_down_the_shaft()
    {
        var plan = ArmoryPlan.Read();
        var pillars = shaft.Pieces.Where(p => p.Key.StartsWith("pillar:")).Select(p => p.Position).ToList();
        var slabs = shaft.Pieces.Where(p => p.Key.StartsWith("landing:") || p.Key.StartsWith("bridge:")).ToList();
        var open = plan.Voids.SelectMany(EdgeOf).Where(at => !slabs.Any(s => Holds(s, at))).Concat(slabs.SelectMany(OverTheVoid)).Where(at => !IsGuarded(at) && !plan.Flights.Any(f => IsEndOf(f, at)));
        Assert.Empty(open.Select(at => $"{at}"));
        Assert.Empty(plan.Flights.SelectMany(SidesOf).Where(at => !IsGuarded(at)).Select(at => $"{at}"));

        var rails = shaft.Pieces.SelectMany(RailingsOf).ToList();
        Assert.Empty(shaft.Walls.Where(w => !rails.Any(r => MathF.Abs(r.Z - (w.At[2] - w.Size[2] / 2)) < 2 && Beside(w, r))).Select(w => w.Key));

        bool IsGuarded(P3Float at) => shaft.Walls.Any(w => Beside(w, at)) || pillars.Any(p => MathF.Abs(p.X - at.X) < Pillar && MathF.Abs(p.Y - at.Y) < Pillar);

        // Where the edge of a slab has nothing before it: no floor of the storey, and no other slab.
        IEnumerable<P3Float> OverTheVoid(Layout.Piece slab)
        {
            var (x, y) = (SlabSizes[slab.Base].X / 2 * slab.Scale, SlabSizes[slab.Base].Y / 2 * slab.Scale);
            for (float along = -1; along <= 1; along += Step / 256)
                foreach (var out_ in new P3Float[] { new(along * x, y + 1, 0), new(along * x, -y - 1, 0), new(x + 1, along * y, 0), new(-x - 1, along * y, 0) })
                {
                    var at = slab.Position + out_;
                    bool isVoid = plan.Voids.Any(v => at.Z > v.Box[2] + 4 && at.Z < v.Box[5] + 4 && at.X > v.Box[0] && at.X < v.Box[3] && at.Y > v.Box[1] && at.Y < v.Box[4]);
                    if (isVoid && !slabs.Any(s => Holds(s, at))) yield return at;
                }
        }

        bool Holds(Layout.Piece slab, P3Float at) => MathF.Abs(slab.At[2] - at.Z) < 4 && MathF.Abs(slab.At[0] - at.X) <= SlabSizes[slab.Base].X / 2 * slab.Scale && MathF.Abs(slab.At[1] - at.Y) <= SlabSizes[slab.Base].Y / 2 * slab.Scale;

        // The head of a stair, or its foot, which stands a run further and a rise lower.
        static bool IsEndOf(ArmoryPlan.Flight f, P3Float at)
        {
            float foot = f.At[1] + (f.Heading == 0 ? f.Run : -f.Run);
            return MathF.Abs(at.X - f.At[0]) <= f.Wide / 2 && (MathF.Abs(at.Z - f.At[2]) < 4 && MathF.Abs(at.Y - f.At[1]) <= Step || MathF.Abs(at.Z - f.At[2] + f.Rise) < 4 && MathF.Abs(at.Y - foot) <= Step);
        }

        static IEnumerable<P3Float> SidesOf(ArmoryPlan.Flight f)
        {
            for (float t = 0; t <= f.Run; t += Step) foreach (float side in new[] { -.5f, .5f }) yield return new(f.At[0] + side * f.Wide, f.At[1] + (f.Heading == 0 ? t : -t), f.At[2] - f.Rise * t / f.Run + 40);
        }

        // Foot of the railing in the middle of each length that a wall may stand on. The one of a stair climbs: a wall stands on each quarter of it, from its lower end.
        static IEnumerable<P3Float> RailingsOf(Layout.Piece p)
        {
            if (LengthOf(p.Base) is { } length) yield return p.Position + Geometry.Rotated(new P3Float(length * p.Scale / 2, 0, 0), p.Rotation);
            if (!p.Base.EndsWith(@"\FlightRail.nif")) yield break;
            for (int i = 0; i < 4; i++) yield return p.Position + Geometry.Rotated(new P3Float(0, 375 * (i + .5f) / 4, 0), p.Rotation) + new P3Float(0, 0, 18 + 342 * i / 4f);
        }

        // From one wall of pillars to the next: the last void ends at the wall of the room.
        IEnumerable<P3Float> EdgeOf(ArmoryPlan.Void hole)
        {
            float[] box = hole.Box;
            float floor = plan.Storeys.Select(s => s.Floor).Where(f => f > box[2]).Min();
            for (float x = box[0]; x <= box[3]; x += Step) foreach (float y in new[] { box[1], box[4] }.Where(y => y < NorthWall)) yield return new(x, y, floor);
            for (float y = box[1]; y <= box[4]; y += Step) foreach (float x in new[] { box[0], box[3] }) yield return new(x, y, floor);
        }

        static bool Beside(Layout.Box wall, P3Float at) => MathF.Abs(at.X - wall.At[0]) <= wall.Size[0] / 2 + Step && MathF.Abs(at.Y - wall.At[1]) <= wall.Size[1] / 2 + Step && MathF.Abs(at.Z - wall.At[2]) <= wall.Size[2] / 2 + 2;
    }

    static readonly Dictionary<string, (float X, float Y)> SlabSizes = new() { [@"BSC\Deep\BridgeSlab.nif"] = (256, 256), [@"BSC\Deep\BridgeEnd.nif"] = (256, 256), [@"BSC\Deep\LandingSlab.nif"] = (367, 352) };

    /// How long a level railing is, as the name of its model says (<c>Rail382</c>). Null for anything else, the post alone too.
    static float? LengthOf(string model) => System.Text.RegularExpressions.Regex.Match(model, @"\\Rail(\d+)\.nif$") is { Success: true } named ? float.Parse(named.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : null;

    [Fact]
    public void A_bay_has_a_kind_a_size_and_a_section_with_a_register()
    {
        string[] kinds = ["wall", "case", "niche", "stand", "pedestal", "shelf"];
        Assert.All(shaft.Bays, b => Assert.True(kinds.Contains(b.Kind) && b.Size.Length == 3 && b.Size.All(s => s > 0), b.Key));
        Assert.Equal(shaft.Bays.Select(b => b.Section).Distinct().Order(StringComparer.Ordinal), shaft.Desks.Select(d => d.Section).Order(StringComparer.Ordinal));
    }

    /// <summary>What "moved" says at least since the room became a shaft, which moved everything. A later version that moves a bay again raises its own number.</summary>
    const int Shaft = 2;

    /// <summary>A save keeps a marker, too, where it first met it: whatever stands elsewhere than in the version before takes one that this version never had.</summary>
    [Fact]
    public void What_moved_follows_a_marker_that_no_save_knows()
    {
        var markers = shaft.Chests.Where(c => c.Moved > 1).Select(c => (Key: "deep:fixture:" + c.Key, c.Moved)).Concat(shaft.Coffers.Select(c => (Key: "unique:chestspot:" + c.Stratum, c.Moved)))
            .Concat(shaft.Bays.Select(b => (Key: "unique:fixture:" + b.Key, b.Moved))).ToList();
        Assert.All(markers, m => Assert.True(m.Moved >= Shaft, $"{m.Key}: {m.Moved}"));
        Assert.All(markers, m => Assert.Equal($"{m.Key}:{m.Moved}", DeepArmoryWriter.MarkerOf(m.Key, m.Moved)));
        Assert.Equal(["unique:fixture:x", "unique:fixture:x", "unique:fixture:x:2"], new[] { 0, 1, 2 }.Select(n => DeepArmoryWriter.MarkerOf("unique:fixture:x", n)));
    }
}

/// <summary>The showroom of <c>showroom.json</c>: a stand for each element, the lectern by the door, and the spot of the last autosave free.</summary>
public class ShowroomLayoutTests
{
    /// <summary>Where the player stood in Autosave3, made in the old showroom, from the origin of the room.</summary>
    static readonly P3Float Autosave = new(0, -394.7f, 0);

    const float SmallestWidth = 256, SmallestDepth = 192, SmallestHeight = 120, Aisle = 160, LowEnough = 142, NearTheDoor = 340, Clear = 40;

    readonly Showroom room = Showroom.Read();

    [Fact]
    public void There_is_a_stand_for_each_element()
    {
        Assert.Equal(30, room.Stands.Length);
        Assert.True(room.Stands.Length >= Themes.Elements);
    }

    /// <summary>The last ten elements dress whole rooms and what lies outside: they get the platforms along the walls.</summary>
    [Fact]
    public void The_largest_elements_have_the_platforms()
    {
        var platforms = room.Stands.Where(s => s.Display == Display.Dais).Select(s => s.Key).ToList();
        Assert.Empty(Enumerable.Range(21, 10).Select(i => $"stand:{i:00}").Except(platforms));
        Assert.All(room.Stands.Where(s => s.Display == Display.Dais), s => Assert.Single(room.Pieces, p => p.Key == "dais:" + s.Key));
    }

    /// <summary>One look from the door takes in the whole room: nothing of it but furniture and lamps stands between the walls.</summary>
    [Fact]
    public void The_room_is_open()
    {
        var floors = room.Pieces.Where(p => p.Key.StartsWith("shell:")).ToList();
        Assert.True(floors.Count <= 26, $"{floors.Count} tiles: the room was twice as large, and too much of a walk");
        Assert.DoesNotContain(room.Pieces, p => p.Key.StartsWith("booth:") || p.Base.Contains("Booth") || p.Base.Contains("Stage"));
        Assert.Equal(@"BSC\Showroom\Rack.nif", Assert.Single(room.Pieces.Select(p => p.Base).Where(PluginBuilder.IsMesh))); // The rest is made of the pieces of the game.
        Assert.All(room.Stands.Where(s => !s.IsOnWall && s.Rack == 0), s => Assert.True(s.Box[5] <= LowEnough, $"{s.Key} hides what is behind it"));
    }

    /// <summary>The ledger lies towards the visitor, on the furniture that the stand gives it.</summary>
    [Fact]
    public void A_ledger_opens_towards_the_way()
    {
        foreach (var stand in room.Stands)
        {
            var towards = Geometry.Rotated(new P3Float(0, -1, 0), stand.Rotation);
            var ledger = stand.LedgerAt(default).Position - stand.Position;
            Assert.True(ledger.X * towards.X + ledger.Y * towards.Y > 20, stand.Key);
            Assert.Equal(stand.Rotation.Z, stand.LedgerAt(default).Rotation.Z, 0.001f);
            Assert.True((stand.Furniture.Position - stand.LedgerAt(default).Position with { Z = stand.Furniture.Position.Z }).Magnitude < 80, stand.Key);
        }
    }

    /// <summary>With themes of twenty elements, no empty platform, and no sign that sends the player to one.</summary>
    [Fact]
    public void A_stand_without_an_element_is_not_built()
    {
        var part = room.For(20);
        Assert.Equal(20, part.Stands.Length);
        Assert.DoesNotContain(part.Pieces, p => p.Key.EndsWith(":stand:21"));
        Assert.Equal(room.Pieces.Count(p => p.Key.StartsWith("shell:")), part.Pieces.Count(p => p.Key.StartsWith("shell:")));
        Assert.Equal(room.Signs.Length - 1, part.Signs.Length);
        Assert.Equal(room.Pieces.Length, room.For(30).Pieces.Length);
    }

    [Fact]
    public void Signs_stand_out_of_the_way()
    {
        Assert.NotEmpty(room.Signs);
        foreach (var sign in room.Signs)
        {
            var box = Geometry.Footprint.Around(sign.At is [var x, var y, var z] ? new P3Float(x, y, z) : default, Clear, 1);
            Assert.DoesNotContain(room.Stands, s => s.BuiltIn(default).Overlaps(box));
            Assert.False(box.Overlaps(Geometry.Footprint.Around(ShowroomWriter.Arrival, Clear, 1)), sign.Key);
        }
    }

    /// <summary>Whoever reads a ledger stands in front of it, without a brazier, a bench or a sign between them.</summary>
    [Fact]
    public void Nothing_stands_where_a_ledger_is_read()
    {
        const float Reach = 90, Reader = 60, OverHead = 190;
        var furniture = room.Pieces.Where(p => p.Key.StartsWith("room:")).Concat(room.Signs.Select(s => s.Placed)).Where(p => p.Position.Z < OverHead).ToList();
        foreach (var stand in room.Stands)
        {
            var (ledger, turn) = (stand.LedgerAt(default).Position, stand.Rotation);
            var reader = Geometry.Footprint.Around(new P3Float(ledger.X, ledger.Y, 0) + Geometry.Rotated(new P3Float(0, -Reach, 0), turn), Reader, 1);
            foreach (var piece in furniture) Assert.False(reader.Overlaps(Geometry.Footprint.Around(new(piece.Position.X, piece.Position.Y, 0), 1, 1)), $"{piece.Key} in front of the ledger of {stand.Key}");
        }
    }

    [Fact]
    public void A_stand_box_holds_a_sample_and_its_ledger()
    {
        Assert.All(room.Stands, s =>
        {
            var box = s.BoxIn(default);
            var (width, depth) = (Math.Max(box.Max.X - box.Min.X, box.Max.Y - box.Min.Y), Math.Min(box.Max.X - box.Min.X, box.Max.Y - box.Min.Y));
            Assert.True(width >= SmallestWidth && depth >= SmallestDepth && box.Max.Z - box.Min.Z >= SmallestHeight, s.Key);
            var (ledger, _) = s.LedgerAt(default);
            Assert.True(Showroom.Inside(new(ledger, ledger), box), s.Key);
        });
    }

    /// <summary>Two stands never share room. Stands that face the same way may stand side by side, and two desks may stand back to back;
    /// any other two leave a way between what stands there: people walk over the rugs before a desk.</summary>
    [Fact]
    public void Stands_stand_apart()
    {
        foreach (var (one, other) in room.Stands.SelectMany((s, i) => room.Stands.Skip(i + 1).Select(o => (s, o))))
        {
            var (a, b) = (one.BuiltIn(default), other.BuiltIn(default));
            Assert.False(a.Overlaps(b), $"{one.Key} and {other.Key}");
            bool sideBySide = (one.Turn?[2] ?? 0) == (other.Turn?[2] ?? 0);
            bool backToBack = Facing(one, other) < 0 && Facing(other, one) < 0;
            if (!sideBySide && !backToBack) Assert.True(Gap(a, b) >= Aisle, $"{one.Key} and {other.Key}: {Gap(a, b)}");
        }

        // Positive when the other stand lies in front of this one.
        static float Facing(Stand one, Stand other)
        {
            var front = Geometry.Rotated(new P3Float(0, -1, 0), one.Rotation);
            var towards = other.Position - one.Position;
            return front.X * towards.X + front.Y * towards.Y;
        }

        static float Gap(Geometry.Footprint a, Geometry.Footprint b) =>
            Math.Max(Math.Max(b.Min.X - a.Max.X, a.Min.X - b.Max.X), Math.Max(b.Min.Y - a.Max.Y, a.Min.Y - b.Max.Y));
    }

    [Fact]
    public void The_lectern_stands_by_the_door_and_the_last_save_on_free_floor()
    {
        Assert.InRange((room.Selector.Position - ShowroomWriter.Arrival).Magnitude, 0, NearTheDoor);
        foreach (var spot in new[] { Autosave, ShowroomWriter.Arrival })
        {
            Assert.True((room.Selector.Position - spot).Magnitude > Clear * 2, $"{spot}");
            Assert.DoesNotContain(room.Stands, s => s.BoxIn(default).Overlaps(Geometry.Footprint.Around(spot, Clear, 1)));
        }
    }

    [Fact]
    public void Dressing_stays_out_of_the_stands_and_the_way_in()
    {
        var way = Geometry.Footprint.Around(ShowroomWriter.Arrival, Clear, 1);
        foreach (var box in room.Dressing.Select(b => new Geometry.Footprint(new(b[0], b[1], b[2]), new(b[3], b[4], b[5]))))
        {
            Assert.DoesNotContain(room.Stands, s => s.BoxIn(default).Overlaps(box));
            Assert.False(box.Overlaps(way));
        }
    }

    [Fact]
    public void The_room_is_the_one_of_the_cell() => Assert.Equal(Showroom.Room, room.Origin);
}

/// <summary>The themes as the writers make them, over the keep of <see cref="MiniCastle"/>: see <see cref="MiniThemes"/>.</summary>
public class ThemeWriterTests
{
    readonly MiniCastle castle = new();
    readonly MiniThemes themes;

    public ThemeWriterTests() => themes = castle.AddThemes();

    ThemeStates States => ThemeStates.Read(castle.Main);

    ThemeStates.Element Element(string key) => States.Themes.SelectMany(t => t.Elements).Single(e => e.Key == key);

    IReadOnlyDictionary<FormKey, IPlacedObjectGetter> Placed => castle.Main.EnumerateMajorRecords<IPlacedObjectGetter>().ToDictionary(p => p.FormKey);

    FormKey ParentOf(FormKey piece) => Placed[piece].EnableParent?.Reference.FormKey ?? FormKey.Null;

    PlacedObject Named(string key) => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == castle.Keys.Find(key));

    [Fact]
    public void Each_theme_is_read_back_with_its_elements_in_order()
    {
        Assert.Equal(new[] { "Hunters", "Imperial" }, States.Themes.Select(t => t.Key));
        Assert.Equal(new[] { "Banners", "Lights" }, States.Themes[0].Elements.Select(e => e.Key));
        Assert.Equal(FormKey.Factory($"{Themes.ControllerId:X6}:BetterSkystoneCastle.esp"), States.Controller);
    }

    /// <summary>On a new game, every piece that a group holds is hidden, and the chandeliers and their lights hang as built.</summary>
    [Fact]
    public void A_new_game_shows_the_bare_castle()
    {
        var on = States.On(new ThemeState.NewGame());
        Assert.NotEmpty(themes.Decor.Pieces);
        foreach (var piece in themes.Decor.Pieces)
        {
            var parent = ParentOf(piece.FormKey);
            Assert.True(States.Layers.ContainsKey(parent) || States.Fixtures.ContainsKey(parent), piece.FormKey.ToString());
            Assert.Equal(piece.Piece.Kind.IsFixture, on.Contains(parent));
        }
    }

    [Fact]
    public void A_layer_carried_by_both_themes_is_one_marker()
    {
        var rugs = themes.Decor.Layers[new CastleDecor.Group("Carpets", "Common", "KeepWest")];
        Assert.Contains(rugs, Element("Banners").Carries);
        Assert.Contains(rugs, Element("Court").Carries);
    }

    /// <summary>Hiding the chandelier as built leaves its common part; relighting a zone hides its lights; a restyle of banners hides no chandelier.</summary>
    [Fact]
    public void Replaces_holds_what_the_file_names_and_what_the_writer_derives()
    {
        string Names(string element) => string.Join(" ", Element(element).Replaces.Select(r => States.Fixtures[r]).Select(f => $"{f.Part}@{f.Zone}"));
        Assert.Equal("Built@KeepWest", Names("Banners"));
        Assert.Equal("Lights@KeepEast", Names("Lights"));
        Assert.Equal("", Names("Court"));
    }

    [Fact]
    public void An_element_needs_the_one_section_that_holds_it()
    {
        Assert.Equal(new[] { castle.Section.FormKey }, Element("Cellar").Needs);
        Assert.Empty(Element("Court").Needs);
        Assert.Empty(Element("Lights").Needs);
    }

    /// <summary>Something that shows at once needs nothing; what lies behind several boards needs every one of them, or it could be bought
    /// and shown nowhere the player can go.</summary>
    [Fact]
    public void An_element_spread_over_closed_sections_needs_them_all()
    {
        Assert.Equal(new[] { "CompanyHall", "PrivateChambers" }, ThemePlanner.NeedsOf(["PrivateChambers", "CompanyHall", "PrivateChambers"]));
        Assert.Equal(new[] { "VipQuarters" }, ThemePlanner.NeedsOf(["VipQuarters"]));
        Assert.Empty(ThemePlanner.NeedsOf(["PrivateChambers", null, "CompanyHall"]));
        Assert.Empty(ThemePlanner.NeedsOf([null]));
        Assert.Empty(ThemePlanner.NeedsOf([]));
    }

    [Fact]
    public void A_restyle_copies_the_families_it_names_where_they_stand()
    {
        var shield = themes.Decor.Pieces.Single(p => p.Reference.Base.FormKey == MiniThemes.Shield);
        var copy = Named($"theme:Imperial:restyle:Court:{shield.FormKey}");
        Assert.Equal(MiniThemes.Standard, copy.Base.FormKey);
        Assert.Equal(shield.Reference.Placement.Position, copy.Placement.Position);
        Assert.Equal(1.1f, copy.Scale);
        Assert.Equal(Element("Court").Marker, copy.EnableParent.Reference.FormKey);
        Assert.DoesNotContain(castle.Main.EnumerateMajorRecords<PlacedObject>(), p => p.Base.FormKey == MiniThemes.Standard && p.Placement.Position.Z == 300 && p.Placement.Position.X < 1000);
    }

    /// <summary>Each light of the zone gets a copy at its place, with its own radius; Lazz's light hides behind the lights of the zone.</summary>
    [Fact]
    public void A_relight_copies_every_light_of_its_zone()
    {
        var lights = themes.Decor.Fixtures[new CastleDecor.Fixture(CastleDecor.FixturePart.Lights, "KeepEast")];
        foreach (var lamp in themes.EastLamps)
        {
            var copy = Named($"theme:Hunters:relight:Lights:{lamp.FormKey}");
            Assert.Equal(MiniThemes.Candle, copy.Base.FormKey);
            Assert.Equal(lamp.Placement.Position, copy.Placement.Position);
            Assert.Equal(lamp.Radius, copy.Radius);
            Assert.Equal(lights, ParentOf(lamp.FormKey));
        }
        Assert.NotEqual(lights, ParentOf(themes.WestLamp.FormKey));
    }

    [Fact]
    public void The_stands_show_a_ledger()
    {
        var ledger = Named("theme:Hunters:showroom:Banners:ledger");
        Assert.Equal("BSC_ThemeHuntersBannersLedgerRef", ledger.EditorID);
        Assert.Equal(States.Themes[0].Showroom, ledger.EnableParent.Reference.FormKey);
        Assert.Equal(themes.Showroom.Stands[0].LedgerAt(themes.Showroom.Origin).Position, ledger.Placement.Position);
    }

    /// <summary>The pile is made of what the element shows in the castle: the banner, its post and the rug of the keep.</summary>
    [Fact]
    public void The_pile_of_an_element_is_made_of_its_pieces()
    {
        var pile = OnShow(Element("Banners").Marker);
        Assert.True(pile.Count >= 4);
        Assert.Contains(pile, p => p.Base.FormKey == MiniThemes.Banner);
        Assert.Contains(pile, p => p.Base.FormKey == MiniThemes.Rug);
        Assert.All(pile, p => Assert.True(themes.Showroom.Stands[0].Holds(new(p.Placement.Position, p.Placement.Position), themes.Showroom.Origin)));
        Assert.NotEmpty(OnShow(Element("Court").Marker));
    }

    /// <summary>The three themes share the stands: the glass of an element has a marker of its own, that starts off.</summary>
    [Fact]
    public void Each_piece_of_a_pile_has_its_twin_in_glass()
    {
        var marker = Named("theme:Hunters:marker:Glass:Banners");
        Assert.Equal(0x400 | 0x800, marker.MajorRecordFlagsRaw & 0xC00);
        var (pile, glass) = (OnShow(Element("Banners").Marker), OnShow(marker.FormKey));
        Assert.Equal(pile.Select(p => p.Placement.Position).OrderBy(p => p.X).ThenBy(p => p.Z).ThenBy(p => p.Y), glass.Select(p => p.Placement.Position).OrderBy(p => p.X).ThenBy(p => p.Z).ThenBy(p => p.Y));
        var stone = castle.Main.TextureSets.Single(t => t.EditorID == "BSC_CastStone").FormKey;
        Assert.All(glass, p =>
        {
            Assert.Equal("BSC_GlassPiece", p.VirtualMachineAdapter.Scripts.Single().Name);
            Assert.All(castle.Main.Statics[p.Base.FormKey].Model.AlternateTextures, t => Assert.Equal(stone, t.NewTexture.FormKey));
        });
    }

    [Fact]
    public void The_showroom_lists_the_glass_of_every_element()
    {
        var controller = castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey.ID == PileWriter.ControllerId);
        var script = controller.VirtualMachineAdapter.Scripts.Single();
        FormList List(string property) => castle.Main.FormLists[((ScriptObjectProperty)script.Properties.Single(p => p.Name == property)).Object.FormKey];
        Assert.Equal(themes.Showroom.Stands.Length, List("Spots").Items.Count);
        var casts = List("Casts").Items.Select(l => castle.Main.FormLists[l.FormKey].Items.Select(i => i.FormKey).ToList()).ToList();
        Assert.Equal(States.Themes.Select(t => t.Elements.Select(e => Named($"theme:{t.Key}:marker:Glass:{e.Key}").FormKey).ToList()).ToList(), casts);
    }

    /// <summary>It only relights: its pile is made of the sample of the theme file.</summary>
    [Fact]
    public void An_element_of_light_alone_piles_its_sample()
    {
        var pile = OnShow(Element("Lights").Marker);
        Assert.InRange(pile.Count, 3, PileMaker.OnDesk);
        Assert.All(pile, p => Assert.Equal(MiniThemes.Horn, p.Base.FormKey));
    }

    List<PlacedObject> OnShow(FormKey marker) => castle.Main.EnumerateMajorRecords<Cell>().Where(c => c.FormKey == themes.ShowroomCell)
        .SelectMany(c => c.Temporary.Concat(c.Persistent).OfType<PlacedObject>()).Where(p => p.EnableParent?.Reference.FormKey == marker).ToList();

    [Fact]
    public void The_controller_lists_every_marker_and_starts_the_first_set_and_the_fixtures()
    {
        var states = States;
        var lists = castle.Main.FormLists.ToDictionary(l => l.EditorID, l => l.Items.Select(i => i.FormKey).ToList());
        // The castle's own walls and the spare ones are nobody's to switch.
        var walls = states.Walls.Keys.Concat(states.Spares.Keys).ToList();
        Assert.Equal(states.Markers.Except(walls).Order(), lists["BSC_ThemeMarkers"].Concat(lists["BSC_ThemeIdleMarkers"]).Order());
        Assert.Equal(lists["BSC_ThemeFixtures"].Prepend(states.Themes[0].Showroom).Order(), lists["BSC_ThemeStartsOn"].Order());
        Assert.Equal(states.On(new ThemeState.NewGame()).Except(walls).Order(), lists["BSC_ThemeStartsOn"].Order());
        var idle = themes.Decor.Layers[new CastleDecor.Group("Heraldry", "Built", "KeepEast")];
        Assert.Contains(idle, lists["BSC_ThemeIdleMarkers"]);
    }

    /// <summary>The audit of the themes reads what these writers write, with the FormID files they fill: the two meet here. The menu's page
    /// literals are the real titles, so the first theme bears the real one.</summary>
    [Fact]
    public void The_themes_as_written_pass_the_audit()
    {
        // As the works program does when it writes the plugin.
        castle.Main.ModHeader.Stats.NextFormID = castle.Keys.NextFormID;
        var plugins = castle.Plugins;
        var set = new PluginSet(plugins.Take(2).ToList(), plugins.Skip(2).ToList(), new ScriptSources(Repository.Scripts),
            new KeyFiles(castle.Keys.MainIds, castle.Keys.ThemeIds));
        var ids = castle.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EditorID != null).ToDictionary(p => p.EditorID, p => p.FormKey.ID);
        var delivered = themes.Delivered.Select(g => g with { Id = ids[g.Marker] }).ToList();
        Assert.Empty(Audit.Run(set, MiniCastle.Sorted, MiniThemeAudit.Rules with { Delivered = delivered }).Problems);
    }

    /// <summary>What a theme carries never moves a FormID of the main file: a variant carried later finds its FormIDs kept.</summary>
    [Fact]
    public void What_a_theme_carries_leaves_the_main_file_alone()
    {
        var other = new MiniCastle();
        var more = MiniThemes.HuntersJson.Replace("\"Carpets@KeepWest\"]", "\"Carpets@KeepWest\", \"Chandeliers.Elven@KeepWest\"]");
        var withVariant = other.AddThemes(more);
        Assert.Contains(withVariant.Decor.Layers.Keys, g => g.Style == "Elven");
        var before = Main(castle);
        var after = Main(other);
        Assert.All(before, r => Assert.Equal(r.Value, after[r.Key]));
        Assert.Equal(before.Values.Order(), after.Values.Where(before.ContainsValue).Order());

        static Dictionary<string, FormKey> Main(MiniCastle castle) => castle.Main.EnumerateMajorRecords()
            .Where(r => r.EditorID != null && r.FormKey.ModKey == castle.Main.ModKey && r.FormKey.ID < FormKeyStore.ThemesFirst).ToDictionary(r => r.EditorID, r => r.FormKey);
    }

    [Fact]
    public void The_works_go_with_their_themes()
    {
        WorksRemover.Remove(castle.Main);
        Assert.DoesNotContain(castle.Main.EnumerateMajorRecords(), r => WorksRemover.IsWork(r.FormKey, castle.Main.ModKey));
        Assert.DoesNotContain(castle.Main.EnumerateMajorRecords<IPlacedObjectGetter>(), p => p.EnableParent is { } parent && WorksRemover.IsWork(parent.Reference.FormKey, castle.Main.ModKey));
    }

    [Theory]
    [InlineData("\"price\": 1000, \"text\": \"Red", "\"price\": 1010, \"text\": \"Red", "costs 1010")]
    [InlineData("\"Heraldry.Built@KeepWest\", ", "", "without banners on them")]
    [InlineData("\"Heraldry.Posts@KeepWest\", ", "", "they would float")]
    [InlineData("Carpets@KeepWest\"]", "Carpets@KeepWest\", \"Carpets.Red@Vault\"]", "matches nothing")]
    [InlineData("\"zones\": \"KeepEast\"}", "\"zones\": \"Showroom\"}", "no theme decorates Showroom")]
    [InlineData("\"at\": [0, 53, 300]", "\"at\": [0, 53, 1000]", "does not fit in the box of stand:01")]
    [InlineData("[8192, 8922, 500]", "[8192, 8192, 0]", "outside the dressing boxes")]
    [InlineData("\"to\": \"0C82C7:Skyrim.esm\"", "\"to\": \"0F4B4B:Skyrim.esm\"", "is not a light")]
    [InlineData("\"Fixture.Built@KeepWest\"", "\"Carpets@KeepWest\"", "names fixtures only")]
    [InlineData("\"relight\": [{\"to\"", "\"castle\": [\"Carpets@KeepWest\"], \"relight\": [{\"to\"", "carries Carpets.Common@KeepWest twice: Banners, Lights")]
    [InlineData("\"replaces\": [\"Fixture.Built@KeepWest\"],", "\"replaces\": [\"Fixture.Built@KeepWest\"], \"relight\": [{\"to\": \"same\", \"base\": \"900010:SkystoneCastle.esp\", \"zones\": \"KeepEast\"}],", ":SkystoneCastle.esp twice: Banners, Lights")]
    [InlineData("\"base\": \"812C43:SkystoneCastle.esp\", \"at\": [0, 53, 300]", "\"base\": \"000808:Skyrim.esm\", \"at\": [0, 53, 300]", "something the player uses")]
    [InlineData("\"replaces\": [\"Fixture.Built@KeepWest\"],", "\"replaces\": [\"Fixture.Built@KeepWest\"], \"restyle\": [{\"kind\": \"Statues\", \"zones\": \"KeepEast\", \"families\": [null]}],", "not a kind of decoration")]
    [InlineData("Carpets@KeepWest\"]", "Carpets@KeepWest\", \"Carpets@Nowhere\"]", "is neither a zone")]
    [InlineData("[8192, 8922, 500]", "[7892, 8792, 100]", "stands in the box of stand:01")]
    [InlineData("\"scale\": 0.5}]", "\"scale\": 0.5}, {\"key\": \"a\", \"base\": \"0C82C7:Skyrim.esm\", \"at\": [0, 0, 100]}, {\"key\": \"b\", \"base\": \"0C82C7:Skyrim.esm\", \"at\": [0, 0, 120]}]", "is a second light")]
    [InlineData("\"scale\": 0.5}]", "\"scale\": 0.5}, {\"key\": \"a\", \"base\": \"0C82C7:Skyrim.esm\", \"at\": [0, 0, 100], \"radius\": 10}]", "lights 266 around")]
    public void A_theme_that_breaks_a_rule_is_refused(string from, string to, string problem)
    {
        var hunters = MiniThemes.HuntersJson.Replace(from, to);
        Assert.NotEqual(MiniThemes.HuntersJson, hunters);
        var refused = Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(hunters), Themes.Parse(MiniThemes.ImperialJson)]));
        Assert.Contains(problem, refused.Message);
    }

    [Fact]
    public void A_theme_of_the_wrong_size_is_refused()
    {
        var planner = new ThemePlanner(themes.Decor, themes.Zones, themes.Cache, themes.Showroom, _ => true, MiniThemes.Elements + 1);
        var refused = Assert.Throws<InvalidOperationException>(() => planner.Plan(themes.Themes));
        Assert.Contains("Hunters: has 2 elements, not 3", refused.Message);
    }

    [Fact]
    public void A_model_that_no_archive_holds_is_refused()
    {
        var planner = new ThemePlanner(themes.Decor, themes.Zones, themes.Cache, themes.Showroom, _ => false, MiniThemes.Elements);
        var hunters = MiniThemes.HuntersJson.Replace("{\"key\": \"banner\", \"base\": \"812C43:SkystoneCastle.esp\", \"at\": [8192", "{\"key\": \"banner\", \"base\": \"meshes\\\\nothing.nif\", \"at\": [8192");
        Assert.NotEqual(MiniThemes.HuntersJson, hunters);
        var refused = Assert.Throws<InvalidOperationException>(() => planner.Plan([Themes.Parse(hunters), Themes.Parse(MiniThemes.ImperialJson)]));
        Assert.Contains(@"meshes\nothing.nif is in none of the archives", refused.Message);
    }

    [Fact]
    public void Too_much_dressing_is_refused()
    {
        var dressing = string.Join(", ", Enumerable.Range(0, Themes.MostDressing + 1).Select(i => $"{{\"key\": \"d{i}\", \"base\": \"812C43:SkystoneCastle.esp\", \"at\": [8192, 8922, 500]}}"));
        var hunters = MiniThemes.HuntersJson.Replace("\"dressing\": [{\"key\": \"banner\", \"base\": \"812C43:SkystoneCastle.esp\", \"at\": [8192, 8922, 500]}]", $"\"dressing\": [{dressing}]");
        Assert.NotEqual(MiniThemes.HuntersJson, hunters);
        var refused = Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(hunters), Themes.Parse(MiniThemes.ImperialJson)]));
        Assert.Contains($"with {Themes.MostDressing + 1} pieces, more than {Themes.MostDressing}", refused.Message);
    }

    [Fact]
    public void The_selector_counts_the_elements_of_each_theme()
    {
        var menu = castle.Main.Messages.Single(m => m.EditorID == "BSC_ThemeSelectorMenu");
        Assert.Equal("Which theme should the castle follow?\n\nHall of the Dragon Hunters: %.0f of 2 elements\nImperial Court: %.0f of 2", menu.Description.String);
        Assert.Equal(new[] { "Hall of the Dragon Hunters", "Imperial Court", "Leave" }, menu.MenuButtons.Select(b => b.Text.String));
    }

    [Fact]
    public void Two_family_styles_of_one_kind_and_zone_are_refused()
    {
        var court = MiniThemes.ImperialJson.Replace("\"castle\": [\"Carpets@KeepWest\"]", "\"castle\": [\"Carpets@KeepWest\", \"Heraldry.Built@KeepEast\"]");
        var refused = Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(MiniThemes.HuntersJson), Themes.Parse(court)]));
        Assert.Contains("two family styles of Heraldry in KeepEast", refused.Message);
    }

    [Fact]
    public void Lights_relit_by_one_theme_are_relit_whole_by_another()
    {
        string one = $"\"{themes.EastLamps[0].FormKey}\"";
        var court = MiniThemes.ImperialJson.Replace("\"castle\": [\"Carpets@KeepWest\"],", $"\"castle\": [\"Carpets@KeepWest\"], \"relight\": [{{\"to\": \"same\", \"refs\": [{one}]}}],");
        var refused = Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(MiniThemes.HuntersJson), Themes.Parse(court)]));
        Assert.Contains("relights part of the lights of KeepEast", refused.Message);
    }

    [Fact]
    public void A_theme_of_the_wrong_size_or_price_is_refused()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => themes.Planner.Plan([Themes.Parse(MiniThemes.HuntersJson),
            Themes.Parse(MiniThemes.ImperialJson.Replace("\"price\": 2000", "\"price\": 20000"))]));
        Assert.Contains("more than 10% from the mean", refused.Message);
    }
}

