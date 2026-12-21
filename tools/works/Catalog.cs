using Noggog;

namespace CastleWorks;

/// <summary>Everything that can be bought, with its price and its text. Where it goes in the castle is in <see cref="Rooms"/>.</summary>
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

    // ---- Decorations

    /// <summary>A style is bought once for the whole castle. It takes the place of the pieces a room was built with.</summary>
    /// <param name="Size">Scale of the new piece for a replaced piece of scale 1.</param>
    /// <param name="MaxSize">Upper limit of the resulting scale.</param>
    /// <param name="Alike">Pieces that already look like this style: a room that only has those does not offer it.</param>
    public record Style(string Key, string Button, string Title, int Price, string Text, string Piece, float Size = 1, float MaxSize = 10, params string[] Alike)
    {
        public bool IsIn(IEnumerable<string> pieces) => pieces.All(p => p == Piece || Alike.Contains(p));
    }

    /// <param name="Pieces">Bases that belong to this kind of decoration when they are found in a room.</param>
    /// <param name="CanBeEmpty">The room may go without: not for what holds its lights.</param>
    public record Decoration(string Key, string Button, string Question, bool CanBeEmpty, string[] Pieces, Style[] Styles);

    /// <summary>Round rugs are sunk into the floor and have no counterpart in other colours: a rectangular one replaces them.</summary>
    public const string RoundRug = "A555EA" + Castle;

    /// <summary>Ends and middle of the long carpet. It has no counterpart either: a row of rectangular rugs replaces it.</summary>
    public static readonly string[] Runner = { "82C1DE" + Castle, "82C1DF" + Castle, "82C1E0" + Castle };

    /// <summary>Length of the rectangular rugs of the castle, all of the same size.</summary>
    public const float RugLength = 428;

    /// <summary>All the chandeliers below hang from the same height as this one.</summary>
    public const string ElvenChandelier = "012DBF:Dawnguard.esm";

    public static readonly Decoration Carpets = new("Carpets", "Carpets", "Which carpet should lie in this room?", true,
        new[] { "82C1AF" + Castle, "82C1AB" + Castle, "82C1B1" + Castle, RoundRug }.Concat(Runner).ToArray(),
        new Style[]
        {
            new("CarpetsRed", "Red", "Red carpets", 500, "Red carpets, for every room of the castle.", "82C1AF" + Castle, Alike: Runner),
            new("CarpetsBlue", "Blue", "Blue carpets", 500, "Blue carpets, for every room of the castle.", "82C1AB" + Castle),
            new("CarpetsGreen", "Green", "Green carpets", 500, "Green carpets, for every room of the castle.", "82C1B1" + Castle),
        });

    public static readonly Decoration Banners = new("Banners", "Banners", "Which banners should hang in this room?", true,
        new[] { "812C43" + Castle, "812C42" + Castle, "812C44" + Castle, "817D53" + Castle, "812C45" + Castle },
        new Style[]
        {
            new("BannersBlack", "Black", "Black banners", 750, "Black banners of Skystone, for every room of the castle.", "812C44" + Castle),
            new("BannersRed", "Red", "Red banners", 750, "Red banners of Skystone, for every room of the castle.", "812C43" + Castle, Alike: "812C42" + Castle),
            new("BannersBlue", "Blue", "Blue banners", 750, "Blue banners of Skystone, for every room of the castle.", "817D53" + Castle),
            new("BannersGreen", "Green", "Green banners", 750, "Green banners of Skystone, for every room of the castle.", "812C45" + Castle),
        });

    /// Planters that stand on the floor, not the herbs and pots of the workshops.
    public static readonly Decoration Ornaments = new("Ornaments", "Plants and statues", "What should stand along the walls of this room?", true,
        new[] { "A04167" + Castle, "A0416A" + Castle, "A0416D" + Castle },
        new Style[]
        {
            new("OrnamentsFerns", "Glazed ferns", "Glazed ferns", 750, "Ferns in glazed pots, for every room of the castle.",
                "AC4D5F" + Castle, 1.9f, 1.3f),
            new("OrnamentsCandles", "Candelabras", "Candelabras", 1000, "Wrought iron candelabras, for every room of the castle.",
                "0CE026" + Skyrim, 1.5f, 1.1f),
            new("OrnamentsMara", "Statues of Mara", "Statues of Mara", 2000, "Statues of Mara, for every room of the castle.",
                "0E3FC7" + Skyrim, 1.05f, .9f),
        });

    public static readonly Decoration Chandeliers = new("Chandeliers", "Chandeliers", "Which chandelier should hang in this room?", false,
        new[] { ElvenChandelier, "08D28A" + Skyrim },
        new Style[]
        {
            new("ChandeliersHorn", "Horn", "Horn chandeliers", 500, "Chandeliers of carved horn, for every room of the castle.", "024F20" + Skyrim, 1.28f),
            new("ChandeliersIron", "Iron ring", "Iron ring chandeliers", 750, "Chandeliers with a single iron ring, for every room of the castle.", "05F21D" + Skyrim),
            new("ChandeliersTiered", "Two iron rings", "Two-tiered chandeliers", 1000, "Chandeliers with two iron rings, for every room of the castle.", "0C4BC2" + Skyrim),
        });

    public static readonly Decoration[] Decorations = { Carpets, Banners, Ornaments, Chandeliers };
}
