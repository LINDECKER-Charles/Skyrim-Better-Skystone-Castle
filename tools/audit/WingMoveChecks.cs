using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The crafting wing is rebuilt with new walls: what the player left lying about in the wing of 1.0 may be under one of them or over the void, and one script lays
/// it by the entrance of the sorting hall.</summary>
static class WingMoveChecks
{
    const int Persistent = 0x400;

    public static void Run(PluginSet plugins, Report report)
    {
        if (plugins.Main.EnumerateMajorRecords<ICellGetter>().SingleOrDefault(c => c.EditorID == Rooms.Crafting.Cell) is not { } room) return;
        var placed = room.Persistent.Concat(room.Temporary).OfType<IPlacedObjectGetter>().Where(p => !p.IsDeleted).ToDictionary(p => p.FormKey);
        var movers = placed.Values.Where(p => p.Script(WingMoveWriter.Script) != null).ToList();
        if (movers.Count != 1)
        {
            report.Problem($"{movers.Count} references carry {WingMoveWriter.Script}, not one: what lies about in the crafting wing of an earlier version stays under its walls");
            return;
        }
        var (mover, script) = (movers[0], movers[0].Script(WingMoveWriter.Script));
        if (!plugins.Sources.LookedUpBy(WingMoveWriter.Script).Contains(mover.FormKey.ID)) report.Problem($"{mover} is not where {WingMoveWriter.Script} looks for it");
        if (!placed.TryGetValue(script.One("Chest"), out var place) || (place.MajorRecordFlagsRaw & Persistent) == 0) report.Problem($"{mover} has no place in its room to lay things");
        Keepers(plugins, room, report);
    }

    /// <summary>Each keeper of a stall is a person of the room that the script looks up, and so is his post: a marker where he stands, that the script sends him to once and that his only
    /// package keeps him at. The place where the plugin puts him will not do: a save keeps the one where it first met him.</summary>
    static void Keepers(PluginSet plugins, ICellGetter room, Report report)
    {
        var (looked, posts) = (plugins.Sources.LookedUpIn(WingMoveWriter.Script, "Keepers"), plugins.Sources.LookedUpIn(WingMoveWriter.Script, "Posts"));
        var people = room.Persistent.OfType<IPlacedNpcGetter>().Where(p => !p.IsDeleted).ToList();
        var markers = room.Persistent.OfType<IPlacedObjectGetter>().Where(p => !p.IsDeleted && p.Base.FormKey == PluginBuilder.Heading && (p.MajorRecordFlagsRaw & Persistent) != 0).ToDictionary(p => p.FormKey);
        for (int i = 0; i < WingMoveWriter.Keepers.Count; i++)
        {
            string keeper = WingMoveWriter.Keepers[i];
            if (people.SingleOrDefault(p => p.EditorID == keeper) is not { } person)
            {
                report.Problem($"{keeper} is no person kept in {room.EditorID}: {WingMoveWriter.Script} looks for the keepers of the stalls there");
                continue;
            }
            if (looked.ElementAtOrDefault(i) != person.FormKey.ID) report.Problem($"{WingMoveWriter.Script} does not look up {keeper} ({person.FormKey.ID:X6}) as number {i} of the keepers: the move sends him away from his stall");
            var id = new FormKey(plugins.Main.ModKey, posts.ElementAtOrDefault(i));
            if (!markers.TryGetValue(id, out var post)) report.Problem($"{keeper} has no post: {WingMoveWriter.Script} looks for a marker at {id}");
            else if (!SamePlace(post.Placement, person.Placement)) report.Problem($"the post {id} of {keeper} is not where he stands: a save keeps the marker, a new place needs a new one");
            if (!KeepsTo(plugins, person, id)) report.Problem($"{keeper} does not keep to his post {id}: a save walks him back to where it first met him");
        }
        if (looked.Count != WingMoveWriter.Keepers.Count) report.Problem($"{WingMoveWriter.Script} looks up {looked.Count} keepers, not {WingMoveWriter.Keepers.Count}");
        if (posts.Count != WingMoveWriter.Keepers.Count) report.Problem($"{WingMoveWriter.Script} looks up {posts.Count} posts for {WingMoveWriter.Keepers.Count} keepers");
    }

    static bool SamePlace(IPlacementGetter one, IPlacementGetter other) =>
        (one.Position - other.Position).Magnitude < 1 && MathF.Abs(MathF.IEEERemainder(one.Rotation.Z - other.Rotation.Z, MathF.Tau)) < 0.02f;

    /// <summary>One package, at any hour and on no condition, whose place is that marker and nothing around it.</summary>
    static bool KeepsTo(PluginSet plugins, IPlacedNpcGetter person, FormKey post) =>
        plugins.Main.Npcs.TryGetValue(person.Base.FormKey, out var npc) && npc.Packages is [var only] && plugins.Main.Packages.TryGetValue(only.FormKey, out var package)
        && package.Conditions.Count == 0 && package.ScheduleHour < 0
        && package.Data.Values.OfType<IPackageDataLocationGetter>().Select(d => d.Location).ToList() is [{ Radius: < 50, Target: ILocationTargetGetter target }] && target.Link.FormKey == post;
}
