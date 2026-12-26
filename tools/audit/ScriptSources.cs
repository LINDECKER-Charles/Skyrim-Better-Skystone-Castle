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
    readonly List<(string Script, FormKey Record, string Type)> optional = new();
    readonly Dictionary<string, List<uint>> own = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<(string Script, string Function), List<uint>> ownIn = new();
    readonly Dictionary<string, HashSet<string>> events = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Dictionary<string, string>> literals = new(StringComparer.OrdinalIgnoreCase);

    readonly HashSet<string> freezing = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="folder">scripts/Source of the repository, which has the sources of the plugins too.</param>
    public ScriptSources(string folder)
    {
        string plugins = Path.Combine(folder, "..", "..", "plugins"), measured = Path.Combine(folder, "..", "..", "tools", "works", "layouts", "collectibles");
        // Those that tools/works writes are ours from the day their mod was measured, before the text of the plugin is there.
        var written = Directory.Exists(measured) ? Directory.GetFiles(measured, "*.json").Select(f => "BetterSkystoneCastle-" + Path.GetFileNameWithoutExtension(f)) : [];
        Patches = Directory.Exists(plugins) ? Directory.GetDirectories(plugins).Select(Path.GetFileName).Concat(written).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        var names = new Dictionary<(string, string), string>();
        var named = new List<(string Script, string Owner, string Function, uint Id, string Type)>();
        var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.GetFiles(folder, "*.psc"))
        {
            var text = File.ReadAllText(file);
            var header = Regex.Match(text, @"^\s*scriptname\s+(\w+)(?:\s+extends\s+(\w+))?", Options);
            parents[header.Groups[1].Value] = header.Groups[2].Value;
            texts[header.Groups[1].Value] = text;
            properties[header.Groups[1].Value] = Regex.Matches(text, @"^\s*(\w+(?:\[\])?)\s+Property\s+(\w+)([^\r\n]*)", Options)
                .Where(m => !Regex.IsMatch(m.Groups[3].Value, "ReadOnly|Hidden", RegexOptions.IgnoreCase))
                .ToDictionary(m => m.Groups[2].Value, m => m.Groups[1].Value, StringComparer.OrdinalIgnoreCase);
            literals[header.Groups[1].Value] = Regex.Matches(text, @"^\s*String\s+Property\s+(\w+)\s*=\s*""([^""]*)""", Options)
                .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.OrdinalIgnoreCase);
            events[header.Groups[1].Value] = Regex.Matches(text, @"^\s*event\s+(\w+)", Options).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
            own[header.Groups[1].Value] = InMain(text);
            if (Regex.IsMatch(text, @"^[^;\r\n]*(?:\bBSC_Hall\.Freeze\(Self\)|(?<![\w.])SetMotionType\()", Options)) freezing.Add(header.Groups[1].Value);
            foreach (Match body in Regex.Matches(text, @"^[^;\r\n]*\bfunction\s+(\w+)\s*\([^\n]*\n(.*?)^\s*endfunction", Options | RegexOptions.Singleline))
                ownIn[Named(header.Groups[1].Value, body.Groups[1].Value)] = InMain(body.Groups[2].Value);
            lookups.AddRange(Regex.Matches(text, @"GetFormFromFile\(0x([0-9a-f]+),\s*""([^""]+)""\)", Options)
                .Select(m => (header.Groups[1].Value, new FormKey(ModKey.FromFileName(m.Groups[2].Value), Convert.ToUInt32(m.Groups[1].Value, 16)))));
            string script = header.Groups[1].Value;
            foreach (Match name in Regex.Matches(text, @"^\s*String\s+Function\s+(\w+)\(\)[^\r\n]*\s+Return\s+""([^""]+\.es[mpl])""", Options))
                names[Named(script, name.Groups[1].Value)] = name.Groups[2].Value;
            named.AddRange(Regex.Matches(text, @"GetFormFromFile\(0x([0-9a-f]+),\s*(?:(\w+)\.)?(\w+)\(\)\)(?:\s+as\s+(\w+))?", Options)
                .Select(m => (script, m.Groups[2].Success ? m.Groups[2].Value : script, m.Groups[3].Value, Convert.ToUInt32(m.Groups[1].Value, 16), m.Groups[4].Success ? m.Groups[4].Value : "Form")));
        }
        foreach (var (script, owner, function, id, type) in named)
            if (names.TryGetValue(Named(owner, function), out var plugin)) optional.Add((script, new FormKey(ModKey.FromFileName(plugin), id), type));

        NoneLists = CastleAudit.NoneLists.Find(texts);

        // BSC_Hall names the main plugin without naming itself.
        static List<uint> InMain(string text) => Regex.Matches(text, @"GetFormFromFile\(0x([0-9a-f]+),\s*(?:BSC_Hall\.)?PluginName\(\)\)", Options).Select(m => Convert.ToUInt32(m.Groups[1].Value, 16)).ToList();

        static (string, string) Named(string script, string function) => (script.ToLowerInvariant(), function.ToLowerInvariant());
    }

    /// <summary>Where a source writes None for an array (<see cref="CastleAudit.NoneLists"/>).</summary>
    public IReadOnlyList<NoneLists.Place> NoneLists { get; }

    /// <summary>Names of the plugins that the repository makes, whether the audit reads them or not. Null for scripts that are in no repository.</summary>
    public IReadOnlySet<string> Patches { get; }

    /// <summary>FormID of the only record that a script looks up in the main plugin.</summary>
    public uint LookedUp(string script) => own[script].Single();

    /// <summary>FormIDs that a script looks up in the main plugin; none for a script without source.</summary>
    public IReadOnlyList<uint> LookedUpBy(string script) => own.TryGetValue(script, out var ids) ? ids : [];

    /// <summary>FormIDs that one function of a script looks up in the main plugin; none for a function that is not in its source.</summary>
    public IReadOnlyList<uint> LookedUpIn(string script, string function) => ownIn.TryGetValue((script.ToLowerInvariant(), function.ToLowerInvariant()), out var ids) ? ids : [];

    /// <summary>FormIDs that some script looks up in the main plugin.</summary>
    public IReadOnlySet<uint> AllLookedUp => own.Values.SelectMany(ids => ids).ToHashSet();

    /// <summary>Value of a string property that the source gives, as <c>String Property Name = "value" AutoReadOnly</c>. Null when it gives none.</summary>
    public string Literal(string script, string property) =>
        literals.TryGetValue(script, out var values) && values.TryGetValue(property, out var value) ? value : null;

    /// <summary>Records that a script looks up by FormID in a plugin named in full: no compiler checks them.</summary>
    public IReadOnlyList<(string Script, FormKey Record)> Lookups => lookups;

    /// <summary>Records that a script looks up in a plugin named by a function, as <c>String Function Name() Return "Plugin.esp"</c>, with the type it
    /// takes them for: the ones of our main plugin, and of the mods it can do without.</summary>
    public IReadOnlyList<(string Script, FormKey Record, string Type)> OptionalLookups => optional;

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

    /// <summary>True when the script, or one it extends, holds its reference still: Havok then tells the save where it is.</summary>
    public bool Freezes(string script) => Line(script).Any(freezing.Contains);

    public bool Extends(string script, string type) => Line(script).Contains(type, StringComparer.OrdinalIgnoreCase);

    /// <summary>Type of every property, inherited ones included.</summary>
    public Dictionary<string, string> PropertiesOf(string script) =>
        Line(script).Where(Knows).SelectMany(s => properties[s]).ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
}
