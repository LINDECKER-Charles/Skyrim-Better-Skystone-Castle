using Noggog;

namespace CastleWorks;

/// <summary>Sections and merchants, with their price and their text. The decorations are in <see cref="Decorations"/>.</summary>
static class Catalog
{
    const string Castle = ":SkystoneCastle.esp";
    const string Skyrim = ":Skyrim.esm";

    // ---- Sections

    /// <param name="Side">Point on the side the player comes from. Only for doors that load no other cell.</param>
    public record Gate(string Door, P3Float? Side = null);

    public record Section(string Key, string Title, int Price, string Text, Gate[] Gates);

    public static readonly Section[] Sections =
    {
        new("DiningHall", "Dining Hall", 15000, "The dining hall was never finished. The masons are ready to start.",
            new[] { Door("257601") }),
        new("PrivateChambers", "Private Chambers", 12000,
            "The upper floor is still bare. The masons would build the chambers of the lord and their guests.",
            new[] { Door("243154", 4000, 730, 0), Door("243155", 4000, 2777, 0), Door("659987") }),
        new("Underkeep", "Underkeep", 10000, "The cellars under the keep have to be dug out and shored up.",
            new[] { Door("257CA4") }),
        new("ArmoryPool", "Armory Pool", 10000,
            "The east wing of the armory is a shell. The masons would dig the pool and lay the marble.",
            new[] { Door("B3F0F1", 1500, 1024, 248) }),
        new("Garden", "Garden", 8000, "The garden lies fallow. It needs soil, walls and a greenhouse.",
            new[] { Door("177A79"), Door("243158") }),
        new("GuardHouse", "Guard House", 8000, "The guards have no quarters yet.", new[] { Door("1A5569") }),
        new("Baths", "Baths", 6000, "The baths need water, pipes and tiles.", new[] { Door("22EC84", 4000, 1753, 0) }),
        new("Stables", "Stables", 3000, "The stables have a roof and nothing else.", new[] { Door("1A556A") }),
        new("Gatehouse", "Gatehouse", 2500, "The gatehouse stands empty.", new[] { Door("8733E7") }),
        new("Jail", "Jail", 2500, "The cells have no bars.", new[] { Door("8733EB") }),
    };

    static Gate Door(string id) => new(id + Castle);
    static Gate Door(string id, float x, float y, float z) => new(id + Castle, new P3Float(x, y, z));

    // ---- Merchants

    /// <param name="Keeper">Placed merchant of the Crafting Wing.</param>
    /// <param name="Register">Placed register of their counter: the contract lies next to it.</param>
    public record Merchant(string Key, string Name, string Title, int Price, string Keeper, string Register, string Text);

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
    };
}
