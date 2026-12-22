using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>What holds for any plugin: links, names, groups of the cells, doors.</summary>
static class RecordChecks
{
    public const int PersistentFlag = 0x400;

    /// Traps of other plugins seem to stay loaded around the origin of every cell: our own rooms are built away from it.
    const float SafeDistance = 4096;

    /// Made by the game itself, in no plugin.
    static readonly FormKey PlayerRef = FormKey.Factory("000014:Skyrim.esm");

    /// <param name="draft">These plugins are a draft of the works, before <c>tools/supports.ps1</c>.</param>
    public static void Run(PluginSet plugins, bool draft, Report report)
    {
        CheckLinks(plugins, draft ? SupportChecks.Left(plugins) : new HashSet<FormKey>(), report);
        CheckNames(plugins, report);
        foreach (var cell in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()))
        {
            CheckGroups(cell, report);
            foreach (var door in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().Where(r => r.TeleportDestination != null))
                CheckDoor(plugins, door, report);
        }
        CheckDistance(plugins, report);
    }

    /// <param name="left">What <c>tools/supports.ps1</c> is about to stop naming.</param>
    static void CheckLinks(PluginSet plugins, IReadOnlySet<FormKey> left, Report report)
    {
        int links = 0;
        foreach (var record in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords()))
            foreach (var link in record.EnumerateFormLinks().Where(l => !l.IsNull && l.FormKey != PlayerRef && l.FormKey != ThemePlanner.NoTexture))
            {
                links++;
                if (!left.Contains(link.FormKey) && !plugins.Links.TryResolve(link.FormKey, typeof(ISkyrimMajorRecordGetter), out _)) report.Problem($"{record} -> {link.FormKey} does not exist");
            }
        report.Note($"{links} links");
    }

    static void CheckNames(PluginSet plugins, Report report)
    {
        var own = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords().Where(r => r.FormKey.ModKey == m.ModKey && !string.IsNullOrEmpty(r.EditorID)));
        foreach (var name in own.GroupBy(r => r.EditorID, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            report.Problem($"{name.Count()} records are named {name.Key}");
    }

    /// The game only finds a reference from afar when both the flag and the group of the cell say that it is persistent.
    static void CheckGroups(ICellGetter cell, Report report)
    {
        foreach (var placed in cell.Persistent.Where(r => (r.MajorRecordFlagsRaw & PersistentFlag) == 0)) report.Problem($"{placed} is in the persistent group without the flag");
        foreach (var placed in cell.Temporary.Where(r => (r.MajorRecordFlagsRaw & PersistentFlag) != 0)) report.Problem($"{placed} is in the temporary group with the persistent flag");
    }

    static void CheckDoor(PluginSet plugins, IPlacedObjectGetter door, Report report)
    {
        if (!plugins.Links.TryResolve<IPlacedObjectGetter>(door.TeleportDestination.Door.FormKey, out var other)) report.Problem($"{door} leads to a door that does not exist");
        else if (other.TeleportDestination?.Door.FormKey != door.FormKey) report.Problem($"{door} leads to {other}, which does not lead back");
    }

    static void CheckDistance(PluginSet plugins, Report report)
    {
        var rooms = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).Where(c => c.FormKey.ModKey == plugins.Main.ModKey && c.Flags.HasFlag(Cell.Flag.IsInteriorCell));
        foreach (var placed in rooms.SelectMany(c => c.Persistent.Concat(c.Temporary)))
            if (placed.Placement is { } at && at.Position.Magnitude < SafeDistance) report.Problem($"{placed} is {at.Position.Magnitude:0} away from the origin of its cell, less than {SafeDistance:0}");
    }
}
