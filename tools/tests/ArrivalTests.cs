using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>What our real scripts do while the game brings the player into a cell: they never move them, which would start a journey inside another.</summary>
public sealed class ArrivalTests
{
    static readonly string[] Arrivals = ["OnLoad", "OnCellAttach", "OnCellLoad", "OnCellDetach", "OnUnload"];
    static readonly Regex Body = new(@"^[ \t]*(?:[\w\[\]]+[ \t]+)?(?:Function|Event)[ \t]+(\w+)[ \t]*\(.*?^[ \t]*End(?:Function|Event)", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Singleline);
    static readonly Regex Moves = new(@"(?:GetPlayer\(\)|\bPlayer)\.MoveTo\(", RegexOptions.IgnoreCase);
    static readonly Regex Calls = new(@"(?:\b(BSC_\w+|Parent|Self)\.|(?<![.\w]))(\w+)\(", RegexOptions.IgnoreCase);

    static readonly Dictionary<string, (string Parent, Dictionary<string, string> Functions)> Scripts = Directory.GetFiles(Repository.Scripts, "BSC_*.psc").ToDictionary(
        f => Path.GetFileNameWithoutExtension(f), f => Read(File.ReadAllText(f)), StringComparer.OrdinalIgnoreCase);

    static (string, Dictionary<string, string>) Read(string source)
    {
        string text = Regex.Replace(Regex.Replace(source, @"\{[^}]*\}", ""), ";[^\r\n]*", "");
        var functions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // A state may have its own version of a function: any of them may be the one that runs.
        foreach (Match body in Body.Matches(text)) functions[body.Groups[1].Value] = functions.GetValueOrDefault(body.Groups[1].Value) + body.Value[body.Value.IndexOf('\n')..];
        return (Regex.Match(text, @"\bExtends\s+(\w+)", RegexOptions.IgnoreCase).Groups[1].Value, functions);
    }

    /// <summary>The way from a function to the player being moved, through the functions of our scripts that it calls by name; null when there is none.</summary>
    static string WayToMove(string script, string function, HashSet<string> seen)
    {
        for (string at = script; Scripts.TryGetValue(at, out var known); at = known.Parent)
        {
            if (!known.Functions.TryGetValue(function, out string body)) continue;
            if (!seen.Add($"{script}>{at}.{function}")) return null;
            if (Moves.IsMatch(body)) return $"{at}.{function}";
            foreach (Match call in Calls.Matches(body))
            {
                string on = call.Groups[1].Value;
                string way = WayToMove(on.StartsWith("BSC_", StringComparison.OrdinalIgnoreCase) ? on : on.Equals("Parent", StringComparison.OrdinalIgnoreCase) ? known.Parent : script, call.Groups[2].Value, seen);
                if (way != null) return $"{at}.{function} > {way}";
            }
            return null;
        }
        return null;
    }

    [Fact]
    public void Nothing_moves_the_player_while_a_cell_loads() =>
        Assert.Empty(Scripts.Keys.SelectMany(script => Arrivals.Select(arrival => WayToMove(script, arrival, []))).Where(way => way != null).Distinct());

    [Fact]
    public void The_player_left_in_the_former_hall_still_comes_back_when_a_game_is_loaded() => Assert.NotNull(WayToMove("BSC_Works", "OnUpdate", []));
}
