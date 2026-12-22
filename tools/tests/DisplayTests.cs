using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>Racks, plaques, cases and mannequins as the works write them, then one defect at a time.</summary>
public class DisplayTests
{
    readonly MiniCastle castle = new();
    readonly RoomWriter rooms;
    readonly DisplayWriter displays;

    public DisplayTests()
    {
        rooms = new RoomWriter(castle.Builder, castle.Plugins[1]);
        displays = new DisplayWriter(castle.Builder, rooms, castle.Hall, "test", MiniCastle.Here);
        displays.Plaque(new("plaque", null, [0, 100, 193], [0, 0, 180]));
        displays.Case(new("case", "0C5891:Skyrim.esm", [200, 0, 0]));
        displays.Case(new("flat", "0C5892:Skyrim.esm", [400, 0, 60]));
        Stand("one", 0);
        Stand("two", 100);
    }

    void Stand(string key, float x) => displays.Stand(new(key, "089A85:Skyrim.esm", [x, 60, 0], [0, 0, 180]));

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        DisplayChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));

    IEnumerable<PlacedObject> Placed(string piece) => castle.Hall.Persistent.OfType<PlacedObject>().Where(p => p.Base.FormKey == FormKey.Factory(piece + ":Skyrim.esm"));

    PlacedObject Support => Placed("0E49CA").Single();
    PlacedObject Handle => Placed("0E49CB").Single();
    PlacedObject Marker => (PlacedObject)castle.Hall.Persistent.Single(p => p.FormKey == Body.LinkedReferences.Single().Reference.FormKey);
    PlacedObject Box => Placed("0D750D").First();
    PlacedNpc Body => castle.Hall.Persistent.OfType<PlacedNpc>().First(p => p.Base.FormKey == DisplayWriter.Mannequin);

    [Fact]
    public void What_the_works_write_has_no_problem()
    {
        Assert.Empty(Problems());
        Assert.Equal(2, castle.Hall.Persistent.OfType<PlacedNpc>().Count(p => p.Base.FormKey == DisplayWriter.Mannequin));
        // Three on the plaque, one in the case for a weapon, none in the flat one.
        Assert.Equal(4, new[] { "0E49CB", "0E49C9", "0E49CD", "0E946D" }.Sum(h => Placed(h).Count()));
    }

    [Fact]
    public void Something_that_is_no_rack_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => rooms.PlaceRack(castle.Hall, "test", new("rock", "000804:Skyrim.esm", [0, 0, 0]), MiniCastle.Here));

    // ---- Racks

    [Fact]
    public void A_rack_without_its_link()
    {
        Support.LinkedReferences.Clear();
        Finds("no handle of its kind");
        Finds("without a rack");
    }

    [Fact]
    public void A_rack_with_the_handle_of_another_kind()
    {
        Handle.Base.SetTo(FormKey.Factory("0E49CD:Skyrim.esm"));
        Finds("no handle of its kind");
    }

    [Fact]
    public void A_handle_that_does_not_link_back()
    {
        Handle.LinkedReferences.Clear();
        Finds("does not link back");
    }

    [Fact]
    public void A_handle_that_starts_on()
    {
        Handle.MajorRecordFlagsRaw = (int)PluginBuilder.PersistentFlag;
        Finds("does not start disabled");
    }

    [Fact]
    public void A_handle_away_from_its_rack()
    {
        Handle.Placement.Position = new(8192, 8192, 50);
        Finds("is not at its place");
    }

    [Fact]
    public void A_rack_that_follows_a_marker()
    {
        Support.EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey);
        Finds("what the player left there would stay behind");
    }

    [Fact]
    public void A_rack_that_is_not_persistent()
    {
        Support.MajorRecordFlagsRaw = 0;
        Finds("is not persistent");
    }

    // ---- What opens, in the room where it is furniture

    PlacedObject Chest()
    {
        castle.Hall.EditorID = DisplayChecks.Furnished;
        return castle.Builder.Place(castle.Hall, "test", new("chest", "BSC_Unused", [0, 300, 0]), MiniCastle.Here, castle.Bin.FormKey, persistent: true);
    }

    [Fact]
    public void Chests_and_cases_that_stand_by_themselves()
    {
        Chest();
        Assert.Empty(Problems());
    }

    [Fact]
    public void A_chest_that_follows_a_marker()
    {
        Chest().EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey);
        Finds("container");
        Finds("what the player left there would stay behind");
    }

    [Fact]
    public void A_chest_that_is_not_persistent()
    {
        Chest().MajorRecordFlagsRaw = 0;
        Finds("is not persistent");
    }

    [Fact]
    public void A_glass_case_that_follows_a_marker()
    {
        castle.Hall.EditorID = DisplayChecks.Furnished;
        castle.Hall.Temporary.OfType<PlacedObject>().Single(p => p.Base.FormKey == FormKey.Factory("0C5892:Skyrim.esm")).EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey);
        Finds("glass case");
    }

    // ---- Mannequins

    [Fact]
    public void A_mannequin_that_starts_hidden()
    {
        Body.MajorRecordFlagsRaw |= 0x800;
        Finds("would never dress it again");
    }

    [Fact]
    public void A_mannequin_without_its_marker()
    {
        Body.LinkedReferences.Clear();
        Finds("no marker to stand on");
    }

    [Fact]
    public void Two_mannequins_on_one_marker()
    {
        castle.Hall.Persistent.OfType<PlacedNpc>().Last(p => p.Base.FormKey == DisplayWriter.Mannequin).LinkedReferences.Single().Reference.SetTo(Marker.FormKey);
        Finds("with another mannequin");
    }

    [Fact]
    public void A_mannequin_away_from_its_marker()
    {
        Marker.Placement.Rotation = default;
        Finds("is not at its place");
    }

    [Fact]
    public void A_mannequin_that_nobody_can_dress()
    {
        Body.ActivateParents = null;
        Finds("it cannot be dressed");
        Finds("without a mannequin");
    }

    [Fact]
    public void A_box_that_the_crosshair_goes_through()
    {
        Box.CollisionLayer = (uint)BoxLayer.Enter;
        Finds("is not one that the crosshair meets");
    }

    [Fact]
    public void A_box_beside_its_mannequin()
    {
        Box.Placement.Position = new(8192 + 60, 8192 + 60, 78);
        Finds("is not around it");
    }

    [Fact]
    public void Too_many_mannequins_in_a_room()
    {
        for (int i = 2; i <= DisplayChecks.MostMannequins; i++) Stand("more" + i, 100 * i);
        Finds("37 mannequins, more than 36");
    }

    [Fact]
    public void Too_many_racks_in_a_room()
    {
        for (int i = 0; i < DisplayChecks.MostRacks - 3; i++) rooms.PlaceRack(castle.Hall, "test", new("rack" + i, "06A4A3:Skyrim.esm", [50 * i, 300, 40]), MiniCastle.Here);
        Finds("241 rack slots, more than 240");
    }

    /// <summary>Any other box of ours that is clicked is refused: this one has a name, and is the game's own way.</summary>
    [Fact]
    public void The_box_of_a_mannequin_may_be_clicked()
    {
        castle.Plugins[0].Activators.Add(new Activator(DisplayWriter.MannequinTrigger, SkyrimRelease.SkyrimSE) { EditorID = "MannequinActivateTrig", Name = "Mannequin" });
        var report = new Report();
        BoxChecks.Run(castle.Set(), report);
        Assert.Empty(report.Problems);
    }
}
