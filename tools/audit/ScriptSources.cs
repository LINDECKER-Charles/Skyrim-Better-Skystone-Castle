using System.Text.RegularExpressions;
using Mutagen.Bethesda.Plugins;

namespace CastleAudit;

/// <summary>Papyrus sources: which script extends which, and the properties each one can be given.</summary>
sealed class ScriptSources
{
    const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Multiline;

    readonly Dictionary<string, string> parents = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Dictionary<string, string>> properties = new(StringComparer.OrdinalIgnoreCase);
    readonly List<(string Script, FormKey Record)> lookups = new();
    readonly Dictionary<string, List<uint>> own = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, HashSet<string>> events = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Dictionary<string, string>> literals = new(StringComparer.OrdinalIgnoreCase);

    public ScriptSources(string folder)
    {
        foreach (var file in Directory.GetFiles(folder, "*.psc"))
        {
            var text = File.ReadAllText(file);
            var header = Regex.Match(text, @"^\s*scriptname\s+(\w+)(?:\s+extends\s+(\w+))?", Options);
            parents[header.Groups[1].Value] = header.Groups[2].Value;
            properties[header.Groups[1].Value] = Regex.Matches(text, @"^\s*(\w+(?:\[\])?)\s+Property\s+(\w+)([^\r\n]*)", Options)
                .Where(m => !Regex.IsMatch(m.Groups[3].Value, "ReadOnly|Hidden", RegexOptions.IgnoreCase))
                .ToDictionary(m => m.Groups[2].Value, m => m.Groups[1].Value, StringComparer.OrdinalIgnoreCase);
            literals[header.Groups[1].Value] = Regex.Matches(text, @"^\s*String\s+Property\s+(\w+)\s*=\s*""([^""]*)""", Options)
                .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.OrdinalIgnoreCase);
            events[header.Groups[1].Value] = Regex.Matches(text, @"^\s*event\s+(\w+)", Options).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
            own[header.Groups[1].Value] = Regex.Matches(text, @"GetFormFromFile\(0x([0-9a-f]+),\s*BSC_Hall\.PluginName\(\)\)", Options).Select(m => Convert.ToUInt32(m.Groups[1].Value, 16)).ToList();
            lookups.AddRange(Regex.Matches(text, @"GetFormFromFile\(0x([0-9a-f]+),\s*""([^""]+)""\)", Options)
                .Select(m => (header.Groups[1].Value, new FormKey(ModKey.FromFileName(m.Groups[2].Value), Convert.ToUInt32(m.Groups[1].Value, 16)))));
        }
    }

    /// <summary>FormID of the only record that a script looks up in the main plugin.</summary>
    public uint LookedUp(string script) => own[script].Single();

    /// <summary>FormIDs that a script looks up in the main plugin; none for a script without source.</summary>
    public IReadOnlyList<uint> LookedUpBy(string script) => own.TryGetValue(script, out var ids) ? ids : [];

    /// <summary>FormIDs that some script looks up in the main plugin.</summary>
    public IReadOnlySet<uint> AllLookedUp => own.Values.SelectMany(ids => ids).ToHashSet();

    /// <summary>Value of a string property that the source gives, as <c>String Property Name = "value" AutoReadOnly</c>. Null when it gives none.</summary>
    public string Literal(string script, string property) =>
        literals.TryGetValue(script, out var values) && values.TryGetValue(property, out var value) ? value : null;

    /// <summary>Records that a script looks up by FormID in a plugin named in full: no compiler checks them.</summary>
    public IReadOnlyList<(string Script, FormKey Record)> Lookups => lookups;

    public bool Knows(string script) => properties.ContainsKey(script);

    /// <summary>The script and everything it extends, down to the native type.</summary>
    public IEnumerable<string> Line(string script)
    {
        while (!string.IsNullOrEmpty(script))
        {
            yield return script;
            parents.TryGetValue(script, out script);
        }
    }

    /// <summary>True when the script, or one it extends, has a handler for the event, in any state.</summary>
    public bool Handles(string script, string name) => Line(script).Where(Knows).Any(s => events[s].Contains(name));

    public bool Extends(string script, string type) => Line(script).Contains(type, StringComparer.OrdinalIgnoreCase);

    /// <summary>Type of every property, inherited ones included.</summary>
    public Dictionary<string, string> PropertiesOf(string script) =>
        Line(script).Where(Knows).SelectMany(s => properties[s]).ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
}
