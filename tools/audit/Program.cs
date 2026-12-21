using CastleWorks;

namespace CastleAudit;

/// <summary>Called by tools/test.ps1 and tools/works.ps1: audit &lt;folder of the plugins and their masters&gt; &lt;script sources&gt;</summary>
static class AuditProgram
{
    static int Main(string[] args)
    {
        try
        {
            using var plugins = PluginSet.Load(args[0], args[1]);
            var report = Audit.Run(plugins, Rooms.All.SelectMany(h => h.Rooms).Select(r => r.Key), SortingExamples.All);
            foreach (var note in report.Notes) Console.WriteLine(note);
            foreach (var problem in report.Problems) Console.WriteLine("PROBLEM " + problem);
            Console.WriteLine($"audit: {report.Problems.Count} problem(s)");
            return report.Problems.Count == 0 ? 0 : 1;
        }
        catch (InvalidOperationException problem)
        {
            Console.Error.WriteLine("audit: " + problem.Message);
            return 1;
        }
    }
}
