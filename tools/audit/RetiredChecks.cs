using CastleWorks;
using Mutagen.Bethesda.Plugins;

namespace CastleAudit;

/// <summary>Nothing has the number of a reference that is gone: a save holds it as disabled, and would hide whatever took it (<see cref="Retired"/>).</summary>
static class RetiredChecks
{
    /// <param name="draft">The plugins are a draft of the works: <c>tools/supports.ps1</c> has not taken the pedestals of the patches out yet.</param>
    public static void Run(PluginSet plugins, IReadOnlyDictionary<ModKey, IReadOnlySet<uint>> retired, bool draft, Report report)
    {
        foreach (var plugin in plugins.Ours.Where(p => retired.ContainsKey(p.ModKey)))
        {
            var numbers = retired[plugin.ModKey];
            bool waits = draft && plugin != plugins.Main;
            Action<string> tell = waits ? report.Note : report.Problem;
            foreach (var record in plugin.EnumerateMajorRecords().Where(r => r.FormKey.ModKey == plugin.ModKey && numbers.Contains(r.FormKey.ID)))
                tell($"{record} has the number of a reference that is gone: a save that holds it as disabled would hide it for ever. Give it a new {(plugin == plugins.Main ? "key" : "FormID")}");
            uint next = plugin.ModHeader.Stats.NextFormID;
            if (next <= numbers.Max()) tell($"{plugin.ModKey}: its next FormID is {next:X6}, not past {numbers.Max():X6}, the last of the references that are gone: the Creation Kit would give their numbers again");
        }
    }
}
