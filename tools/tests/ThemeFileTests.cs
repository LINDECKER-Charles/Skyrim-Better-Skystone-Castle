using System.Text.Json;
using CastleWorks;
using Mutagen.Bethesda.Plugins;

namespace CastleTests;

/// <summary>The three theme files: their shape, their catalogue, and the selectors they name.</summary>
public class ThemeFileTests
{
    static readonly IReadOnlyList<Themes.Theme> All = Themes.ReadAll();
    static readonly Zones Zones = Layout.Zones();

    [Fact]
    public void Three_themes_in_the_order_of_their_numbers()
    {
        Assert.Equal(new[] { ("Hunters", 1, "Hall of the Dragon Hunters"), ("Imperial", 2, "Imperial Court"), ("Dwemer", 3, "Dwemer Arcanum") },
            All.Select(t => (t.Key, t.Number, t.Title)));
        Assert.Equal(Themes.Count, All.Count);
    }

    [Fact]
    public void Each_theme_has_twenty_elements() => Assert.All(All, t => Assert.Equal(Themes.Elements, t.Elements.Length));

    [Fact]
    public void Prices_and_totals_keep_to_the_rules()
    {
        Assert.All(All.SelectMany(t => t.Elements), e => Assert.True(e.Price is >= Themes.LowestPrice and <= Themes.HighestPrice && e.Price % Themes.PriceStep == 0, $"{e.Key} {e.Price}"));
        var totals = All.Select(t => t.Elements.Sum(e => e.Price)).ToList();
        Assert.Equal(new[] { 62500, 61000, 62500 }, totals);
        double mean = totals.Average();
        Assert.All(totals, total => Assert.InRange(Math.Abs(total - mean) / mean, 0, Themes.TotalSpread));
    }

    /// <summary>Stubs: the content lanes fill pieces, samples and dressing, and take each pending note away as they do.</summary>
    [Fact]
    public void Until_the_content_is_in_every_element_says_what_it_lacks() =>
        Assert.All(All.SelectMany(t => t.Elements), e => Assert.True(e.Pending != null || (e.Sample.Length > 0), $"{e.Key} has neither a sample nor a pending note"));

    [Fact]
    public void Every_selector_names_a_kind_a_style_and_zones_that_exist()
    {
        foreach (var element in All.SelectMany(t => t.Elements))
        {
            foreach (var text in element.Castle)
            {
                var selector = CastleDecor.Selector.Parse(text);
                Assert.False(selector.IsFixture, $"{element.Key}: {text} is a fixture, which goes in replaces");
                Assert.NotEmpty(Zones.Expand(selector.Zones));
            }
            foreach (var text in element.Replaces)
            {
                var selector = CastleDecor.Selector.Parse(text);
                Assert.True(selector.IsFixture, $"{element.Key}: {text} is not a fixture");
                Assert.NotEmpty(Zones.Expand(selector.Zones));
            }
            Assert.All(element.Except, zone => Assert.True(Zones.Contains(zone), $"{element.Key}: no zone {zone}"));
        }
    }

    [Fact]
    public void Every_restyle_and_relight_names_what_exists()
    {
        foreach (var element in All.SelectMany(t => t.Elements))
        {
            foreach (var rule in element.Restyle)
            {
                var kind = CastleDecor.ByKey(rule.Kind);
                Assert.Equal(kind.Families.Length, rule.Families.Length);
                Assert.All(rule.Families.Where(f => f != null).SelectMany(f => f).Concat(rule.Heights?.Keys ?? Enumerable.Empty<string>()), b => FormKey.Factory(b));
                Assert.NotEmpty(Zones.Expand(rule.Zones));
            }
            foreach (var rule in element.Relight)
            {
                if (rule.To != Themes.RelightRule.Same) _ = FormKey.Factory(rule.To);
                if (rule.Base != null) _ = FormKey.Factory(rule.Base);
                if (rule.Zones != null) Assert.NotEmpty(Zones.Expand(rule.Zones));
                Assert.All(rule.Refs ?? [], r => FormKey.Factory(r));
            }
        }
    }

    [Fact]
    public void The_controller_is_found_by_the_next_number_that_scripts_look_up()
    {
        Assert.Equal(0x0F0001u, Themes.ControllerId);
        Assert.True(Themes.ControllerId > TableServiceWriter.QuestId);
        var ids = JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(Path.Combine(Repository.Tools, "works", "formkeys.json")));
        Assert.DoesNotContain(ids, p => p.Value == Themes.ControllerId && p.Key != Themes.ControllerKey);
    }

    /// <summary>The controller script looks its record up by number: once it exists, its number is the controller's. check-repo then checks that
    /// the plugin holds a record there.</summary>
    [Fact]
    public void The_controller_script_looks_up_the_controller()
    {
        if (!File.Exists(Path.Combine(Repository.Scripts, "BSC_DecorThemes.psc"))) return;
        Assert.Equal(Themes.ControllerId, new CastleAudit.ScriptSources(Repository.Scripts).LookedUp("BSC_DecorThemes"));
    }

    const string Minimal = """{"key": "Test", "number": 1, "title": "T", "text": "T", "elements": [{"key": "One", "title": "One", "price": 250, "text": "T"}]}""";

    [Fact]
    public void A_file_may_leave_its_lists_out()
    {
        var theme = Themes.Parse(Minimal);
        var one = Assert.Single(theme.Elements);
        Assert.Empty(theme.Dressing);
        Assert.Empty(one.Castle);
        Assert.Empty(one.Restyle);
        Assert.Empty(one.Pieces);
        Assert.Null(one.Pending);
    }

    [Fact]
    public void A_piece_reads_as_a_layout_piece()
    {
        var theme = Themes.Parse(Minimal.Replace("\"text\": \"T\"}", """
            "text": "T", "pieces": [{"key": "rug", "cell": "00Skystone", "base": "0DEDCE:Skyrim.esm", "at": [1738, 1754, 1], "turn": [0, 0, 90]}]}
            """));
        var piece = Assert.Single(theme.Elements[0].Pieces).ToLayout();
        Assert.Equal(("rug", 1f, FormKey.Factory("0DEDCE:Skyrim.esm")), (piece.Key, piece.Scale, piece.Object));
        Assert.Equal(90 * Geometry.Degree, piece.Rotation.Z, 4);
    }

    [Theory]
    [InlineData("\"number\": 1", "\"number\": 4", "number 4")]
    [InlineData("\"key\": \"Test\"", "\"key\": \"test\"", "not a theme key")]
    [InlineData("\"key\": \"One\"", "\"key\": \"one\"", "not an element key")]
    [InlineData("\"price\": 250", "\"price\": 0", "no price")]
    [InlineData("\"text\": \"T\"}", "\"text\": \"T\", \"pieces\": [{\"key\": \"a\", \"base\": \"0DEDCE:Skyrim.esm\", \"at\": [0, 0, 0]}]}", "a cell")]
    [InlineData("\"text\": \"T\"}", "\"text\": \"T\", \"sample\": [{\"key\": \"a\", \"cell\": \"X\", \"base\": \"0DEDCE:Skyrim.esm\", \"at\": [0, 0, 0]}]}", "no cell")]
    [InlineData("\"text\": \"T\"}", "\"text\": \"T\", \"sample\": [{\"key\": \"a\", \"base\": \"0DEDCE:Skyrim.esm\", \"at\": [0, 0]}]}", "\"at\" [x, y, z]")]
    [InlineData("\"text\": \"T\"}", "\"text\": \"T\", \"relight\": [{\"to\": \"same\", \"base\": \"A5A6EF:SkystoneCastle.esp\"}]}", "either")]
    [InlineData("\"text\": \"T\"}", "\"text\": \"T\", \"relight\": [{\"to\": \"same\", \"refs\": [\"1:A.esp\"], \"zones\": \"*\"}]}", "either")]
    [InlineData("\"text\": \"T\"}", "\"text\": \"T\", \"restyle\": [{\"kind\": \"Paintings\", \"zones\": \"*\"}]}", "restyle")]
    [InlineData("\"text\": \"T\"}", "\"text\": \"T\", \"pending\": \" \"}", "empty pending")]
    public void A_file_of_the_wrong_shape_is_refused(string from, string to, string problem) =>
        Assert.Contains(problem, Assert.Throws<InvalidOperationException>(() => Themes.Parse(Minimal.Replace(from, to))).Message);

    [Fact]
    public void Two_elements_of_one_theme_never_share_a_key_or_a_title()
    {
        string two = Minimal.Replace("}]}", """}, {"key": "Two", "title": "One", "price": 250, "text": "T"}]}""");
        Assert.Contains("titled", Assert.Throws<InvalidOperationException>(() => Themes.Parse(two)).Message);
    }

    [Fact]
    public void An_unknown_field_is_refused() => Assert.ThrowsAny<JsonException>(() => Themes.Parse(Minimal.Replace("\"price\"", "\"cost\": 1, \"price\"")));
}
