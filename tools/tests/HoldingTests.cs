using System.Reflection;
using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The mini castle is published, then a new version breaks one thing at a time: what the player had stored would be lost, and the audit says so.</summary>
public class HoldingTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Persistent = 0x400, Disabled = 0x800;
    const string Move = "BSC_ArmoryMove";

    readonly MiniCastle castle = new();
    readonly PlacedObject shelf, former, spot, carrier;
    readonly Container box;
    readonly Cell cellar;
    readonly FormList emptied;
    readonly EncounterZone home;
    readonly NavigationMesh floor;
    readonly MiscItem token;

    public HoldingTests()
    {
        var plugin = castle.Builder;
        box = new Container(new FormKey(castle.Main.ModKey, 0x0F9991), Release) { EditorID = "Box" };
        castle.Main.Containers.Add(box);
        token = new MiscItem(new FormKey(castle.Main.ModKey, 0x0F9992), Release) { EditorID = "Token" };
        castle.Main.MiscItems.Add(token);
        home = new EncounterZone(new FormKey(castle.Main.ModKey, 0x0F9993), Release) { EditorID = "Home", Flags = EncounterZone.Flag.NeverResets };
        castle.Main.EncounterZones.Add(home);
        castle.Hall.EncounterZone.SetTo(home.FormKey);
        shelf = plugin.Place(castle.Hall, "shelf", box.FormKey, MiniCastle.Here + new P3Float(100, 0, 0), default, persistent: true);
        former = plugin.Place(castle.Hall, "former shelf", box.FormKey, MiniCastle.Here + new P3Float(200, 0, 0), default, persistent: true);
        spot = plugin.Place(castle.Hall, "spot", PluginBuilder.Marker, shelf.Placement.Position, default, persistent: true);
        emptied = new FormList(new FormKey(castle.Main.ModKey, 0x0F9994), Release) { EditorID = "Emptied" };
        castle.Main.FormLists.Add(emptied);
        carrier = plugin.Place(castle.Hall, "carrier", PluginBuilder.Marker, MiniCastle.Here, default, persistent: true);
        floor = Floor(MiniCastle.Here);
        castle.Hall.NavigationMeshes.Add(floor);
        // A stand of the castle that this version leaves alone.
        cellar = (Cell)castle.Plugins[1].EnumerateMajorRecords<ICellGetter>().Single(c => c.EditorID == "Cellar");
    }

    /// A square of 512 units a side, its middle at a point.
    static NavigationMesh Floor(P3Float at)
    {
        var data = new NavigationMeshData { Parent = new CellNavmeshParent() };
        data.Vertices.AddRange([at + new P3Float(-256, -256, 0), at + new P3Float(256, -256, 0), at + new P3Float(256, 256, 0), at + new P3Float(-256, 256, 0)]);
        data.Triangles.AddRange([new NavmeshTriangle { Vertices = new(0, 1, 2) }, new NavmeshTriangle { Vertices = new(0, 2, 3) }]);
        return new NavigationMesh(new FormKey(ModKey.FromFileName("BetterSkystoneCastle.esp"), 0x0F9999), Release) { Data = data };
    }

    static readonly FormKey Rock = FormKey.Factory("000804:Skyrim.esm");

    /// <summary>What the audit says of the castle as <paramref name="change"/> leaves it, over the one it was before.</summary>
    IReadOnlyList<string> Since(System.Action change, params Published.Exception[] exceptions)
    {
        var before = HoldingsReader.Read(castle.Set());
        change();
        var report = new Report();
        HoldingChecks.Run(castle.Set(), new(new Dictionary<string, Holdings> { ["1.0"] = before }, exceptions), report);
        return report.Problems;
    }

    void Finds(string text, System.Action change, params Published.Exception[] exceptions) => Assert.Contains(Since(change, exceptions), p => p.Contains(text));

    [Fact]
    public void The_same_version_loses_nothing() => Assert.Empty(Since(() => { }));

    [Fact]
    public void A_new_container_is_no_loss() => Assert.Empty(Since(() => castle.Builder.Place(castle.Hall, "new shelf", box.FormKey, MiniCastle.Here, default, persistent: true)));

    /// <summary>The file of a published version says all that was read from it.</summary>
    [Fact]
    public void What_is_written_is_what_was_read()
    {
        var read = HoldingsReader.Read(castle.Set());
        using var file = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(read.ToJson()));
        var again = Holdings.Parse(file);
        Assert.Equal(read.ToJson(), again.ToJson());
        Assert.True(again.Holders.Count > 0 && again.Chests.Count > 0 && again.Scripts.Count > 0 && again.Things.Count > 0 && again.Aliases.Count > 0 && again.Rooms.Values.Any(r => r.Floor.Length > 0));
    }

    /// <summary>The files of the repository are read, and each exception names a test that exists.</summary>
    [Fact]
    public void The_published_versions_and_their_exceptions()
    {
        var published = Published.Read();
        Assert.True(published.Versions["0.3.0"].Holders.Count > 700);
        foreach (var name in published.Exceptions.SelectMany(e => new[] { e.Test, e.Again }).Where(n => n != null))
            Assert.True(name.Split('.') is [var type, var method] && GetType().Assembly.GetTypes().Any(t => t.Name == type && t.GetMethod(method) != null), $"no test {name}");
    }

    // ---- Holders

    [Fact]
    public void A_shelf_that_is_gone() => Finds($"container {shelf.FormKey} is gone", () => castle.Hall.Persistent.Remove(shelf));

    [Fact]
    public void A_shelf_marked_as_deleted() => Finds($"container {shelf.FormKey} is gone", () => shelf.IsDeleted = true);

    [Fact]
    public void Another_base() => Finds($"was {box.FormKey} and is {castle.Bin.FormKey}", () => shelf.Base.SetTo(castle.Bin.FormKey));

    [Fact]
    public void Another_cell() => Finds("a save keeps it in the first one", () =>
    {
        castle.Hall.Persistent.Remove(shelf);
        castle.Library.Persistent.Add(shelf);
    });

    [Fact]
    public void A_shelf_that_no_longer_stays_loaded() => Finds("no longer persistent", () => shelf.MajorRecordFlagsRaw &= ~Persistent);

    [Fact]
    public void A_shelf_out_of_sight() => Finds($"container {shelf.FormKey} starts out of sight", () => shelf.MajorRecordFlagsRaw |= Disabled);

    /// <summary>Its marker shows nothing until something turns it on.</summary>
    [Fact]
    public void A_shelf_behind_a_marker_that_is_off() => Finds($"container {shelf.FormKey} starts out of sight", () => shelf.EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey));

    [Fact]
    public void A_shelf_that_follows_another_marker()
    {
        shelf.EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey);
        Finds("a save knows the state of the first one only", () => shelf.EnableParent = PluginBuilder.Follow(spot.FormKey));
    }

    [Fact]
    public void A_container_that_empties_itself() => Finds("the game would empty it", () => box.Flags |= Container.Flag.Respawns);

    [Fact]
    public void A_base_that_holds_something_else()
    {
        var stock = new ContainerEntry { Item = new ContainerItem { Count = 3 } };
        stock.Item.Item.SetTo(Rock);
        box.Items = [stock];
        Finds("a save only keeps the difference", () => box.Items = null);
    }

    [Fact]
    public void A_shelf_moved_without_a_way_back() => Finds("nothing brings the one of a save there", () => shelf.Placement.Position += new P3Float(0, 50, 0));

    [Fact]
    public void A_shelf_moved_with_its_marker()
    {
        Assert.Empty(Since(() =>
        {
            shelf.VirtualMachineAdapter = Scripts.Attach("BSC_Fixture");
            Link(shelf, spot);
            shelf.Placement.Position += new P3Float(0, 50, 0);
            spot.Placement.Position = shelf.Placement.Position;
        }));
    }

    [Fact]
    public void A_shelf_moved_away_from_its_marker()
    {
        shelf.VirtualMachineAdapter = Scripts.Attach("BSC_Fixture");
        Link(shelf, spot);
        Finds("nothing brings the one of a save there", () => shelf.Placement.Position += new P3Float(0, 50, 0));
    }

    [Fact]
    public void A_shelf_where_nobody_walks() => Finds("is out of reach", () => shelf.Placement.Position += new P3Float(0, 0, 900));

    /// <summary>The castle's own containers are not in the file of a version that left them alone.</summary>
    [Fact]
    public void A_container_of_the_castle_taken_out_of_sight() => Finds("container 0009F0:SkystoneCastle.esp starts out of sight", ChangeTheChestOfTheCastle(c => c.MajorRecordFlagsRaw |= Disabled));

    [Fact]
    public void A_container_of_the_castle_marked_as_deleted() => Finds("container 0009F0:SkystoneCastle.esp is gone", ChangeTheChestOfTheCastle(c => c.IsDeleted = true));

    [Fact]
    public void A_container_of_the_castle_changed_without_a_loss() => Assert.Empty(Since(ChangeTheChestOfTheCastle(c => c.EditorID = "Chest")));

    System.Action ChangeTheChestOfTheCastle(System.Action<PlacedObject> change)
    {
        var chest = new PlacedObject(FormKey.Factory("0009F0:SkystoneCastle.esp"), Release) { Placement = new() { Position = MiniCastle.Here } };
        chest.Base.SetTo(FormKey.Factory("00080C:Skyrim.esm"));
        cellar.Temporary.Add(chest);
        return () =>
        {
            var ours = chest.DeepCopy();
            change(ours);
            castle.Builder.CellOf(cellar.FormKey).Temporary.Add(ours);
        };
    }

    // ---- Chests that show what they hold

    [Fact]
    public void An_item_that_its_chest_no_longer_knows()
    {
        Finds($"no longer knows {castle.Items.Items[0].FormKey}", castle.Items.Items.Clear);
    }

    /// <summary>The records of one place count one by one.</summary>
    [Fact]
    public void A_record_taken_out_of_its_place()
    {
        var group = new FormList(new FormKey(castle.Patch.ModKey, 0x000F00), Release) { EditorID = "Group" };
        group.Items.Add(Rock.ToLink<ISkyrimMajorRecordGetter>());
        castle.Patch.FormLists.Add(group);
        castle.Items.Items.Add(group.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        Finds($"no longer knows {Rock}", group.Items.Clear);
    }

    // ---- What a save remembers

    [Fact]
    public void A_purchase_that_is_gone() => Finds("with all that it remembered", () => castle.Hall.Persistent.Remove(castle.Section));

    [Fact]
    public void A_purchase_without_its_script() => Finds("BSC_Section: the record or its script is gone", () => castle.Section.VirtualMachineAdapter = null);

    [Fact]
    public void A_property_that_names_what_is_gone() => Finds($"names {castle.SectionMarker.FormKey}, and that record is gone", () => castle.Hall.Persistent.Remove(castle.SectionMarker));

    [Fact]
    public void A_property_that_changes() => Finds("OtherBin changed from", () => MiniCastle.Give(castle.SortChest, "OtherBin", shelf.FormKey));

    [Fact]
    public void A_property_that_the_script_no_longer_has()
    {
        var former = new ScriptObjectProperty { Name = "Former" };
        former.Object.SetTo(spot.FormKey);
        castle.SortChest.VirtualMachineAdapter.Scripts[0].Properties.Add(former);
        Assert.Empty(Since(() => castle.SortChest.VirtualMachineAdapter.Scripts[0].Properties.Remove(former)));
    }

    /// <summary>No mesh said anything of it; the one of the room made anew leaves it aside.</summary>
    [Fact]
    public void A_shelf_that_a_new_floor_leaves_aside()
    {
        castle.Hall.NavigationMeshes.Clear();
        Finds("is out of reach", () => castle.Hall.NavigationMeshes.Add(Floor(MiniCastle.Here + new P3Float(2000, 0, 0))));
    }

    /// <summary>Another storey, that the mesh leaves out: nothing says that he reaches it.</summary>
    [Fact]
    public void A_shelf_on_a_storey_without_a_mesh() => Finds("is out of reach", () => shelf.Placement.Position += new P3Float(0, 0, -360));

    [Fact]
    public void An_array_that_grows() => Finds("RuleBins changed from 2 records to 3 records", () =>
    {
        var added = new ScriptObjectProperty();
        added.Object.SetTo(shelf.FormKey);
        MiniCastle.Property<ScriptObjectListProperty>(castle.SortChest, "RuleBins").Objects.Add(added);
    });

    [Fact]
    public void An_item_of_ours_that_is_gone() => Finds($"MiscItem {token.FormKey} is gone", () => castle.Main.MiscItems.Remove(token));

    [Fact]
    public void A_number_that_became_something_else() => Finds("is no longer the same thing", () =>
    {
        castle.Main.MiscItems.Remove(token);
        castle.Main.Keys.Add(new Key(token.FormKey, Release));
    });

    [Fact]
    public void An_alias_that_is_gone()
    {
        var quest = castle.Main.Quests.First(q => q.Aliases.Count > 0);
        uint alias = quest.Aliases[0].ID;
        Finds($"{quest.FormKey} lost its alias {alias}", () => quest.Aliases.RemoveAt(0));
    }

    // ---- Rooms

    [Fact]
    public void A_room_that_resets() => Finds("BSC_CollectionHall resets", () => castle.Hall.EncounterZone.Clear());

    [Fact]
    public void A_room_without_a_door() => Finds("no door leads to BSC_CollectionHall", () => castle.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.TeleportDestination != null).ToList().ForEach(d => d.TeleportDestination = null));

    [Fact]
    public void A_floor_that_goes_elsewhere() => Finds("of its former floor", () => floor.Data.Vertices.SetTo(Floor(MiniCastle.Here + new P3Float(0, 0, -600)).Data.Vertices));

    /// <summary>tools/works.ps1 audits its draft before the navigation meshes are written: no floor is there yet, and nothing else may slip through.</summary>
    [Fact]
    public void A_draft_without_its_floors()
    {
        Assert.Empty(Draft(() => castle.Hall.NavigationMeshes.Clear(), out string notes));
        Assert.Contains("wait for the navigation meshes", notes);
        Assert.Contains(Draft(() => castle.Hall.EncounterZone.Clear(), out _), p => p.Contains("resets"));

        IReadOnlyList<string> Draft(System.Action change, out string notes)
        {
            var before = HoldingsReader.Read(castle.Set());
            change();
            var report = new Report();
            HoldingChecks.Run(castle.Set(), new(new Dictionary<string, Holdings> { ["1.0"] = before }, []), report, draft: true);
            notes = string.Join("\n", report.Notes);
            return report.Problems;
        }
    }

    [Fact]
    public void A_plugin_that_is_gone()
    {
        var before = HoldingsReader.Read(castle.Set());
        var chest = before.Holders.First(h => h.Key.EndsWith(castle.Patch.ModKey.FileName, StringComparison.Ordinal));
        before.Holders[chest.Key.Replace("Ducks", "Geese")] = chest.Value;
        var report = new Report();
        HoldingChecks.Run(castle.Set(), new(new Dictionary<string, Holdings> { ["1.0"] = before }, []), report);
        Assert.Contains(report.Problems, p => p.Contains("BetterSkystoneCastle-Geese.esp: gone with everything"));
    }

    // ---- Exceptions

    Published.Exception Excuse(string rule = HoldingChecks.Hidden) => new(rule, carrier.FormKey.ToString(), Move, "ArmoryMoveTests.Everything_left_in_the_earlier_room_reaches_the_chest", "Goes into a chest.", List: "Emptied");

    /// The former shelf goes out of sight, and the carrier empties it.
    void Retire()
    {
        former.MajorRecordFlagsRaw |= Disabled;
        emptied.Items.Add(former.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        carrier.VirtualMachineAdapter = Scripts.Attach(Move, Scripts.Of("Retired", emptied.FormKey));
    }

    [Fact]
    public void A_shelf_that_a_script_empties() => Assert.Empty(Since(Retire, Excuse()));

    [Fact]
    public void A_shelf_that_the_script_forgets() => Finds("starts out of sight", () =>
    {
        Retire();
        emptied.Items.Clear();
        emptied.Items.Add(shelf.FormKey.ToLink<ISkyrimMajorRecordGetter>());
    }, Excuse());

    /// <summary>It remembers in the save that it is done: it would never go again.</summary>
    [Fact]
    public void A_script_that_has_finished_already()
    {
        carrier.VirtualMachineAdapter = Scripts.Attach(Move, Scripts.Of("Retired", emptied.FormKey));
        Finds("starts out of sight", Retire, Excuse());
    }

    [Fact]
    public void A_script_that_is_known_to_go_again()
    {
        carrier.VirtualMachineAdapter = Scripts.Attach(Move, Scripts.Of("Retired", emptied.FormKey));
        Assert.Empty(Since(Retire, Excuse() with { Again = "ArmoryMoveTests.It_runs_once" }));
    }

    [Fact]
    public void Nothing_excuses_a_holder_that_is_gone() => Finds("nothing excuses that rule", () => castle.Hall.Persistent.Remove(former), Excuse("gone"));

    [Fact]
    public void An_exception_without_its_script() => Finds("does not carry that script", () => former.MajorRecordFlagsRaw |= Disabled, Excuse());

    [Fact]
    public void An_exception_without_its_list() => Finds("is not given the list", () =>
    {
        Retire();
        carrier.VirtualMachineAdapter = Scripts.Attach(Move);
    }, Excuse());

    [Fact]
    public void An_exception_that_proves_nothing() => Finds("it names no test", Retire, Excuse() with { Test = "" });

    [Fact]
    public void An_exception_that_serves_nothing() => Finds("it excuses nothing", () => carrier.VirtualMachineAdapter = Scripts.Attach(Move, Scripts.Of("Retired", emptied.FormKey)), Excuse());

    /// <summary>The exceptions of the repository name tests that exist.</summary>
    [Fact]
    public void The_tests_of_the_exceptions_exist()
    {
        foreach (var name in Published.Read().Exceptions.SelectMany(e => new[] { e.Test, e.Again }).Where(t => t != null))
        {
            var parts = name.Split('.');
            var method = typeof(HoldingTests).Assembly.GetType("CastleTests." + parts[0])?.GetMethod(parts[^1]);
            Assert.True(method?.GetCustomAttribute<FactAttribute>() != null, $"{name} is no test");
        }
    }

    static void Link(PlacedObject from, PlacedObject to)
    {
        var link = new LinkedReferences();
        link.Reference.SetTo(to.FormKey);
        from.LinkedReferences.Add(link);
    }
}
