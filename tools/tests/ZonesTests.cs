using CastleWorks;
using Noggog;

namespace CastleTests;

/// <summary>The zones cut every interior cell of the castle and of this mod into named parts, with nothing left over.</summary>
public class ZonesTests
{
    static readonly Zones Castle = Layout.Zones();

    /// Every interior cell of the castle and of our plugins, the observatory and the showroom included. The outside is one more.
    static readonly string[] Interiors =
    {
        "00Skystone", "00SkystoneArmory", "00SkystoneDining", "00SkystoneDisplay", "00SkystoneGarden", "00SkystoneGatehouse", "00SkystoneGateJail", "00SkystoneGuard",
        "00SkystoneStables", "00SkystoneUnderkeep", "00SkystoneX", "BSC_CollectionHall", "BSC_CraftingWing", "BSC_DeepArmory", "BSC_Showroom", "BSC_SkyshardRoom", "BSC_TerracedGardens", "BSC_VipQuarters",
    };

    [Fact]
    public void Every_interior_cell_and_the_outside_have_their_zones() => Assert.Equal(Interiors.Append(Exterior.World).Order(), Castle.Cells.Order());

    [Fact]
    public void The_cells_of_the_castle_that_hold_decoration_have_zones() => Assert.All(CastleDecor.Cells, c => Assert.Contains(c, Castle.Cells));

    [Fact]
    public void Each_cell_has_one_zone_for_what_no_box_holds() =>
        Assert.All(Castle.Cells, cell => Assert.Single(Castle.All, z => z.Cell == cell && z.Boxes == null));

    [Fact]
    public void Thirty_two_zones_are_themed_four_in_the_hall_two_outside_and_the_rest_in_the_wings()
    {
        var themed = Castle.Expand(Zones.Everywhere);
        Assert.Equal(32, themed.Count);
        Assert.Equal(new[] { "ThroneNave", "ThroneRoom", "Entrance", "Stairs" }.Order(), Castle.Expand("#Hall").Order());
        Assert.Equal(26, Castle.Expand("#Wings").Count);
        Assert.Empty(Castle.Expand("#Hall").Intersect(Castle.Expand("#Wings")));
        Assert.Equal(new[] { "Courtyard", "Skyline" }, Castle.Expand("#Outside").Order());
        Assert.Equal(themed.Order(), Castle.Expand("#Hall").Concat(Castle.Expand("#Wings")).Concat(Castle.Expand("#Outside")).Order());
        Assert.Equal(new[] { "Arcanaeum", "ArmoryPool", "GateJail", "ModelStore", "Showroom", "SkyshardRoom", "TerracedGardens", "Wilds" }, Castle.All.Where(z => !z.Themed).Select(z => z.Key).Order());
    }

    [Fact]
    public void The_zones_are_those_of_the_catalogue_of_the_themes()
    {
        string[] catalogue =
        {
            "ThroneNave", "ThroneRoom", "Entrance", "Stairs", "PrivateChambers", "CompanyHall", "DiningHall", "Library", "Kitchen", "DiningPool", "GuestsWest", "GuestsEast",
            "MannequinGallery", "Forge", "DisplayHall", "WarRoom", "UnderkeepLounge", "Dormitory", "SecretCabinet", "TalosTemple", "Cavern", "Greenhouse", "GardenLounge",
            "GuardHouse", "Stables", "Gatehouse", "CollectionHall", "CraftingWing", "VipQuarters", "DeepArmory", "Courtyard", "Skyline",
        };
        Assert.Equal(catalogue.Order(), Castle.Expand(Zones.Everywhere).Order());
    }

    [Fact]
    public void A_zone_lies_in_one_section_at_most_and_names_it_as_the_catalogue_does()
    {
        var sections = Catalog.Sections.Select(s => s.Key).ToHashSet();
        Assert.All(Castle.All.Where(z => z.Section != null), z => Assert.Contains(z.Section, sections));
        Assert.Equal("CompanyHall", Castle["CompanyHall"].Section);
        Assert.Equal("Underkeep", Castle["Cavern"].Section);
        Assert.Equal("VipQuarters", Castle["VipQuarters"].Section);
        Assert.Null(Castle["ThroneRoom"].Section);
    }

    [Fact]
    public void Zone_keys_are_never_cell_names() => Assert.All(Castle.All, z => Assert.DoesNotContain(z.Key, Castle.Cells));

    /// Places outside, and what is seen from afar.
    [Theory]
    [InlineData(-12110, -25934, -5172, "Courtyard")] // the fountain
    [InlineData(-12110, -23380, -4650, "Courtyard")] // over the gate
    [InlineData(-12110, -26715, -4228, "Courtyard")] // the front of the keep
    [InlineData(-13628, -27031, -4832, "Courtyard")] // the hot spring
    [InlineData(-15500, -23500, -5516, "Courtyard")] // the foot of the north west tower
    [InlineData(-14685, -24085, -4338, "Skyline")] // the roof of that tower
    [InlineData(-12110, -23560, -4504, "Skyline")] // the roof of the gate
    [InlineData(-12519, -27543, -3469, "Skyline")] // a rear tower
    [InlineData(-8800, -25900, -3400, "Skyline")] // the east cliff
    [InlineData(-13700, -25720, -4376, "Skyline")] // the roof of the guard house
    [InlineData(-10517, -25722, -4352, "Skyline")] // the roof of the stables
    [InlineData(-15400, -25900, -4264, "Skyline")] // the west ridge
    [InlineData(-11200, -21500, -5617, "Skyline")] // the knoll
    [InlineData(-16600, -22900, -6178, "Skyline")] // the main road
    [InlineData(-20000, -25000, -5000, "Wilds")]
    public void A_place_outside_lies_in_its_zone(float x, float y, float z, string zone) => Assert.Equal(zone, Castle.Of(Exterior.World, new P3Float(x, y, z)));

    [Fact]
    public void The_skyline_alone_is_seen_from_afar() => Assert.Equal("Skyline", Assert.Single(Castle.All, z => z.Far).Key);

    /// Places that the specification of the themes names.
    [Theory]
    [InlineData("00Skystone", 2583, 1760, 826, "ThroneNave")] // 37A3CE, the fill light of the nave
    [InlineData("00Skystone", 2092, 1754, 451, "ThroneNave")] // 262608, a nave chandelier
    [InlineData("00Skystone", 2093, 1754, 438, "ThroneNave")] // 229A83, its glow
    [InlineData("00Skystone", 1391.8, 1751, 0, "ThroneNave")] // 24315B, the nave runner
    [InlineData("00Skystone", 1500, 1497, 505, "ThroneRoom")] // 38E7F7, a window fill
    [InlineData("00Skystone", 1500, 2011, 505, "ThroneRoom")] // 38E7F8
    [InlineData("00Skystone", 2347, 1066, 300, "ThroneRoom")] // a Jorrvaskr banner of the piers
    [InlineData("00Skystone", 2347, 2442, 300, "ThroneRoom")]
    [InlineData("00Skystone", 3115, 1366, 0, "ThroneRoom")] // 24827C, the cross of the runner at the throne
    [InlineData("00Skystone", 1058, 1754, 451, "Entrance")] // 262615, an entrance chandelier
    [InlineData("00Skystone", 551, 1754, 451, "Entrance")] // 262618
    [InlineData("00Skystone", 1500, 4000, 300, "Stairs")] // the gallery toward the display hall
    [InlineData("00Skystone", 5900, 2000, -200, "CompanyHall")] // the baths
    [InlineData("00Skystone", 4652, 1754, 0, "CompanyHall")] // behind the door to the baths, 22EC84
    [InlineData("00Skystone", 5000, 2800, 0, "PrivateChambers")] // the north stairs, behind the boards of the chambers
    [InlineData("00Skystone", 7000, 2000, 0, "PrivateChambers")]
    [InlineData("00SkystoneDining", 0, -1000, 0, "DiningHall")]
    [InlineData("00SkystoneDining", -2000, -1000, 0, "Library")]
    [InlineData("00SkystoneDining", 1800, -1000, 0, "Kitchen")]
    [InlineData("00SkystoneDining", 0, -3000, 0, "DiningPool")]
    [InlineData("00SkystoneDining", -1300, -2836, 0, "DiningPool")] // the west landing, before the door of the guest rooms 94D330
    [InlineData("00SkystoneDining", -2300, -2300, 0, "GuestsWest")]
    [InlineData("00SkystoneDining", 2300, -3300, 0, "GuestsEast")]
    [InlineData("00SkystoneArmory", -512, 1229, 264, "Forge")] // the alcove heraldry of the workshop
    [InlineData("00SkystoneArmory", -1600, 1000, 0, "MannequinGallery")]
    [InlineData("00SkystoneArmory", 1500, 1000, 0, "Forge")] // the antechamber, before the wall of the VIP Quarters
    [InlineData("00SkystoneArmory", 2500, 1000, 0, "ArmoryPool")]
    [InlineData("00SkystoneUnderkeep", 1300, 8300, 0, "WarRoom")]
    [InlineData("00SkystoneUnderkeep", -2000, 8000, 0, "Cavern")]
    [InlineData("00SkystoneUnderkeep", 0, 8300, 0, "TalosTemple")]
    [InlineData("00SkystoneGarden", -1200, -1000, 0, "Greenhouse")]
    [InlineData("00SkystoneGarden", -1200, 0, 0, "GardenLounge")]
    [InlineData("BSC_CollectionHall", 8192, 8256, 8194, "CollectionHall")] // the entrance of the hall
    [InlineData("BSC_CollectionHall", 8192, 13000, 8194, "CollectionHall")] // before the door of the arcanaeum
    [InlineData("BSC_CollectionHall", 8192, 13891, 8194, "Arcanaeum")] // its entrance
    [InlineData("BSC_SkyshardRoom", 0, 0, 0, "SkyshardRoom")]
    [InlineData("BSC_Showroom", 8192, 8192, 0, "Showroom")]
    public void A_place_lies_in_its_zone(string cell, float x, float y, float z, string zone) => Assert.Equal(zone, Castle.Of(cell, new P3Float(x, y, z)));

    [Fact]
    public void The_first_box_that_holds_a_point_wins()
    {
        var zones = Zones.Parse("""
            {"zones": [
              {"key": "Narrow", "cell": "C", "boxes": [[0, 0, 0, 10, 10, 10]]},
              {"key": "Wide", "cell": "C", "boxes": [[0, 0, 0, 100, 100, 100]]},
              {"key": "Rest", "cell": "C"}
            ], "sets": {"Pair": ["Narrow", "Wide"]}}
            """);
        Assert.Equal("Narrow", zones.Of("C", new P3Float(5, 5, 5)));
        Assert.Equal("Wide", zones.Of("C", new P3Float(10, 5, 5))); // The end of a box is outside it.
        Assert.Equal("Rest", zones.Of("C", new P3Float(500, 5, 5)));
        Assert.Throws<InvalidOperationException>(() => zones.Of("D", default));
        Assert.Equal(new[] { "Narrow", "Wide" }, zones.Expand("#Pair"));
        Assert.Equal(new[] { "Narrow", "Wide", "Rest" }, zones.Expand("C"));
        Assert.Equal(new[] { "Wide" }, zones.Expand("Wide"));
    }

    [Theory]
    [InlineData("""{"zones": [{"key": "A", "cell": "C", "boxes": [[0, 0, 0, 1, 1, 1]]}]}""", "without a box")]
    [InlineData("""{"zones": [{"key": "A", "cell": "C"}, {"key": "B", "cell": "C"}]}""", "without a box")]
    [InlineData("""{"zones": [{"key": "A", "cell": "C"}, {"key": "A", "cell": "D"}]}""", "two zones")]
    [InlineData("""{"zones": [{"key": "C", "cell": "C"}]}""", "name of a cell")]
    [InlineData("""{"zones": [{"key": "Under_Score", "cell": "C"}]}""", "PascalCase")]
    [InlineData("""{"zones": [{"key": "A", "cell": "C", "boxes": [[1, 0, 0, 0, 1, 1]]}, {"key": "B", "cell": "C"}]}""", "each start below its end")]
    [InlineData("""{"zones": [{"key": "A", "cell": "C", "themed": false}], "sets": {"S": ["A"]}}""", "not a themed zone")]
    [InlineData("""{"zones": [{"key": "A", "cell": "C"}], "sets": {"S": ["B"]}}""", "not a themed zone")]
    public void A_wrong_file_of_zones_is_refused(string json, string problem) =>
        Assert.Contains(problem, Assert.Throws<InvalidOperationException>(() => Zones.Parse(json)).Message);

    [Fact]
    public void An_unknown_field_is_refused() =>
        Assert.ThrowsAny<Exception>(() => Zones.Parse("""{"zones": [{"key": "A", "cell": "C", "box": [[0, 0, 0, 1, 1, 1]]}]}"""));

    [Theory]
    [InlineData("#None")]
    [InlineData("Nowhere")]
    [InlineData("")]
    public void An_unknown_expression_is_refused(string expression) => Assert.Throws<InvalidOperationException>(() => Castle.Expand(expression));
}
