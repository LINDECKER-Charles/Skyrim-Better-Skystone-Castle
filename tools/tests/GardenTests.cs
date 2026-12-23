using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The Terraced Gardens: what the audit must find in the plugin, and what their layout and their crops must hold.</summary>
public class GardenTests
{
    readonly MiniCastle castle = new();
    static readonly GardensWriter.Room Room = GardensWriter.Room.Read();

    MiniGardens Gardens => castle.Gardens;

    void Finds(string text) => Assert.Contains(castle.Problems(), p => p.Contains(text));

    static ScriptObjectProperty Of(PlacedObject placed, string property) => MiniCastle.Property<ScriptObjectProperty>(placed, property);

    // ---- What the audit finds

    [Fact]
    public void A_part_that_the_gardener_forgets()
    {
        Gardens.Parts.Items.RemoveAt(1);
        Finds("does not go round every part");
    }

    [Fact]
    public void A_bed_that_belongs_to_another_part()
    {
        Of(Gardens.Beds[0], "Part").Object.SetTo(Gardens.Sections[1].FormKey);
        Finds("is not a bed of Part 0");
    }

    [Fact]
    public void A_bed_that_no_part_opens()
    {
        ((FormList)castle.Main.FormLists[Of(Gardens.Sections[1], "Beds").Object.FormKey]).Items.Clear();
        Finds("belongs to no part");
    }

    [Fact]
    public void A_bed_that_stands_there_before_it_is_bought()
    {
        Gardens.Beds[1].EnableParent = null;
        Finds("does not show when Part 1 is bought");
    }

    [Fact]
    public void A_bed_that_goes_away_once_it_is_bought()
    {
        Gardens.Beds[1].EnableParent.Flags |= EnableParent.Flag.SetEnableStateToOppositeOfParent;
        Finds("does not show when Part 1 is bought");
    }

    [Fact]
    public void Lists_of_what_is_planted_and_of_what_grows_that_are_not_in_the_same_order()
    {
        (Gardens.Items.Items[0], Gardens.Items.Items[1]) = (Gardens.Items.Items[1], Gardens.Items.Items[0]);
        Finds("does not come from what is planted");
    }

    [Fact]
    public void A_crop_that_nothing_plants()
    {
        Gardens.Items.Items.RemoveAt(1);
        Gardens.Planted.Items.RemoveAt(1);
        Finds("cannot be planted, or in two ways");
    }

    [Fact]
    public void Two_crops_that_give_the_same()
    {
        Of(Gardens.Crops[1], "Item").Object.SetTo(Of(Gardens.Crops[0], "Item").Object.FormKey);
        Gardens.Items.Items[1] = Gardens.Items.Items[0];
        Finds("two crops give");
    }

    [Fact]
    public void A_bag_that_loses_what_a_cut_game_left_there()
    {
        Gardens.BagKind.Flags |= Container.Flag.Respawns;
        Finds("does not only hold what the player puts there");
    }

    [Fact]
    public void A_bag_that_is_not_always_there()
    {
        Gardens.Bag.MajorRecordFlagsRaw |= 0x800;
        Finds("is not always there to be opened");
    }

    [Fact]
    public void Gardens_without_a_bag()
    {
        Gardens.Bag.VirtualMachineAdapter = null;
        Finds("0 bags for what is planted");
    }

    /// The beds look for the bag by its number: another one, or something that does not open, takes nothing.
    [Fact]
    public void A_bag_that_the_beds_do_not_find()
    {
        Gardens.Store.VirtualMachineAdapter.Scripts.Add(Gardens.Bag.VirtualMachineAdapter.Scripts[0]);
        Gardens.Bag.VirtualMachineAdapter = null;
        Finds("is not where the beds look for the bag");
        Finds("is no container: nothing can be planted");
    }

    [Fact]
    public void A_bed_whose_menu_lacks_a_button()
    {
        castle.Main.Messages[Of(Gardens.Bag, "BedMenu").Object.FormKey].MenuButtons.RemoveAt(0);
        Finds("does not have 3 buttons");
    }

    [Fact]
    public void A_crop_that_gives_nothing()
    {
        Of(Gardens.Crops[0], "Item").Object.SetTo(FormKey.Null);
        Finds("gives nothing");
    }

    [Fact]
    public void A_crop_without_a_yield()
    {
        MiniCastle.Property<ScriptIntProperty>(Gardens.Crops[0], "Yield").Data = 0;
        Finds("has no yield");
    }

    [Fact]
    public void A_plant_that_does_not_lead_to_its_bed()
    {
        castle.Main.Activators[Of(Gardens.Crops[0], "Plant").Object.FormKey].VirtualMachineAdapter = null;
        Finds("does not lead to its bed");
    }

    // ---- The plants of the game

    [Fact]
    public void A_plant_that_gives_something_else()
    {
        castle.GardenTree.Ingredient.SetTo(MiniCastle.Bench);
        Finds("grows from 00080E:Skyrim.esm but gives");
    }

    [Fact]
    public void Plants_that_are_not_in_the_order_of_what_is_planted()
    {
        (Gardens.Flora.Items[0], Gardens.Flora.Items[1]) = (Gardens.Flora.Items[1], Gardens.Flora.Items[0]);
        Assert.Equal(2, castle.Problems().Count(p => p.Contains("grows from")));
    }

    [Fact]
    public void A_crop_without_a_plant()
    {
        Gardens.Flora.Items.RemoveAt(1);
        Finds("1 plants for 2 things to plant");
    }

    [Fact]
    public void A_plant_that_nobody_can_pick()
    {
        Gardens.Flora.Items[0] = Of(Gardens.Crops[0], "Plant").Object;
        Finds("is no plant that can be picked");
    }

    /// The plants of Hearthfire give an object that a script turns into the real things.
    [Fact]
    public void A_plant_whose_hidden_object_turns_into_something_else()
    {
        ((ScriptObjectProperty)castle.HiddenHarvest.VirtualMachineAdapter.Scripts[0].Properties.Single(p => p.Name == "itemToAddIngredient")).Object.SetTo(MiniCastle.Bench);
        Finds("but gives");
    }

    [Fact]
    public void A_plant_whose_hidden_object_stays_what_it_is()
    {
        castle.HiddenHarvest.VirtualMachineAdapter = null;
        Finds("but gives");
    }

    // ---- The spots

    [Fact]
    public void A_bed_without_its_spots()
    {
        Gardens.Spots.Items.RemoveAt(3);
        Finds("the list of the spots does not hold each bed");
    }

    [Fact]
    public void A_spot_that_answers_for_another_bed()
    {
        (Gardens.Spots.Items[1], Gardens.Spots.Items[5]) = (Gardens.Spots.Items[5], Gardens.Spots.Items[1]);
        Assert.Equal(2, castle.Problems().Count(p => p.Contains("is not a spot of")));
    }

    [Fact]
    public void A_spot_that_shows_before_its_bed()
    {
        castle.Hall.Persistent.OfType<PlacedObject>().Single(p => p.FormKey == Gardens.Spots.Items[5].FormKey).EnableParent = null;
        Finds("does not show with its bed");
    }

    [Fact]
    public void Two_plans_for_one_part()
    {
        Of(Gardens.Plans[1], "Part").Object.SetTo(Gardens.Sections[0].FormKey);
        Finds("Part 0 does not have one planting plan");
        Finds("Part 1 does not have one planting plan");
    }

    [Fact]
    public void A_harvest_that_goes_nowhere()
    {
        Of(Gardens.Hub, "Store").Object.SetTo(Gardens.Hub.FormKey);
        Finds("the harvest of the gardens goes nowhere");
    }

    [Fact]
    public void Gardens_that_nobody_can_tend()
    {
        Of(Gardens.Hub, "Gardener").Object.SetTo(Gardens.Store.FormKey);
        Finds("nobody can be hired to tend the gardens");
    }

    /// A floor cut off from the door has no mesh, and no island either: only the beds tell.
    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(400, 0, false)]
    [InlineData(0, 348, false)]
    public void A_bed_that_nobody_can_walk_to(float away, float above, bool reached)
    {
        var data = new NavigationMeshData();
        foreach (var corner in new P3Float[] { new(60, 0, 0), new(100, 0, 0), new(60, 40, 0) }) data.Vertices.Add(MiniCastle.Here + corner + new P3Float(away, 0, above));
        data.Triangles.Add(new NavmeshTriangle { Vertices = new P3Int16(0, 1, 2) });
        castle.Hall.NavigationMeshes.Add(new NavigationMesh(new FormKey(castle.Main.ModKey, 0x02F800), SkyrimRelease.SkyrimSE) { Data = data });
        Assert.Equal(!reached, castle.Problems().Any(p => p.Contains("nobody can walk to")));
    }

    // ---- What the generator writes

    [Fact]
    public void The_five_parts_are_sold_after_everything_else_and_each_has_beds_and_a_plan()
    {
        Assert.Equal(5, Catalog.Terraces.Length);
        Assert.Equal(Catalog.Terraces, Catalog.Sections.Select(s => s.Key).Where(Catalog.Terraces.Contains));
        Assert.Equal([1, 2, 3, 4, 5], Room.Plans.Select(p => p.Part).Order());
        Assert.Equal([1, 2, 3, 4, 5], Room.Beds.Select(b => b.Part).Distinct().Order());
        Assert.Equal([2, 3, 4, 5], Room.Sites.Select(s => s.Part).Order());
        Assert.All(Room.Sites, s => Assert.NotEmpty(s.Boards));
    }

    /// The navigation mesh is cut once, around what stands there from the start: a bed must take no more floor than the works it replaces, or it would stand in someone's way.
    [Fact]
    public void A_building_site_stands_where_the_beds_will()
    {
        foreach (var site in Room.Sites)
        {
            var beds = Room.Beds.Where(b => b.Part == site.Part).Select(b => b.Place.Position).ToList();
            Assert.All(site.Works.Concat(site.Boards), w => Assert.True(beds.Min(b => b.Distance(w.Position)) < 260, $"{w.Key} of part {site.Part} stands far from every bed"));
        }
    }

    /// A save knows both lists: a crop is only ever added at the end.
    [Fact]
    public void The_crops_that_were_delivered_keep_their_place()
    {
        string[] delivered = ["Wheat", "Potato", "Leek", "Cabbage", "Carrot", "Gourd", "BlueFlower", "RedFlower", "PurpleFlower", "YellowFlower", "Lavender", "DragonsTongue", "TundraCotton", "Thistle", "Gleamblossom",
            "Snowberry", "Juniper", "Jazbay", "CanisRoot", "SpikyGrass", "CreepCluster", "Nightshade", "Deathbell", "Nirnroot", "FlyAmanita", "BleedingCrown", "WhiteCap", "ImpStool", "NamirasRot", "Blisterwort",
            "ScalyPholiota", "MoraTapinella", "GlowingMushroom", "SwampFungalPod", "GiantLichen", "AshYam", "Scathecraw", "TramaRoot", "AshCreepCluster", "AshenGrass"];
        Assert.Equal(delivered, GardenCrops.All.Take(delivered.Length).Select(c => c.Key));
    }

    [Fact]
    public void Every_crop_has_a_name_an_item_and_a_plant_of_its_own()
    {
        var crops = GardenCrops.All;
        Assert.Equal(crops.Length, crops.Select(c => c.Key).Distinct().Count());
        Assert.Equal(crops.Length, crops.Select(c => c.Item).Distinct().Count());
        Assert.Equal(crops.Length, crops.Select(c => c.Plant).Distinct().Count());
        Assert.All(crops, c => Assert.InRange(c.Yield, 1, 3));
    }
}
