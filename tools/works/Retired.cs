using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>The FormIDs of what is gone since the version of 2026-12-22: the walls in the textures of a theme, and the pedestals of the collections in them.
/// A save holds many of them as disabled, by number: whatever took one would be hidden in that save from the start, for ever.</summary>
/// <remarks>In the main plugin, <see cref="FormKeyStore"/> never gives a number twice, as its files keep the keys that nothing writes any more. A patch has
/// no such file: its next FormID is past them, which <c>tools/build.ps1</c> sees to. The audit refuses any record that has one of them.</remarks>
static class Retired
{
    /// <summary><c>layouts/retired.json</c>: by plugin, numbers and ranges of numbers.</summary>
    public static IReadOnlyDictionary<ModKey, IReadOnlySet<uint>> Read() => Layout.Read<Dictionary<string, string>>("retired").ToDictionary(p => ModKey.FromFileName(p.Key), p => Parse(p.Value));

    public static IReadOnlySet<uint> Parse(string ranges)
    {
        var numbers = new HashSet<uint>();
        foreach (string range in ranges.Split(' '))
        {
            var ends = range.Split('-').Select(e => Convert.ToUInt32(e, 16)).ToArray();
            for (uint id = ends[0]; id <= ends[^1]; id++) numbers.Add(id);
        }
        return numbers;
    }
}
