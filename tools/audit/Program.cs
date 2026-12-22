namespace CastleAudit;

/// <summary>Called by tools/test.ps1 and tools/works.ps1: audit &lt;folder of the plugins and their masters&gt; &lt;script sources&gt;
/// [&lt;formkeys.json of the plugins&gt;] [--draft]. Without the FormIDs of the works, the checks that need them are skipped with a note.
/// With --draft, what tools/supports.ps1 puts right after the works is only noted.</summary>
static class AuditProgram
{
    static int Main(string[] args)
    {
        try
        {
            bool draft = args.Contains("--draft");
            args = args.Where(a => a != "--draft").ToArray();
            using var plugins = PluginSet.Load(args[0], args[1], args.Length > 2 ? args[2] : null);
            var report = Audit.Run(plugins, SortingExamples.All, ThemeRules.FromThemeFiles(), draft);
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
