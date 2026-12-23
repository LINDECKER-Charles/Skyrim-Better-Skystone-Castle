namespace CastleWorks;

/// <summary>What the rooms of the castle do for the player: dishes, crops, destinations, with their prices and their effects.</summary>
static class Services
{
    /// A third of a day in the game: as long as a good night does.
    const int EightHours = 1440;

    /// <param name="Effect">EditorID of the effect of the game.</param>
    /// <param name="Seconds">Of play: 180 of them make an hour in the game.</param>
    public sealed record Benefit(string Effect, float Strength, int Seconds = EightHours);

    // ---- Kitchen

    /// <param name="Plates">Statics of the castle, one after the other around the table.</param>
    /// <param name="Lift">Height of the origin of the model over the table, for the ones that are not drawn from their bottom.</param>
    /// <param name="Button">Shorter than the name: the buttons of a menu share one line.</param>
    public sealed record Dish(string Key, string Name, int Price, string[] Plates, Benefit[] Benefits, float Lift = 0, string Button = null);

    public static readonly Dish[] Dishes =
    {
        new("Feast", "Skystone Feast", 150, ["82C1CD", "82C1CE", "82C1CF"], [new("AlchFortifyHealth", 40), new("AlchFortifyStamina", 40), new("AlchFortifyMagicka", 40)], Button: "Feast"),
        new("Stew", "Hunter's Stew", 80, ["83B5E9"], [new("AlchFortifyStamina", 40), new("AlchFortifyStaminaRate", 25)], 3, "Stew"),
        new("Pie", "Meat Pie", 80, ["83B5EB"], [new("AlchFortifyCarryWeight", 50)], 4.8f),
        new("PotatoSoup", "Potato Soup", 40, ["82C1C7"], [new("AlchFortifyHealRate", 25)]),
        new("CabbageSoup", "Cabbage Soup", 40, ["82C1C8"], [new("AlchFortifyMagickaRate", 25)]),
        new("TomatoSoup", "Tomato Soup", 40, ["82C1C9"], [new("AlchFortifyStaminaRate", 25)]),
        new("SweetRolls", "Sweet Rolls", 60, ["83B5ED"], [new("AlchFortifyMagicka", 40)]),
        new("Tart", "Fruit Tart", 60, ["83B5EE"], [new("AlchFortifyHealth", 40)]),
    };

    // ---- Baths

    public static readonly Benefit[] Bath =
        [new("AlchCureDisease", 5, 0), new("AlchFortifyHealRate", 20), new("AlchFortifyMagickaRate", 20), new("AlchFortifyStaminaRate", 20)];

    // ---- Library and training yard

    /// <param name="Skills">Name on the button, and name in the game.</param>
    public sealed record School(string Name, (string Shown, string Name)[] Skills);

    public static readonly School Combat = new("Combat",
        [("One-Handed", "OneHanded"), ("Two-Handed", "TwoHanded"), ("Archery", "Marksman"), ("Block", "Block"), ("Light Armor", "LightArmor"), ("Heavy Armor", "HeavyArmor")]);

    public static readonly School[] Schools =
    {
        Combat,
        new("Magic", [("Alteration", "Alteration"), ("Conjuration", "Conjuration"), ("Destruction", "Destruction"), ("Illusion", "Illusion"), ("Restoration", "Restoration"), ("Enchanting", "Enchanting")]),
        new("Trades", [("Smithing", "Smithing"), ("Alchemy", "Alchemy"), ("Speech", "Speechcraft"), ("Lockpicking", "Lockpicking"), ("Pickpocket", "Pickpocket"), ("Sneak", "Sneak")]),
    };

    // ---- Garden

    /// <param name="Items">What a basket holds, and how many of each.</param>
    public sealed record Crop(string Key, string Name, (string Item, int Count)[] Items);

    public static readonly Crop[] Crops =
    {
        new("Vegetables", "Vegetables", [("064B3F", 3), ("064B41", 3), ("064B40", 3), ("0669A5", 3), ("064B42", 3), ("10D666", 2)]),
        new("Orchard", "Apples and berries", [("064B2E", 4), ("064B2F", 4), ("05076E", 3), ("01B3BD", 3)]),
        new("Flowers", "Mountain flowers", [("077E1C", 3), ("077E1D", 3), ("077E1E", 3), ("045C28", 3), ("0889A2", 3)]),
        new("Mushrooms", "Mushrooms", [("04DA00", 2), ("04DA20", 2), ("04DA22", 2), ("04DA23", 2), ("04DA24", 2), ("04DA25", 2)]),
        new("Kitchen", "Wheat and garlic", [("04B0BA", 5), ("034D22", 4), ("0134AA", 4)]),
        new("Poisons", "Nightshade and deathbell", [("02F44C", 4), ("0516C8", 4)]),
    };

    // ---- Stables and Gatehouse

    /// <param name="Marker">Where the carriages of the game stop.</param>
    /// <param name="Crimes">Faction that keeps the bounty of the hold.</param>
    public sealed record Hold(string Capital, string Name, string Marker, string Crimes);

    public static readonly Hold[] Holds =
    {
        new("Whiterun", "Whiterun", "108D8D", "0267EA"),
        new("Solitude", "Haafingar", "0B09FF", "029DB0"),
        new("Markarth", "The Reach", "0B09FE", "02816C"),
        new("Riften", "The Rift", "0B0A00", "02816B"),
        new("Windhelm", "Eastmarch", "0B0EF6", "0267E3"),
        new("Morthal", "Hjaalmarch", "09F28A", "02816D"),
        new("Dawnstar", "The Pale", "09F270", "02816E"),
        new("Falkreath", "Falkreath", "0A6BEB", "028170"),
        new("Winterhold", "Winterhold", "09F289", "02816F"),
    };

    public const int CarriageFare = 50, EnvoyFee = 100;

    // ---- War room

    /// <param name="Needed">Adventurers it takes at least.</param>
    /// <param name="Danger">Percentage taken off the chances of success.</param>
    /// <param name="Loot">What the company brings back, twice when it goes well: leveled lists and items of the game, and how many of each.</param>
    /// <param name="Button">Shorter than the name: the buttons of a menu share one line.</param>
    public sealed record Expedition(string Key, string Name, string Button, int Needed, int Days, int Danger, (string Item, int Count)[] Loot);

    public static readonly Expedition[] Expeditions =
    {
        new("Hunt", "Hunt in the wilds", "Hunt", 1, 1, 0, [("10D9D3", 3), ("10D9D1", 2), ("0DB5D2", 2)]),
        new("Bandits", "Bandit camp", "Bandits", 2, 1, 20, [("0B420A", 1), ("00000F", 60)]),
        new("Dwemer", "Dwemer ruin", "Ruin", 3, 2, 35, [("070C1F", 1), ("068525", 1), ("00000F", 80)]),
        new("Barrow", "Draugr barrow", "Barrow", 4, 2, 45, [("0B4209", 1), ("068525", 1), ("00000F", 100)]),
        new("Dragon", "Dragon's lair", "Dragon", 6, 3, 70, [("03ADA4", 1), ("03ADA3", 1), ("0F77F6", 1), ("0F77F3", 1), ("068525", 1), ("00000F", 200)]),
    };

    // ---- Waitresses

    /// <summary>What the waitresses sell at the tables, items of the game: ale, Nord mead, wine, Alto wine, sweet roll.</summary>
    public static readonly string[] Drinks = { "034C5E", "034C5D", "03133C", "03133B", "064B3D" };

    /// <summary>Times what the game says they are worth: brought to the table, they cost more than at the counter of the baker.</summary>
    public const int DrinkMarkup = 2;
}
