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
sealed record PileSource(FormKey Base, string Model, string Skin, int Count, bool Lies, float Scale);

/// <summary>A piece of a pile, in the cell.</summary>
/// <param name="Number">Of the piece on its stand, from 1.</param>
sealed record PiledPiece(int Number, PileSource Source, Vector3 Position, Vector3 Turn, float Scale);

/// <summary>Piles what an element brings on its stand: what hangs on walls on the panel, what hangs from a ceiling under the roof, rugs on the
/// floor, large things behind and small ones in front. Every piece is judged by the check that judges the rooms (<see cref="PlacementCheck"/>)
/// before it is kept, so a pile holds on its stand and shows its front, whatever the content of the themes.</summary>
sealed class PileMaker
{
    /// <summary>Pieces of a pile, samples of the theme file included: under a desk stand, and on a stage.</summary>
    public const int OnDesk = 6, OnStage = 8;

    /// <summary>Things this small are shown a little larger than they are, and a stand of nothing else takes more of them.</summary>
    const float Small = 60, Enlarged = 1.5f;
    const int OfSmall = 9;

    /// <summary>Two pieces of one model at most, unless the element has next to nothing else to show.</summary>
    const int Copies = 2, FewModels = 3, MoreCopies = 4;

    /// <summary>Below this, a stand looks empty: the models it has are repeated.</summary>
    public const int Poor = 4;

    /// <summary>What comes less than once in so many pieces of an element does not stand for it in a booth.</summary>
    const int Rare = 50;

    /// <summary>Pieces that glass can show, on a stand worth a look.</summary>
    const int Solids = 3;

    /// <summary>A stage whose pieces all hang above this looks empty.</summary>
    public const float EyeLevel = 150;

    /// <summary>No model gets so small that nobody would know it: the towers of a skyline stand on a stage like toys.</summary>
    const float Smallest = 0.02f, Step = 0.02f;

    /// <summary>Share of the size that a place allows, under which another place is better.</summary>
    const float Shrunk = 0.5f;

    /// <summary>Models tried in one place before leaving it empty.</summary>
    const int Tries = 10;

    /// <summary>Ways to lay down what hung on a chain, the flattest first.</summary>
    const int LaidTurns = 8;

    /// <summary>Room between two pieces of a pile, seen as boxes.</summary>
    const float Apart = -2;

    enum Hold { Rug, Upright, Wall, Floor, Table, Ceiling, Room, Pillar }

    /// <summary>A place on a stand, in its own axes: x to its right, y to its back.</summary>
    /// <param name="Low">Also where a piece stands, unless the place is on top of others.</param>
    /// <param name="OnTop">The piece comes down on whatever is there.</param>
    /// <param name="Least">Width under which a piece belongs elsewhere: a swag spans the stand, a chandelier does not.</param>
    sealed record Slot(Hold Hold, Vector3 Low, Vector3 High, bool OnTop = false, float Least = 0);

    static Slot At(Hold hold, float x0, float y0, float z0, float x1, float y1, float z1, bool onTop = false) => new(hold, new(x0, y0, z0), new(x1, y1, z1), onTop);

    /// <summary>Front of the panel, underside of the roof and top of the desk, from the origin of a stand.</summary>
    const float Panel = 54, Roof = 392, StageRoof = 412, DeskTop = 63.4f, StageTop = 10;

    /// <summary>In the order they are filled: first what tells the most.</summary>
    static readonly Slot[] Desk =
    [
        At(Hold.Upright, -62, 20, 100, 62, Panel, 384), At(Hold.Rug, -120, -218, 0.2f, 120, -56, 12),
        At(Hold.Upright, -170, 20, 100, -66, Panel, 384), At(Hold.Upright, 66, 20, 100, 170, Panel, 384),
        At(Hold.Wall, -172, 20, 110, -62, Panel, 384), At(Hold.Floor, 68, -70, 0.2f, 172, 50, 340),
        .. Swags(172, Roof), At(Hold.Ceiling, -80, -100, 190, 80, 30, Roof),
        At(Hold.Floor, -172, -70, 0.2f, -68, 50, 340), At(Hold.Wall, 62, 20, 110, 172, Panel, 384),
        At(Hold.Table, -62, -20, DeskTop, -24, 24, 140), At(Hold.Table, 24, -20, DeskTop, 62, 24, 140),
        At(Hold.Floor, 72, -215, 0.2f, 172, -80, 150), At(Hold.Floor, -172, -215, 0.2f, -72, -80, 150),
        At(Hold.Floor, -172, -70, 0.2f, -68, 50, 108), At(Hold.Floor, 68, -70, 0.2f, 172, 50, 108),
        At(Hold.Wall, -60, 20, 130, 60, Panel, 384),
        At(Hold.Rug, -170, -200, 0.2f, -70, -70, 12), At(Hold.Rug, 70, -200, 0.2f, 170, -70, 12),
        At(Hold.Ceiling, -172, -100, 220, -84, 30, Roof), At(Hold.Ceiling, 84, -100, 220, 172, 30, Roof),
        .. Tiles(172, 384),
        At(Hold.Floor, -172, -150, 0.2f, -100, -76, 110), At(Hold.Floor, 100, -150, 0.2f, 172, -76, 110),
        At(Hold.Table, -20, 4, DeskTop, 20, 24, 110),
    ];

    static readonly Slot[] Stage =
    [
        At(Hold.Room, -170, -270, StageTop, 225, 52, 400), At(Hold.Pillar, -232, -200, StageTop, -172, -130, 400),
        At(Hold.Rug, -120, -330, StageTop, 200, -120, 24, true),
        At(Hold.Floor, -120, -110, StageTop, 40, 40, 380, true), At(Hold.Floor, 50, -110, StageTop, 210, 40, 380, true),
        At(Hold.Wall, -220, 20, 110, -80, Panel, 400), At(Hold.Wall, -70, 20, 110, 70, Panel, 400), At(Hold.Wall, 80, 20, 110, 220, Panel, 400),
        .. Swags(225, StageRoof), At(Hold.Ceiling, -100, -170, 200, 100, 20, StageRoof),
        At(Hold.Floor, -60, -220, StageTop, 70, -115, 200, true), At(Hold.Floor, 90, -220, StageTop, 210, -115, 200, true),
        At(Hold.Floor, -225, -200, StageTop, -110, 40, 300, true),
        At(Hold.Floor, -80, -335, StageTop, 60, -225, 110, true), At(Hold.Floor, 80, -335, StageTop, 225, -225, 110, true),
        At(Hold.Ceiling, -225, -170, 220, -110, 20, StageRoof), At(Hold.Ceiling, 110, -170, 220, 225, 20, StageRoof),
        .. Tiles(225, 400),
    ];

    /// <summary>What hangs from one side of the stand to the other, one behind the next.</summary>
    static IEnumerable<Slot> Swags(float side, float top) =>
        from y in new[] { 4, -44, -92 } select At(Hold.Ceiling, -side, y, top - 160, side, y + 46, top) with { Least = side };

    /// <summary>Small places all over the panel, for what is left once the large ones are taken: the outer ones first, at the height of the eyes.</summary>
    static IEnumerable<Slot> Tiles(float side, float top) =>
        from z in new[] { top - 180, top - 90, top - 270 }
        from x in new[] { -side, side - 82, -84, 2 }
        select At(Hold.Wall, x, 20, z, x + 82, Panel, z + 88);

    /// <summary>Kept free for the hand that takes the ledger: this wide, and from here up, from the ledger to the front.</summary>
    const float Reach = 24, OverLedger = 46;

    /// <summary>Where the visitor stands to read it: this wide on each side, from the desk to the front, and up to his head. He walks over what is
    /// lower. A sample laid by hand may come nearer, as long as he sees the ledger.</summary>
    const float Reader = 40, DeskEdge = 32, Underfoot = 14, Head = 150;

    /// <summary>A flame and its smoke go with the bowl under them.</summary>
    const float SameSpot = 10;

    static readonly Vector3[] Quarters =
        (from x in new[] { 0, 90, 180, 270 } from y in new[] { 0, 90, 180, 270 } from z in new[] { 0, 90, 180, 270 }
         orderby (x == 0 ? 0 : 1) + (y == 0 ? 0 : 1), x, y, z
         select new Vector3(x, y, z) * Geometry.Degree).ToArray();

    readonly StandModels models;
    readonly Stand stand;
    readonly Vector3 origin;
    readonly Matrix4x4 turn, back;
    readonly bool isStage;
    readonly List<Piece> around, pieces = new();
    readonly List<(Vector3 Low, Vector3 High, Hold Hold)> taken = new();
    readonly List<PiledPiece> made = new();
    readonly Dictionary<string, int> used = new();
    readonly (Vector3 Low, Vector3 High) free, reader;

    /// <summary>What is wrong with the stand itself, or with samples that nobody has looked at: not for the pile to put right.</summary>
    readonly HashSet<string> known;
    Space space;

    /// <param name="around">What stands there whatever the theme, the stand itself and its ledger included.</param>
    /// <param name="samples">Pieces laid by hand on this stand.</param>
    public PileMaker(StandModels models, Stand stand, P3Float room, IEnumerable<Piece> around, IEnumerable<(PileSource Source, Piece Piece)> samples)
    {
        (this.models, this.stand) = (models, stand);
        isStage = stand.IsStage;
        origin = From(room + stand.Desk.Position);
        turn = Piece.Rotation(0, 0, stand.Desk.Rotation.Z);
        back = Matrix4x4.Transpose(turn);
        this.around = around.ToList();
        var ledger = Local(From(stand.LedgerAt(room).Position));
        free = (new(ledger.X - Reach, -400, ledger.Z - 6), new(ledger.X + Reach, ledger.Y + 16, ledger.Z + OverLedger));
        reader = (new(ledger.X - Reader, -400, Underfoot), new(ledger.X + Reader, ledger.Y - DeskEdge, Head));
        known = new PlacementCheck(this.around, models.Reviews).Problems().ToHashSet();
        var all = samples.ToList();
        var hiding = all.Where(s => Bounds(s.Piece) is var box && Meets(box, (reader.Low with { X = free.Low.X }, reader.High with { X = free.High.X }), 0)).Select(s => s.Piece).ToList();
        hiding.AddRange(all.Select(s => s.Piece).Except(hiding).Where(p => models.Reviews[p.Model] is { Mount: Mount.Free } && hiding.Any(h => IsOver(p.Position, h.Position))).ToList());
        all.RemoveAll(s => hiding.Contains(s.Piece));
        LeftOut = [.. hiding.Select(p => (p, $"{p} stands before the ledger")), .. Keep(all).Select(p => (p, Problems(p).First()))];
    }

    /// <summary>True for what shares the spot of another piece, whatever the heights: the flame of a brazier.</summary>
    public static bool IsOver(Vector3 one, Vector3 other) => MathF.Abs(one.X - other.X) < SameSpot && MathF.Abs(one.Y - other.Y) < SameSpot;

    bool HidesLedger((Vector3 Low, Vector3 High) box) => Meets(box, free, 0) || Meets(box, reader, 0);

    /// <summary>Samples that would float here, or hide the ledger: the pile shows the same things in their place. One whose model
    /// nobody has looked at stays, and the check of the scenery reports it.</summary>
    public IReadOnlyList<(Piece Sample, string Problem)> LeftOut { get; }

    /// <summary>Keeps the samples that are well placed, whatever their order: one may stand on the next.</summary>
    /// <returns>The others.</returns>
    List<Piece> Keep(List<(PileSource Source, Piece Piece)> samples)
    {
        while (samples.FindIndex(s => models.Reviews[s.Piece.Model] == null || !Problems(s.Piece).Any()) is >= 0 and var next)
        {
            var (source, piece) = samples[next];
            known.UnionWith(Problems(piece));
            samples.RemoveAt(next);
            pieces.Add(piece);
            used[source.Skin] = used.GetValueOrDefault(source.Skin) + 1;
            var (low, high) = Bounds(piece);
            taken.Add((low, high, high.Z < 14 ? Hold.Rug : Hold.Floor));
        }
        return samples.Select(s => s.Piece).ToList();
    }

    /// <summary>What a piece would make wrong here, the ledger that it hides included.</summary>
    IEnumerable<string> Problems(Piece piece) => new PlacementCheck([.. around, .. pieces, piece], models.Reviews).Problems().Except(known);

    public static Vector3 From(P3Float p) => new(p.X, p.Y, p.Z);

    /// <summary>True when the element had nothing solid to show, or nothing before the eyes of the visitor.</summary>
    public bool HasBorrowed { get; private set; }

    /// <summary>Fills the stand from what the element brings, the most telling first.</summary>
    /// <param name="spare">What to show when it brings only smoke, dust or glows, which no glass can show, or only a ceiling: the lamps of the theme.</param>
    /// <param name="elsewhere">Skins that the other themes show on this stand: what else the element brings comes first, so that the stands differ.</param>
    public IReadOnlyList<PiledPiece> Fill(IReadOnlyList<PileSource> sources, IReadOnlyList<PileSource> spare = null, IReadOnlySet<string> elsewhere = null)
    {
        seen = elsewhere ?? new HashSet<string>();
        Fill(sources);
        bool isSeen = sources.All(s => models.Reviews[s.Model] != null) && pieces.All(p => models.Reviews[p.Model] != null);
        var solid = pieces.Where(p => models.CastOf(p.Model) != null).ToList();
        if (spare is { Count: > 0 } && isSeen && (solid.Count < Solids || (isStage && solid.All(p => Bounds(p).Low.Z > EyeLevel))))
        {
            Fill(Good(spare), MoreCopies, isStage ? OnStage : OnDesk);
            HasBorrowed = true;
        }
        return made;
    }

    IReadOnlySet<string> seen = new HashSet<string>();

    void Fill(IReadOnlyList<PileSource> sources)
    {
        var good = Good(sources);
        int copies = good.Select(s => s.Skin).Concat(used.Keys).Distinct().Count() <= FewModels ? MoreCopies : Copies;
        // The kinds that make up a booth: one crystal among five hundred bottles is no sample of a cellar.
        int all = good.Sum(s => s.Count);
        var usual = isStage ? good : good.Where(s => s.Count * Rare >= all).ToList();
        bool isSmall = !isStage && usual.All(s => Size(s) < Small);
        (copies, int most) = (isSmall ? MoreCopies : copies, isStage ? OnStage : isSmall ? OfSmall : OnDesk);
        Fill(usual.Where(s => !seen.Contains(s.Skin)).ToList(), copies, most);
        Fill(usual, copies, most);
        if (pieces.Count < Poor) Fill(good, MoreCopies, Poor);
    }

    List<PileSource> Good(IReadOnlyList<PileSource> sources) =>
        sources.Where(s => WhyNot(s.Model) == null).OrderByDescending(Weight).ThenBy(s => s.Skin, StringComparer.Ordinal).ToList();

    /// <summary>Why a model never goes on a stand, null when it may.</summary>
    public string WhyNot(string model) =>
        models.Reviews[model] == null ? "no line in tools/scenery/models" : models.Meshes[model].Parts.Count == 0 ? "nothing to see in it" : models.CastOf(model) == null ? "cannot be glass" : null;

    void Fill(IReadOnlyList<PileSource> good, int copies, int most)
    {
        bool isAllRugs = good.Count > 0 && good.All(s => Fits(s, Hold.Rug)); // Shown upright as well, or the panel would stay empty.
        foreach (var slot in isStage ? Stage : Desk)
        {
            if (slot.Hold == Hold.Upright && !isAllRugs) continue;
            if (pieces.Count >= most) break;
            int tries = 0;
            foreach (var source in good.Where(s => Fits(s, slot.Hold) && used.GetValueOrDefault(s.Skin) < copies).OrderBy(s => slot.Hold == Hold.Room ? Rank(s) : used.GetValueOrDefault(s.Skin)).ToList())
                if (Put(source, slot) || ++tries >= Tries) break;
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
        var mount = models.Reviews[source.Model].Mount;
        return hold switch
        {
            Hold.Rug or Hold.Upright => source.Lies && mount == Mount.Wall,
            Hold.Wall => mount == Mount.Flat || (mount == Mount.Wall && !source.Lies),
            Hold.Ceiling => mount == Mount.Ceiling,
            Hold.Room => mount == Mount.Room && !IsPillar(source),
            Hold.Pillar => mount == Mount.Room && IsPillar(source),
            Hold.Table => mount is Mount.Stands or Mount.Hung && Size(source) < 90,
            // A booth has no corner of a room: a pillar, an arch or the rib of a dragon stands on its floor, in small.
            _ => mount is Mount.Stands or Mount.Hung || (!isStage && mount == Mount.Room),
        };
    }

    /// <summary>For the bit of room on a stage: a corner tells the most, then a wall. A floor alone would only be a slab.</summary>
    int Rank(PileSource source)
    {
        var (low, high) = Solid.Bounds(models.Meshes[source.Model].Body);
        string name = Path.GetFileName(source.Model);
        return high.Z - low.Z < 64 ? 3 : name.Contains("cor") && !name.Contains("corridor") ? 0 : name.Contains("wall") && !name.Contains("wallex") ? 1 : 2;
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

    bool Put(PileSource source, Slot slot)
    {
        var review = models.Reviews[source.Model];
        var mesh = models.Meshes[source.Model];
        foreach (var angles in Turns(review, slot.Hold, source, mesh))
        {
            var way = Piece.Rotation(angles.X, angles.Y, angles.Z);
            var (low, high) = Solid.Bounds(mesh.Body.Select(p => Vector3.Transform(Vector3.Transform(p, way), back)));
            var (size, room) = (high - low, slot.High - slot.Low);
            float fits = MathF.Min(MathF.Min(room.X / MathF.Max(size.X, 1), room.Y / MathF.Max(size.Y, 1)), room.Z / MathF.Max(size.Z, 1));
            float most = MathF.Min(MathF.Max(Vector3.Distance(low, high) < Small ? Enlarged : 1, source.Scale), fits);
            if (most * size.X < slot.Least) continue;
            for (float scale = most; scale >= MathF.Max(Smallest, most * Shrunk); scale *= 0.75f)
            {
                float rounded = MathF.Max(Smallest, MathF.Floor(scale / Step) * Step);
                if (rounded * Vector3.Distance(low, high) < 14 && rounded < 0.9f) break; // Nobody would see it.
                if (Try(source, slot, mesh, angles, way, low * rounded, high * rounded, rounded)) return true;
            }
        }
        return false;
    }

    bool Try(PileSource source, Slot slot, Mesh mesh, Vector3 angles, Matrix4x4 way, Vector3 low, Vector3 high, float scale)
    {
        var middle = (slot.Low + slot.High) / 2;
        var at = new Vector3(middle.X - (low.X + high.X) / 2, middle.Y - (low.Y + high.Y) / 2, slot.Low.Z - low.Z);
        if (slot.Hold == Hold.Room) at.Y = slot.High.Y - 0.4f - high.Y;
        if (slot.Hold is Hold.Wall or Hold.Upright)
        {
            at.Z = middle.Z - (low.Z + high.Z) / 2;
            at.Y = Face(low + at, high + at) - 0.4f - high.Y;
            if (low.Y + at.Y < slot.Low.Y - 200) return false;
        }
        if (slot.Hold == Hold.Ceiling) at.Z = slot.High.Z - high.Z;
        if (slot.OnTop) at.Z = Top(low + at, high + at, slot.High.Z) + 0.1f - low.Z;
        var (from, to) = (low + at, high + at);
        if (to.Z > slot.High.Z + 1 || HidesLedger((from, to))) return false;
        bool isFlat = slot.Hold is Hold.Rug or Hold.Room; // What stands on a rug, or in the bit of room, may lie within its box.
        if (taken.Any(t => !(isFlat || t.Hold is Hold.Rug or Hold.Room) && Meets((from, to), (t.Low, t.High), Apart))) return false;
        if (isFlat && taken.Any(t => t.Hold == slot.Hold && Meets((from, to), (t.Low, t.High), Apart))) return false;

        var position = Vector3.Transform(at, turn) + origin;
        var piece = new Piece($"pile {made.Count + 1}", Path.GetFileNameWithoutExtension(source.Model), source.Model, mesh, position, way, scale, true, false, false, Parent: "pile");
        if (Problems(piece).Any()) return false;
        pieces.Add(piece);
        space = null;
        taken.Add((from, to, slot.Hold));
        used[source.Skin] = used.GetValueOrDefault(source.Skin) + 1;
        made.Add(new(made.Count + 1, source, position, angles, scale));
        return true;
    }

    /// <summary>Quarter turns that show the front of a model to the visitor, its top up.</summary>
    IEnumerable<Vector3> Turns(Review review, Hold hold, PileSource source, Mesh mesh)
    {
        var towards = Vector3.TransformNormal(-Vector3.UnitY, turn);
        if (hold == Hold.Rug)
            // The long side of a rug goes across a wide place.
            return Quarters.Where(q => Shows(review.FrontAxis ?? Vector3.UnitZ, q, Vector3.UnitZ)).OrderBy(q => q.Z).Take(4)
                .OrderByDescending(q => Extent(mesh, q).X).Take(1);
        if (hold == Hold.Upright)
            return Quarters.Where(q => Shows(review.FrontAxis ?? Vector3.UnitZ, q, towards)).OrderByDescending(q => MathF.Round(Extent(mesh, q).Z)).Take(1);
        if (hold == Hold.Pillar) return [Vector3.Zero];
        // Taken off its chain, it lies as flat as it can.
        if (review is { Mount: Mount.Hung, FrontAxis: null, UpAxis: null }) return Quarters.OrderBy(q => MathF.Round(Extent(mesh, q).Z)).Take(LaidTurns);
        if (hold == Hold.Room) return Quarters.Where(q => q.X == 0 && q.Y == 0).OrderByDescending(q => Openness(mesh, q)).Take(1);
        var front = review.FrontAxis;
        var held = Quarters.Where(q => (front is not { } f || Shows(f, q, towards)) && (review.UpAxis is not { } up || Shows(up, q, Vector3.UnitZ)));
        if (review.Mount == Mount.Flat && front is { } side) held = Quarters.Where(q => Shows(side, q, towards));
        // A swag, a hedge: its broad side.
        if (front == null && review.UpAxis != null) held = held.OrderByDescending(q => MathF.Round(Extent(mesh, q).X));
        // Without a front, and lying on any side: as it is made.
        return held.Take(front == null && review.UpAxis == null ? 1 : 2);
    }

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

    /// <summary>Where the wall behind a piece starts, the nearest of five points: the panel, or the wall of the bit of room before it.</summary>
    float Face(Vector3 low, Vector3 high)
    {
        const float From = -140;
        var (middle, half) = ((low + high) / 2, (high - low) * 0.4f);
        var back = Vector3.TransformNormal(Vector3.UnitY, turn);
        return new[] { (0, 0), (-1, -1), (-1, 1), (1, -1), (1, 1) }.Min(c =>
        {
            var point = Vector3.Transform(new Vector3(middle.X + c.Item1 * half.X, From, middle.Z + c.Item2 * half.Z), turn) + origin;
            return MathF.Min(Panel, From + Around.Cast(point, back).Distance);
        });
    }

    /// Height of what lies under a piece, the lowest of five points: a foot on a step would leave the others in the air.
    float Top(Vector3 low, Vector3 high, float from)
    {
        var (middle, half) = ((low + high) / 2, (high - low) / 4);
        return new[] { (0, 0), (-1, -1), (-1, 1), (1, -1), (1, 1) }.Min(c =>
        {
            var point = Vector3.Transform(new Vector3(middle.X + c.Item1 * half.X, middle.Y + c.Item2 * half.Y, 150), turn) + origin;
            float distance = Around.Cast(point, -Vector3.UnitZ).Distance;
            return float.IsInfinity(distance) ? StageTop : 150 - distance;
        });
    }

    Vector3 Local(Vector3 inRoom) => Vector3.Transform(inRoom - origin, back);

    (Vector3 Low, Vector3 High) Bounds(Piece piece) => Solid.Bounds(piece.Body.Select(Local));

    static bool Meets((Vector3 Low, Vector3 High) one, (Vector3 Low, Vector3 High) other, float apart) =>
        one.Low.X < other.High.X + apart && other.Low.X < one.High.X + apart && one.Low.Y < other.High.Y + apart && other.Low.Y < one.High.Y + apart
        && one.Low.Z < other.High.Z + apart && other.Low.Z < one.High.Z + apart;
}
