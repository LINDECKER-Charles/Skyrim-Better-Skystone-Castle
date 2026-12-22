using Mutagen.Bethesda.Plugins;
using static CastleWorks.CastleDecor;

namespace CastleWorks;

/// <summary>What the version of 2026-12-22 put behind markers that a theme could turn off: the walls that a theme dressed again, the lights it relit, the
/// things it hid. A save made with it may hold any of them as hidden, for ever if nothing turned them on again. The list never changes: it says what that
/// version did, whatever the themes do now.</summary>
static class Delivered
{
    /// <summary><c>layouts/delivered.json</c>: <c>Shell@&lt;Zone&gt;</c>, <c>Lights@&lt;Zone&gt;</c> or <c>Hidden@&lt;Zone&gt;:&lt;FormKey&gt;</c>, and what followed its marker.
    /// Without the second copies of some walls, which the works write again.</summary>
    public static IReadOnlyDictionary<string, FormKey[]> Read() =>
        Layout.Read<Dictionary<string, string[]>>("delivered").ToDictionary(d => d.Key, d => d.Value.Select(r => FormKey.Factory(r)).ToArray(), StringComparer.Ordinal);

    public static (FixturePart Part, string Zone) Parse(string name)
    {
        int at = name.IndexOf('@'), end = name.IndexOf(':');
        return (Enum.Parse<FixturePart>(name[..at]), name[(at + 1)..(end < 0 ? name.Length : end)]);
    }
}
