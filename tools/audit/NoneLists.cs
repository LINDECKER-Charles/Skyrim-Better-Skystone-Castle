using System.Text.RegularExpressions;

namespace CastleAudit;

/// <summary>Where a Papyrus source writes <c>None</c> for an array. The compiler takes it and makes a cast of it, which the game refuses: it writes an error to its log, and the
/// variable that the compiler used loses its type. The next array that goes through the same one is refused too, so that a function further down receives nothing:
/// that is how the menu of 0.2.0 told 0 people hired out of 0.</summary>
/// <remarks>Read on the text, function by function. An array variable that was only declared is empty without a cast: it can be returned, given and tested.</remarks>
static class NoneLists
{
    const RegexOptions Options = RegexOptions.IgnoreCase;

    /// <param name="Function">Empty outside a function.</param>
    /// <param name="Line">From 1.</param>
    public sealed record Place(string Script, string Function, int Line, string Text)
    {
        public override string ToString() => $"{Script}, line {Line}: {Text}";
    }

    sealed record Known(string Script, string[] Parameters, bool GivesList);

    /// <param name="sources">Every script by its name: a call is judged on the function that it names.</param>
    public static IReadOnlyList<Place> Find(IReadOnlyDictionary<string, string> sources)
    {
        var scripts = sources.ToDictionary(s => s.Key, s => Clean(s.Value), StringComparer.OrdinalIgnoreCase);
        var functions = new Dictionary<string, List<Known>>(StringComparer.OrdinalIgnoreCase);
        var properties = new Dictionary<string, List<bool>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (script, lines) in scripts)
            foreach (string line in lines)
                if (Head(line) is { } head) Of(functions, head.Name).Add(new(script, head.Parameters.Select(p => p.Type).ToArray(), IsList(head.Type)));
                else if (Regex.Match(line, @"^(\w+(?:\[\])?)\s+Property\s+(\w+)", Options) is { Success: true } property) Of(properties, property.Groups[2].Value).Add(IsList(property.Groups[1].Value));

        var found = new List<Place>();
        foreach (var (script, lines) in scripts)
        {
            var fields = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in Outside(lines))
                if (Regex.Match(line, @"^(\w+(?:\[\])?)\s+(?:Property\s+)?(\w+)\s*(?:=|$|Auto)", Options) is { Success: true } field) fields[field.Groups[2].Value] = IsList(field.Groups[1].Value);

            (string Type, string Name, (string Type, string Name)[] Parameters)? function = null;
            var locals = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            for (int number = 0; number < lines.Length; number++)
            {
                string line = lines[number];
                if (Head(line) is { } head)
                {
                    function = head;
                    locals = head.Parameters.ToDictionary(p => p.Name, p => IsList(p.Type), StringComparer.OrdinalIgnoreCase);
                }
                else if (Regex.IsMatch(line, "^End(Function|Event)$", Options)) function = null;
                else if (function != null && Regex.Match(line, @"^(?!(?:If|ElseIf|While|Return)\b)(\w+(?:\[\])?)\s+(\w+)\s*(?:=(?!=)|$)", Options) is { Success: true } local) locals[local.Groups[2].Value] = IsList(local.Groups[1].Value);

                bool Holds(string name) => locals.TryGetValue(name, out bool here) ? here : fields.TryGetValue(name, out bool there) && there;
                if (Breaks(line, script, function is { } f && IsList(f.Type), Holds, functions, properties)) found.Add(new(script, function?.Name ?? "", number + 1, line));
            }
        }
        return found;
    }

    static bool Breaks(string line, string script, bool givesList, Func<string, bool> holds, Dictionary<string, List<Known>> functions, Dictionary<string, List<bool>> properties)
    {
        if (givesList && Regex.IsMatch(line, @"^Return\s+\(*None\)*$", Options)) return true;
        if (Regex.IsMatch(line, @"\bNone\s+as\s+\w+\[\]", Options)) return true;
        // A declaration, or a parameter that has None for its default: whoever leaves it out makes the cast.
        if (Regex.IsMatch(line, @"\w+\[\]\s+(?:Property\s+)?\w+\s*=\s*None\b", Options)) return true;
        // A value given, and a comparison: both sides are made the same type first.
        foreach (Match sides in Regex.Matches(line, @"(?<owner>\.\s*)?\b(?<name>\w+)\s*(?:=|==|!=)\s*None\b|\bNone\s*(?:==|!=)\s*(?<left>(?:\w+\.)*\w+)\b(?!\s*[\[(.])", Options))
        {
            string name = sides.Groups["left"].Success ? sides.Groups["left"].Value : sides.Groups["name"].Value;
            bool owned = sides.Groups["owner"].Success || name.Contains('.');
            name = name[(name.LastIndexOf('.') + 1)..];
            if (owned ? properties.TryGetValue(name, out var kinds) && kinds.All(k => k) : holds(name)) return true;
        }
        return Calls(line).Any(call => GivesNone(call, script, functions));
    }

    /// A function that several scripts write, called on an object whose type the text does not tell: refused when each of them takes a list there.
    static bool GivesNone((string Owner, string Name, string[] Arguments) call, string script, Dictionary<string, List<Known>> functions)
    {
        if (!functions.TryGetValue(call.Name, out var known)) return false;
        var named = known.Where(k => Same(k.Script, call.Owner == "" ? script : call.Owner)).ToList();
        if (named.Count == 0) named = known;
        for (int i = 0; i < call.Arguments.Length; i++)
            if (Same(call.Arguments[i], "None") && named.All(k => i < k.Parameters.Length && IsList(k.Parameters[i]))) return true;
        return false;
    }

    static IEnumerable<(string Owner, string Name, string[] Arguments)> Calls(string line)
    {
        if (Head(line) != null) yield break;
        foreach (Match opening in Regex.Matches(line, @"(?:(\w+)\s*\.\s*|(\)\s*\.\s*|\]\s*\.\s*))?\b(\w+)\s*\("))
        {
            var arguments = new List<string>();
            int depth = 0, from = opening.Index + opening.Length, at = from;
            for (; at < line.Length && depth >= 0; at++)
            {
                if (line[at] is '(' or '[') depth++;
                else if (line[at] is ')' or ']') depth--;
                if (depth < 0 || (depth == 0 && line[at] == ','))
                {
                    arguments.Add(line[from..at].Trim());
                    from = at + 1;
                }
            }
            yield return (opening.Groups[2].Success ? "?" : opening.Groups[1].Value, opening.Groups[3].Value, [.. arguments]);
        }
    }

    static (string Type, string Name, (string Type, string Name)[] Parameters)? Head(string line)
    {
        if (Regex.Match(line, @"^(?:(\w+(?:\[\])?)\s+)?(?:Function|Event)\s+(\w+)\s*\((.*)\)[^()]*$", Options) is not { Success: true } head) return null;
        return (head.Groups[1].Value, head.Groups[2].Value, head.Groups[3].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => Regex.Match(p.Trim(), @"^(\S+)\s+(\w+)"))
            .Select(p => (p.Groups[1].Value, p.Groups[2].Value)).ToArray());
    }

    /// The lines that belong to no function: the variables and the properties of the script.
    static IEnumerable<string> Outside(string[] lines)
    {
        bool inside = false;
        foreach (string line in lines)
        {
            if (Head(line) != null && !Regex.IsMatch(line, @"\)[^()]*\bnative\b", Options)) inside = true;
            else if (Regex.IsMatch(line, "^End(Function|Event)$", Options)) inside = false;
            else if (!inside) yield return line;
        }
    }

    /// Without what people read, the lines keeping their number.
    static string[] Clean(string source)
    {
        string text = Regex.Replace(source.ReplaceLineEndings("\n"), @"""[^""\n]*""|;/.*?/;|;[^\n]*|\{[^}]*\}", m => m.Value[0] == '"' ? "\"\"" : new string('\n', m.Value.Count(c => c == '\n')), RegexOptions.Singleline);
        return text.Split('\n').Select(l => l.Trim()).ToArray();
    }

    static List<T> Of<T>(Dictionary<string, List<T>> all, string name) => all.TryGetValue(name, out var known) ? known : all[name] = [];

    static bool IsList(string type) => type.EndsWith("[]", StringComparison.Ordinal);

    static bool Same(string one, string other) => one.Equals(other, StringComparison.OrdinalIgnoreCase);
}
