using System.Text.RegularExpressions;

namespace CastleAudit;

/// <summary>Papyrus sources: which script extends which, and the properties each one can be given.</summary>
sealed class ScriptSources
{
    const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Multiline;

    readonly Dictionary<string, string> parents = new(StringComparer.OrdinalIgnoreCase);
    readonly string folder;
    readonly Dictionary<string, Dictionary<string, string>> properties = new(StringComparer.OrdinalIgnoreCase);

    public ScriptSources(string folder)
    {
        this.folder = folder;
        foreach (var file in Directory.GetFiles(folder, "*.psc"))
        {
            var text = File.ReadAllText(file);
            var header = Regex.Match(text, @"^\s*scriptname\s+(\w+)(?:\s+extends\s+(\w+))?", Options);
            parents[header.Groups[1].Value] = header.Groups[2].Value;
            properties[header.Groups[1].Value] = Regex.Matches(text, @"^\s*(\w+(?:\[\])?)\s+Property\s+(\w+)([^\r\n]*)", Options)
                .Where(m => !Regex.IsMatch(m.Groups[3].Value, "ReadOnly|Hidden", RegexOptions.IgnoreCase))
                .ToDictionary(m => m.Groups[2].Value, m => m.Groups[1].Value, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>First FormID that a script looks up in a plugin.</summary>
    public uint LookedUp(string script) =>
        Convert.ToUInt32(Regex.Match(File.ReadAllText(Path.Combine(folder, script + ".psc")), @"GetFormFromFile\(0x([0-9A-F]+)", Options).Groups[1].Value, 16);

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

    public bool Extends(string script, string type) => Line(script).Contains(type, StringComparer.OrdinalIgnoreCase);

    /// <summary>Type of every property, inherited ones included.</summary>
    public Dictionary<string, string> PropertiesOf(string script) =>
        Line(script).Where(Knows).SelectMany(s => properties[s]).ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
}
