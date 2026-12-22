using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CastleWorks;

/// <summary>The decoration themes, one file each in <c>tools/works/layouts/themes/&lt;Key&gt;.json</c>: what each element brings into the castle,
/// what it shows of the castle's own decoration, and what it hides. This reader checks the shape of a file only: the writer of the themes
/// refuses what does not fit the castle.</summary>
static class Themes
{
    /// <summary>The controller, <c>BSC_DecorThemesRef</c>. Its script finds it by this FormID: <c>BSC_DecorThemes.Get()</c> holds the literal, and
    /// the checks compare them. Ask for it with <see cref="FormKeyStore.Fixed"/>.</summary>
    public const string ControllerKey = "ref:DecorThemes";

    /// <inheritdoc cref="ControllerKey"/>
    public const uint ControllerId = FormKeyStore.LookedUp + 1;

    /// <summary>Number of themes: each has its FormID block.</summary>
    public const int Count = FormKeyStore.MaxThemes;

    /// <summary>Elements of a theme, and stands of the showroom.</summary>
    public const int Elements = 20;

    public const int LowestPrice = 250, HighestPrice = 20000, PriceStep = 50;

    /// <summary>Largest gap between the total price of a theme and the mean of the three.</summary>
    public const double TotalSpread = .1;

    /// <summary>Most pieces of a theme that dress the showroom.</summary>
    public const int MostDressing = 40;

    /// <summary>Folder of the theme files among the layouts.</summary>
    public const string Folder = "themes";

    static readonly Regex ThemeKey = new("^[A-Z][A-Za-z]+$", RegexOptions.CultureInvariant), ElementKey = new("^[A-Z][A-Za-z0-9]+$", RegexOptions.CultureInvariant);

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Disallow,
    };

    /// <summary>A reference that a theme places.</summary>
    /// <param name="Key">Unique in its element, or in the dressing: it gives the FormID.</param>
    /// <param name="Base">FormKey of a STAT, MSTT, LIGH or TREE, or the path of a model under meshes, which becomes a static.</param>
    /// <param name="At">Cell coordinates; for a sample, relative to the origin of its stand.</param>
    /// <param name="Turn">Degrees about each axis; for a sample, added to the stand's.</param>
    /// <param name="Radius">Lights only: added to the radius of the base.</param>
    /// <param name="Cell">EditorID of the cell of a piece of an element. None for a sample or a piece of dressing.</param>
    /// <param name="Patch">Mod of the optional patch that holds it. None in this delivery.</param>
    public record Piece(string Key, string Base, float[] At, float[] Turn = null, float Scale = 1, float? Radius = null, string Cell = null, string Patch = null)
    {
        public Layout.Piece ToLayout() => new(Key, Base, At, Turn, Scale, Radius);
    }

    /// <summary>A new base for the castle's own family pieces of one kind, standing where they stand.</summary>
    /// <param name="Zones">Zone expression: a zone, a cell, <c>*</c> or <c>#Set</c>.</param>
    /// <param name="Families">One entry per family of the kind, in its order: bases taking turns, or null for no copy at all.</param>
    /// <param name="Scale">Multiplies the ratio of the heights.</param>
    /// <param name="Lift">Added to z.</param>
    /// <param name="Offset">x, y, z in the frame of the original.</param>
    /// <param name="Turn">Degrees, added to the original's rotation.</param>
    /// <param name="Heights">Height of a new base, for the ratio of the heights.</param>
    public record RestyleRule(string Kind, string Zones, string[][] Families, float? Scale = null, float? Lift = null, float[] Offset = null, float[] Turn = null,
        Dictionary<string, float> Heights = null);

    /// <summary>A copy of a new light at the place of each of the castle's lights that it matches: by <paramref name="Base"/> in
    /// <paramref name="Zones"/>, or by <paramref name="Refs"/>.</summary>
    /// <param name="To">The new LIGH, or <c>same</c> for the original's base.</param>
    /// <param name="Radius">Added to the radius of the new base.</param>
    public record RelightRule(string To, string Base = null, string Zones = null, string[] Refs = null, float? Radius = null, float? Fade = null)
    {
        public const string Same = "same";
    }

    /// <summary>One purchase of a theme.</summary>
    /// <param name="Key">Never changes once delivered: a renamed key gets new FormIDs, and saves lose the element.</param>
    /// <param name="Title">Also the name of its ledger, shown at the crosshair.</param>
    /// <param name="Castle">Selectors of the castle's groups it shows: <c>&lt;Kind&gt;[.&lt;Style&gt;]@&lt;Zone|Cell|*|#Set&gt;</c>.</param>
    /// <param name="Except">Zones that <paramref name="Castle"/>, <paramref name="Restyle"/> and the derived fixtures leave out.</param>
    /// <param name="Replaces">Fixtures it hides beyond those the writer derives: <c>Fixture@Z</c>, <c>Fixture.Built@Z</c>, <c>Fixture.Common@Z</c>.</param>
    /// <param name="Sample">Shown on its stand of the showroom.</param>
    /// <param name="Pending">What is still missing. No delivered file has one.</param>
    public record Element(string Key, string Title, int Price, string Text, string[] Castle = null, string[] Except = null, string[] Replaces = null,
        RestyleRule[] Restyle = null, RelightRule[] Relight = null, Piece[] Pieces = null, Piece[] Sample = null, string Pending = null);

    /// <param name="Key">Goes into EditorIDs and names the FormID file. Never changes once delivered.</param>
    /// <param name="Number">1 to <see cref="Count"/>: the value of <c>BSC_DecorTheme</c>, the order of the selector and of the menu pages, and the
    /// FormID block. Never changes.</param>
    /// <param name="Elements">In the order of the stands and of the menu.</param>
    /// <param name="Dressing">Pieces in <c>BSC_Showroom</c>, in cell coordinates, while the theme is on show.</param>
    public record Theme(string Key, int Number, string Title, string Text, Element[] Elements, Piece[] Dressing = null);

    /// <summary>Every theme file, in the order of their numbers.</summary>
    public static IReadOnlyList<Theme> ReadAll()
    {
        var themes = Layout.ReadAll(Folder, Parse).OrderBy(t => t.Number).ToList();
        if (themes.GroupBy(t => t.Number).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidOperationException($"themes {string.Join(" and ", twice.Select(t => t.Key))} have the same number");
        if (themes.GroupBy(t => t.Title).FirstOrDefault(g => g.Count() > 1) is { } same) throw new InvalidOperationException($"themes {string.Join(" and ", same.Select(t => t.Key))} have the same title");
        return themes;
    }

    public static Theme Parse(Stream json) => Checked(JsonSerializer.Deserialize<Theme>(json, Options));

    public static Theme Parse(string json) => Checked(JsonSerializer.Deserialize<Theme>(json, Options));

    /// <summary>Fills the lists a file leaves out with empty ones, and refuses a file of the wrong shape.</summary>
    static Theme Checked(Theme theme)
    {
        if (theme == null) throw new InvalidOperationException("a theme file is empty");
        string at = $"theme {theme.Key}";
        Require(ThemeKey.IsMatch(theme.Key ?? ""), $"\"{theme.Key}\" is not a theme key");
        Require(theme.Number is >= 1 and <= Count, $"{at}: number {theme.Number} is not 1 to {Count}");
        Require(!string.IsNullOrWhiteSpace(theme.Title) && !string.IsNullOrWhiteSpace(theme.Text), $"{at}: a title and a text are needed");
        Require(theme.Elements != null, $"{at}: no elements");
        var elements = theme.Elements.Select(e => Checked(e, at)).ToArray();
        Unique(elements.Select(e => e.Key), $"{at}: two elements are keyed");
        Unique(elements.Select(e => e.Title), $"{at}: two elements are titled");
        var dressing = Pieces(theme.Dressing, $"{at}, dressing", false);
        return theme with { Elements = elements, Dressing = dressing };
    }

    static Element Checked(Element element, string theme)
    {
        string at = $"{theme}, element {element.Key}";
        Require(ElementKey.IsMatch(element.Key ?? ""), $"{theme}: \"{element.Key}\" is not an element key");
        Require(!string.IsNullOrWhiteSpace(element.Title) && !string.IsNullOrWhiteSpace(element.Text), $"{at}: a title and a text are needed");
        Require(element.Price > 0, $"{at}: no price");
        Require(element.Pending == null || element.Pending.Trim().Length > 0, $"{at}: an empty pending");
        foreach (var list in new[] { element.Castle, element.Except, element.Replaces })
            Require(list == null || list.All(s => !string.IsNullOrWhiteSpace(s)), $"{at}: an empty selector");
        foreach (var rule in element.Restyle ?? [])
            Require(!string.IsNullOrWhiteSpace(rule.Kind) && !string.IsNullOrWhiteSpace(rule.Zones) && rule.Families is { Length: > 0 }
                && (rule.Offset == null || rule.Offset.Length == 3) && (rule.Turn == null || rule.Turn.Length == 3), $"{at}: a restyle needs a kind, zones and families");
        foreach (var rule in element.Relight ?? [])
            Require(!string.IsNullOrWhiteSpace(rule.To) && (rule.Refs is { Length: > 0 }) != (rule.Base != null || rule.Zones != null)
                && (rule.Refs != null || (rule.Base != null && rule.Zones != null)), $"{at}: a relight needs \"to\", and either \"base\" with \"zones\" or \"refs\"");
        return element with
        {
            Castle = element.Castle ?? [], Except = element.Except ?? [], Replaces = element.Replaces ?? [], Restyle = element.Restyle ?? [],
            Relight = element.Relight ?? [], Pieces = Pieces(element.Pieces, at, true), Sample = Pieces(element.Sample, $"{at}, sample", false),
        };
    }

    static Piece[] Pieces(Piece[] pieces, string at, bool inCell)
    {
        pieces ??= [];
        foreach (var piece in pieces)
            Require(!string.IsNullOrWhiteSpace(piece.Key) && !string.IsNullOrWhiteSpace(piece.Base) && piece.At is { Length: 3 } && (piece.Turn == null || piece.Turn.Length == 3)
                && piece.Scale > 0 && (piece.Cell != null) == inCell, $"{at}: piece {piece.Key} needs a key, a base, \"at\" [x, y, z], \"turn\" of 3 when given, a scale above 0, and {(inCell ? "a cell" : "no cell")}");
        Unique(pieces.Select(p => p.Key), $"{at}: two pieces are keyed");
        return pieces;
    }

    static void Unique(IEnumerable<string> values, string problem)
    {
        if (values.GroupBy(v => v, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidOperationException($"{problem} {twice.Key}");
    }

    static void Require(bool condition, string problem)
    {
        if (!condition) throw new InvalidOperationException(problem);
    }
}
