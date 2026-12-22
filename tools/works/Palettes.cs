using System.Text.RegularExpressions;

namespace CastleWorks;

/// <summary>What takes the place of a texture on a model, by the palettes of a theme: see <see cref="Themes.Theme.Palettes"/>.</summary>
static class Palettes
{
    /// <summary>A family names every texture that it does not name one by one.</summary>
    public const string Any = "*";

    /// <summary>The first palette that says something of the texture decides. In a palette, the longest family that matches the model and names the
    /// texture; only when none names it, the longest one that speaks of any texture.</summary>
    /// <param name="palettes">Palettes of the theme, in the order of the rule.</param>
    /// <param name="model">As the keys of <see cref="Shells.Models"/>.</param>
    /// <param name="texture">Name of the diffuse, without folder nor extension.</param>
    /// <returns>Null when the shape keeps its texture: a palette says so, or none says anything.</returns>
    public static Themes.Skin Find(IEnumerable<Dictionary<string, Dictionary<string, Themes.Skin>>> palettes, string model, string texture)
    {
        foreach (var palette in palettes)
        {
            var families = palette.Where(f => Matches(f.Key, model)).OrderByDescending(f => f.Key.Length).ThenBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Value).ToList();
            foreach (string name in new[] { texture, Any })
                foreach (var family in families)
                    if (family.FirstOrDefault(s => s.Key.Equals(name, StringComparison.OrdinalIgnoreCase)) is { Key: not null } found) return found.Value;
        }
        return null;
    }

    /// <param name="family">Path under meshes, where <c>*</c> stands for any text.</param>
    public static bool Matches(string family, string model) =>
        Regex.IsMatch(model, "^" + Regex.Escape(family).Replace(@"\*", ".*") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
