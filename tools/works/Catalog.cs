using Noggog;

namespace CastleWorks;

/// <summary>Sections and merchants, with their price and their text. The decoration themes are in <c>layouts/themes</c>.</summary>
static class Catalog
{
    const string Castle = ":SkystoneCastle.esp";
    const string Skyrim = ":Skyrim.esm";

    // ---- Sections

    public const string VipQuarters = "VipQuarters", DeepArmory = "DeepArmory", GreatLibrary = "GreatLibrary";

    /// <summary>The parts of the Terraced Gardens, in the order of <c>layouts/gardens.json</c>. The first one opens the door.</summary>
    public static readonly string[] Terraces = ["KitchenGarden", "MeadowGarden", "HerbGallery", "FarLandsGallery", "MushroomGrotto"];

    /// <param name="Side">Point on the side the player comes from. Only for doors that load no other cell.</param>
    public record Gate(string Door, P3Float? Side = null);

    /// <param name="Gates">Doors of the castle that lead there. None when the door is one of this mod: the writer of the room boards it up.</param>
    public record Section(string Key, string Title, int Price, string Text, params Gate[] Gates);

    public static readonly Section[] Sections =
    {
        new("CompanyHall", "Company Hall", 4000,
            "The old baths under the throne room are sealed. The masons would clean them, for the guests to bathe, and fit out a hall around them where people come to be hired.",
            new[] { Door("22EC84", 4000, 1753, 0) }),
        new("DiningHall", "Dining Hall", 15000,
            "The dining hall was never finished, nor its kitchen, its library and its baths. The masons are ready to start.",
            new[] { Door("257601") }),
        new("GuestsWest", "West Guest Rooms", 4000, "Five rooms with a bed each, for guests who pay for their stay. Their keys hang in the Company Hall, where guests are invited.", new[] { Door("94D330", -1400, -2836, 0) }),
        new("GuestsEast", "East Guest Rooms", 4000, "Five more rooms with a bed each, for guests who pay for their stay. Their keys hang in the Company Hall, where guests are invited.", new[] { Door("95C689", 1400, -2836, 0) }),
        new("PrivateChambers", "Private Chambers", 12000,
            "The upper floor is still bare. The masons would build bedrooms for me and my family, with room to store what we own.",
            new[] { Door("243154", 4000, 730, 0), Door("243155", 4000, 2777, 0), Door("659987") }),
        new("Underkeep", "Underkeep", 10000, "The cellars under the keep have to be dug out and shored up: a war room to send expeditions from, and beds for six.",
            new[] { Door("257CA4") }),
        new("Garden", "Garden", 8000, "The garden lies fallow. With soil, walls and a greenhouse, a gardener could fill a basket every day.",
            new[] { Door("177A79"), Door("243158") }),
        new("GuardHouse", "Guard House", 8000, "The guards have no quarters yet, and nobody has a yard to train in.", new[] { Door("1A5569") }),
        new("Stables", "Stables", 3000, "The stables have a roof and nothing else: no carriage, and no beds for the hands.", new[] { Door("1A556A") }),
        new("Gatehouse", "Gatehouse", 2500, "The gatehouse stands empty. An envoy could settle my bounties from there.", new[] { Door("8733E7") }),
        new(VipQuarters, "VIP Quarters", 6000, "The way to the old pool is walled up. The masons would fit out a house of its own behind the armory, with twenty beds for the people who travel with me. They stay for free, and I can send them there from anywhere."),
        new(DeepArmory, "Deep Armory", 20000, "Behind the armory a shaft goes down into the rock, three floors deep. The masons would line it with galleries, bridges and stairs, under a vault as high as a temple, with room for every weapon and every treasure I bring home."),
        new(GreatLibrary, "Great Library", 15000, "The east alcove of the armory hides another door. Behind it the masons would raise a round hall like those of the College of Winterhold, with two galleries of bookcases, room for every book of Skyrim, and the map of the Skyshards in the middle."),
        new("KitchenGarden", "Kitchen Garden", 5000, "Behind the garden lies a hall of the Snow Elves, two floors high. The masons would open it, clear the great stairs and set thirteen beds of earth around the fountain and along the west side. I plant there whatever I carry, and the gardener brings in the harvest every day."),
        new("MeadowGarden", "Meadow Garden", 6500, "The east side of the terraced gardens is still a building site. Nine more beds would fit there."),
        new("HerbGallery", "Herb Gallery", 8000, "The west gallery, up the great stairs, waits for its beds: ten of them, enough for an apothecary."),
        new("FarLandsGallery", "Far Lands Gallery", 9500, "The east gallery, up the great stairs, waits for its beds: ten of them, where even the plants of Solstheim would take root."),
        new("MushroomGrotto", "Mushroom Grotto", 12000, "The gardens end in a grotto where giant mushrooms glow. Ten beds would stand in the damp and the dark, for everything that hates the sun."),
    };

    static Gate Door(string id) => new(id + Castle);
    static Gate Door(string id, float x, float y, float z) => new(id + Castle, new P3Float(x, y, z));

    // ---- Merchants

    /// <param name="Keeper">Placed merchant of the Crafting Wing.</param>
    /// <param name="Register">Placed register of their counter: the contract lies next to it. Its EditorID, or <c>room:piece</c> for a register that
    /// dresses a room of the wing (<see cref="WingWriter"/>), which has none.</param>
    /// <param name="Later">Hired since after the first saves: the quest that a save holds keeps the list of merchants it had, so <c>BSC_LaterMerchants</c>
    /// holds this one, as <c>BSC_LaterPurchases</c> does the later sections.</param>
    public record Merchant(string Key, string Name, string Title, int Price, string Keeper, string Register, string Text, bool Later = false);

    public static readonly Merchant[] Merchants =
    {
        new("Enchanter", "Ilmarwen the Enchanter", "Enchanter (Ilmarwen)", 3000, "BSC_EnchanterRef", "BSC_RegisterEnchantingRef",
            "Ilmarwen offers to keep the enchanting section, and to trade in soul gems and enchanted goods."),
        new("Apothecary", "Thalorin the Apothecary", "Apothecary (Thalorin)", 1500, "BSC_ApothecaryRef", "BSC_RegisterAlchemyRef",
            "Thalorin offers to keep the alchemy section, and to trade in ingredients and potions."),
        new("Smith", "Gorzhak the Smith", "Smith (Gorzhak)", 2000, "BSC_SmithRef", "BSC_RegisterSmithyRef",
            "Gorzhak offers to keep the smithy, and to trade in metals and tools."),
        new("Armorer", "Cassida the Armorer", "Armorer (Cassida)", 2000, "BSC_ArmorerRef", "BSC_RegisterArmoryRef",
            "Cassida offers to keep the armory section, and to trade in weapons and armor."),
        new("Cook", "Old Hrodvar the Cook", "Cook (Hrodvar)", 1000, "BSC_CookRef", "BSC_RegisterKitchenRef",
            "Old Hrodvar offers to keep the kitchen, and to trade in food and drink."),
        new("Treasurer", "Mirabeth the Treasurer", "Treasurer (Mirabeth)", 2500, "BSC_TreasurerRef", "BSC_RegisterTreasuryRef",
            "Mirabeth offers to keep the treasury, and to trade in jewels."),
        // Last, as BSC_WingMove looks the keepers up. His name is the one of layouts/wing/fence.json.
        new("Fence", "Zhan'dari the Fence", "Fence (Zhan'dari)", 2000, FenceWriter.PersonId, FenceWriter.Register,
            "Zhan'dari offers to keep the clerk's table of the sorting rotunda, and to clean the stolen goods of the sorting bins and of your packs, for a fee each time.",
            Later: true),
    };
}
