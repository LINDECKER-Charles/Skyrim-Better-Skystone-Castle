using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The gallery of the guests replaces the Display Hall of the castle and the former Collection Hall: what a save holds in them must reach the chest by
/// the door, exactly one of the two doors of the armory may show, and whoever is still in the Display Hall must find a way out.</summary>
static class HallMoveChecks
{
    const int StartsDisabled = 0x800, Persistent = 0x400;

    /// <summary>Two doors in one doorway. Units.</summary>
    const float SameDoorway = 40;

    /// <summary>BSC_GalleryEntrance.Reach, and BSC_Hall.BringPlayerBack: beyond it, a thing is taken for one of the former hall.</summary>
    public const float Reach = 8000;

    public static void Run(PluginSet plugins, Report report)
    {
        var hall = plugins.Main.EnumerateMajorRecords<ICellGetter>().SingleOrDefault(c => c.EditorID == Rooms.Collections.Cell);
        if (hall == null || !Of(hall).Any(p => p.EditorID == GalleryWriter.ArmoryDoor)) return;
        var closed = plugins.Main.EnumerateMajorRecords<ICellGetter>().SingleOrDefault(c => c.FormKey == HallMoveWriter.DisplayHall);
        var move = Carrier(HallMoveWriter.Script, closed, "what the player left in the Display Hall stays there");
        var entrance = Carrier(GalleryWriter.Script, hall, "what he laid in the former Collection Hall stays there, and a save made in it wakes up in the void");

        var chest = Of(hall).SingleOrDefault(p => p.FormKey == Value(move, HallMoveWriter.Script));
        if (chest is not IPlacedObjectGetter box || !plugins.Links.TryResolve<IContainerGetter>(box.Base.FormKey, out _)) report.Problem($"{HallMoveWriter.Script} has no chest of the gallery to put things in");
        else if (!Has(chest, Persistent) || !Has(chest, StartsDisabled)) report.Problem($"{chest}: the chest of the former rooms must stay loaded, and start out of sight");
        else if (Value(entrance, GalleryWriter.Script) != chest.FormKey) report.Problem($"{GalleryWriter.Script} and {HallMoveWriter.Script} do not fill the same chest");

        var passage = Of(hall).SingleOrDefault(p => p.FormKey == Key(HallMoveWriter.PassageId));
        if (passage == null || !Has(passage, Persistent) || Has(passage, StartsDisabled)) report.Problem($"{HallMoveWriter.PassageName} must be in the hall, loaded, and on: what a save holds in the Display Hall would be sealed in");
        var visit = Of(hall).SingleOrDefault(p => p.FormKey == Key(HallMoveWriter.VisitId));
        if (visit == null || !Has(visit, Persistent) || !Has(visit, StartsDisabled)) report.Problem($"{HallMoveWriter.VisitName} must be in the hall, loaded, and off: the gallery has its own door on the stairs");
        foreach (var marker in new[] { passage, visit }.Where(m => m != null && !plugins.Sources.LookedUpBy(HallMoveWriter.Script).Contains(m.FormKey.ID)))
            report.Problem($"{marker} is not where {HallMoveWriter.Script} looks for it");

        var placed = plugins.Main.EnumerateMajorRecords<IPlacedObjectGetter>().ToList();
        var former = placed.SingleOrDefault(p => p.FormKey == HallMoveWriter.OldDoor);
        var door = placed.SingleOrDefault(p => p.EditorID == GalleryWriter.ArmoryDoorOutside);
        if (former == null || !Follows(former, opposite: false)) report.Problem($"the door of the armory to the Display Hall must show while {HallMoveWriter.PassageName} is on: one visit empties the hall");
        var stairs = placed.SingleOrDefault(p => p.FormKey == HallMoveWriter.OldStairsDoor);
        if (stairs == null || !Follows(stairs, opposite: false, HallMoveWriter.VisitId)) report.Problem($"the door of the stairs to the Display Hall must show while {HallMoveWriter.VisitName} is on: whoever is inside must be able to leave that way");
        if (door == null || !Follows(door, opposite: true)) report.Problem($"the door of the armory to the gallery must show while {HallMoveWriter.PassageName} is off");
        if (former != null && door != null && (former.Placement.Position - door.Placement.Position).Magnitude > SameDoorway) report.Problem($"{door} does not stand in the doorway of the one it replaces");

        if (entrance != null)
            foreach (var far in plugins.Ours.Where(m => m != plugins.Main).SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).Where(c => c.FormKey == hall.FormKey).SelectMany(Of)
                         .Where(p => p.Placement != null && (p.Placement.Position - entrance.Placement.Position).Magnitude > Reach))
                report.Problem($"{far} is more than {Reach} units from the entrance of the gallery: what lies there is taken for a thing of the former hall");

        FormKey Key(uint id) => new(plugins.Main.ModKey, id);
        bool Follows(IPlacedObjectGetter piece, bool opposite, uint marker = HallMoveWriter.PassageId) =>
            piece.EnableParent is { } parent && parent.Reference.FormKey == Key(marker) && parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent) == opposite;

        IPlacedObjectGetter Carrier(string script, ICellGetter cell, string lost)
        {
            var carriers = plugins.Main.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => p.Script(script) != null).ToList();
            if (carriers.Count != 1 || cell == null || Of(cell).All(p => p.FormKey != carriers[0].FormKey))
            {
                report.Problem($"{carriers.Count} references carry {script}, not one in {cell?.EditorID ?? "its room"}: {lost}");
                return null;
            }
            if (!Has(carriers[0], Persistent)) report.Problem($"{carriers[0]} must stay loaded: scripts look it up");
            if (!plugins.Sources.AllLookedUp.Contains(carriers[0].FormKey.ID)) report.Problem($"no script looks {carriers[0]} up");
            return carriers[0];
        }
    }

    static IEnumerable<IPlacedGetter> Of(ICellGetter cell) => cell.Persistent.Concat(cell.Temporary).Where(p => !p.IsDeleted);

    static bool Has(IPlacedGetter piece, int flag) => (piece.MajorRecordFlagsRaw & flag) != 0;

    static FormKey Value(IPlacedObjectGetter carrier, string script) =>
        carrier?.Script(script)?.Properties.OfType<IScriptObjectPropertyGetter>().FirstOrDefault(p => p.Name == "Chest")?.Object.FormKey ?? FormKey.Null;
}
