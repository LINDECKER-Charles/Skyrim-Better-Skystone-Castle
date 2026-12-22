using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Loading sign: one quest, where its script looks for it, started with the game. Without it the works go on in silence, and nothing else
/// says that it is missing.</summary>
static class ProgressChecks
{
    const string Script = "BSC_Progress";

    public static void Run(PluginSet plugins, Report report)
    {
        var signs = plugins.Main.Quests.Where(q => q.VirtualMachineAdapter?.Scripts.Any(s => s.Name == Script) == true).ToList();
        if (signs.Count != 1) report.Problem($"{signs.Count} quests carry {Script}, not one");
        foreach (var sign in signs)
        {
            if (sign.FormKey.ID != plugins.Sources.LookedUp(Script)) report.Problem($"{sign} is not where {Script} looks for it");
            if (!sign.Flags.HasFlag(Quest.Flag.StartGameEnabled)) report.Problem($"{sign} does not start with the game: its watch over the black screen would not run");
        }
    }
}
