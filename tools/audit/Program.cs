namespace CastleAudit;

/// <summary>Called by tools/test.ps1 and tools/works.ps1: audit &lt;folder of the plugins and their masters&gt; &lt;script sources&gt;
/// [&lt;formkeys.json of the plugins&gt;] [--draft]. Without the FormIDs of the works, the checks that need them are skipped with a note.
/// With --draft, what tools/supports.ps1 puts right after the works is only noted.
/// audit --holdings &lt;folder&gt; &lt;script sources&gt; prints what a version that is about to be published lets the player store (<see cref="Published"/>).
/// audit --places &lt;folder&gt; &lt;script sources&gt; prints where it has what a save can keep in place, without what an earlier version says already (<see cref="Places"/>).
/// audit --stored &lt;folder&gt; &lt;script sources&gt; only makes the comparison with the published versions: a fraction of the time and the memory.</summary>
static class AuditProgram
{
    static int Main(string[] args)
    {
        try
        {
            bool draft = args.Contains("--draft");
            args = args.Where(a => a != "--draft").ToArray();
            if (args is ["--holdings", var folder, var scripts])
            {
                using var build = PluginSet.Load(folder, scripts);
                Console.Out.Write(HoldingsReader.Read(build).ToJson());
                return 0;
            }
            if (args is ["--places", var made, var sources])
            {
                using var build = PluginSet.Load(made, sources);
                Console.Out.Write(Places.Read().ToJson(Places.Of(build)));
                return 0;
            }
            bool storedOnly = args.Contains("--stored");
            args = args.Where(a => a != "--stored").ToArray();
            using var plugins = PluginSet.Load(args[0], args[1], args.Length > 2 ? args[2] : null);
            var report = new Report();
            if (storedOnly)
            {
                HoldingChecks.Run(plugins, Published.Read(), report);
                PlaceChecks.Run(plugins, Places.Read(), report);
            }
            else report = Audit.Run(plugins, SortingExamples.All, ThemeRules.FromThemeFiles(), draft, published: Published.Read(), places: Places.Read());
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
