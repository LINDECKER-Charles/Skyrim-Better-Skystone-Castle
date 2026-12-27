using System.Numerics;
using CastleAudit;
using CastleWorks;

namespace CastleTests;

/// <summary>The sections of the Deep Armory, and the rule that an item is shown in the section of its theme. Whether each place is large enough needs the models of the game:
/// <c>works armoryplan</c> answers that.</summary>
public class ArmoryPlanTests
{
    static readonly Uniques.Catalogue Catalogue = Uniques.Read();
    static readonly ArmoryPlan.Room Plan = ArmoryPlan.Read();

    /// <summary>The great dragon at the bottom is walked around: its wings alone are 500 wide, and none of it lies before the last stair.</summary>
    [Fact]
    public void The_dragon_leaves_the_foot_of_the_last_stair_free()
    {
        var stair = Plan.Flights.Single(f => f.Key == "third");
        var foot = new System.Numerics.Vector2(stair.At[0], stair.At[1] - stair.Run);
        var bones = DeepArmoryWriter.Read().Pieces.Where(p => p.Key.StartsWith("dragons:bones:")).ToList();
        Assert.Equal(8, bones.Count);
        Assert.All(bones, b => Assert.True(System.Numerics.Vector2.Distance(foot, new(b.At[0], b.At[1])) > 400, b.Key));
    }

    [Fact]
    public void The_room_keeps_to_its_plan() => Assert.Empty(ArmoryPlan.Problems(Plan, DeepArmoryWriter.Read(), Catalogue));

    /// <summary>A register counts a choice between the pieces that it shows: two sides in two sections would each lack the other.</summary>
    [Fact]
    public void A_choice_is_shown_in_one_section_and_held_by_one_chest() =>
        Assert.All(Catalogue.Items.Where(i => i.Pair != null).GroupBy(i => i.Pair), pair => Assert.Single(pair.Select(i => (i.Theme, i.Stratum)).Distinct()));

    /// <summary>The mould for the made-up rooms below: the war on the left, the thieves on the right, one storey down.</summary>
    static readonly ArmoryPlan.Room Made = new([new("above", 0, 500), new("below", -360, -80)],
        [new("war", 0, "", [[-500, 0, 0, -100, 400, 500]]), new("thieves", 1, "", [[100, 0, -360, 500, 400, -80]])], [new("shaft", [-90, 0, -360, 90, 400, 0])], [new("only", [0, 0, 0], 0, 360, 375, 160)]);

    static DeepArmoryWriter.Shaft Room(params DeepArmoryWriter.Bay[] bays) => new(null, [], [], [], [], [], [], [], [], Bays: bays,
        Desks: [new("war", [-300, 10, 0]), new("thieves", [300, 10, -360])], Coffers: [new("men", [0, -50, 0])]);

    static readonly Uniques.Catalogue MadeCatalogue = new(true, [new("men", "Men")], [], [], [], Themes: [new("war", "The War"), new("thieves", "The Thieves")]);

    static DeepArmoryWriter.Bay Bay(string key, string section, float x, float y, float z, float turn = 0) => new(key, "stand", section, [x, y, z], [80, 60, 170], [0, 0, turn]);

    static void Refuses(string text, params DeepArmoryWriter.Bay[] bays) => Refuses(text, Made, Room(bays));
    static void Refuses(string text, ArmoryPlan.Room plan, DeepArmoryWriter.Shaft room = null) => Assert.Contains(ArmoryPlan.Problems(plan, room ?? Room(), MadeCatalogue), p => p.Contains(text));

    [Fact]
    public void A_room_that_holds_together_is_accepted() => Assert.Empty(ArmoryPlan.Problems(Made, Room(Bay("a", "war", -400, 200, 0), Bay("b", "war", -300, 200, 0, 90), Bay("c", "thieves", 300, 200, -360)), MadeCatalogue));

    [Fact]
    public void Two_places_that_overlap() => Refuses("the places a and b overlap", Bay("a", "war", -400, 200, 0), Bay("b", "war", -330, 200, 0));

    [Fact]
    public void A_place_in_the_section_of_another() => Refuses("a leaves its section thieves", Bay("a", "thieves", -400, 200, 0));

    [Fact]
    public void A_place_over_the_void() => Refuses("a is over the void shaft", Bay("a", "war", -120, 200, 0));

    [Fact]
    public void A_place_in_a_stair() => Refuses("a is in the stair only", Bay("a", "war", -105, 200, 0));

    [Fact]
    public void A_storey_that_no_stair_leads_to() => Refuses("no stair goes from above to below", Made with { Flights = [new("only", [0, 0, 0], 0, 300, 375, 160)] });

    [Fact]
    public void Two_sections_in_one_place() => Refuses("the sections war and thieves overlap", Made with { Sections = [new("war", 0, "", [[0, 0, 0, 100, 100, 100]]), new("thieves", 0, "", [[50, 0, 0, 150, 100, 100]])] });

    [Fact]
    public void A_theme_without_a_section() => Refuses("the theme thieves has 0 sections", Made with { Sections = [new("war", 0, "", [[0, 0, 0, 100, 100, 100]])] });

    // ---- The rule

    static readonly ArmoryPlan.Shown Home = new("blade", "thieves", new(300, 100, -300)), Lost = new("blade", "thieves", new(-300, 100, 50)), Nowhere = new("blade", "thieves", new(0, 100, 50));

    static Report Judged(params ArmoryPlan.Shown[] shown)
    {
        var report = new Report();
        SectionChecks.Judge(Made, shown, report);
        return report;
    }

    [Fact]
    public void An_item_among_its_own_is_accepted() => Assert.Empty(Judged(Home).Problems);

    [Fact]
    public void An_item_shown_with_another_section_is_refused() => Assert.Contains("blade belongs to the section thieves and is shown in war", Assert.Single(Judged(Home, Lost).Problems));

    [Fact]
    public void An_item_shown_in_no_section_is_refused() => Assert.Contains("is shown in no section", Assert.Single(Judged(Nowhere).Problems));

    [Fact]
    public void A_theme_without_a_register() => Refuses("the section thieves needs one register", Made, Room() with { Desks = [new("war", [-300, 10, 0])] });

    [Fact]
    public void A_chest_without_a_place() => Refuses("the chest of men has no place", Made, Room() with { Coffers = [] });
}
