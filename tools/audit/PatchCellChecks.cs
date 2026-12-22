using Mutagen.Bethesda;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>A patch that changes a reference carries the record of its cell too, and loads after our main plugin: it must be a copy of the one of
/// the main plugin, or of the castle, or the patch takes back the light, the music or the owner of the room.</summary>
static class PatchCellChecks
{
    static readonly Cell.TranslationMask Kept = new(true)
    {
        Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false,
        Timestamp = false, UnknownGroupData = false, PersistentTimestamp = false, PersistentUnknownGroupData = false, TemporaryTimestamp = false, TemporaryUnknownGroupData = false,
        FormVersion = false, Version2 = false, VersionControl = false,
    };

    public static void Run(PluginSet plugins, Report report)
    {
        var before = plugins.Castle.EnumerateMajorRecords<ICellGetter>().ToDictionary(c => c.FormKey);
        foreach (var cell in plugins.Main.EnumerateMajorRecords<ICellGetter>()) before[cell.FormKey] = cell;
        int copies = 0;
        foreach (var patch in plugins.Ours.Where(m => m != plugins.Main))
            foreach (var cell in patch.EnumerateMajorRecords<ICellGetter>())
            {
                if (!before.TryGetValue(cell.FormKey, out var wanted)) continue;
                copies++;
                if (!cell.Equals(wanted, Kept)) report.Problem($"{patch.ModKey}: {cell} is not the one of {(plugins.Records.ContainsKey(cell.FormKey) ? plugins.Main.ModKey : plugins.Castle.ModKey)}: the patch would change the room");
            }
        report.Note($"{copies} cells carried by the patches as they are in the main plugin");
    }
}
