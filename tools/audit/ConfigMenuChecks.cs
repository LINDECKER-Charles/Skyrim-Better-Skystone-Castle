using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The configuration menu only shows what gives and takes back to whoever asks for it in the console: the switch is there, off, and where the scripts look for it.</summary>
static class ConfigMenuChecks
{
    const string Switch = "BSC_DevMenu", Finder = "BSC_Additions";

    public static void Run(PluginSet plugins, Report report)
    {
        var found = plugins.Ours.SelectMany(m => m.Globals).Where(g => g.EditorID == Switch).ToList();
        if (found.Count == 0) report.Problem($"the global {Switch} is missing: nothing could show the pages of the developer");
        foreach (var dev in found)
        {
            if (!plugins.Sources.LookedUpBy(Finder).Contains(dev.FormKey.ID)) report.Problem($"{dev} is not where {Finder} looks for it");
            if (dev is not IGlobalShortGetter { Data: 0 }) report.Problem($"{dev} does not start at 0: every player would have the pages of the developer");
        }
    }
}
