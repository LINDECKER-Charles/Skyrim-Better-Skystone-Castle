namespace CastleWorks;

/// <summary>What can grow in the Terraced Gardens: the plants are the ones of the greenhouses of Hearthfire and of the wilds, and they give the items of the game.</summary>
static class GardenCrops
{
    /// <param name="Item">What a bed gives.</param>
    /// <param name="Yield">How many of them, each day.</param>
    /// <param name="Plant">Tree or flora of the game that lends its model.</param>
    /// <param name="Size">Scale of the plant: the ones that do not come from a greenhouse are too large for a bed.</param>
    public sealed record Crop(string Key, string Name, string Item, int Yield, string Plant, float Size = 1);

    /// <param name="Name">On the button.</param>
    public sealed record Family(string Key, string Name, Crop[] Crops);

    /// <summary>Added to, never reordered: a menu has room for nine crops, and a list keeps the order of its buttons.</summary>
    public static readonly Family[] Families =
    [
        new("Vegetables", "Vegetables and grain",
        [
            Greenhouse("Wheat", "Wheat", "04B0BA", 3, "0110CD"), Greenhouse("Potato", "Potatoes", "064B41", 3, "0110BA"), Greenhouse("Leek", "Leeks", "0669A5", 3, "010460"),
            Greenhouse("Cabbage", "Cabbages", "064B3F", 3, "01045E"), Greenhouse("Carrot", "Carrots", "064B40", 3, "0110B9"), Greenhouse("Gourd", "Gourds", "10D666", 2, "01045F"),
        ]),
        new("Flowers", "Flowers",
        [
            Greenhouse("BlueFlower", "Blue Mountain Flowers", "077E1C", 3, "0110BF"), Greenhouse("RedFlower", "Red Mountain Flowers", "077E1D", 3, "0110C1"),
            Greenhouse("PurpleFlower", "Purple Mountain Flowers", "077E1E", 3, "0110C0"), new("YellowFlower", "Yellow Mountain Flowers", "002A78:Dawnguard.esm", 2, "002A76:Dawnguard.esm", .5f),
            Greenhouse("Lavender", "Lavender", "045C28", 3, "010468"), Greenhouse("DragonsTongue", "Dragon's Tongue", "0889A2", 3, "010463"),
            Greenhouse("TundraCotton", "Tundra Cotton", "03F7F8", 3, "0110BB"), Greenhouse("Thistle", "Thistle", "0134AA", 3, "0110CC"),
            new("Gleamblossom", "Gleamblossom", "00B097:Dawnguard.esm", 2, "010F37:Dawnguard.esm", .55f),
        ]),
        new("Herbs", "Berries, herbs and poisons",
        [
            Greenhouse("Snowberry", "Snowberries", "01B3BD", 3, "0110CA"), Greenhouse("Juniper", "Juniper Berries", "05076E", 3, "010467"), Greenhouse("Jazbay", "Jazbay Grapes", "06AC4A", 2, "010466"),
            Greenhouse("CanisRoot", "Canis Root", "06ABCB", 2, "010461"), Greenhouse("SpikyGrass", "Grass Pods", "083E64", 3, "0110CB"), Greenhouse("CreepCluster", "Creep Cluster", "0B2183", 2, "0110BC"),
            Greenhouse("Nightshade", "Nightshade", "02F44C", 2, "010469"), Greenhouse("Deathbell", "Deathbell", "0516C8", 2, "010462"), Greenhouse("Nirnroot", "Nirnroot", "059B86", 1, "0110C8"),
        ]),
        new("Mushrooms", "Mushrooms",
        [
            Greenhouse("FlyAmanita", "Fly Amanita", "04DA00", 3, "0110C2"), Greenhouse("BleedingCrown", "Bleeding Crown", "04DA20", 3, "0110C3"), Greenhouse("WhiteCap", "White Cap", "04DA22", 3, "0110C4"),
            Greenhouse("ImpStool", "Imp Stool", "04DA23", 3, "0110C5"), Greenhouse("NamirasRot", "Namira's Rot", "04DA24", 3, "0110C6"), Greenhouse("Blisterwort", "Blisterwort", "04DA25", 3, "0110C7"),
            Greenhouse("ScalyPholiota", "Scaly Pholiota", "06F950", 2, "0110C9"), Greenhouse("MoraTapinella", "Mora Tapinella", "0EC870", 2, "0110BE"),
            Greenhouse("GlowingMushroom", "Glowing Mushrooms", "07EE01", 2, "010465"),
        ]),
        new("FarLands", "Marsh and Solstheim",
        [
            Greenhouse("SwampFungalPod", "Swamp Fungal Pods", "07E8B7", 2, "0110BD"), Greenhouse("GiantLichen", "Giant Lichen", "07E8C1", 2, "010464"), Solstheim("AshYam", "Ash Yams", "0206E7", 3, "0206E8", .75f),
            Solstheim("Scathecraw", "Scathecraw", "017E97", 2, "017E93", .33f), Solstheim("TramaRoot", "Trama Root", "017008", 2, "017005", .42f),
            Solstheim("AshCreepCluster", "Ash Creep Cluster", "01CD74", 2, "0195DC", .45f), Solstheim("AshenGrass", "Ashen Grass Pods", "016E26", 3, "016E24", .9f),
        ]),
    ];

    public static IEnumerable<Crop> All => Families.SelectMany(f => f.Crops);

    static Crop Greenhouse(string key, string name, string item, int yield, string plant) => new(key, name, item + ":Skyrim.esm", yield, plant + ":HearthFires.esm");

    static Crop Solstheim(string key, string name, string item, int yield, string plant, float size) => new(key, name, item + ":Dragonborn.esm", yield, plant + ":Dragonborn.esm", size);
}
