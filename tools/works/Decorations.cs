namespace CastleWorks;

/// <summary>The ten kinds of decoration sold in the showroom. Each one is bought once, for the whole castle: until then the castle goes
/// without it. Nothing that has a use belongs to a kind: furniture, containers, racks, lights and crafting stations stay as they are.</summary>
static class Decorations
{
    const string Castle = ":SkystoneCastle.esp";
    const string Skyrim = ":Skyrim.esm";

    /// <param name="Pieces">For each family of the kind, what takes the place of its members. Several pieces take turns.</param>
    public record Style(string Key, string Button, params string[][] Pieces);

    /// <param name="Models">Parts of the paths, under meshes, of the models that belong to the kind.</param>
    public record Kind(string Key, string Title, int Price, string Text, params string[] Models)
    {
        /// <summary>Models that a part above would catch by mistake.</summary>
        public string[] Except { get; init; } = Array.Empty<string>();

        /// <summary>Bases of the same size, which can stand for one another. The other members stay as built in every style.</summary>
        public string[][] Families { get; init; } = Array.Empty<string[]>();

        public Style[] Styles { get; init; } = Array.Empty<Style>();

        /// <summary>Height a piece hangs from, for those that are not all of the same size.</summary>
        public Dictionary<string, float> Heights { get; init; } = new();

        /// <summary>There from the start, because the rooms need it.</summary>
        public bool BuiltIn { get; init; }

        /// <summary>Also found in the rooms of this mod: the rest of what they hold tells what is in their containers.</summary>
        public bool InOurRooms { get; init; }

        public bool Has(string model) => Models.Any(model.Contains) && !Except.Any(model.Contains);

        /// <summary>Scale of a piece that takes the place of another, so that it hangs from the same point.</summary>
        public float Ratio(string from, string to) => Heights.TryGetValue(from, out var one) && Heights.TryGetValue(to, out var other) ? one / other : 1;
    }

    /// <summary>Interior cells of the castle that are open to the player.</summary>
    public static readonly string[] Cells =
    {
        "00Skystone", "00SkystoneArmory", "00SkystoneDining", "00SkystoneDisplay", "00SkystoneGarden", "00SkystoneGatehouse", "00SkystoneGuard", "00SkystoneStables",
        "00SkystoneUnderkeep",
    };

    static string[] Here(params string[] ids) => ids.Select(id => id.Contains(':') ? id : id + Castle).ToArray();

    static readonly Kind Carpets = new("Carpets", "Carpets", 2000, "Carpets for every room, from the throne room to the stables.", @"\rug", @"\la_rug", @"\la_sovrug", @"\dwerunner", @"\wrcastlerug", @"\wrjorrvaskrrug", @"\sovrug")
    {
        InOurRooms = true,
        Families = new[]
        {
            Here("82C1AF", "82C1AB", "82C1B1", "0E3ED0" + Skyrim),
            Here("821F68", "82C1AE", "821F65", "82C1E0", "0DEDDC" + Skyrim, "0E3ED2" + Skyrim, "0E9D7C" + Skyrim),
            Here("821F66", "82C1AC", "821F63", "82C1DE", "0E3ED1" + Skyrim),
            Here("821F67", "82C1AD", "821F64", "82C1DF", "0E3ED3" + Skyrim),
        },
        Styles = new Style[]
        {
            new("Red", "Red", Here("82C1AF"), Here("821F68"), Here("821F66"), Here("821F67")),
            new("Blue", "Blue", Here("82C1AB"), Here("82C1AE"), Here("82C1AC"), Here("82C1AD")),
            new("Green", "Green", Here("82C1B1"), Here("821F65"), Here("821F63"), Here("821F64")),
        },
    };

    static readonly Kind Heraldry = new("Heraldry", "Banners and shields", 3000, "Banners and shields with the arms of Skystone, on every wall that can bear them.",
        @"\la_bannerskystone", @"\la_shieldskystone", @"clutter\banners\", @"\winterholdbannerpost", @"\skuldafnbanneranchor", @"\wrjovaskrbanner", @"fancybanner")
    {
        InOurRooms = true,
        Families = new[] { Here("812C43", "812C42", "812C44", "812C45", "817D53"), Here("817D54", "817D55") },
        Styles = new Style[]
        {
            new("Red", "Red", Here("812C43"), Here("817D55")),
            new("Blue", "Blue", Here("817D53"), Here("817D54")),
            new("Green", "Green", Here("812C45"), Array.Empty<string>()),
            new("Black", "Black", Here("812C44"), Array.Empty<string>()),
        },
    };

    const string Elven = "012DBF:Dawnguard.esm", Horn = "024F20" + Skyrim, IronRing = "05F21D" + Skyrim, TwoRings = "0C4BC2" + Skyrim;

    static readonly Kind Chandeliers = new("Chandeliers", "Chandeliers", 2500, "The chandeliers of the castle, all of one make.", "chandel")
    {
        BuiltIn = true,
        InOurRooms = true,
        Families = new[] { new[] { Elven, Horn, IronRing, TwoRings } },
        Heights = new() { [Elven] = 280.7f, [Horn] = 220.5f, [IronRing] = 280.7f, [TwoRings] = 280.7f },
        Styles = new Style[]
        {
            new("Elven", "Snow elf", new[] { Elven }), new("Horn", "Horn", new[] { Horn }),
            new("Ring", "Iron ring", new[] { IronRing }), new("TwoRings", "Two iron rings", new[] { TwoRings }),
        },
    };

    /// Every painting has the same frame.
    static readonly string[] Wilderness = Here("72E820", "72E81E", "72E81C", "7101C9", "71A3EA", "71A3EC"), Nights = Here("6B4DBC", "7101C6", "7101D0", "71A3DD", "7101C5", "71A3D9"),
        Towers = Here("71A3DF", "7101D2", "72E81A", "71A3D7", "71A3DB");

    static readonly Kind Paintings = new("Paintings", "Paintings and trophies", 2500, "Paintings, maps, skulls and arms to look at.",
        @"lazz\paintings\", @"\wallart\", @"clutter\bones\", @"clutter\warhorns\", @"booksets\maps\", @"clutter\elderscroll\", @"\norhosmural", @"loadscreenart\loadscreeninstruments", @"loadscreenart\loadscreenspriggan",
        @"armor\blades\", @"armor\draugr\", @"armor\elven\", @"armor\glass\", @"armor\imperial\", @"armor\iron\", @"armor\nordplate\", @"armor\orcish\", @"armor\steel\", @"armor\wolf\", @"\armorsteelset",
        @"weapons\daedric\", @"weapons\dwarven\", @"weapons\ebony\", @"weapons\elven\", @"weapons\glass\", @"weapons\iron\", @"weapons\silver\", @"weapons\steel\", @"weapons\dragonbone\", @"weapons\stahlrim\")
    {
        Families = new[] { Wilderness.Concat(Nights).Concat(Towers).ToArray() },
        Styles = new Style[] { new("Wilderness", "Wilderness", Wilderness), new("Nights", "Moon and ice", Nights), new("Towers", "Towers and fires", Towers) },
    };

    static readonly Kind Tableware = new("Tableware", "Tableware and food", 1500, "Plates, goblets, bread, cheese and fruit on every table.",
        @"clutter\silver\", @"clutter\sovngarde\sovgoblet", @"clutter\sovngarde\sovbowl", @"clutter\glazedplate", @"clutter\glazedgoblet", @"clutter\glazedcup", @"clutter\glazedjug", @"clutter\glazedbowl",
        @"clutter\dining set\", @"clutter\food\", @"lazz\food\", @"oaristys\food\", @"loliceptresource\food\", @"ingredients\sweetroll", @"ingredients\stew", @"ingredients\venison", @"ingredients\pie")
    {
        Except = new[] { "candlestick" },
        Families = new[]
        {
            Here("149F6E", "82C1CB", "20B181"), Here("149F6C", "82C1CA", "20B183"), Here("144DED", "20B17D"), Here("149EF5", "20B15A", "20B186"), Here("149F6A", "20B17F"),
        },
        Styles = new Style[] { new("Gold", "Gilded", Here("20B181"), Here("20B183"), Here("20B17D"), Here("20B186"), Here("20B17F")) },
    };

    /// Wall lights, torches and floor lamps light the castle: they stay.
    static readonly Kind Candles = new("Candles", "Candles", 1200, "Candles and candlesticks on tables, desks and shelves.",
        @"clutter\candles\candlehorntable", @"clutter\candles\candlehornfloor", @"clutter\glazedcandles", @"\silvercandlestick", @"clutter\imperial\impcandle", @"oaristys\candles\", @"\candlelanternwithcandle");

    static readonly Kind Pottery = new("Pottery", "Pottery and baskets", 1200, "Urns, vases, baskets, and pots with what grows in them.",
        @"clutter\glazed02pottery", @"clutter\glazedpot", @"clutter\ruins\ruinspot", @"clutter\basket05", @"loliceptresource\basket\");

    /// <summary>Parts of the paths of the pots that things grow in, among all the kinds.</summary>
    public static readonly string[] Pots = { @"clutter\glazed02pottery", @"clutter\glazedpot", @"clutter\ruins\ruinspot", @"clutter\basket05", @"loliceptresource\basket\", @"\sbigplanter" };

    static readonly Kind Plants = new("Plants", "Plants and ivy", 2000, "Flowers and ferns in their planters, and ivy along the walls.",
        @"lazz\planters\", @"snowelf\planters\", @"\da13vine", @"\norvinefloor", @"farmhouse\ivy", @"\sbigplanter", @"blackreachtinymushroom", @"blackreachsmallmushroom", @"meshes\plants\")
    {
        InOurRooms = true,
    };

    static readonly Kind Books = new("Books", "Books and scrolls", 2000, "Books on every shelf, scrolls and papers on every desk.",
        @"clutter\books\", @"\scroll01", @"lazz\booksets\", @"\quillinkwellpaper", @"\dragonparchment", @"\loadscreenspelltome", @"\loadscreenbook", @"\dlc2mapsolstheim")
    {
        Except = new[] { @"booksets\maps\" },
    };

    static readonly Kind Bottles = new("Bottles", "Bottles and curiosities", 1500, "Wine, mead, potions, poisons and soul gems.",
        @"clutter\wine\", @"clutter\potions\", @"ingredients\mead", @"\dlc02cyrodilacwine", @"\alchemyclutter\", @"clutter\soulgem\", @"oaristys\soulgems\", @"critters\", @"\dweichorgoo", @"\azurascrystal", @"\azuraepiccrystal", @"\blackreachcrystal")
    {
        // Real soul gems lie on them.
        Except = new[] { "soulgemholder" },
    };

    /// <summary>In the order of the stands.</summary>
    public static readonly Kind[] All = { Carpets, Heraldry, Chandeliers, Paintings, Tableware, Candles, Pottery, Plants, Books, Bottles };

    /// <param name="model">Path as in a record, with or without its first folder.</param>
    public static Kind Of(string model)
    {
        string path = model.ToLowerInvariant();
        if (!path.StartsWith(@"meshes\", StringComparison.Ordinal)) path = @"meshes\" + path;
        return All.FirstOrDefault(k => k.Has(path));
    }
}
