using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>The mini castle is published, then a new version moves one thing at a time: a save would keep it where it was, and the audit says so.</summary>
public class PlaceTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;

    static readonly P3Float Step = new(0, 50, 0);
    static readonly P3Float Quarter = new(0, 0, MathF.PI / 2);

    readonly MiniCastle castle = new();
    readonly PlacedObject box, cast, gem, wall, heading, marker;

    public PlaceTests()
    {
        var plugin = castle.Builder;
        // Its own script holds it still, as a cast of a collection.
        var glass = new Activator(new FormKey(castle.Main.ModKey, 0x0F9981), Release) { EditorID = "Cast", VirtualMachineAdapter = Scripts.Attach("BSC_UniqueSpot") };
        castle.Main.Activators.Add(glass);
        var stone = new MiscItem(new FormKey(castle.Main.ModKey, 0x0F9982), Release) { EditorID = "Gem" };
        castle.Main.MiscItems.Add(stone);
        var stand = new Static(new FormKey(castle.Main.ModKey, 0x0F9984), Release) { EditorID = "Wall" };
        castle.Main.Statics.Add(stand);
        box = plugin.Place(castle.Hall, "place:box", castle.Bin.FormKey, MiniCastle.Here + new P3Float(100, 0, 0), default, persistent: true);
        cast = plugin.Place(castle.Hall, "place:cast", glass.FormKey, MiniCastle.Here + new P3Float(200, 0, 0), default);
        gem = plugin.Place(castle.Hall, "place:gem", stone.FormKey, MiniCastle.Here + new P3Float(300, 0, 0), default);
        wall = plugin.Place(castle.Hall, "place:wall", stand.FormKey, MiniCastle.Here + new P3Float(400, 0, 0), default);
        heading = plugin.Place(castle.Hall, "place:heading", PluginBuilder.Heading, MiniCastle.Here + new P3Float(500, 0, 0), default, persistent: true);
        marker = plugin.Place(castle.Hall, "place:marker", PluginBuilder.Marker, MiniCastle.Here + new P3Float(600, 0, 0), default, persistent: true);
    }

    static Places PublishedAs(PluginSet set) => new(new Dictionary<string, IReadOnlyDictionary<string, Places.Place>> { ["1.0"] = Places.Parse(Places.None.ToJson(Places.Of(set))) }, []);

    IReadOnlyList<string> Since(System.Action change, params Places.Accepted[] accepted)
    {
        var before = PublishedAs(castle.Set()) with { Exceptions = accepted };
        change();
        return ProblemsSince(before);
    }

    IReadOnlyList<string> ProblemsSince(Places before)
    {
        var report = new Report();
        PlaceChecks.Run(castle.Set(), before, report);
        return report.Problems;
    }

    static void Shift(PlacedObject piece) => piece.Placement.Position += Step;

    [Fact]
    public void The_same_version_moves_nothing() => Assert.Empty(Since(() => { }));

    /// <summary>The fault of 0.4.0.</summary>
    [Fact]
    public void A_cast_left_behind() => Assert.Contains("Cast", Assert.Single(Since(() => Shift(cast)), p => p.Contains($"{cast.FormKey} moved from") && p.Contains("nothing brings the one of a save there")));

    [Fact]
    public void A_cast_with_the_marker_of_its_piece() => Assert.Empty(Since(() =>
    {
        Shift(cast);
        castle.Builder.Fix(castle.Hall, cast, "place:cast:spot");
        cast.VirtualMachineAdapter = null; // Its own script goes there.
    }));

    [Fact]
    public void A_box_left_behind() => Assert.Contains(Since(() => Shift(box)), p => p.Contains($"{box.FormKey} moved from"));

    [Fact]
    public void A_box_with_its_marker() => Assert.Empty(Since(() =>
    {
        Shift(box);
        castle.Builder.Fix(castle.Hall, box, "place:box:spot");
    }));

    [Fact]
    public void A_link_that_no_script_follows() => Assert.Contains(Since(() =>
    {
        Shift(box);
        castle.Builder.Fix(castle.Hall, box, "place:box:spot");
        box.VirtualMachineAdapter = null;
    }), p => p.Contains("nothing brings the one of a save there"));

    [Fact]
    public void A_marker_left_at_the_former_place()
    {
        castle.Builder.Fix(castle.Hall, box, "place:box:spot");
        Assert.Contains(Since(() => Shift(box)), p => p.Contains("but its marker") && p.Contains("stands elsewhere"));
    }

    /// <summary>Nothing moved since, but its script turns it the wrong way in every game.</summary>
    [Fact]
    public void A_marker_turned_another_way()
    {
        var spot = castle.Builder.Fix(castle.Hall, box, "place:box:spot");
        spot.Placement.Rotation = Quarter * 2;
        Assert.Contains(Since(() => { }), p => p.Contains($"{box.FormKey} goes to its marker {spot.FormKey}, which does not stand where it does"));
    }

    /// <summary>A save keeps the marker as well: moving it with its piece brings the piece to where the marker was.</summary>
    [Fact]
    public void A_marker_that_a_save_knows()
    {
        var spot = castle.Builder.Fix(castle.Hall, box, "place:box:spot");
        Assert.Contains(Since(() => { Shift(box); Shift(spot); }), p => p.Contains($"its marker {spot.FormKey} moved too since 1.0"));
    }

    [Fact]
    public void A_box_turned_in_place()
    {
        castle.Builder.Fix(castle.Hall, box, "place:box:spot");
        Assert.Contains(Since(() => box.Placement.Rotation = Quarter), p => p.Contains($"{box.FormKey} turned from"));
    }

    [Fact]
    public void A_box_turned_with_a_new_marker() => Assert.Empty(Since(() =>
    {
        box.Placement.Rotation = Quarter;
        castle.Builder.Fix(castle.Hall, box, "place:box:spot");
    }));

    /// <summary>The chests of the library only look at the distance.</summary>
    [Fact]
    public void A_turn_that_its_script_does_not_see() => Assert.Contains(Since(() =>
    {
        box.Placement.Rotation = Quarter;
        castle.Builder.Fix(castle.Hall, box, "place:box:spot");
        box.VirtualMachineAdapter = Scripts.Attach("BSC_LibraryChest");
    }), p => p.Contains("nothing brings the one of a save there"));

    /// <summary>Six chests of the hall stood with their backs to the room: their markers kept a turn that the chests had lost, and the script goes by the marker.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void A_chest_of_a_collection_stands_as_its_marker(bool follows)
    {
        var problems = Since(() =>
        {
            if (follows) box.Placement.Rotation = Quarter;
            castle.Builder.Fix(castle.Hall, box, "place:box:spot");
            box.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionVault");
            if (!follows) castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == box.LinkedReferences.Single().Reference.FormKey).Placement.Rotation = Quarter;
        });
        if (follows) Assert.Empty(problems); else Assert.Contains("which does not stand where it does", Assert.Single(problems));
    }

    [Fact]
    public void A_box_laid_on_its_side() => Assert.Contains(Since(() =>
    {
        box.Placement.Rotation = new(MathF.PI / 2, 0, 0);
        castle.Builder.Fix(castle.Hall, box, "place:box:spot");
    }), p => p.Contains("the scripts only look at the vertical"));

    /// <summary>The game writes 270 for what the plugin writes -90.</summary>
    [Fact]
    public void A_whole_turn_is_none()
    {
        box.Placement.Rotation = -Quarter;
        Assert.Empty(Since(() => box.Placement.Rotation = Quarter * 3));
    }

    [Fact]
    public void What_the_player_could_have_pushed() => Assert.Contains(Since(() => Shift(gem)), p => p.Contains($"Gem {gem.FormKey} moved from"));

    [Fact]
    public void Another_cell() => Assert.Contains(Since(() =>
    {
        castle.Hall.Persistent.Remove(box);
        castle.Library.Persistent.Add(box);
    }), p => p.Contains($"{box.FormKey} went from the cell"));

    /// <summary>A wall is read from the plugin each time that its cell loads.</summary>
    [Fact]
    public void A_wall_may_move() => Assert.Empty(Since(() => Shift(wall)));

    /// <summary>It is on or off: nobody goes there.</summary>
    [Fact]
    public void A_marker_of_a_state_may_move() => Assert.Empty(Since(() => Shift(marker)));

    [Fact]
    public void A_place_that_nothing_goes_to_may_move() => Assert.Empty(Since(() => Shift(heading)));

    [Fact]
    public void A_place_that_something_goes_to()
    {
        castle.Main.FormLists.Add(List(heading));
        Assert.Contains(Since(() => Shift(heading)), p => p.Contains($"{heading.FormKey} moved from"));
    }

    [Fact]
    public void An_accepted_place() => Assert.Empty(Since(() => Shift(box), new Places.Accepted("Out of sight.", [box.FormKey.ToString()])));

    [Fact]
    public void An_exception_that_excuses_nothing() => Assert.Contains("it excuses nothing", Assert.Single(Since(() => { }, new Places.Accepted("Out of sight.", [box.FormKey.ToString()]))));

    static FormList List(PlacedObject holds)
    {
        var list = new FormList(FormKey.Factory("0F9983:BetterSkystoneCastle.esp"), Release) { EditorID = "Stops" };
        list.Items.Add(holds.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        return list;
    }

    /// <summary>A save may come from any version, not from the last one only.</summary>
    [Fact]
    public void Every_published_version_counts()
    {
        var first = PublishedAs(castle.Set());
        Shift(box);
        string added = first.ToJson(Places.Of(castle.Set()));
        var both = new Places(new Dictionary<string, IReadOnlyDictionary<string, Places.Place>>(first.Versions) { ["2.0"] = Places.Parse(added) }, []);
        // The second file only says what changed.
        Assert.Equal([box.FormKey.ToString()], both.Versions["2.0"].Keys);
        Assert.Contains(ProblemsSince(both), p => p.StartsWith("since 1.0"));
        box.Placement.Position -= Step;
        Assert.Contains(ProblemsSince(both), p => p.StartsWith("since 2.0"));
    }

    /// <summary>The files of the repository.</summary>
    [Fact]
    public void The_places_of_the_published_versions()
    {
        var published = Places.Read();
        Assert.Equal(Published.Read().Versions.Keys.Order(), published.Versions.Keys.Order());
        // The cast of the crown of Barenziah, on two storeys, then on four.
        var (before, after) = (published.Versions["0.3.0"]["0223B2:BetterSkystoneCastle.esp"], published.Versions["0.4.0"]["0223B2:BetterSkystoneCastle.esp"]);
        Assert.InRange(before.Apart(after), 1400, 1420);
        Assert.All(published.Exceptions, e => Assert.False(string.IsNullOrWhiteSpace(e.Why)));
    }
}
