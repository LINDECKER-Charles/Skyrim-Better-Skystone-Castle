using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Noggog;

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
    public const int Elements = 30;

    /// <summary>The first elements, whose keys and order are the ones that were delivered: they never change.</summary>
    public const int FirstDelivered = 20;

    /// <summary>The elements after <see cref="FirstDelivered"/>: the same keys, in the same order, in every theme.</summary>
    public static readonly string[] SharedElements =
        ["HallShell", "DiningShell", "ChambersShell", "ArmsShell", "UnderShell", "GroundsShell", "HallsShell", AtmosphereElement, "Courtyard", FacadeElement];

    /// <summary>The only element that gives an <see cref="Element.Atmosphere"/>.</summary>
    public const string AtmosphereElement = "Atmosphere";

    /// <summary>The only element that dresses the walls outside again: <see cref="Element.Facade"/>.</summary>
    public const string FacadeElement = "Skyline";

    /// <summary>Zones that another branch makes. While <c>zones.json</c> lacks one, what names it is left out with a note rather than refused.</summary>
    public static readonly string[] AwaitedZones = ["Courtyard", "Skyline", "DeepArmory"];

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
    /// <param name="Base">FormKey of a STAT, MSTT, LIGH, TREE or SOUN, or the path of a model under meshes, which becomes a static.</param>
    /// <param name="At">Cell coordinates; for a sample, relative to the origin of its stand.</param>
    /// <param name="Turn">Degrees about each axis; for a sample, added to the stand's.</param>
    /// <param name="Radius">Lights only: added to the radius of the base.</param>
    /// <param name="Cell">EditorID of the cell of a piece of an element. None for a sample or a piece of dressing.</param>
    /// <param name="Patch">Mod of the optional patch that holds it. None in this delivery.</param>
    /// <param name="Zone">Instead of <paramref name="Cell"/>: the zone where it stands. Needed outside, where <paramref name="At"/> is in the
    /// coordinates of the world.</param>
    /// <param name="Moves">For a model given by its path that has an animation, a gear or a flag: a movable static, which plays it, instead of a static.</param>
    public record Piece(string Key, string Base, float[] At, float[] Turn = null, float Scale = 1, float? Radius = null, string Cell = null, string Patch = null, string Zone = null,
        bool Moves = false)
    {
        public Layout.Piece ToLayout() => new(Key, Base, At, Turn, Scale, Radius, Moves);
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

    /// <summary>What takes the place of one texture of a shell. In a file, a text gives the diffuse alone, and null keeps the texture as it is.</summary>
    /// <param name="Diffuse">Path under textures.</param>
    /// <param name="Normal">By default the diffuse's own, <c>&lt;name&gt;_n.dds</c>.</param>
    /// <param name="Environment">Cube map, for a shape that has a reflecting shader. By default, the one the shape has.</param>
    /// <param name="Mask">Where it reflects. By default the diffuse's own, <c>&lt;name&gt;_m.dds</c>, when there is one.</param>
    /// <param name="Glow">For a shape that has a glowing shader.</param>
    [JsonConverter(typeof(SkinConverter))]
    public record Skin(string Diffuse, string Normal = null, string Environment = null, string Mask = null, string Glow = null);

    /// <summary>Replays the architecture of zones with other textures: copies of the same models, at the same places.</summary>
    /// <param name="Zones">Zone expressions.</param>
    /// <param name="Palettes">Names among the theme's palettes. The first one that says something of a texture decides.</param>
    /// <param name="Note">For the authors: lights, shaders. Never written in the plugin.</param>
    /// <param name="Above">Only the walls whose origin lies at this height of the cell, or higher.</param>
    /// <param name="Below">Only the walls whose origin lies under this height of the cell.</param>
    /// <param name="Box">Only the walls whose origin lies in this box of the cell, <c>[x0, y0, z0, x1, y1, z1]</c>, from inclusive to exclusive.</param>
    /// <remarks>An element may have several rules for a zone: the first one whose limits hold a wall dresses it, and the one without limits, wherever
    /// it stands, takes the rest. What no rule holds keeps its look.</remarks>
    public record ReshellRule(string[] Zones, string[] Palettes, string Note = null, float? Above = null, float? Below = null, float[] Box = null)
    {
        public bool IsLimited => Above != null || Below != null || Box != null;

        public bool Holds(P3Float at) => at.Z >= (Above ?? float.MinValue) && at.Z < (Below ?? float.MaxValue)
            && (Box == null || (at.X >= Box[0] && at.X < Box[3] && at.Y >= Box[1] && at.Y < Box[4] && at.Z >= Box[2] && at.Z < Box[5]));
    }

    /// <summary>Dresses the walls of the castle again as they are seen from outside, all of them at once: a part alone would show a seam on every tower.
    /// Left out, with a note, when <see cref="Exterior.DressesWalls"/> is off.</summary>
    /// <param name="Palettes">As in <see cref="ReshellRule"/>.</param>
    /// <param name="Note">For the authors.</param>
    public record FacadeRule(string[] Palettes, string Note = null);

    /// <summary>The air of the cells of some zones. Fog and light belong to a whole cell: the zones of one rule cover every themed zone of each of
    /// their cells.</summary>
    /// <param name="Zones">Zone expressions.</param>
    /// <param name="Template">FormKey of a LGTM.</param>
    /// <param name="Note">For the authors.</param>
    public record AirRule(string[] Zones, Fog Fog = null, string Template = null, string Note = null);

    /// <param name="Near">Distance at which it starts.</param>
    /// <param name="Far">Distance at which it is whole.</param>
    /// <param name="Color">Red, green and blue, 0 to 255.</param>
    /// <param name="FarColor">The same as <paramref name="Color"/> by default.</param>
    /// <param name="Power">Above 1, it gathers in the distance.</param>
    public record Fog(float Near, float Far, int[] Color, int[] FarColor = null, float Power = 1);

    /// <summary>One purchase of a theme.</summary>
    /// <param name="Key">Never changes once delivered: a renamed key gets new FormIDs, and saves lose the element.</param>
    /// <param name="Title">Also the name of its ledger, shown at the crosshair.</param>
    /// <param name="Castle">Selectors of the castle's groups it shows: <c>&lt;Kind&gt;[.&lt;Style&gt;]@&lt;Zone|Cell|*|#Set&gt;</c>.</param>
    /// <param name="Except">Zones that <paramref name="Castle"/>, <paramref name="Restyle"/> and the derived fixtures leave out.</param>
    /// <param name="Replaces">Fixtures it hides beyond those the writer derives: <c>Fixture@Z</c>, <c>Fixture.Built@Z</c>, <c>Fixture.Common@Z</c>.</param>
    /// <param name="Sample">Shown on its stand of the showroom.</param>
    /// <param name="Pending">What is still missing. No delivered file has one.</param>
    /// <param name="Reshell">The architecture it dresses again.</param>
    /// <param name="Hides">References of the bare castle that go while it shows, by FormKey: a fire that it replaces, an emblem. Never what somebody uses,
    /// takes, walks on or looks for.</param>
    /// <param name="Atmosphere">Fog and light of the cells, for the element <see cref="AtmosphereElement"/> only.</param>
    /// <param name="Facade">The walls outside, for the element <see cref="FacadeElement"/> only.</param>
    public record Element(string Key, string Title, int Price, string Text, string[] Castle = null, string[] Except = null, string[] Replaces = null,
        RestyleRule[] Restyle = null, RelightRule[] Relight = null, Piece[] Pieces = null, Piece[] Sample = null, string Pending = null, ReshellRule[] Reshell = null,
        AirRule[] Atmosphere = null, string[] Hides = null, FacadeRule Facade = null);

    /// <param name="Key">Goes into EditorIDs and names the FormID file. Never changes once delivered.</param>
    /// <param name="Number">1 to <see cref="Count"/>: the value of <c>BSC_DecorTheme</c>, the order of the selector and of the menu pages, and the
    /// FormID block. Never changes.</param>
    /// <param name="Elements">In the order of the stands and of the menu.</param>
    /// <param name="Dressing">Pieces in <c>BSC_Showroom</c>, in cell coordinates, while the theme is on show.</param>
    /// <param name="Palettes">By name, then by family of models, then by texture: what takes its place. A family is the path of a model under
    /// meshes, where <c>*</c> stands for any text; the longest one that matches a model decides. A texture is the name of a diffuse, without folder
    /// nor <c>.dds</c>, or <c>*</c> for all those not named.</param>
    public record Theme(string Key, int Number, string Title, string Text, Element[] Elements, Piece[] Dressing = null,
        Dictionary<string, Dictionary<string, Dictionary<string, Skin>>> Palettes = null);

    /// <summary>Every theme file, in the order of their numbers.</summary>
    public static IReadOnlyList<Theme> ReadAll()
    {
        var themes = Layout.ReadAll(Folder, Parse).OrderBy(t => t.Number).ToList();
        if (themes.GroupBy(t => t.Number).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidOperationException($"themes {string.Join(" and ", twice.Select(t => t.Key))} have the same number");
        if (themes.GroupBy(t => t.Title).FirstOrDefault(g => g.Count() > 1) is { } same) throw new InvalidOperationException($"themes {string.Join(" and ", same.Select(t => t.Key))} have the same title");
        return themes;
    }

    /// <summary>What a theme file could say until 2026-12-22, and no longer: the player wants the castle of Lazz under the themes, which only add to it.</summary>
    static readonly string[] Retired = ["reshell", "facade", "palettes"];

    public static Theme Parse(Stream json)
    {
        using var reader = new StreamReader(json);
        return Parse(reader.ReadToEnd());
    }

    public static Theme Parse(string json)
    {
        using (var file = JsonDocument.Parse(json)) RefuseRetired(file.RootElement);
        return Checked(JsonSerializer.Deserialize<Theme>(json, Options));
    }

    static void RefuseRetired(JsonElement theme)
    {
        if (theme.ValueKind != JsonValueKind.Object) return;
        var elements = theme.TryGetProperty("elements", out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object) : [];
        var found = elements.Prepend(theme).SelectMany(part => Retired.Where(name => part.TryGetProperty(name, out _)).Select(name => $"{NameOf(part)}: \"{name}\"")).ToList();
        Require(found.Count == 0, $"the walls, floors, ceilings and the outside of the castle keep their own look: a theme adds pieces and changes no texture. Take out {string.Join(", ", found)}");

        static string NameOf(JsonElement part) => part.TryGetProperty("key", out var key) ? key.ToString() : "?";
    }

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
        var palettes = Checked(theme.Palettes ?? [], at);
        foreach (var element in elements)
            foreach (string name in element.Reshell.SelectMany(r => r.Palettes).Concat(element.Facade?.Palettes ?? []))
                Require(palettes.ContainsKey(name), $"{at}, element {element.Key}: there is no palette {name}");
        return theme with { Elements = elements, Dressing = dressing, Palettes = palettes };
    }

    static Dictionary<string, Dictionary<string, Dictionary<string, Skin>>> Checked(Dictionary<string, Dictionary<string, Dictionary<string, Skin>>> palettes, string theme)
    {
        foreach (var (name, families) in palettes)
        {
            string at = $"{theme}, palette {name}";
            Require(ElementKey.IsMatch(name), $"{theme}: \"{name}\" is not a palette name");
            Require(families is { Count: > 0 }, $"{at}: no family of models");
            foreach (var (family, skins) in families)
            {
                Require(family.Trim().Length > 0 && !family.Contains('/') && skins is { Count: > 0 }, $"{at}: \"{family}\" needs a path with backslashes, and textures");
                foreach (var (old, skin) in skins)
                {
                    Require(old.Trim().Length > 0 && !old.Contains('\\') && !old.Contains('/') && !old.EndsWith(Dds, StringComparison.OrdinalIgnoreCase),
                        $"{at}, {family}: \"{old}\" is not the name of a texture, without folder nor {Dds}");
                    foreach (string path in skin == null ? [] : new[] { skin.Diffuse, skin.Normal, skin.Environment, skin.Mask, skin.Glow })
                        Require(path == null ? path != skin.Diffuse : IsTexture(path), $"{at}, {family}: \"{path}\" is not the path of a texture under textures, with backslashes and {Dds}");
                }
            }
        }
        return palettes;
    }

    const string Dds = ".dds";

    static bool IsTexture(string path) => path.EndsWith(Dds, StringComparison.OrdinalIgnoreCase) && path.Contains('\\') && !path.Contains('/')
        && !path.StartsWith(@"textures\", StringComparison.OrdinalIgnoreCase);

    static Element Checked(Element element, string theme)
    {
        string at = $"{theme}, element {element.Key}";
        Require(ElementKey.IsMatch(element.Key ?? ""), $"{theme}: \"{element.Key}\" is not an element key");
        Require(!string.IsNullOrWhiteSpace(element.Title) && !string.IsNullOrWhiteSpace(element.Text), $"{at}: a title and a text are needed");
        Require(element.Price > 0, $"{at}: no price");
        Require(element.Pending == null || element.Pending.Trim().Length > 0, $"{at}: an empty pending");
        foreach (var list in new[] { element.Castle, element.Except, element.Replaces, element.Hides })
            Require(list == null || list.All(s => !string.IsNullOrWhiteSpace(s)), $"{at}: an empty selector");
        foreach (var rule in element.Restyle ?? [])
            Require(!string.IsNullOrWhiteSpace(rule.Kind) && !string.IsNullOrWhiteSpace(rule.Zones) && rule.Families is { Length: > 0 }
                && (rule.Offset == null || rule.Offset.Length == 3) && (rule.Turn == null || rule.Turn.Length == 3), $"{at}: a restyle needs a kind, zones and families");
        foreach (var rule in element.Relight ?? [])
            Require(!string.IsNullOrWhiteSpace(rule.To) && (rule.Refs is { Length: > 0 }) != (rule.Base != null || rule.Zones != null)
                && (rule.Refs != null || (rule.Base != null && rule.Zones != null)), $"{at}: a relight needs \"to\", and either \"base\" with \"zones\" or \"refs\"");
        foreach (var rule in element.Reshell ?? [])
        {
            Require(AreNamed(rule.Zones) && AreNamed(rule.Palettes), $"{at}: a reshell needs zones and palettes");
            Require((rule.Above ?? float.MinValue) < (rule.Below ?? float.MaxValue), $"{at}: a reshell above {rule.Above} and below {rule.Below} holds nothing");
            Require(rule.Box == null || (rule.Box.Length == 6 && rule.Box[0] < rule.Box[3] && rule.Box[1] < rule.Box[4] && rule.Box[2] < rule.Box[5]),
                $"{at}: the box of a reshell is [x0, y0, z0, x1, y1, z1], the lower corner first");
        }
        Require(element.Facade == null || (element.Key == FacadeElement && AreNamed(element.Facade.Palettes)), $"{at}: only the element {FacadeElement} has a facade, with palettes");
        Require(element.Atmosphere == null || element.Key == AtmosphereElement, $"{at}: only the element {AtmosphereElement} gives an atmosphere");
        foreach (var rule in element.Atmosphere ?? [])
        {
            Require(AreNamed(rule.Zones) && (rule.Fog != null || rule.Template != null), $"{at}: an atmosphere needs zones, and a fog or a template");
            Require(rule.Fog == null || (rule.Fog.Near >= 0 && rule.Fog.Far > rule.Fog.Near && rule.Fog.Power > 0 && IsColor(rule.Fog.Color) && (rule.Fog.FarColor == null || IsColor(rule.Fog.FarColor))),
                $"{at}: a fog needs \"near\" from 0, \"far\" beyond it, a power above 0, and colours [red, green, blue] from 0 to 255");
        }
        return element with
        {
            Hides = element.Hides ?? [], Reshell = element.Reshell ?? [], Atmosphere = element.Atmosphere ?? [],
            Castle = element.Castle ?? [], Except = element.Except ?? [], Replaces = element.Replaces ?? [], Restyle = element.Restyle ?? [],
            Relight = element.Relight ?? [], Pieces = Pieces(element.Pieces, at, true), Sample = Pieces(element.Sample, $"{at}, sample", false),
        };
    }

    static Piece[] Pieces(Piece[] pieces, string at, bool inCell)
    {
        pieces ??= [];
        foreach (var piece in pieces)
            Require(!string.IsNullOrWhiteSpace(piece.Key) && !string.IsNullOrWhiteSpace(piece.Base) && piece.At is { Length: 3 } && (piece.Turn == null || piece.Turn.Length == 3)
                && piece.Scale > 0 && (inCell ? piece.Cell != null ^ piece.Zone != null : piece.Cell == null && piece.Zone == null),
                $"{at}: piece {piece.Key} needs a key, a base, \"at\" [x, y, z], \"turn\" of 3 when given, a scale above 0, and {(inCell ? "a cell or a zone" : "no cell")}");
        foreach (var piece in pieces.Where(p => p.Moves)) Require(PluginBuilder.IsMesh(piece.Base), $"{at}: piece {piece.Key} \"moves\", which is for a model given by its path: a record of the game is what it is");
        Unique(pieces.Select(p => p.Key), $"{at}: two pieces are keyed");
        return pieces;
    }

    static bool AreNamed(string[] names) => names is { Length: > 0 } && names.All(n => !string.IsNullOrWhiteSpace(n));

    static bool IsColor(int[] color) => color is { Length: 3 } && color.All(c => c is >= 0 and <= 255);

    static void Unique(IEnumerable<string> values, string problem)
    {
        if (values.GroupBy(v => v, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidOperationException($"{problem} {twice.Key}");
    }

    static void Require(bool condition, string problem)
    {
        if (!condition) throw new InvalidOperationException(problem);
    }

    /// <summary>Reads a <see cref="Skin"/> given as the path of its diffuse alone, or whole.</summary>
    sealed class SkinConverter : JsonConverter<Skin>
    {
        /// Same fields, without the converter.
        sealed record Whole(string Diffuse, string Normal = null, string Environment = null, string Mask = null, string Glow = null);

        public override Skin Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String) return new(reader.GetString());
            var whole = JsonSerializer.Deserialize<Whole>(ref reader, options);
            return new(whole.Diffuse, whole.Normal, whole.Environment, whole.Mask, whole.Glow);
        }

        public override void Write(Utf8JsonWriter writer, Skin value, JsonSerializerOptions options) => throw new NotSupportedException();
    }
}
