using CastleWorks;

namespace CastleTests;

/// <summary>Each unique item belongs to one section of the room, by who or what a visitor thinks of: the file says which, and why when there was a choice.</summary>
public class UniqueThemeTests
{
    static readonly Uniques.Catalogue Delivered = Uniques.Read();

    /// <summary>A shield drawn for an arm is askew on its own axes: turned by them alone, one side of its back leaves the wall.</summary>
    [Fact]
    public void A_model_made_askew_lies_flat_on_its_wall()
    {
        var reviews = CastleScenery.Reviews.Load(Path.Combine(Repository.Tools, "scenery", "models.json"));
        const string Shield = @"meshes\armor\shieldofysgramor\shieldofysgramor.nif";
        var look = Delivered.Families["shield"].Hangs.With(Delivered.Models[Shield]);
        var back = -System.Numerics.Vector3.TransformNormal(reviews[Shield].FrontAxis.Value, look.Turn);
        Assert.True(back.Y > .9999f, $"its back points to {back}");
        Assert.True(-System.Numerics.Vector3.TransformNormal(reviews[Shield].FrontAxis.Value, Delivered.Families["shield"].Hangs.Turn).Y < .99f);
    }

    [Fact]
    public void Every_item_has_a_section_and_every_section_has_items()
    {
        var themes = Delivered.Themes.Select(t => t.Key).ToList();
        Assert.Equal(themes.Order(), Delivered.Items.Select(i => i.Theme).Distinct().Order());
        Assert.Equal(themes.Count, themes.Distinct().Count());
    }

    /// <summary>What a visitor would look for in the wrong place if the file were wrong, each settled by the quest that gives it.</summary>
    [Theory]
    [InlineData("skeleton-key", "thieves"), InlineData("chillrend", "thieves"), InlineData("nightingale-blade", "thieves"), InlineData("nightingale-bow", "thieves"), InlineData("nightingale-armor", "thieves")]
    [InlineData("keening", "college"), InlineData("staff-of-magnus", "college"), InlineData("wuuthrad", "companions"), InlineData("jagged-crown", "war"), InlineData("firiniels-end", "brotherhood")]
    [InlineData("auriels-bow", "dawnguard"), InlineData("konahrik", "dragons"), InlineData("dawnbreaker", "daedra"), InlineData("aetherial-crown", "dwemer"), InlineData("the-gauldur-amulet", "nords")]
    public void The_quest_settles_it(string item, string section)
    {
        var found = Delivered.Items.Single(i => i.Key == item);
        Assert.Equal(section, found.Theme);
        Assert.True(item is not ("skeleton-key" or "chillrend" or "keening") || found.Why?.Length > 20, $"{item} could go elsewhere and nothing says why it does not");
    }

    [Fact]
    public void Each_people_has_a_chest_of_its_own_look()
    {
        var models = Delivered.Strata.Select(s => Path.GetFileNameWithoutExtension(UniqueWriter.CofferModel(s.Key).Replace('\\', '/'))).ToList();
        Assert.Equal(6, models.Distinct().Count());
        Assert.All(models, m => Assert.True(File.Exists(Path.Combine(Repository.Tools, "..", "assets", "containers", m + ".json")), m));
    }

    /// <summary>The jars of the game hold an insect and a second skin of the glass: as glass, two skins on one place flicker. The mods that replace them name their shapes in
    /// another way, so hiding some by name does nothing there: the cast is a model of ours.</summary>
    [Fact]
    public void The_cast_of_a_jar_is_the_jar_alone()
    {
        var jars = Delivered.Items.Where(i => i.Key.StartsWith("jar-")).ToList();
        Assert.Equal(5, jars.Count);
        string[] casts = Delivered.Casts.Where(c => c.Key.EndsWith("injar.nif")).Select(c => c.Value).ToArray();
        Assert.Equal(Enumerable.Repeat(@"meshes\bsc\casts\jar.nif", jars.Count), casts);
    }

    /// <summary>The page that people read says the same as the file: docs/ARMORY-SECTIONS.md.</summary>
    [Fact]
    public void The_page_of_the_sections_is_up_to_date()
    {
        string[] lines = File.ReadAllLines(Path.Combine(Repository.Tools, "..", "docs", "ARMORY-SECTIONS.md"));
        foreach (var section in Delivered.Themes)
        {
            var items = Delivered.Items.Where(i => i.Theme == section.Key).ToList();
            Assert.Contains(lines, l => l.StartsWith($"| {section.Title} |") && l.Contains($" | {items.Count} | ") && l.EndsWith($" | {items.Count(i => i.Tier == 1)} |"));
            string text = string.Join(" ", lines.SkipWhile(l => l != "### " + section.Title).Skip(1).TakeWhile(l => !l.StartsWith('#')));
            Assert.All(items, i => Assert.Contains(i.Name, text));
        }
    }

    [Fact]
    public void A_section_that_does_not_exist_is_refused() => Refused(Item("sword", "nowhere"), "sword has the theme nowhere");

    [Fact]
    public void An_item_of_no_section_is_refused() => Refused(Item("sword", null), "sword has the theme of nothing");

    [Fact]
    public void A_set_is_never_cut_in_two() => Refused(Item("boots", "guild", set: "thief"), "the set thief is shown in several sections", Item("hood", "war", set: "thief"));

    [Fact]
    public void A_choice_is_never_cut_in_two() => Refused(Item("ring", "guild", pair: "either"), "the choice either is shown in several sections", Item("robe", "war", pair: "either"));

    static void Refused(Uniques.Item item, string reason, params Uniques.Item[] others)
    {
        var catalogue = new Uniques.Catalogue(true, [new("men", "Men")], new() { ["sword"] = new(null, null, []) }, [], [item, .. others], Themes: [new("guild", "Guild"), new("war", "War")]);
        Assert.Contains(reason, Assert.Throws<InvalidOperationException>(() => catalogue.Checked()).Message);
    }

    static int next = 1;

    static Uniques.Item Item(string key, string theme, string set = null, string pair = null)
    {
        string record = $"{next++:X6}:Skyrim.esm";
        return new(key, key, [record], record, "sword", "men", "men", 2, Set: set, Pair: pair, Theme: theme);
    }
}
