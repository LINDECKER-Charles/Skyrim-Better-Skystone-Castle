using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Lazz's decoration, as the themes see it. Each free piece of the castle that a kind tags falls into one group,
/// <c>&lt;Kind&gt;.&lt;Style&gt;@&lt;Zone&gt;</c>, whose layer starts off; the chandeliers, and the glows hanging with them, fall into the fixtures of their
/// zone, which start on. What a piece holds goes with it: the plants and soil of a pot, the loose items lying in a bowl. Nothing that has a use
/// belongs to a kind: furniture, containers, racks, displays, lights, crafting stations, and the items, flora and books the player takes or reads,
/// stay as they are.</summary>
/// <remarks>Mutagen, Noggog and <see cref="Geometry"/> only, so that the audit can compile this file as it is.</remarks>
static class CastleDecor
{
    const string Castle = ":SkystoneCastle.esp";
    const string Skyrim = ":Skyrim.esm";
    static readonly ModKey Main = ModKey.FromFileName("BetterSkystoneCastle.esp");

    /// <summary>Styles of the originals: outside any family, in a family, and the banner posts that hold a family banner.</summary>
    public const string Common = "Common", Built = "Built", Posts = "Posts";

    /// <summary>A post this close to a <see cref="Built"/> banner holds it, and a glow this close to a chandelier hangs with it.</summary>
    public const float PostReach = 64, GlowReach = 64;

    /// <summary>The only kind whose originals are fixtures rather than layers.</summary>
    public const string Chandeliers = "Chandeliers";

    public const string Heraldry = "Heraldry";

    /// <summary>Today's style copies, which a theme may carry: for each family of the kind, the bases that take turns. An empty entry keeps the
    /// original base.</summary>
    public record Variant(string Key, params string[][] Pieces);

    /// <param name="Models">Parts of the paths, under meshes, of the models that belong to the kind.</param>
    public record Kind(string Key, params string[] Models)
    {
        /// <summary>Models that a part above would catch by mistake.</summary>
        public string[] Except { get; init; } = [];

        /// <summary>Bases of the same size, which can stand for one another. A piece in a family is <see cref="Built"/>, the others
        /// <see cref="Common"/>.</summary>
        public string[][] Families { get; init; } = [];

        public Variant[] Variants { get; init; } = [];

        /// <summary>Height a piece hangs from, for those that are not all of the same size.</summary>
        public Dictionary<string, float> Heights { get; init; } = new();

        /// <summary>Also found in the rooms of this mod.</summary>
        public bool InOurRooms { get; init; }

        /// <summary>Decoration outside only (<see cref="Exterior.World"/>).</summary>
        public bool OutsideOnly { get; init; }

        public bool IsFixture => Key == Chandeliers;

        /// <param name="model">Lower case, under meshes.</param>
        public bool Has(string model) => Models.Any(model.Contains) && !Except.Any(model.Contains);

        /// <summary>Index of the family of a base, or -1.</summary>
        public int FamilyOf(FormKey piece) => Array.FindIndex(Families, f => f.Contains(piece.ToString()));

        /// <summary>Scale of a piece that takes the place of another, so that it hangs from the same point.</summary>
        public float Ratio(string from, string to) => Heights.TryGetValue(from, out var one) && Heights.TryGetValue(to, out var other) ? one / other : 1;

        /// <summary>Styles a group of this kind may have.</summary>
        public IEnumerable<string> Styles => new[] { Common, Built }.Concat(Key == Heraldry ? [Posts] : []).Concat(Variants.Select(v => v.Key));
    }

    /// <summary>Interior cells of the castle that are open to the player, in no particular order: they are read in the order of the castle's records.</summary>
    public static readonly string[] Cells =
    {
        "00Skystone", "00SkystoneArmory", "00SkystoneDining", "00SkystoneDisplay", "00SkystoneGarden", "00SkystoneGatehouse", "00SkystoneGuard", "00SkystoneStables",
        "00SkystoneUnderkeep",
    };

    /// <summary>Pieces that <c>tools/works/layouts/rooms.json</c> places and that are decoration all the same, by room and by the start of their
    /// key. They are classified with the castle's own pieces of their cell. Every other piece of a room stays as the room decides.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> RoomDecor = new Dictionary<string, string[]>
    {
        // The heraldry of the walled armory alcoves. Its candle sconces light the alcoves: they stay.
        ["ArmoryWorkshop"] = ["post:", "banner:", "shield:"],
    };

    public static bool IsRoomDecor(string room, string piece) => RoomDecor.TryGetValue(room, out var starts) && starts.Any(s => piece.StartsWith(s, StringComparison.Ordinal));

    /// <summary>References that the player made by hand in the Creation Kit, in the main plugin, in a cell of the castle, and that are decoration all
    /// the same: by cell, their FormIDs. Every other hand-made reference stays as it is: nothing tells a mural from a tool but the eye.</summary>
    public static readonly IReadOnlyDictionary<string, uint[]> HandDecor = new Dictionary<string, uint[]>
    {
        // The fencing room: the Skystone shield, the bear mural and the map of Solstheim. The display weapons, the war table with its map,
        // quill and candle, the trophy and the statues are what the room is for: they stay.
        ["00SkystoneArmory"] = [0x0102B4, 0x0102BC, 0x0102BD],
    };

    public static bool IsHandDecor(string cell, FormKey piece) => piece.ModKey == Main && HandDecor.TryGetValue(cell, out var ids) && ids.Contains(piece.ID);

    static string[] Here(params string[] ids) => ids.Select(id => id.Contains(':') ? id : id + Castle).ToArray();

    /// <summary>The rugs that a theme lays in place of Lazz's are flat, at the height of the feet of what stands on them: this much higher, they no longer flicker with those.</summary>
    public const float RugLift = .3f;

    static readonly Kind CarpetKind = new("Carpets", @"\rug", @"\la_rug", @"\la_sovrug", @"\dwerunner", @"\wrcastlerug", @"\wrjorrvaskrrug", @"\sovrug")
    {
        InOurRooms = true,
        Families =
        [
            Here("82C1AF", "82C1AB", "82C1B1", "0E3ED0" + Skyrim),
            Here("821F68", "82C1AE", "821F65", "82C1E0", "0DEDDC" + Skyrim, "0E3ED2" + Skyrim, "0E9D7C" + Skyrim),
            Here("821F66", "82C1AC", "821F63", "82C1DE", "0E3ED1" + Skyrim),
            Here("821F67", "82C1AD", "821F64", "82C1DF", "0E3ED3" + Skyrim),
        ],
        Variants =
        [
            new("Red", Here("82C1AF"), Here("821F68"), Here("821F66"), Here("821F67")),
            new("Blue", Here("82C1AB"), Here("82C1AE"), Here("82C1AC"), Here("82C1AD")),
            new("Green", Here("82C1B1"), Here("821F65"), Here("821F63"), Here("821F64")),
        ],
    };

    static readonly Kind HeraldryKind = new(Heraldry,
        @"\la_bannerskystone", @"\la_shieldskystone", @"clutter\banners\", @"\winterholdbannerpost", @"\skuldafnbanneranchor", @"\wrjovaskrbanner", @"fancybanner")
    {
        InOurRooms = true,
        // Banners first: a post holds a banner of the first family.
        Families = [Here("812C43", "812C42", "812C44", "812C45", "817D53"), Here("817D54", "817D55")],
        Variants =
        [
            new("Red", Here("812C43"), Here("817D55")),
            new("Blue", Here("817D53"), Here("817D54")),
            new("Green", Here("812C45"), []),
            new("Black", Here("812C44"), []),
        ],
    };

    const string Elven = "012DBF:Dawnguard.esm", Horn = "024F20" + Skyrim, IronRing = "05F21D" + Skyrim, TwoRings = "0C4BC2" + Skyrim;

    static readonly Kind ChandelierKind = new(Chandeliers, "chandel")
    {
        InOurRooms = true,
        Families = [[Elven, Horn, IronRing, TwoRings]],
        Heights = new() { [Elven] = 280.7f, [Horn] = 220.5f, [IronRing] = 280.7f, [TwoRings] = 280.7f },
        Variants = [new("Elven", [Elven]), new("Horn", [Horn]), new("Ring", [IronRing]), new("TwoRings", [TwoRings])],
    };

    /// Every painting has the same frame.
    static readonly string[] Wilderness = Here("72E820", "72E81E", "72E81C", "7101C9", "71A3EA", "71A3EC"), Nights = Here("6B4DBC", "7101C6", "7101D0", "71A3DD", "7101C5", "71A3D9"),
        Towers = Here("71A3DF", "7101D2", "72E81A", "71A3D7", "71A3DB");

    static readonly Kind PaintingKind = new("Paintings",
        @"lazz\paintings\", @"\wallart\", @"clutter\bones\", @"clutter\warhorns\", @"booksets\maps\", @"clutter\elderscroll\", @"\norhosmural", @"loadscreenart\loadscreeninstruments", @"loadscreenart\loadscreenspriggan",
        @"armor\blades\", @"armor\draugr\", @"armor\elven\", @"armor\glass\", @"armor\imperial\", @"armor\iron\", @"armor\nordplate\", @"armor\orcish\", @"armor\steel\", @"armor\wolf\", @"\armorsteelset",
        @"weapons\daedric\", @"weapons\dwarven\", @"weapons\ebony\", @"weapons\elven\", @"weapons\glass\", @"weapons\iron\", @"weapons\silver\", @"weapons\steel\", @"weapons\dragonbone\", @"weapons\stahlrim\")
    {
        Families = [Wilderness.Concat(Nights).Concat(Towers).ToArray()],
        Variants = [new("Wilderness", Wilderness), new("Nights", Nights), new("Towers", Towers)],
    };

    static readonly Kind TablewareKind = new("Tableware",
        @"clutter\silver\", @"clutter\sovngarde\sovgoblet", @"clutter\sovngarde\sovbowl", @"clutter\glazedplate", @"clutter\glazedgoblet", @"clutter\glazedcup", @"clutter\glazedjug", @"clutter\glazedbowl",
        @"clutter\dining set\", @"clutter\food\", @"lazz\food\", @"oaristys\food\", @"loliceptresource\food\", @"ingredients\sweetroll", @"ingredients\stew", @"ingredients\venison", @"ingredients\pie")
    {
        Except = ["candlestick"],
        Families = [Here("149F6E", "82C1CB", "20B181"), Here("149F6C", "82C1CA", "20B183"), Here("144DED", "20B17D"), Here("149EF5", "20B15A", "20B186"), Here("149F6A", "20B17F")],
        Variants = [new("Gold", Here("20B181"), Here("20B183"), Here("20B17D"), Here("20B186"), Here("20B17F"))],
    };

    /// Wall lights, torches and floor lamps light the castle: they stay.
    static readonly Kind CandleKind = new("Candles",
        @"clutter\candles\candlehorntable", @"clutter\candles\candlehornfloor", @"clutter\glazedcandles", @"\silvercandlestick", @"clutter\imperial\impcandle", @"oaristys\candles\", @"\candlelanternwithcandle");

    static readonly Kind PotteryKind = new("Pottery", @"clutter\glazed02pottery", @"clutter\glazedpot", @"clutter\ruins\ruinspot", @"clutter\basket05", @"loliceptresource\basket\");

    /// <summary>Parts of the paths of the pots that things grow in, among all the kinds.</summary>
    public static readonly string[] Pots = [@"clutter\glazed02pottery", @"clutter\glazedpot", @"clutter\ruins\ruinspot", @"clutter\basket05", @"loliceptresource\basket\", @"\sbigplanter", @"\planter04base"];

    static readonly Kind PlantKind = new("Plants",
        @"lazz\planters\", @"snowelf\planters\", @"\da13vine", @"\norvinefloor", @"farmhouse\ivy", @"\sbigplanter", @"blackreachtinymushroom", @"blackreachsmallmushroom", @"meshes\plants\")
    {
        InOurRooms = true,
    };

    static readonly Kind BookKind = new("Books",
        @"clutter\books\", @"\scroll01", @"lazz\booksets\", @"\quillinkwellpaper", @"\dragonparchment", @"\loadscreenspelltome", @"\loadscreenbook", @"\dlc2mapsolstheim")
    {
        Except = [@"booksets\maps\"],
    };

    static readonly Kind BottleKind = new("Bottles",
        @"clutter\wine\", @"clutter\potions\", @"ingredients\mead", @"\dlc02cyrodilacwine", @"\alchemyclutter\", @"clutter\soulgem\", @"oaristys\soulgems\", @"critters\", @"\dweichorgoo", @"\azurascrystal", @"\azuraepiccrystal", @"\blackreachcrystal")
    {
        // Real soul gems lie on them.
        Except = ["soulgemholder"],
    };

    /// The goddess of the fountain and the one of the hot spring. Inside, a statue is what its room is for.
    static readonly Kind StatueKind = new("Statuary", @"clutter\statues\statuedibella") { OutsideOnly = true };

    /// <summary>The kinds, in the order of the former stands, then the one that only the outside has.</summary>
    public static readonly Kind[] All = [CarpetKind, HeraldryKind, ChandelierKind, PaintingKind, TablewareKind, CandleKind, PotteryKind, PlantKind, BookKind, BottleKind, StatueKind];

    public static Kind ByKey(string key) => All.FirstOrDefault(k => k.Key == key) ?? throw new InvalidOperationException($"there is no kind of decoration {key}");

    /// <param name="model">Path as in a record, with or without its first folder.</param>
    public static Kind Of(string model)
    {
        string path = Path(model);
        return All.FirstOrDefault(k => k.Has(path));
    }

    static string Path(string model)
    {
        string path = model.ToLowerInvariant();
        return path.StartsWith(@"meshes\", StringComparison.Ordinal) ? path : @"meshes\" + path;
    }

    public static bool IsPost(string model) => Path(model).Contains(@"\winterholdbannerpost");

    public static bool IsGlow(string model) => Path(model).Contains("fxglow");

    /// <summary>Model of a static or a movable static, the only bases a kind tags. Null for anything else.</summary>
    public static string ModelOf(IPlacedObjectGetter piece, ILinkCache cache) =>
        cache.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var record) ? record switch
        {
            IStaticGetter still => still.Model?.File.GivenPath,
            IMoveableStaticGetter moving => moving.Model?.File.GivenPath,
            _ => null,
        } : null;

    /// <summary>Kind of a piece whatever shows or hides it: what the audit asks of a built plugin.</summary>
    public static Kind KindOf(IPlacedObjectGetter piece, ILinkCache cache) => ModelOf(piece, cache) is { } model ? Of(model) : null;

    const int Hidden = 0x20 | 0x800;

    /// <summary>Shown as it is by the castle: nothing else shows or hides it.</summary>
    public static bool IsFree(IPlacedObjectGetter piece) =>
        (piece.MajorRecordFlagsRaw & Hidden) == 0 && piece.EnableParent == null && piece.VirtualMachineAdapter == null && piece.Placement != null;

    /// <summary>A group of originals or of a variant, and its layer marker.</summary>
    public readonly record struct Group(string Kind, string Style, string Zone)
    {
        public const string KeyStart = "marker:Layer:", EditorIdStart = "BSC_Layer_";

        /// <summary><c>Carpets.Built@ThroneRoom</c>.</summary>
        public string Name => $"{Kind}.{Style}@{Zone}";

        /// <summary>FormID key of its layer marker, in the main file.</summary>
        public string Key => KeyStart + Name;

        public string EditorId => $"{EditorIdStart}{Kind}_{Style}_{Zone}";

        /// <summary>A group of the castle's own pieces, not of today's style copies.</summary>
        public bool IsOriginal => Style is Common or Built or Posts;

        public static bool TryParseEditorId(string editorId, out Group group)
        {
            group = default;
            if (editorId?.StartsWith(EditorIdStart, StringComparison.Ordinal) != true) return false;
            var parts = editorId[EditorIdStart.Length..].Split('_');
            if (parts.Length != 3 || parts.Any(p => p.Length == 0)) return false;
            group = new(parts[0], parts[1], parts[2]);
            return true;
        }
    }

    /// <summary><see cref="Shell"/>, the castle's own walls, is no longer for a theme to hide: its markers stay for the saves that know them.</summary>
    /// <remarks>Their FormIDs are given in this order: a new part goes last.</remarks>
    public enum FixturePart { Built, Common, Lights, Shell, Hidden }

    /// <summary>A marker that the bare castle shows and that an element may hide.</summary>
    /// <param name="Piece"><see cref="FixturePart.Hidden"/> only: the one reference that follows it. Themes hide different things of a room.</param>
    public readonly record struct Fixture(FixturePart Part, string Zone, FormKey Piece = default)
    {
        /// <summary><c>Fixture.Built@ThroneNave</c>, <c>Lights@ThroneRoom</c>, <c>Shell@ThroneRoom</c>, <c>Hidden@DiningHall:2EBB77:SkystoneCastle.esp</c>.</summary>
        public string Name => Part == FixturePart.Hidden ? $"{Part}@{Zone}:{Piece}" : Part >= FixturePart.Lights ? $"{Part}@{Zone}" : $"Fixture.{Part}@{Zone}";

        /// <summary>FormID key of its marker, in the main file.</summary>
        public string Key => Part == FixturePart.Hidden ? $"marker:{Part}:{Piece}" : Part >= FixturePart.Lights ? $"marker:{Part}:{Zone}" : $"marker:Fixture:{Part}:{Zone}";

        public string EditorId => Part == FixturePart.Hidden ? $"BSC_{Part}_{Zone}_{Piece.ID:X6}{(Piece.ModKey == Main ? "Own" : "")}" : Part >= FixturePart.Lights ? $"BSC_{Part}_{Zone}" : $"BSC_Fixture_{Part}_{Zone}";

        /// <summary>The parts that a zone has once, whose FormIDs are kept from the start.</summary>
        public static IEnumerable<FixturePart> ZoneParts => Enum.GetValues<FixturePart>().Where(p => p != FixturePart.Hidden);

        public static bool TryParseEditorId(string editorId, out Fixture fixture)
        {
            fixture = default;
            if (editorId == null) return false;
            foreach (var part in ZoneParts)
            {
                string start = new Fixture(part, "").EditorId;
                if (editorId.StartsWith(start, StringComparison.Ordinal) && editorId.Length > start.Length && !editorId[start.Length..].Contains('_'))
                {
                    fixture = new(part, editorId[start.Length..]);
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>A selector of a theme file: <c>&lt;Kind&gt;[.&lt;Style&gt;]@&lt;Zones&gt;</c> for groups, <c>Fixture[.Built|.Common]@&lt;Zones&gt;</c> for
    /// fixtures.</summary>
    /// <param name="Style">Null for every group of originals (<see cref="Common"/>, <see cref="Built"/>, and <see cref="Posts"/> for heraldry),
    /// or for both fixtures.</param>
    /// <param name="Zones">A zone expression (<see cref="CastleWorks.Zones.Expand"/>).</param>
    public readonly record struct Selector(string Kind, string Style, string Zones)
    {
        public const string Fixture = "Fixture";

        public bool IsFixture => Kind == Fixture;

        public static Selector Parse(string text)
        {
            int at = text?.IndexOf('@') ?? -1;
            if (at <= 0 || at == text.Length - 1) throw new InvalidOperationException($"\"{text}\" is not a selector: <Kind>[.<Style>]@<Zone|Cell|*|#Set>");
            var head = text[..at].Split('.');
            if (head.Length > 2 || head.Any(h => h.Length == 0)) throw new InvalidOperationException($"\"{text}\" is not a selector: <Kind>[.<Style>]@<Zone|Cell|*|#Set>");
            var selector = new Selector(head[0], head.Length == 2 ? head[1] : null, text[(at + 1)..]);
            if (selector.IsFixture)
            {
                if (selector.Style is not (null or nameof(FixturePart.Built) or nameof(FixturePart.Common))) throw new InvalidOperationException($"\"{text}\": a fixture is Built or Common");
            }
            else if (!ByKey(selector.Kind).Styles.Contains(selector.Style ?? Common)) throw new InvalidOperationException($"\"{text}\": {selector.Kind} has no style {selector.Style}");
            return selector;
        }

        /// <summary>Styles a group must have to match.</summary>
        public IEnumerable<string> Styles => Style != null ? [Style] : IsFixture ? [nameof(FixturePart.Built), nameof(FixturePart.Common)] : [Common, Built, Posts];

        public override string ToString() => Style == null ? $"{Kind}@{Zones}" : $"{Kind}.{Style}@{Zones}";
    }

    /// <summary>A piece of the castle that a kind tags, and where it goes.</summary>
    /// <param name="Family">Index of its family in the kind, or -1.</param>
    /// <param name="Turn">Number of the piece in its kind, over the whole run: the bases of a variant or a restyle take turns by it.</param>
    /// <param name="Held">What would hang in the air without it, and follows it: the plants and soil of a pot.</param>
    public sealed record Piece(IPlacedObjectGetter Placed, Kind Kind, string Style, string Zone, int Family, int Turn, IReadOnlyList<IPlacedObjectGetter> Held)
    {
        /// <summary>The layer the piece follows. None for a chandelier.</summary>
        public Group? Group => Kind.IsFixture ? null : new Group(Kind.Key, Style, Zone);

        /// <summary>The fixture the piece follows. None but for a chandelier.</summary>
        public Fixture? Fixture => Kind.IsFixture ? new Fixture(Style == Built ? FixturePart.Built : FixturePart.Common, Zone) : null;

        /// <summary>FormID key of its copy in a variant: the one of today's style copies.</summary>
        public string VariantKey(string variant) => $"kind:{Kind.Key}:{variant}:{Placed.FormKey.ID:X6}";

        /// <summary>Base and scale of its copy in a variant, as today. None outside a family.</summary>
        public (FormKey Base, float Scale)? Variant(string variant)
        {
            if (Family < 0) return null;
            var choices = Kind.Variants.Single(v => v.Key == variant).Pieces[Family];
            string old = Placed.Base.FormKey.ToString(), now = choices.Length == 0 ? old : choices[Turn % choices.Length];
            return (FormKey.Factory(now), MathF.Round((Placed.Scale ?? 1) * Kind.Ratio(old, now), 3));
        }

        /// <summary>Where its copy in a variant stands: on its own spot, but for a rug (<see cref="RugLift"/>).</summary>
        public P3Float VariantPosition => Placed.Placement.Position + new P3Float(0, 0, Kind == CarpetKind ? RugLift : 0);
    }

    /// <summary>A glow that hangs with a chandelier, and the fixture of that chandelier.</summary>
    public sealed record Glow(IPlacedObjectGetter Placed, Fixture Fixture);

    /// <summary>What one cell holds of the decoration.</summary>
    public sealed record CellDecor(string Cell, IReadOnlyList<Piece> Pieces, IReadOnlyList<Glow> Glows);

    /// <summary>Classifies the cells of one run. Feed the castle's cells in the order of its records, then our rooms: a piece's
    /// <see cref="Piece.Turn"/> counts the pieces of its kind before it, as the copies of today's styles did.</summary>
    public sealed class Classifier(ILinkCache cache, Func<string, P3Float, string> zoneOf)
    {
        /// A planter that stands on furniture tells what is stored in it.
        const float FloorTolerance = 10;

        /// Floor of a tower, that the castle shrinks into the soil of its pots.
        static readonly FormKey Soil = FormKey.Factory("1096C3:Skyrim.esm");
        const float LargestSoil = .15f, UnderPot = 2, OverPot = 8;

        readonly Dictionary<Kind, int> counts = All.ToDictionary(k => k, _ => 0);

        /// <summary>Pieces of each kind so far.</summary>
        public IReadOnlyDictionary<Kind, int> Counts => counts;

        /// <summary>A cell of the castle: its free pieces, then the room pieces of <see cref="RoomDecor"/> placed in it.</summary>
        /// <param name="pieces">Every reference of the cell, the castle's own.</param>
        /// <param name="taken">References that the rooms already decide: they stay out.</param>
        /// <param name="roomDecor">Pieces of <see cref="RoomDecor"/> in this cell, placed by the works.</param>
        public CellDecor Castle(string cell, IReadOnlyList<IPlacedObjectGetter> pieces, Func<FormKey, bool> taken, IReadOnlyList<IPlacedObjectGetter> roomDecor = null)
        {
            var ordered = pieces.OrderBy(p => p.FormKey.ID).ToList();
            var found = new List<(IPlacedObjectGetter Placed, Kind Kind)>();
            foreach (var piece in ordered.Where(p => IsFree(p) && !taken(p.FormKey)).Concat((roomDecor ?? []).OrderBy(p => p.FormKey.ID)))
                if (ModelOf(piece, cache) is { } model && Of(model) is { } kind && (!kind.OutsideOnly || cell == Exterior.World)) found.Add((piece, kind));
            var held = new HashSet<FormKey>();
            var result = found.Select(f => Classify(cell, f.Placed, f.Kind, GrowingIn(f.Placed, ordered, taken).Where(p => held.Add(p.FormKey)).ToList())).ToList();
            // After Classify: a piece left out still counts in the turns of its kind, so the copies of the others keep their bases.
            result = WithoutHolders(result, ordered.Where(p => IsLoose(p) && !taken(p.FormKey) && !held.Contains(p.FormKey)));
            return new(cell, WithPosts(result), GlowsOf(cell, ordered.Where(p => IsFree(p) && !taken(p.FormKey)), result));
        }

        /// <summary>The references of <see cref="HandDecor"/> in a cell of the castle. Call it once every other piece of the run is classified: a
        /// piece found by hand then never shifts the <see cref="Piece.Turn"/> of one found before, which picks the base of its copies.</summary>
        /// <param name="pieces">References of the main plugin in the cell; those that <see cref="HandDecor"/> does not name stay out.</param>
        public CellDecor Hand(string cell, IReadOnlyList<IPlacedObjectGetter> pieces)
        {
            var result = new List<Piece>();
            foreach (var piece in pieces.Where(p => IsHandDecor(cell, p.FormKey)).OrderBy(p => p.FormKey.ID))
            {
                var kind = ModelOf(piece, cache) is { } model ? Of(model) : null;
                if (kind == null || kind.IsFixture) throw new InvalidOperationException($"{piece.FormKey} of {cell} is named as decoration made by hand, but no kind of decoration tags it");
                result.Add(Classify(cell, piece, kind, []));
            }
            return new(cell, WithPosts(result), []);
        }

        /// <summary>A room of this mod: the pieces of the kinds found there too, the plants only on the floor.</summary>
        /// <param name="floor">Height of the room's floor.</param>
        public CellDecor OurRoom(string cell, IReadOnlyList<IPlacedObjectGetter> pieces, float floor)
        {
            var result = new List<Piece>();
            foreach (var piece in pieces.OrderBy(p => p.FormKey.ID))
                if (ModelOf(piece, cache) is { } model && Of(model) is { InOurRooms: true } kind && (kind.Key != "Plants" || piece.Placement.Position.Z - floor < FloorTolerance))
                    result.Add(Classify(cell, piece, kind, []));
            return new(cell, WithPosts(result), []);
        }

        Piece Classify(string cell, IPlacedObjectGetter placed, Kind kind, IReadOnlyList<IPlacedObjectGetter> growing)
        {
            int family = kind.FamilyOf(placed.Base.FormKey);
            return new Piece(placed, kind, family < 0 ? Common : Built, zoneOf(cell, placed.Placement.Position), family, counts[kind]++, growing);
        }

        /// <summary>A post near a banner of the first family holds it.</summary>
        List<Piece> WithPosts(List<Piece> pieces)
        {
            var banners = pieces.Where(p => p.Kind.Key == Heraldry && p.Family == 0).Select(p => p.Placed.Placement.Position).ToList();
            return pieces.Select(p => p.Kind.Key == Heraldry && p.Family < 0 && ModelOf(p.Placed, cache) is { } model && IsPost(model)
                && banners.Any(b => Distance(b, p.Placed.Placement.Position) <= PostReach) ? p with { Style = Posts } : p).ToList();
        }

        List<Glow> GlowsOf(string cell, IEnumerable<IPlacedObjectGetter> free, List<Piece> pieces)
        {
            var chandeliers = pieces.Where(p => p.Kind.IsFixture).ToList();
            var glows = new List<Glow>();
            foreach (var glow in free.Where(p => ModelOf(p, cache) is { } model && IsGlow(model)))
            {
                var near = chandeliers.Select(c => (c, d: Distance(c.Placed.Placement.Position, glow.Placement.Position))).Where(c => c.d <= GlowReach).OrderBy(c => c.d).FirstOrDefault().c;
                if (near != null) glows.Add(new Glow(glow, near.Fixture.Value));
            }
            return glows;
        }

        /// <summary>A piece that holds an item the player takes stays out of the decoration, and the item with it: hidden with a layer, the item
        /// would be out of his reach in every theme that does not show that layer, and in the bare castle. Every piece around the item stays,
        /// a tray under a bowl too, so that nothing is left hanging. A rug holds nothing up, nor does a chandelier.</summary>
        List<Piece> WithoutHolders(List<Piece> pieces, IEnumerable<IPlacedObjectGetter> loose)
        {
            var holders = pieces.Where(p => !p.Kind.IsFixture && p.Kind.Key != CarpetKind.Key).Select(p => (Piece: p, Box: Geometry.FootprintOf(p.Placed, cache)))
                .Where(h => h.Box != null).ToList();
            var holding = loose.SelectMany(item => holders.Where(h => Holds(h.Box.Value, item.Placement.Position)).Select(h => h.Piece)).ToHashSet();
            return pieces.Where(p => !holding.Contains(p)).ToList();
        }

        /// <summary>Plants and soil of a pot: they would hang in the air without it.</summary>
        IEnumerable<IPlacedObjectGetter> GrowingIn(IPlacedObjectGetter pot, List<IPlacedObjectGetter> pieces, Func<FormKey, bool> taken)
        {
            if (!IsPot(pot) || Geometry.FootprintOf(pot, cache) is not { } inside) return [];
            return pieces.Where(p => Grows(p) && !taken(p.FormKey) && Holds(inside, p.Placement.Position)).ToList();
        }

        static bool Holds(Geometry.Footprint box, P3Float at) => at.X > box.Min.X && at.X < box.Max.X && at.Y > box.Min.Y && at.Y < box.Max.Y
            && at.Z > box.Min.Z - UnderPot && at.Z < box.Max.Z + OverPot;

        bool IsPot(IPlacedObjectGetter piece) => cache.TryResolve<IStaticGetter>(piece.Base.FormKey, out var still) && still.Model?.File.GivenPath is { } model
            && Pots.Any(part => model.Contains(part, StringComparison.OrdinalIgnoreCase));

        /// A plant, harvested or not, or the soil of a tower floor. The cave worms of the Forgotten Vale are activators: they draw back when someone comes near.
        bool Grows(IPlacedObjectGetter piece) => IsFree(piece)
            && (cache.TryResolve<ITreeGetter>(piece.Base.FormKey, out _) || cache.TryResolve<IFloraGetter>(piece.Base.FormKey, out _)
                || (cache.TryResolve<IActivatorGetter>(piece.Base.FormKey, out var worm) && worm.Model?.File.GivenPath is { } model && model.Contains(@"\plants\", StringComparison.OrdinalIgnoreCase))
                || (piece.Base.FormKey == Soil && (piece.Scale ?? 1) <= LargestSoil));

        /// A free item that the player can take and that nothing displays: a gem, a soul gem, a potion, food, an ingredient. Weapons, armour and books
        /// are left out: racks, mannequins and shelves show them, and a book may be read or cast.
        bool IsLoose(IPlacedObjectGetter piece) => IsFree(piece) && cache.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var item)
            && item is IMiscItemGetter or ISoulGemGetter or IIngestibleGetter or IIngredientGetter;

        static float Distance(P3Float a, P3Float b) => (a - b).Magnitude;
    }
}
