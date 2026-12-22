namespace CastleContainers;

/// <summary>Goes through the recipes: one that fails is named with its reason, and never stops the others. What stands in for a missing source
/// is told at once, and written beside the result: such a build holds copies of files of the base game.</summary>
/// <param name="fallbacks">Grows while the recipes are built.</param>
sealed class Progress(string assets, string data, IReadOnlyList<string> fallbacks)
{
    /// <summary>Name, in the folder of the game's data, of the file that is there when the build must not be published.</summary>
    public const string Marker = "BSC-DO-NOT-PUBLISH.txt";

    int failures, told;

    string MarkerFile => Path.Combine(data, Marker);

    public void Try(string recipe, Action build)
    {
        try { build(); }
        catch (Exception problem)
        {
            // Of what we refuse ourselves, the reason is enough. Anything else is a fault of the tool: where it happened matters.
            bool isRefusal = problem is InvalidOperationException or System.Text.Json.JsonException or IOException;
            Console.Error.WriteLine($"{Path.GetRelativePath(assets, recipe)}: {(isRefusal ? problem.Message : problem)}");
            failures++;
        }
        Tell();
    }

    /// <summary>Takes the marker of an earlier build away once everything was built again from its real sources.</summary>
    /// <returns>Whether every recipe was built.</returns>
    public bool Finish()
    {
        if (failures == 0 && fallbacks.Count == 0) File.Delete(MarkerFile);
        return failures == 0;
    }

    /// Not at the end: a fault in the library that writes the models stops the program at once.
    void Tell()
    {
        if (told == fallbacks.Count) return;
        for (; told < fallbacks.Count; told++) Console.WriteLine($"FALLBACK {fallbacks[told]}");
        Directory.CreateDirectory(data);
        File.WriteAllLines(MarkerFile, ["Do not publish this build: sources were missing, and copies of these files of the base game stand in for them.", .. fallbacks]);
    }
}
