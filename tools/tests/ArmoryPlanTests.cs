using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using CastleAudit;
using CastleWorks;

namespace CastleTests;

/// <summary>The plan of the Deep Armory by sections, and the rule that an item is shown in the section of its theme. Whether each place is large enough needs the models of the game:
/// <c>works armoryplan</c> answers that.</summary>
public class ArmoryPlanTests
{
    static readonly Uniques.Catalogue Catalogue = Uniques.Read();
    static readonly ArmoryPlan.Room Plan = ArmoryPlan.Read();

    [Fact]
    public void The_plan_contradicts_nothing() => Assert.Empty(ArmoryPlan.Problems(Plan, Catalogue));

    /// <summary>The mould for the made-up rooms below: the war on the left, the thieves on the right, one storey down.</summary>
    static ArmoryPlan.Room Made(bool built = true, params ArmoryPlan.Bay[] bays) => new(built, [new("above", 0, 500), new("below", -360, -80)],
        [new("war", 0, "", [[-500, 0, 0, -100, 400, 500]]), new("thieves", 1, "", [[100, 0, -360, 500, 400, -80]])], [new("shaft", [-90, 0, -360, 90, 400, 0])], [new("only", [0, 0, 0], 0, 360, 375, 160)], [],
        [new("war", [-300, 10, 0]), new("thieves", [300, 10, -360])], [new("men", [0, -50, 0])], [], [], bays);

    static readonly Uniques.Catalogue MadeCatalogue = new(true, [new("men", "Men")], [], [], [], Themes: [new("war", "The War"), new("thieves", "The Thieves")]);

    static ArmoryPlan.Bay Bay(string key, string section, float x, float y, float z, float turn = 0) => new(key, "stand", section, [x, y, z], [80, 60, 170], [0, 0, turn]);

    static void Refuses(string text, ArmoryPlan.Room plan) => Assert.Contains(ArmoryPlan.Problems(plan, MadeCatalogue), p => p.Contains(text));

    [Fact]
    public void A_room_that_holds_together_is_accepted() => Assert.Empty(ArmoryPlan.Problems(Made(true, Bay("a", "war", -400, 200, 0), Bay("b", "war", -300, 200, 0, 90), Bay("c", "thieves", 300, 200, -360)), MadeCatalogue));

    [Fact]
    public void Two_places_that_overlap() => Refuses("the places a and b overlap", Made(true, Bay("a", "war", -400, 200, 0), Bay("b", "war", -330, 200, 0)));

    [Fact]
    public void A_place_in_the_section_of_another() => Refuses("a leaves its section thieves", Made(true, Bay("a", "thieves", -400, 200, 0)));

    [Fact]
    public void A_place_over_the_void() => Refuses("a is over the void shaft", Made(true, Bay("a", "war", -120, 200, 0)));

    [Fact]
    public void A_place_in_a_stair() => Refuses("a is in the stair only", Made(true, Bay("a", "war", -105, 200, 0)));

    [Fact]
    public void A_storey_that_no_stair_leads_to() => Refuses("no stair goes from above to below", Made() with { Flights = [new("only", [0, 0, 0], 0, 300, 375, 160)] });

    [Fact]
    public void Two_sections_in_one_place() => Refuses("the sections war and thieves overlap", Made() with { Sections = [new("war", 0, "", [[0, 0, 0, 100, 100, 100]]), new("thieves", 0, "", [[50, 0, 0, 150, 100, 100]])] });

    [Fact]
    public void A_theme_without_a_section() => Refuses("the theme thieves has 0 sections", Made() with { Sections = [new("war", 0, "", [[0, 0, 0, 100, 100, 100]])] });

    // ---- The rule

    static readonly ArmoryPlan.Shown Home = new("blade", "thieves", new(300, 100, -300)), Lost = new("blade", "thieves", new(-300, 100, 50)), Nowhere = new("blade", "thieves", new(0, 100, 50));

    static Report Judged(bool built, params ArmoryPlan.Shown[] shown)
    {
        var report = new Report();
        SectionChecks.Judge(Made(built), shown, report);
        return report;
    }

    [Fact]
    public void An_item_among_its_own_is_accepted() => Assert.Empty(Judged(true, Home).Problems);

    [Fact]
    public void An_item_shown_with_another_section_is_refused() => Assert.Contains("blade belongs to the section thieves and is shown in war", Assert.Single(Judged(true, Home, Lost).Problems));

    [Fact]
    public void An_item_shown_in_no_section_is_refused() => Assert.Contains("is shown in no section", Assert.Single(Judged(true, Nowhere).Problems));

    /// <summary>Off, the rule says so in the output of the audit, with what it would refuse.</summary>
    [Fact]
    public void Until_the_room_is_rebuilt_the_rule_only_tells()
    {
        var report = Judged(false, Home, Lost);
        Assert.Empty(report.Problems);
        Assert.Contains("OFF", Assert.Single(report.Notes));
        Assert.Contains("refuse 1 of its 2", report.Notes[0]);
    }

    [Fact]
    public void Once_the_room_is_rebuilt_the_rule_asks_to_be_switched_on() => Assert.Contains("\"built\" must be true", Assert.Single(Judged(false, Home).Problems));

    /// <summary>The room of the strata, read from the text of the plugin: what the player walked through and found incoherent. The rebuilt room makes this test fail, and then it goes, with the switch.</summary>
    [Fact]
    public void The_present_room_breaks_the_rule()
    {
        Assert.False(Plan.Built, "the room is rebuilt: remove this test, the audit now does its work");
        var misplaced = ArmoryPlan.Misplaced(Plan, Present());
        Assert.Contains(misplaced, m => m.StartsWith("nightingale-blade "));
        Assert.Contains(misplaced, m => m.StartsWith("nightingale-bow "));
        Assert.Equal(MisplacedToday, misplaced.Count);
    }

    /// Of the 335 items, against the sections of the plan. It changes when a theme or a section does.
    const int MisplacedToday = 320;

    static IReadOnlyList<ArmoryPlan.Shown> Present()
    {
        using var keys = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Tools, "works", "formkeys.json")));
        var ids = keys.RootElement.TryGetProperty("keys", out var inner) ? inner : keys.RootElement;
        string cell = Directory.GetDirectories(Path.Combine(Repository.Plugins, "BetterSkystoneCastle", "Cells"), "BSC_DeepArmory - *", SearchOption.AllDirectories).Single();
        var places = Regex.Matches(File.ReadAllText(Path.Combine(cell, "RecordData.yaml")).ReplaceLineEndings("\n"), @"FormKey: ([0-9A-F]{6}):BetterSkystoneCastle\.esp\n(?:(?!FormKey: ).*\n)*?  +Position: (.+)\n")
            .GroupBy(m => m.Groups[1].Value).ToDictionary(g => g.Key, g => g.First().Groups[2].Value.Split(", ").Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray());
        return Catalogue.Items.Select(i => (Item: i, At: places[ids.GetProperty("unique:ref:" + i.Key).GetInt32().ToString("X6")])).Select(p => new ArmoryPlan.Shown(p.Item.Key, p.Item.Theme, new(p.At[0] - 8192, p.At[1] - 8192, p.At[2]))).ToList();
    }
}
