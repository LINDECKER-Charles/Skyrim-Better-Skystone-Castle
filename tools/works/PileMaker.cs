using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Noggog;

namespace CastleWorks;

/// <summary>What an element brings into the castle, one line per model and set of textures.</summary>
/// <param name="Base">Of one of its pieces.</param>
/// <param name="Skin">The model with its textures: what tells it from the others.</param>
/// <param name="Model">Path of its model, <c>meshes\</c> included, in lower case.</param>
/// <param name="Count">How many of them the element shows.</param>
/// <param name="Lies">Most of them lie flat rather than hang: a rug, not a tapestry.</param>
/// <param name="Scale">Of the first one.</param>
/// <param name="Choice">Its place among the samples that the theme file names for the element: they come first, in their order.</param>
sealed record PileSource(FormKey Base, string Model, string Skin, int Count, bool Lies, float Scale, int Choice = int.MaxValue)
{
    public bool IsChosen => Choice < int.MaxValue;

    static readonly string[] Lamps = ["brazier", "firepot", "candelabra", "floorlantern"];

    /// <summary>A light on its foot, which every theme puts everywhere.</summary>
    public bool IsLamp => Lamps.Any(l => Path.GetFileName(Model).Contains(l));
}

/// <summary>A piece of a pile, in the cell.</summary>
/// <param name="Number">Of the piece on its stand, from 1.</param>
sealed record PiledPiece(int Number, PileSource Source, Vector3 Position, Vector3 Turn, float Scale);

/// <summary>Composes what an element brings on its stand, as a small scene that is the same on both sides: large things behind, lower ones before
/// them, small ones on the furniture and never on the floor, what hangs on the wall of the room or under the rack of the lamps. Every piece is
/// judged by the check that judges the rooms (<see cref="PlacementCheck"/>) before it is kept, so a pile holds on its stand and shows its front,
/// whatever the content of the themes.</summary>
sealed class PileMaker
{
    /// <summary>Pieces of a pile: around a desk, on a dais, and on a table.</summary>
    public const int OnDesk = 6, OnDais = 8, OnTable = 10;

    /// <summary>Things this small are shown a little larger than they are, and a stand of nothing else takes more of them.</summary>
    const float Small = 60, Enlarged = 1.5f;
    const int OfSmall = 8;

    /// <summary>Two pieces of one model at most, unless the element has next to nothing else to show.</summary>
    const int Copies = 2, FewModels = 3, MoreCopies = 4;

    /// <summary>Below this, a stand looks empty: the models it has are repeated.</summary>
    public const int Poor = 4;

    /// <summary>What comes less than once in so many pieces of an element does not stand for it beside a desk.</summary>
    const int Rare = 50;

    /// <summary>Pieces that glass can show, on a stand worth a look.</summary>
    const int Solids = 3;

    /// <summary>A dais whose pieces all hang above this looks empty.</summary>
    public const float EyeLevel = 150;

    /// <summary>No model gets so small that nobody would know it: the towers of a skyline stand on a dais like toys.</summary>
    const float Smallest = 0.02f;

    /// <summary>Scales are multiples of this.</summary>
    public const float Step = 0.02f;

    /// <summary>Nor any smaller than this, or than this share of its size when it is small.</summary>
    const float Toy = 80, Readable = 0.4f;

    /// <summary>How much of these limits holds: half of it when the stand would be empty otherwise.</summary>
    float strict = 1;

    /// <summary>Share of the size that a place allows, under which another place is better.</summary>
    const float Shrunk = 0.5f;

    /// <summary>Models tried in one place before leaving it empty.</summary>
    const int Tries = 10;

    /// <summary>What is lower and narrower than this is never left on the floor, like something lost.</summary>
    const float Lost = 45, LostAcross = 110;

    /// <summary>Share of a piece that another one may hide from the visitor: of what hangs, and of what stands.</summary>
    const float Hung = 0.2f, Stood = 0.6f;

    /// <summary>A tusk, a rib: its top is this far from its foot, as a share of its width. Two of them make an arch.</summary>
    const float Leaning = 0.15f;

    /// <summary>Cloth that hangs from a beam is this thin, as a share of its height: nothing holds it upright on a floor, and it does not lie there.</summary>
    const float Cloth = 0.2f;

    /// <summary>A chain is this thin, as a share of its height: it holds a lamp, and shows nothing without it.</summary>
    const float Chain = 0.2f;

    /// <summary>A beam is this many times longer than it is thick. It crowns two posts, or is not shown: on the floor, it would look dropped.</summary>
    const float Beam = 4;

    /// <summary>The same for a pipe, which stands upright by a wall or crosses over two others, and nowhere else.</summary>
    const float Pipe = 2.5f;

    /// <summary>A bit of room this many times wider than high was made to lie over something. With the cloth that hangs from it, a beam is no longer thin enough for
    /// <see cref="Beam"/>, and beside a desk it would stand on its cloth.</summary>
    const float Wide = 2.5f;

    /// <summary>Room for a beam over two posts.</summary>
    const float Crown = 40;

    /// <summary>What hung on a chain is laid on any side but its top, the flattest first. The side it was made to stand on wins over one that is a little flatter: a
    /// skull rests on its jaw.</summary>
    const float AsMade = 0.6f;

    /// <summary>Thinner than this, as a share of its width, what is taken down lies like a lid: one of them tells enough.</summary>
    const float Lid = 0.3f;

    /// <summary>Room between two pieces of a pile, seen as boxes.</summary>
    const float Apart = -2;

    /// <summary>What hangs on a post may go this far past its side, and a cloth keeps this far under the top of a panel, where the rail is. To get
    /// there, it comes down this much under its place, and no more.</summary>
    const float Past = 2, UnderRail = 12, Lowered = 24;

    enum Hold { Rug, Upright, Wall, Floor, Table, Ceiling, Room, Pillar, Crown }

    /// <summary>A place on a stand, in its own axes: x to its right, y to its back.</summary>
    /// <param name="Low">Also where a piece stands, unless the place is on top of others.</param>
    /// <param name="OnTop">The piece comes down on whatever is there.</param>
    /// <param name="Tall">Height under which a piece belongs elsewhere: nobody would see it behind the desk.</param>
    /// <param name="IsPair">The same piece goes to the other side as well.</param>
    /// <param name="Across">What a beam has to reach over, from post to post.</param>
    /// <param name="ForRugs">Only on a stand of nothing but rugs.</param>
    sealed record Slot(Hold Hold, Vector3 Low, Vector3 High, bool OnTop = false, float Tall = 0, bool IsPair = false, float Across = 0, bool ForRugs = false)
    {
        public Slot Twin => this with { Low = Low with { X = -High.X }, High = High with { X = -Low.X }, IsPair = false };
    }

    static Slot At(Hold hold, float x0, float y0, float z0, float x1, float y1, float z1, bool onTop = false) => new(hold, new(x0, y0, z0), new(x1, y1, z1), onTop);

    static Slot Pair(Hold hold, float x0, float y0, float z0, float x1, float y1, float z1, bool onTop = false) => At(hold, x0, y0, z0, x1, y1, z1, onTop) with { IsPair = true };

    /// <summary>Top of the desk, and of the dais.</summary>
    const float DeskTop = 63.4f, DaisTop = 10;

    /// <summary>The smooth part of a wall of the room, between two piers: above the furniture, and up to the niches.</summary>
    const float WallLow = 84, WallHigh = 236;

    /// <summary>What is this tall hangs over the niches as well: a banner, the skull of a dragon.</summary>
    const float Great = 156;

    /// <summary>The arms of the rack of the lamps: how far apart, how far before its beam, and the room around a lamp.</summary>
    const float Arms = 86, BeforeBeam = 44, Lamp = 41, LampLow = 118;

    /// <summary>Half of what a drape may cover under the rail of a wall.</summary>
    const float Rail = 150;

    /// <summary>In the order they are filled: first what tells the most.</summary>
    IEnumerable<Slot> Slots()
    {
        var (side, front, top, high) = (box.High.X - 2, box.Low.Y + 4, isDais ? DaisTop : 0.2f, box.High.Z);
        if (stand.Rack > 0)
        {
            float y = stand.Back - BeforeBeam;
            // Under the rail of a wall, a drape goes from one pier to the other.
            if (stand.IsOnWall) yield return At(Hold.Ceiling, -Rail, y - Lamp, WallHigh - 100, Rail, wall, stand.Rack) with { Across = Rail };
            yield return At(Hold.Ceiling, -Lamp, y - Lamp, LampLow, Lamp, y + Lamp, stand.Rack);
            yield return Pair(Hold.Ceiling, Arms - Lamp, y - Lamp, LampLow, Arms + Lamp, y + Lamp, stand.Rack);
        }
        foreach (var slot in isDais ? OnDaisSlots() : AroundDesk()) yield return slot;

        IEnumerable<Slot> OnDaisSlots()
        {
            if (high > 200)
            {
                yield return At(Hold.Room, -112, -200, top, side, depth, high);
                // Two pillars and what lies across them, or two ribs that make an arch: they frame the rest.
                yield return Pair(Hold.Pillar, 84, depth - 84, top, side, depth, high - Crown, true);
                if (Lintel() is { } lintel) yield return lintel;
            }
            if (!stand.IsOnWall) yield return Pair(Hold.Rug, 3, -62, top, side - 4, depth - 4, top + 12, true) with { ForRugs = true };
            yield return At(Hold.Rug, -100, front + 4, top, 100, -64, top + 12, true);
            if (stand.IsOnWall) foreach (var slot in OnWall(WallLow + 12)) yield return slot;
            else yield return At(Hold.Floor, -58, -84, top, 58, depth, high, true);
            yield return Pair(Hold.Floor, 62, -96, top, side, depth, stand.IsOnWall ? high - Crown : high, true);
            if (Lintel() is { } beam) yield return beam;
            // One great thing that stands there, when it hides nothing of the wall, or else that lies there.
            if (stand.IsOnWall) yield return At(Hold.Floor, -60, -84, top, 60, depth, high, true);
            yield return At(Hold.Floor, -116, -88, top, 116, depth, WallLow + 10, true) with { Across = 150 };
            if (stand.IsOnWall) yield return At(Hold.Floor, -60, -84, top, 60, depth, WallLow + 10, true);
            yield return Pair(Hold.Floor, 60, Edge(-165, -190), top, side - 8, Edge(-90, -102), 120, true);
            yield return At(Hold.Floor, -56, front + 8, top, 56, Edge(-104, -140), 74, true);
            if (!stand.IsOnWall) yield return At(Hold.Floor, 64, front + 4, top, side, -194, 74, true);
        }

        // A platform against a wall is less deep than one in the middle.
        float Edge(float onWall, float inMiddle) => stand.IsOnWall ? onWall : inMiddle;

        // Over the two posts that just took their places, when they are as high as each other and do not lean.
        Slot Lintel()
        {
            var posts = Enumerable.Range(0, taken.Count).Where(i => taken[i].Hold is Hold.Floor or Hold.Pillar && taken[i].High.Z > WallHigh && MathF.Abs(taken[i].Low.X + taken[i].High.X) > 124).ToList();
            if (!stand.IsOnWall || posts.Count != 2 || taken.Any(t => t.Hold == Hold.Crown) || posts.Any(i => MathF.Abs(Lean(pieces[i])) > Leaning)) return null;
            var (one, other) = (taken[posts[0]], taken[posts[1]]);
            if (MathF.Abs(one.High.Z - other.High.Z) > 1) return null;
            float end = MathF.Min(MathF.Max(one.High.X, -one.Low.X), MathF.Max(other.High.X, -other.Low.X)) - 2; // Its ends lie on the posts.
            return At(Hold.Crown, -end, MathF.Max(one.Low.Y, other.Low.Y) - 8, one.High.Z, end, depth, high) with { Across = MathF.Abs(one.Low.X + one.High.X - other.Low.X - other.High.X) / 2 };
        }

        IEnumerable<Slot> AroundDesk()
        {
            float inner = stand.Display == Display.Table || stand.IsOnWall ? 90 : 52;
            yield return At(Hold.Rug, -118, Stand.Front - 74, top, 118, stand.Display == Display.Table ? -64 : -54, 12);
            if (stand.IsOnWall) foreach (var slot in OnWall(WallLow)) yield return slot;
            if (stand.Display == Display.Table)
            {
                // The table, then the small ones at its ends.
                yield return Pair(Hold.Table, 20, 10, DeskTop, 80, 58, high, true);
                yield return At(Hold.Table, -19, 10, DeskTop, 19, 58, high, true);
                yield return Pair(Hold.Table, 108, -20, DeskTop, 148, 20, high, true);
                yield return At(Hold.Table, -16, -56, DeskTop, 22, -14, 90, true);
                yield return At(Hold.Table, 24, -56, DeskTop, 52, -14, 90, true);
                yield return At(Hold.Table, 54, -56, DeskTop, 80, -14, 90, true);
                yield return At(Hold.Table, -80, -14, DeskTop, -22, 8, 90, true);
                yield return At(Hold.Table, 22, -12, DeskTop, 80, 8, 90, true);
            }
            else
            {
                // Seen above the desk.
                if (!stand.IsOnWall && stand.Rack == 0) yield return At(Hold.Floor, -48, 14, top, 48, depth, high) with { Tall = 88 };
                yield return Pair(Hold.Floor, inner, -78, top, side, depth, high);
                if (inner == 52)
                {
                    yield return Pair(Hold.Table, 20, -17, DeskTop, 43, 11, 130);
                    yield return Pair(Hold.Table, 25, -46, DeskTop, 43, -18, 130);
                }
                else
                {
                    yield return Pair(Hold.Table, 54, -44, DeskTop, 80, 11, 130);
                    yield return Pair(Hold.Table, 27, -44, DeskTop, 52, 11, 130);
                }
            }
            yield return Pair(Hold.Floor, MathF.Max(inner, 62), Stand.Front, top, side, stand.Display == Display.Table ? -26 : -82, 100);
        }

        IEnumerable<Slot> OnWall(float low)
        {
            yield return At(Hold.Wall, -84, depth - 120, low, 84, wall, high - 14) with { Tall = Great };
            yield return Pair(Hold.Wall, 88, depth - 90, low, side, wall, high - 14) with { Tall = Great };
            yield return At(Hold.Upright, -62, depth - 40, low, 62, wall, WallHigh);
            yield return At(Hold.Wall, -64, depth - 120, low, 64, wall, WallHigh);
            yield return Pair(Hold.Upright, 70, depth - 40, low, side, wall, WallHigh);
            yield return Pair(Hold.Wall, 70, depth - 90, low, side, wall, WallHigh);
            foreach (float z in new[] { low + 78, low })
                yield return Pair(Hold.Wall, 6, depth - 34, z, 66, wall, z + 70);
        }
    }

    /// <summary>Kept free for the hand that takes the ledger: this wide, and from here up, from the ledger to the front.</summary>
    const float Reach = 24, OverLedger = 46;

    /// <summary>Where the visitor stands to read it: this wide on each side, from the desk to the front, and up to his head. He walks over what is
    /// lower.</summary>
    const float Reader = 40, DeskEdge = 32, Underfoot = 14, Head = 150;

    static readonly Vector3[] Quarters =
        (from x in new[] { 0, 90, 180, 270 } from y in new[] { 0, 90, 180, 270 } from z in new[] { 0, 90, 180, 270 }
         orderby (x == 0 ? 0 : 1) + (y == 0 ? 0 : 1), x, y, z
         select new Vector3(x, y, z) * Geometry.Degree).ToArray();

    readonly StandModels models;
    readonly Stand stand;
    readonly Vector3 origin;
    readonly Matrix4x4 turn, back;
    readonly bool isDais;
    readonly List<Piece> pieces = new(), around;
    readonly List<(Vector3 Low, Vector3 High, Hold Hold)> taken = new();
    readonly List<PiledPiece> made = new();
    readonly Dictionary<string, int> used = new();
    readonly (Vector3 Low, Vector3 High) box, free, reader;

    /// <summary>What is wrong with the stand itself, by piece: not for the pile to put right.</summary>
    readonly HashSet<string> known;
    Space space;

    /// <summary>Where the wall behind the stand is, and how far back things stand: before the foot of that wall.</summary>
    readonly float wall, depth;

    /// <param name="around">What stands there whatever the element, the stand itself and its ledger included.</param>
    public PileMaker(StandModels models, Stand stand, P3Float room, IEnumerable<Piece> around)
    {
        (this.models, this.stand) = (models, stand);
        isDais = stand.Display == Display.Dais;
        origin = From(room + stand.Position);
        turn = Piece.Rotation(0, 0, stand.Rotation.Z);
        back = Matrix4x4.Transpose(turn);
        this.around = around.ToList();
        var ledger = Local(From(stand.LedgerAt(room).Position));
        free = (new(ledger.X - Reach, -400, ledger.Z - 6), new(ledger.X + Reach, ledger.Y + 16, ledger.Z + OverLedger));
        reader = (new(ledger.X - Reader, -400, Underfoot), new(ledger.X + Reader, ledger.Y - DeskEdge, Head));
        box = Solid.Bounds([Local(From(stand.BoxIn(room).Min)), Local(From(stand.BoxIn(room).Max))]);
        known = new PlacementCheck(this.around, models.Reviews).Problems().Select(Culprit).ToHashSet();
        wall = stand.Back;
        depth = stand.IsOnWall ? MathF.Min(wall, new[] { -150, -60, 0, 60, 150 }.Min(x => Behind(x, 20))) - 2 : wall - 3;
    }

    /// <summary>How far back something is behind the stand, from the middle of it.</summary>
    float Behind(float x, float z) => Around.Cast(Vector3.Transform(new Vector3(x, 0, z), turn) + origin, Vector3.TransformNormal(Vector3.UnitY, turn)).Distance;

    bool HidesLedger((Vector3 Low, Vector3 High) box) => Meets(box, free, 0) || Meets(box, reader, 0);

    void Add(Piece piece, PileSource source, Vector3 low, Vector3 high, Hold hold)
    {
        pieces.Add(piece);
        space = null;
        taken.Add((low, high, hold));
        used[source.Skin] = used.GetValueOrDefault(source.Skin) + 1;
    }

    /// <summary>What a piece would make wrong here, the ledger that it hides included.</summary>
    IEnumerable<string> Problems(Piece piece) => new PlacementCheck([.. around, .. pieces, piece], models.Reviews).Problems().Where(p => !known.Contains(Culprit(p)));

    static string Culprit(string problem) => problem.Split(": ")[0];

    public static Vector3 From(P3Float p) => new(p.X, p.Y, p.Z);

    /// <summary>True when the element had nothing solid to show, or nothing before the eyes of the visitor.</summary>
    public bool HasBorrowed { get; private set; }

    /// <summary>Fills the stand from what the element brings, the most telling first.</summary>
    /// <param name="spare">What to show when it brings only smoke, dust or glows, which no glass can show, or only a ceiling: the lamps of the theme.</param>
    /// <param name="elsewhere">Skins that the other themes show on this stand, or this theme on the stands before it: what else the element brings comes first, so
    /// that the stands differ.</param>
    /// <param name="limit">Pieces at most, whatever the kind of the stand.</param>
    public IReadOnlyList<PiledPiece> Fill(IReadOnlyList<PileSource> sources, IReadOnlyList<PileSource> spare = null, IReadOnlySet<string> elsewhere = null, int limit = int.MaxValue)
    {
        this.limit = limit;
        seen = elsewhere ?? new HashSet<string>();
        Fill(sources);
        bool isSeen = sources.All(s => models.Reviews[s.Model] != null);
        var solid = pieces.Where(p => models.CastOf(p.Model) != null).ToList();
        if (spare is { Count: > 0 } && isSeen && (solid.Count < Solids || (isDais && solid.All(p => Bounds(p).Low.Z > EyeLevel))))
        {
            Fill(Good(spare), MoreCopies, isDais ? OnDais : OnDesk);
            HasBorrowed = true;
        }
        // Posts with nothing under their arms would only be posts.
        if (spare != null && stand.Rack > 0 && taken.All(t => t.Hold != Hold.Ceiling) && Good(spare).Where(s => Fits(s, Hold.Ceiling)).ToList() is { Count: > 0 } hung)
        {
            Fill(hung, MoreCopies, pieces.Count + 3);
            HasBorrowed = true;
        }
        return made;
    }

    IReadOnlySet<string> seen = new HashSet<string>();
    int limit;

    void Fill(IReadOnlyList<PileSource> sources)
    {
        var good = Good(sources);
        int copies = good.Count <= FewModels ? MoreCopies : Copies;
        // The kinds that make up a stand: one crystal among five hundred bottles is no sample of a cellar.
        int all = good.Sum(s => s.Count);
        var usual = isDais ? good : good.Where(s => s.Count * Rare >= all).ToList();
        bool isSmall = !isDais && usual.All(s => Size(s) < Small);
        (copies, int most) = (isSmall ? MoreCopies : copies, isDais ? OnDais : isSmall ? stand.Display == Display.Table ? OnTable : OfSmall : OnDesk);
        Fill(usual.Where(s => s.IsChosen || !seen.Contains(s.Skin)).ToList(), copies, most);
        Fill(usual, copies, most);
        if (pieces.Count < Poor) Fill(good, MoreCopies, Poor);
        if (pieces.Count >= Solids) return;
        strict = 0.5f;
        Fill(good, 2 * MoreCopies, Solids);
        strict = 1;
    }

    List<PileSource> Good(IReadOnlyList<PileSource> sources) =>
        sources.Where(s => models.WhyNot(s.Model) == null).OrderBy(s => s.Choice).ThenByDescending(Weight).ThenBy(s => s.Skin, StringComparer.Ordinal).ToList();

    void Fill(IReadOnlyList<PileSource> good, int copies, int most)
    {
        most = Math.Min(most, limit);
        // Bowls and candelabra look the same from one stand to the next: a single one, beside what tells the element.
        bool hasElse = good.Count(s => !s.IsLamp && !IsLid(s)) >= Solids - 1;
        int Most(PileSource source, Slot slot) => source.IsLamp || IsLid(source) ? hasElse ? 1 : Solids : slot.Hold == Hold.Crown ? copies + 1 : copies;
        bool isAllRugs = good.Count > 0 && good.All(s => Fits(s, Hold.Rug)); // Shown upright as well, or only the floor would show them.
        foreach (var slot in Slots())
        {
            if ((slot.Hold == Hold.Upright || slot.ForRugs) && !isAllRugs) continue;
            if (pieces.Count >= most) break;
            if (slot.Hold == Hold.Room && taken.Any(t => t.Hold == Hold.Room)) continue; // One bit of room: its floor would show through another one.
            int tries = 0;
            foreach (var source in good.Where(s => Fits(s, slot.Hold) && used.GetValueOrDefault(s.Skin) < Most(s, slot)).OrderBy(s => slot.Hold == Hold.Room ? Rank(s.Model) : used.GetValueOrDefault(s.Skin)).ToList())
            {
                // Alone on its side, a piece would unbalance the stand: the other side takes the same one, at the same size, or something else.
                bool isPut = Put(source, slot);
                if (slot.IsPair && pieces.Count < most && (!(source.IsLamp || IsLid(source)) || used.GetValueOrDefault(source.Skin) < Most(source, slot))) isPut |= Put(source, slot.Twin, isPut ? made[^1].Scale : null);
                if (isPut || ++tries >= Tries) break;
            }
        }
    }

    /// <summary>How much a piece tells of its element: large ones first, then those that come often.</summary>
    float Weight(PileSource source)
    {
        var (low, high) = Solid.Bounds(models.Meshes[source.Model].Body);
        return MathF.Min(400, Vector3.Distance(low, high) * source.Scale) * (1 + MathF.Log(source.Count));
    }

    bool Fits(PileSource source, Hold hold)
    {
        var review = models.Reviews[source.Model];
        var mount = review.Mount;
        var (low, high) = Solid.Bounds(models.Meshes[source.Model].Body);
        var size = high - low;
        bool isBeam = mount is Mount.Hung or Mount.Span or Mount.Ceiling && MathF.Max(size.X, size.Y) > (mount == Mount.Span ? Pipe : Beam) * MathF.Max(MathF.Min(size.X, size.Y), size.Z);
        bool isLong = mount == Mount.Room && MathF.Max(size.X, size.Y) > Beam * MathF.Max(MathF.Min(size.X, size.Y), size.Z);
        if (hold == Hold.Crown) return isLong || (isBeam && mount is Mount.Hung or Mount.Span);
        if (isLong) return false;
        if (hold == Hold.Floor && size.Z < Lost && MathF.Max(size.X, size.Y) < LostAcross) return false;
        if (hold is Hold.Floor or Hold.Table && IsBunch(source.Model)) return false;
        if (hold == Hold.Floor && mount == Mount.Room && MathF.Max(size.X, size.Y) > Wide * size.Z) return false;
        if (mount == Mount.Hung && ((isBeam && hold != Hold.Pillar) || MathF.Min(size.X, size.Y) < Cloth * size.Z)) return false;
        return hold switch
        {
            Hold.Rug or Hold.Upright => source.Lies && mount == Mount.Wall,
            Hold.Wall => mount == Mount.Flat || (mount == Mount.Wall && !source.Lies),
            // A chain alone would end in the air.
            Hold.Ceiling => mount == Mount.Ceiling && MathF.Max(size.X, size.Y) > Chain * size.Z,
            Hold.Room => mount == Mount.Room && !IsPillar(source) && size.Z >= Walled,
            // A beam is a post as well, once upright.
            Hold.Pillar => (mount is Mount.Room or Mount.Stands && IsPillar(source)) || (isBeam && mount is Mount.Hung or Mount.Span && review.UpAxis == null),
            Hold.Table => mount is Mount.Stands or Mount.Hung && strict * Size(source) < (stand.Display == Display.Table ? 200 : 90),
            _ when mount == Mount.Span => false,
            // A desk has no corner of a room beside it: a pillar, an arch or the rib of a dragon stands on its floor, in small.
            _ => mount is Mount.Stands or Mount.Hung || (!isDais && mount == Mount.Room),
        };
    }

    /// <summary>A bit of room often brings its own strip of floor: this much over the top of the platform, or both would show in one plane.</summary>
    public const float OverDais = 1;

    /// <summary>A bit of room has walls: a floor alone would only be a slab.</summary>
    const float Walled = 64;

    /// <summary>Herbs and garlic tied to dry from a hook: lying down, they look dropped.</summary>
    static bool IsBunch(string model) => Path.GetFileName(model).StartsWith("hanging", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(Path.GetDirectoryName(model)).Equals("plants", StringComparison.OrdinalIgnoreCase);

    /// <summary>For the bit of room on a dais: a corner tells the most, then a wall.</summary>
    static int Rank(string model)
    {
        string name = Path.GetFileName(model);
        return name.Contains("cor") && !name.Contains("corridor") ? 0 : name.Contains("wall") && !name.Contains("wallex") ? 1 : 2;
    }

    /// <summary>Whether something may hang on it: a post, or a bit of room with a wall. The skull of a dragon takes the same place, but bears nothing.</summary>
    bool Bears(string model, Hold hold) => hold == Hold.Room ? Rank(model) < 2 : models.Reviews[model] is { Mount: Mount.Room or Mount.Span };

    bool IsLid(PileSource source)
    {
        var (low, high) = Solid.Bounds(models.Meshes[source.Model].Body);
        float[] sides = [high.X - low.X, high.Y - low.Y, high.Z - low.Z];
        return models.Reviews[source.Model] is { Mount: Mount.Hung, UpAxis: null } && sides.Min() < Lid * sides.Order().ElementAt(1);
    }

    bool IsPillar(PileSource source)
    {
        var (low, high) = Solid.Bounds(models.Meshes[source.Model].Body);
        return high.Z - low.Z > 2 * MathF.Max(high.X - low.X, high.Y - low.Y);
    }

    float Size(PileSource source)
    {
        var (low, high) = Solid.Bounds(models.Meshes[source.Model].Body);
        return Vector3.Distance(low, high);
    }

    /// <param name="same">The only size that will do.</param>
    bool Put(PileSource source, Slot slot, float? same = null)
    {
        var review = models.Reviews[source.Model];
        var mesh = models.Meshes[source.Model];
        foreach (var angles in Turns(review, slot, source, mesh))
        {
            var way = Piece.Rotation(angles.X, angles.Y, angles.Z);
            var (low, high) = Solid.Bounds(mesh.Body.Select(p => Vector3.Transform(Vector3.Transform(p, way), back)));
            var (size, room) = (high - low, slot.High - slot.Low);
            float fits = MathF.Min(MathF.Min(room.X / MathF.Max(size.X, 1), room.Y / MathF.Max(size.Y, 1)), room.Z / MathF.Max(size.Z, 1));
            float most = MathF.Min(MathF.Max(Vector3.Distance(low, high) < Small || slot.Hold == Hold.Crown ? Enlarged : 1, source.Scale), fits);
            if (most * size.Z < slot.Tall || most * size.X < slot.Across) continue;
            if (same is { } only)
            {
                if (only <= most + Step && Try(source, slot, mesh, angles, way, low * only, high * only, only)) return true;
                continue;
            }
            for (float scale = most; scale >= MathF.Max(Smallest, most * Shrunk); scale *= 0.75f)
            {
                float rounded = MathF.Max(Smallest, MathF.Floor(scale / Step) * Step);
                if (rounded * size.Z < slot.Tall || rounded * size.X < slot.Across) break;
                if (rounded * Vector3.Distance(low, high) is var shown && ((shown < 14 && rounded < 0.9f) || shown < strict * MathF.Min(Toy, Vector3.Distance(low, high) * Readable))) break; // Nobody would know it.
                if (Try(source, slot, mesh, angles, way, low * rounded, high * rounded, rounded)) return true;
            }
        }
        return false;
    }

    bool Try(PileSource source, Slot slot, Mesh mesh, Vector3 angles, Matrix4x4 way, Vector3 low, Vector3 high, float scale)
    {
        var middle = (slot.Low + slot.High) / 2;
        // A pillar stands at the edge, and leaves the wall between the two free.
        if (slot.Hold == Hold.Pillar) middle.X = middle.X > 0 ? slot.High.X - (high.X - low.X) / 2 : slot.Low.X + (high.X - low.X) / 2;
        var at = new Vector3(middle.X - (low.X + high.X) / 2, middle.Y - (low.Y + high.Y) / 2, slot.Low.Z - low.Z);
        if (slot.Hold == Hold.Room) at = at with { Y = slot.High.Y - 0.4f - high.Y, Z = at.Z + OverDais };
        if (slot.Hold is Hold.Wall or Hold.Upright)
        {
            at.Z = middle.Z - (low.Z + high.Z) / 2;
            if (RailOver(low + at, high + at) - high.Z is var under && under < at.Z && under + low.Z >= slot.Low.Z - Lowered) at.Z = under;
            at.Y = Face(low + at, high + at) - 0.4f - high.Y;
        }
        if (slot.Hold == Hold.Ceiling) at.Z = slot.High.Z - high.Z;
        if (slot.OnTop) at.Z = Top(low + at, high + at, slot.High.Z) + 0.1f - low.Z;
        // A bone taken off its chain lies on the floor, never across what stands there.
        if (slot is { Hold: Hold.Floor, OnTop: true } && models.Reviews[source.Model].Mount == Mount.Hung && low.Z + at.Z > slot.Low.Z + Underfoot) return false;
        var (from, to) = (low + at, high + at);
        if (to.Z > slot.High.Z + 1 || HidesLedger((from, to))) return false;
        bool isFlat = slot.Hold is Hold.Rug or Hold.Room; // What stands on a rug, or in the bit of room, may lie within its box.
        if (taken.Any(t => !(isFlat || t.Hold is Hold.Rug or Hold.Room) && Meets((from, to), (t.Low, t.High), Apart))) return false;
        // Nor one rug on another: they are too thin for their boxes to tell.
        if (isFlat && taken.Any(t => t.Hold == slot.Hold && Meets((from, to), (t.Low with { Z = from.Z }, t.High with { Z = to.Z }), Apart))) return false;
        // Two things on a wall are never one before the other, and a cloth is thinner than what two boxes may share.
        if (slot.Hold is Hold.Wall && taken.Any(t => t.Hold is Hold.Wall or Hold.Upright && Meets((from, to), (t.Low with { Y = from.Y + Apart }, t.High with { Y = to.Y - Apart }), Apart))) return false;
        // It hangs on a wall, or on a post, and not on what stands before the wall.
        if (slot.Hold is Hold.Wall or Hold.Upright && taken.Where((t, i) => t.Hold is Hold.Floor or Hold.Pillar or Hold.Room && !Bears(pieces[i].Model, t.Hold)).Any(t => to.Y <= t.High.Y && Meets((from, to), (t.Low with { Y = from.Y }, t.High with { Y = to.Y }), 0))) return false;
        if (slot.Hold is Hold.Wall or Hold.Upright && middle.X != 0 && taken.Any(t => t.Hold is Hold.Floor or Hold.Pillar && IsBeside((from, to), (t.Low, t.High)))) return false;
        if (!isFlat && taken.Any(t => t.Hold is not (Hold.Rug or Hold.Room) && (IsHidden((from, to), slot.Hold, (t.Low, t.High)) || IsHidden((t.Low, t.High), t.Hold, (from, to))))) return false;

        var position = Vector3.Transform(at, turn) + origin;
        var piece = new Piece($"pile {made.Count + 1}", Path.GetFileNameWithoutExtension(source.Model), source.Model, mesh, position, way, scale, true, false, false, Parent: "pile");
        if (Problems(piece).Any()) return false;
        Add(piece, source, from, to, slot.Hold);
        made.Add(new(made.Count + 1, source, position, angles, scale));
        return true;
    }

    /// <summary>A trophy before a post thinner than itself hangs half beside it, on nothing. In the middle of the stand, it may reach from one post to the other.</summary>
    static bool IsBeside((Vector3 Low, Vector3 High) one, (Vector3 Low, Vector3 High) post) =>
        one.High.Y <= post.High.Y && Meets(one, (post.Low with { Y = one.Low.Y }, post.High with { Y = one.High.Y }), 0) && (one.Low.X < post.Low.X - Past || one.High.X > post.High.X + Past);

    /// <summary>How high the bit of room behind a cloth lets it hang: its top rail would come through.</summary>
    float RailOver(Vector3 low, Vector3 high) =>
        high.Y - low.Y < Cloth * (high.Z - low.Z) && taken.FindIndex(t => t.Hold == Hold.Room) is >= 0 and var i && low.X < taken[i].High.X && high.X > taken[i].Low.X && low.Z < taken[i].High.Z
            ? taken[i].High.Z - UnderRail : float.PositiveInfinity;

    /// <summary>The visitor sees too little of a piece behind another one.</summary>
    static bool IsHidden((Vector3 Low, Vector3 High) one, Hold hold, (Vector3 Low, Vector3 High) by)
    {
        if (by.High.Y > one.High.Y - 1) return false;
        var (low, high) = (Vector3.Max(one.Low, by.Low), Vector3.Min(one.High, by.High));
        if (low.X >= high.X || low.Z >= high.Z) return false;
        var size = one.High - one.Low;
        return (high.X - low.X) * (high.Z - low.Z) > (hold is Hold.Wall or Hold.Upright ? Hung : Stood) * size.X * size.Z;
    }

    /// <summary>How far to the right the top of a model leans from its foot, as a share of its width.</summary>
    float Lean(Mesh mesh, Vector3 angles)
    {
        var way = Piece.Rotation(angles.X, angles.Y, angles.Z);
        return Lean(mesh.Body.Select(p => Vector3.Transform(Vector3.Transform(p, way), back)).ToList());
    }

    float Lean(Piece piece) => Lean(piece.Body.Select(Local).ToList());

    static float Lean(IReadOnlyList<Vector3> points)
    {
        var (low, high) = Solid.Bounds(points);
        float quarter = (high.Z - low.Z) / 4;
        return (points.Where(p => p.Z >= high.Z - quarter).Average(p => p.X) - points.Where(p => p.Z <= low.Z + quarter).Average(p => p.X)) / MathF.Max(1, high.X - low.X);
    }

    /// <summary>Quarter turns that show the front of a model to the visitor, its top up.</summary>
    IEnumerable<Vector3> Turns(Review review, Slot slot, PileSource source, Mesh mesh)
    {
        var hold = slot.Hold;
        var towards = Vector3.TransformNormal(-Vector3.UnitY, turn);
        if (hold == Hold.Rug)
            // The long side of a rug goes across a wide place.
            return Quarters.Where(q => Shows(review.FrontAxis ?? Vector3.UnitZ, q, Vector3.UnitZ)).OrderBy(q => q.Z).Take(4)
                .OrderByDescending(q => Extent(mesh, q).X).Take(1);
        if (hold == Hold.Upright)
            return Quarters.Where(q => Shows(review.FrontAxis ?? Vector3.UnitZ, q, towards)).OrderByDescending(q => MathF.Round(Extent(mesh, q).Z)).Take(1);
        if (hold == Hold.Crown) return Quarters.Where(q => q.X == 0 && q.Y == 0).OrderByDescending(q => Extent(mesh, q).X).Take(1);
        if (hold == Hold.Pillar && review.Mount is Mount.Hung or Mount.Span) return Quarters.OrderByDescending(q => MathF.Round(Extent(mesh, q).Z)).Take(1);
        // Taken off its chain, it lies as flat as it can.
        if (review is { Mount: Mount.Hung, FrontAxis: null, UpAxis: null })
        {
            var sides = Quarters.Where(q => Down(q) != Vector3.UnitZ).DistinctBy(q => (Down(q), Round(Extent(mesh, q)))).OrderBy(q => MathF.Round(Extent(mesh, q).Z) * (Down(q) == -Vector3.UnitZ ? AsMade : 1)).ToList();
            return sides.Concat(sides.Select(q => Settled(mesh, q)));
        }
        // A wall made with a single side is reviewed with its front: how open it is does not tell which side has a face.
        if (hold == Hold.Room) return Quarters.Where(q => q.X == 0 && q.Y == 0 && (review.FrontAxis is not { } face || Shows(face, q, towards))).OrderByDescending(q => Openness(mesh, q)).Take(1);
        var front = review.FrontAxis;
        var held = Quarters.Where(q => (front is not { } f || Shows(f, q, towards)) && (review.UpAxis is not { } up || Shows(up, q, Vector3.UnitZ)));
        if (review.Mount == Mount.Flat && front is { } side) held = Quarters.Where(q => Shows(side, q, towards));
        // A swag, a hedge: its broad side.
        if (front == null && review.UpAxis != null)
        {
            var ways = held.ToList();
            float middle = slot.Low.X + slot.High.X;
            // Two that lean, one on each side, make an arch: the top of each towards the middle.
            var most = middle == 0 ? default : ways.MaxBy(q => -MathF.Sign(middle) * Lean(mesh, q));
            if (middle != 0 && ways.Count > 0 && -MathF.Sign(middle) * Lean(mesh, most) > Leaning) return [most];
            held = ways.OrderByDescending(q => MathF.Round(Extent(mesh, q).X));
        }
        // Without a front, and lying on any side: as it is made.
        return held.Take(front == null && review.UpAxis == null ? 1 : 2);
    }

    /// <summary>The way it comes to rest when it is let go on a floor: rocked a little at a time, as long as its middle gets lower.</summary>
    static Vector3 Settled(Mesh mesh, Vector3 angles)
    {
        var points = mesh.Body.Where((_, i) => i % Math.Max(1, mesh.Body.Count() / 600) == 0).ToList();
        var middle = points.Aggregate((a, b) => a + b) / points.Count;
        float best = Height(angles);
        foreach (float step in new[] { 4 * Geometry.Degree, Geometry.Degree })
            for (int moves = 0; moves < 20; moves++)
            {
                var next = new[] { new Vector3(step, 0, 0), new(-step, 0, 0), new(0, step, 0), new(0, -step, 0) }.Select(t => angles + t).MinBy(Height);
                if (Height(next) >= best - 0.01f) break;
                (angles, best) = (next, Height(next));
            }
        return angles;

        float Height(Vector3 turned)
        {
            var way = Piece.Rotation(turned.X, turned.Y, turned.Z);
            return Vector3.Transform(middle, way).Z - points.Min(p => Vector3.Transform(p, way).Z);
        }
    }

    /// <summary>Side of a model that is turned to the floor.</summary>
    static Vector3 Down(Vector3 angles)
    {
        Matrix4x4.Invert(Piece.Rotation(angles.X, angles.Y, angles.Z), out var undone);
        var side = Vector3.Transform(-Vector3.UnitZ, undone);
        return Round(side);
    }

    static Vector3 Round(Vector3 v) => new(MathF.Round(v.X), MathF.Round(v.Y), MathF.Round(v.Z));

    Vector3 Extent(Mesh mesh, Vector3 angles)
    {
        var way = Piece.Rotation(angles.X, angles.Y, angles.Z);
        var (low, high) = Solid.Bounds(mesh.Body.Select(p => Vector3.Transform(Vector3.Transform(p, way), back)));
        return high - low;
    }

    /// <summary>How well a bit of room is seen from the front: nothing towards the visitor, a wall behind, one on the left rather than on the
    /// right. A wall may have openings: several looks to each side.</summary>
    float Openness(Mesh mesh, Vector3 angles)
    {
        var way = Piece.Rotation(angles.X, angles.Y, angles.Z);
        var body = mesh.Body.Select(p => Vector3.Transform(Vector3.Transform(p, way), back)).ToList();
        var shell = new Space(new[] { (0, (IReadOnlyList<Vector3>)body) });
        var (low, high) = Solid.Bounds(body);
        var (middle, size) = ((low + high) / 2, high - low);
        float Closed(Vector3 side)
        {
            var across = new Vector3(side.Y, side.X, 0) * size * 0.3f;
            return (from x in new[] { -1, -0.5f, 0, 0.5f, 1 } from z in new[] { 0.1f, 0.25f, 0.4f } select middle with { Z = low.Z + size.Z * z } + across * x)
                .Average(from => float.IsInfinity(shell.Cast(from, side).Distance) ? 0f : 1f);
        }
        return 2 * Closed(Vector3.UnitY) - 3 * Closed(-Vector3.UnitY) + Closed(-Vector3.UnitX) - 0.5f * Closed(Vector3.UnitX);
    }

    static bool Shows(Vector3 axis, Vector3 angles, Vector3 towards) =>
        Vector3.Dot(Vector3.TransformNormal(axis, Piece.Rotation(angles.X, angles.Y, angles.Z)), towards) > 0.99f;

    Space Around => space ??= new Space(around.Concat(pieces).Select((p, i) => (i, p.Body)));

    /// <summary>Where the wall behind a piece starts, the nearest of five points: the wall, or the wall of the bit of room before it.</summary>
    float Face(Vector3 low, Vector3 high)
    {
        const float From = -140;
        var (middle, half) = ((low + high) / 2, (high - low) * 0.4f);
        var back = Vector3.TransformNormal(Vector3.UnitY, turn);
        return new[] { (0, 0), (-1, -1), (-1, 1), (1, -1), (1, 1) }.Min(c =>
        {
            var point = Vector3.Transform(new Vector3(middle.X + c.Item1 * half.X, From, middle.Z + c.Item2 * half.Z), turn) + origin;
            return MathF.Min(wall, From + Around.Cast(point, back).Distance);
        });
    }

    /// <summary>Height of what lies under a piece, the lowest of five points: a foot on a step would leave the others in the air.</summary>
    float Top(Vector3 low, Vector3 high, float from)
    {
        var (middle, half) = ((low + high) / 2, (high - low) / 4);
        return new[] { (0, 0), (-1, -1), (-1, 1), (1, -1), (1, 1) }.Min(c =>
        {
            var point = Vector3.Transform(new Vector3(middle.X + c.Item1 * half.X, middle.Y + c.Item2 * half.Y, 150), turn) + origin;
            float distance = Around.Cast(point, -Vector3.UnitZ).Distance;
            return float.IsInfinity(distance) ? 0 : 150 - distance;
        });
    }

    Vector3 Local(Vector3 inRoom) => Vector3.Transform(inRoom - origin, back);

    (Vector3 Low, Vector3 High) Bounds(Piece piece) => Solid.Bounds(piece.Body.Select(Local));

    static bool Meets((Vector3 Low, Vector3 High) one, (Vector3 Low, Vector3 High) other, float apart) =>
        one.Low.X < other.High.X + apart && other.Low.X < one.High.X + apart && one.Low.Y < other.High.Y + apart && other.Low.Y < one.High.Y + apart
        && one.Low.Z < other.High.Z + apart && other.Low.Z < one.High.Z + apart;
}
