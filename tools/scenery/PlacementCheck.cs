using System.Numerics;

namespace CastleScenery;

/// <summary>What a visitor would call badly placed: a piece that shows its back, lies on its side, hangs in the air or is sunk into another one.</summary>
sealed class PlacementCheck
{
    /// Gap that nobody sees under a piece.
    const float RestingGap = 3;
    /// Share of the back of a piece that must have the wall behind it, and of a foot that must have a floor below it.
    const float BackHeld = 0.5f, FootHeld = 0.2f;
    /// Ceilings are made of blocks, and a chain often ends on the joint between two of them.
    const float Joint = 4;
    /// How deep a piece may be sunk into what holds it.
    const float Sunk = 24;
    /// Room needed to look at a piece from the front.
    const float Clearance = 60;
    const int Samples = 60;
    /// What lies on something touches it over this part of its length at least, on both sides of its middle: less, and it is balanced on a tip.
    const float Laid = 0.3f;
    const int LaidSamples = 600;
    /// The largest piece that stands on furniture, along the floor and upwards: larger is furniture itself.
    const float Wide = 140, Tall = 160;
    /// How well a seat looks at what is read from it, within 45 degrees, and the share of its height that is only its back.
    const float Faces = .7f, Rest = .25f;
    /// How steep a top may be and still bear something, as how much it looks up; and how many degrees a piece may lean over it.
    const float Steepest = .95f, Along = 3;
    /// What is longer than this holds, and cuts, as a floor or a wall does, whatever its mount.
    const float Ground = 420;
    /// Degrees that a piece made askew may stand off its wall on one side: more, and one sees behind it.
    const float Flush = 4;

    /// What breaks the rules that a mount asks for, which nothing accepts, and a wall, an arch or a vault through a small piece.
    const string Rule = "placement", ThroughRule = "through";

    /// <summary>The rules of the rooms that a line of <c>accepted.json</c> may name.</summary>
    public static readonly IReadOnlySet<string> Accepting = new HashSet<string> { ContactCheck.Rule, EdgeCheck.Rule, ThroughRule, ClothCheck.Rule };

    readonly Reviews reviews;
    readonly IReadOnlyList<Piece> pieces;
    readonly Space space;
    readonly OverlapCheck overlaps;
    readonly EdgeCheck edges;
    /// Pieces that a state made from another one hides.
    readonly IReadOnlySet<int> hidden;
    readonly Lazy<IReadOnlySet<int>> held;

    public PlacementCheck(IReadOnlyList<Piece> pieces, Reviews reviews)
        : this(pieces, reviews, new(pieces.Select((p, i) => (i, p.Body))), new(pieces, p => !p.IsBox && p.Mesh.HasBody && reviews[p.Model] is not { Mount: Mount.Free }), new HashSet<int>()) { }

    PlacementCheck(IReadOnlyList<Piece> pieces, Reviews reviews, Space space, OverlapCheck overlaps, IReadOnlySet<int> hidden)
    {
        (this.pieces, this.reviews, this.space, this.overlaps, this.hidden) = (pieces, reviews, space, overlaps, hidden);
        held = new(() => new Hanging(this).Held());
        edges = new(pieces, space, overlaps, IsGround);
    }

    /// <summary>The same room in another state: some of its pieces hidden, others added. The triangles of this one are not sorted again.</summary>
    /// <param name="ids">The pieces of the other state.</param>
    public PlacementCheck With(IReadOnlyList<Piece> others)
    {
        var ids = others.Select(p => p.Id).ToHashSet();
        var mine = pieces.Select(p => p.Id).ToHashSet();
        var added = others.Where(p => !mine.Contains(p.Id)).ToList();
        var all = pieces.Concat(added).ToList();
        var gone = Enumerable.Range(0, pieces.Count).Where(i => !ids.Contains(pieces[i].Id)).Concat(hidden).ToHashSet();
        return new(all, reviews, space.With(added.Select((p, i) => (pieces.Count + i, p.Body)), gone), overlaps.With(all, gone), gone);
    }

    /// <summary>Checks the pieces that our plugins placed, against everything in the room. Boxes are left out: nothing shows, and they have no front.</summary>
    /// <param name="known">Pieces that were already checked. Those of this room are added to it.</param>
    /// <param name="accepted">Places where a piece may be held by nothing.</param>
    /// <param name="judged">The pieces to judge, among ours. All of them when left out.</param>
    public IEnumerable<string> Problems(ISet<string> known = null, IReadOnlySet<Vector3> accepted = null, Func<Piece, bool> judged = null) =>
        Defects(known, accepted, judged).Select(d => d.Text).ToList();

    /// <summary>The same, with the rule that each one breaks and its measure, for <see cref="CastleScenery.Accepted"/>.</summary>
    /// <param name="onlyUnsteady">Only looks for small pieces over the edge of what holds them, or with a wall through them: that needs no review.</param>
    public IReadOnlyList<Defect> Defects(ISet<string> known = null, IReadOnlySet<Vector3> accepted = null, Func<Piece, bool> judged = null, bool onlyUnsteady = false)
    {
        var asked = Enumerable.Range(0, pieces.Count).Where(i => !hidden.Contains(i) && pieces[i].IsOurs && !pieces[i].IsBox && judged?.Invoke(pieces[i]) != false
            && known?.Add(pieces[i].Id) != false && accepted?.Contains(pieces[i].Position) != true).ToList();
        if (onlyUnsteady) return asked.AsParallel().AsOrdered().Select(Unsteady).Where(p => p != null).ToList();
        if (asked.Any(i => reviews[pieces[i].Model] is { Mount: Mount.Hung or Mount.Span })) _ = held.Value; // Worked out once, before the pieces are judged side by side.
        return asked.AsParallel().AsOrdered().Select(Problem).Where(p => p != null).ToList();
    }

    /// <summary>The pieces that touch nothing, among ours: see <see cref="ContactCheck"/>.</summary>
    /// <param name="known">Pieces that were already checked. Those of this room are added to it.</param>
    /// <param name="accepted">Places where a piece may be held by nothing.</param>
    /// <param name="isFixed">What holds the others: the castle, and the walls of a room of ours.</param>
    public IReadOnlyList<Defect> Contacts(ISet<string> known, IReadOnlySet<Vector3> accepted, Func<Piece, bool> judged, Func<Piece, bool> isFixed)
    {
        var asked = Enumerable.Range(0, pieces.Count).Where(i => !hidden.Contains(i) && pieces[i].IsOurs && !isFixed(pieces[i]) && judged(pieces[i]) && known.Add(pieces[i].Id) && !accepted.Contains(pieces[i].Position)).ToList();
        return new ContactCheck(pieces, reviews, space, hidden, isFixed).Find(asked).ToList();
    }

    /// <summary>What the cloths of our plugins go through as they sway.</summary>
    public ClothCheck Cloth => new(pieces, reviews, overlaps, space, hidden);

    /// <summary>How much higher or lower a piece may be than the one whose place it takes: the rugs of the themes lie a little above Lazz's.</summary>
    const float SamePlace = .5f;

    /// <summary>Those of some places where the castle itself hangs something that this check would refuse: what takes its place there is no worse.</summary>
    public IReadOnlySet<Vector3> Accepted(IEnumerable<Vector3> places)
    {
        var asked = places.Distinct().ToLookup(p => (p.X, p.Y));
        return Enumerable.Range(0, pieces.Count).Where(i => !pieces[i].IsOurs && reviews[pieces[i].Model] != null)
            .Select(i => (Index: i, Taken: asked[(pieces[i].Position.X, pieces[i].Position.Y)].Where(p => MathF.Abs(p.Z - pieces[i].Position.Z) <= SamePlace).ToList()))
            .Where(p => p.Taken.Count > 0 && Problem(p.Index) != null).SelectMany(p => p.Taken).ToHashSet();
    }

    Defect Problem(int index) => Misplaced(index) is { } wrong ? Of(index, Rule, wrong, 0) : Unsteady(index);

    /// <summary>A small piece that stands, or that nobody has looked at, over the edge of what holds it or with a wall through it.</summary>
    Defect Unsteady(int index)
    {
        if (reviews[pieces[index].Model] is { Mount: not Mount.Stands } || !IsSmall(pieces[index])) return null;
        if (edges.Problem(index) is { } over) return Of(index, EdgeCheck.Rule, over.ToString(), over.Out, over.On);
        // The faces of a wall or an arch close nothing: nothing is ever inside them. Grass, however wide its patch is, bends around what stands in it.
        return overlaps.Cut(index, p => !IsGround(p) || p.Mesh.IsLeaves, isRooted: true) is { } cut ? Of(index, ThroughRule, $"run through: {cut}", cut.Behind, cut.By) : null;
    }

    /// <param name="with">What it reaches over or meets: a line of <c>accepted.json</c> has to name it too.</param>
    Defect Of(int index, string rule, string text, float measure, params Piece[] with) => new(rule, $"{pieces[index]}: {text}", true, measure, measure, [pieces[index], .. with]);

    static bool IsSmall(Piece piece) => Solid.Bounds(piece.Body) is var (low, high) && MathF.Max(high.X - low.X, high.Y - low.Y) <= Wide && high.Z - low.Z <= Tall;

    bool IsGround(Piece piece) => reviews[piece.Model] is { Mount: Mount.Room } || Solid.Bounds(piece.Body) is var (low, high) && MathF.Max(high.X - low.X, high.Y - low.Y) > Ground;

    string Misplaced(int index) => reviews[pieces[index].Model] switch
    {
        null => $"nobody has looked at {pieces[index].Model} yet",
        { Mount: Mount.Free or Mount.Room } => null,
        // Taken off its chain, a bone may also lie on what is below it.
        { Mount: Mount.Hung } => held.Value.Contains(index) || Lies(index, pieces[index])
            ? overlaps.Problem(index) : "hangs in the air: nothing of its own holds it, and it does not lie on what is below it",
        { Mount: Mount.Span } => held.Value.Contains(index) || Lies(index, pieces[index])
            ? overlaps.Problem(index) : "hangs in the air: no wall holds it, nor a piece of its own that a wall holds",
        { Mount: Mount.Worn } worn => Lean(pieces[index], worn) ?? (overlaps.Cut(index, p => reviews[p.Model] is { Mount: Mount.Worn }) is { } cut ? $"cut: {cut}" : null),
        var review => Problem(index, pieces[index], review) ?? overlaps.Problem(index),
    };

    /// <summary>Whether the ceiling, the wall or the rod that a piece is made for holds it.</summary>
    bool IsHeld(int index) => reviews[pieces[index].Model] is var review && Gap(index, pieces[index], review, review.FrontAxis is { } axis ? pieces[index].Direction(axis) : null) == null || IsOnRod(index);

    /// Whether a cloth goes over a rod that its wall holds: below the rod, a vault or a round pillar may well draw away from it.
    bool IsOnRod(int index) => pieces[index].Mesh.Sway.Count > 0 && Enumerable.Range(0, pieces.Count).Any(i => !hidden.Contains(i) && Cloth.IsRodOf(pieces[i], pieces[index]) && IsHeld(i));

    /// <summary>Whether it is made for a wall or a ceiling, that holds it.</summary>
    bool IsHung(int index) => reviews[pieces[index].Model] is { Mount: Mount.Wall or Mount.Ceiling } && IsHeld(index);

    string Problem(int index, Piece piece, Review review)
    {
        var front = review.FrontAxis is { } axis ? piece.Direction(axis) : (Vector3?)null;
        bool lies = review.Mount == Mount.Wall && front is { Z: > 0.9f };
        if (!lies && Lean(piece, review) is { } leans && !(review.Mount == Mount.Stands && FollowsSlope(index, piece, review))) return leans;
        if (Gap(index, piece, review, front) is { } gap && !(review.Mount == Mount.Ceiling && held.Value.Contains(index)) && !IsOnRod(index))
            return $"{(review.Mount == Mount.Stands ? "floats" : "hangs in the air")}: {(float.IsInfinity(gap) ? "nothing" : $"{gap:0} units")} {review.Mount switch { Mount.Stands => "under it", Mount.Ceiling => "above it", Mount.Flat => "from its flat sides", _ => "behind it" }}";
        if (review is { Mount: Mount.Wall, Skew: not 0 } && !lies && Askew(index, piece, front.Value) is { } askew) return askew;
        // A piece on a wall has its back to that wall, or it would hang in the air.
        return review.Mount is Mount.Stands or Mount.Ceiling && front is { } facing && InFront(index, piece, facing) is { } blocker
            ? $"shows its back: its front points to {Name(facing)}, against {blocker.Name}" : null;
    }

    static string Lean(Piece piece, Review review) =>
        review.UpAxis is { } up && piece.Direction(up).Z < MathF.Cos(review.Lean * MathF.PI / 180) ? $"leans: its top points to {Name(piece.Direction(up))}" : null;

    /// The wall behind the middle of a piece whose back was measured, and that is not square to it.
    string Askew(int index, Piece piece, Vector3 front)
    {
        var (low, high) = Solid.Bounds(piece.Body);
        var wall = space.Cast((low + high) / 2, -front, float.PositiveInfinity, index);
        float off = wall.Owner < 0 ? 0 : MathF.Acos(Math.Clamp(Vector3.Dot(wall.Normal, front), -1, 1)) * 180 / MathF.PI;
        return off > Flush ? $"stands off its wall on one side: its back is {off:0} degrees askew" : null;
    }

    /// Whether a piece leans because what it stands on does: a relic on the sloping top of its plinth. A top as steep as a wall holds nothing.
    bool FollowsSlope(int index, Piece piece, Review review)
    {
        var (up, (low, high)) = (piece.Direction(review.UpAxis.Value), Solid.Bounds(piece.Body));
        var middle = (low + high) / 2;
        return space.Cast(middle, -up, float.PositiveInfinity, index) is { Owner: >= 0, IsBehind: false } under && under.Normal.Z >= Steepest
            && under.Distance <= Solid.Points(piece.Body).Max(p => Vector3.Dot(p - middle, -up)) + RestingGap && Vector3.Dot(under.Normal, up) >= MathF.Cos(Along * MathF.PI / 180);
    }

    /// Room between a piece and what should hold it. Null when it is held.
    float? Gap(int index, Piece piece, Review review, Vector3? front)
    {
        var (sides, allowed, share) = review.Mount switch
        {
            Mount.Wall when front.Value.Z > 0.9f => (new[] { -Vector3.UnitZ }, RestingGap, FootHeld),
            Mount.Wall => (new[] { -front.Value }, review.Gap, BackHeld),
            Mount.Flat => (new[] { -Vector3.UnitZ, front.Value, -front.Value }, review.Gap, FootHeld),
            Mount.Ceiling => (new[] { Vector3.UnitZ }, RestingGap, 0),
            _ => (new[] { -Vector3.UnitZ }, RestingGap, FootHeld),
        };
        var body = review is { Mount: Mount.Stands, Up: "+Z" } && IsSmall(piece) ? piece.Standing : piece.Body;
        float gap = sides.Min(side => Gap(index, body, side, share, review.Mount == Mount.Ceiling ? float.PositiveInfinity : Sunk));
        return gap <= allowed || (review.Stacks && IsStacked(index, piece)) || (review.Hangs && Gap(index, piece.Body, Vector3.UnitZ, 0, float.PositiveInfinity) <= RestingGap) ? null : gap;
    }

    /// <summary>What this room holds and the same one with less in it no longer does, whoever placed it: a level of detail took the table from under the bowl. A copy is
    /// compared with the piece on whose spot it stands.</summary>
    /// <remarks>Only what reached as low as the piece may have held it: a book holds nothing of its table. Dust, mist and leaves hold nothing at all. A pelt whose wall
    /// is still behind it only brushed the books under it.</remarks>
    /// <param name="thinned">Made from this one, by <see cref="With"/>.</param>
    public IReadOnlyList<string> Loosened(PlacementCheck thinned)
    {
        var spots = Enumerable.Range(0, pieces.Count).Where(i => !hidden.Contains(i)).ToLookup(i => pieces[i].Position);
        var still = Enumerable.Range(0, thinned.pieces.Count).Where(i => !thinned.hidden.Contains(i)).Select(i => thinned.pieces[i].Position).ToHashSet();
        var gone = Enumerable.Range(0, pieces.Count).Where(i => !hidden.Contains(i) && pieces[i].Body.Count > 0 && !still.Contains(pieces[i].Position) && !Airy.Any(pieces[i].Model.Contains)).Select(i => Solid.Bounds(pieces[i].Body)).ToList();
        return Enumerable.Range(0, thinned.pieces.Count).AsParallel().AsOrdered().Where(i => !thinned.hidden.Contains(i) && !thinned.pieces[i].IsBox && thinned.pieces[i].Body.Count > 0 && IsNear(thinned.pieces[i]) && !thinned.IsHung(i))
            .Where(i => spots[thinned.pieces[i].Position].Any(was => (Rests(was) && !thinned.Rests(i)) || (Touches(was) && !thinned.Touches(i))))
            .Select(i => $"{thinned.pieces[i]}: nothing holds it any more").ToList();

        bool IsNear(Piece piece)
        {
            var (low, high) = Solid.Bounds(piece.Body);
            var margin = new Vector3(Beside);
            return gone.Any(g => g.Low.Z <= low.Z + RestingGap && Vector3.Max(low - margin, g.Low) is var from && Vector3.Min(high + margin, g.High) is var to && from.X <= to.X && from.Y <= to.Y && from.Z <= to.Z);
        }
    }

    static readonly string[] Airy = [@"\effects\", @"\plants\"];

    /// <summary>How close a piece that goes was to the ones it may have held.</summary>
    const float Beside = 6;

    bool Rests(int index) => Gap(index, pieces[index].Body, -Vector3.UnitZ, FootHeld, Sunk) <= RestingGap || Lies(index, pieces[index]);

    bool Touches(int index)
    {
        var met = new HashSet<int>();
        foreach (var point in Solid.Points(pieces[index].Body))
        {
            space.Around(point, Beside, other => other != index && !pieces[other].IsBox, met);
            if (met.Count > 0) return true;
        }
        return false;
    }

    /// Whether the piece stands on another one of its model, in the same place and turned the same way.
    bool IsStacked(int index, Piece piece)
    {
        float foot = Solid.Bounds(piece.Body).Low.Z;
        return Enumerable.Range(0, pieces.Count).Any(i => i != index && !hidden.Contains(i) && pieces[i].Model == piece.Model
            && Vector3.Distance(pieces[i].Position with { Z = piece.Position.Z }, piece.Position) < SamePlace && Vector3.Dot(pieces[i].Direction(Vector3.UnitX), piece.Direction(Vector3.UnitX)) > .999f
            && foot - Solid.Bounds(pieces[i].Body).High.Z is <= RestingGap and >= -Sunk);
    }

    /// <param name="body">Of the piece, or the part of it that is to be held.</param>
    /// <param name="share">Part of that side that must have something behind it.</param>
    /// <param name="sunk">How deep the piece may be inside what holds it: a chain goes a long way into a vault.</param>
    float Gap(int index, IReadOnlyList<Vector3> body, Vector3 side, float share, float sunk)
    {
        if (body.Count == 0) return 0; // A trigger shows nothing: nothing can be missing behind it.
        float edge = body.Max(p => Vector3.Dot(p, side));
        float depth = edge - body.Min(p => Vector3.Dot(p, side));
        float inside = float.IsInfinity(sunk) ? depth : Math.Clamp(depth / 2, 1, sunk);
        var outer = Spread(Solid.Points(body).Where(p => Vector3.Dot(p, side) > edge - MathF.Max(1.5f, depth * 0.1f)).ToList());
        if (float.IsInfinity(sunk)) outer.AddRange(outer.SelectMany(p => new[] { p + new Vector3(Joint, Joint, 0), p - new Vector3(Joint, Joint, 0) }).ToList());
        var distances = outer.Select(p => space.Cast(p - side * inside, side, float.PositiveInfinity, index).Distance - inside - (edge - Vector3.Dot(p, side))).OrderBy(d => d).ToList();
        return distances[(int)(share * (distances.Count - 1))];
    }

    /// Whether a piece lies on what is below it, as a thing without a foot does.
    bool Lies(int index, Piece piece)
    {
        var (low, high) = Solid.Bounds(piece.Body);
        float inside = Math.Clamp((high.Z - low.Z) / 2, 1, Sunk);
        var touching = Spread(Solid.Points(piece.Body).Where(p => p.Z < low.Z + Sunk).ToList(), LaidSamples)
            .Where(p => space.Cast(p + Vector3.UnitZ * inside, -Vector3.UnitZ, float.PositiveInfinity, index).Distance - inside <= RestingGap).ToList();
        if (touching.Count == 0) return false;
        var (from, to) = Solid.Bounds(touching);
        var (size, middle) = (high - low, (low + high) / 2);
        // Along its longest side: a round bone touches the floor in a line.
        return size.X > size.Y ? Holds(from.X, to.X, size.X, middle.X) : Holds(from.Y, to.Y, size.Y, middle.Y);

        static bool Holds(float from, float to, float length, float middle) => to - from >= Laid * length && from <= middle && to >= middle;
    }

    /// What stands right in front of a piece whose back is freer. Null when it faces the open side.
    Piece InFront(int index, Piece piece, Vector3 front)
    {
        front = new(front.X, front.Y, 0);
        if (front.Length() < 0.5f) return null; // Lies flat and shows its top.
        front = Vector3.Normalize(front);
        var (low, high) = Solid.Bounds(piece.Body);
        var centre = (low + high) / 2;
        var (ahead, blocker) = Open(front);
        return ahead < Clearance && !IsReader(pieces[blocker]) && !IsCarried(pieces[blocker]) && Open(-front).Room > ahead ? pieces[blocker] : null;

        // What a pedestal holds stands in it, its middle over its foot, and hides nothing of it.
        bool IsCarried(Piece relic)
        {
            var (from, to) = Solid.Bounds(relic.Body);
            var middle = (from + to) / 2;
            return !IsGround(relic) && middle.X > low.X && middle.X < high.X && middle.Y > low.Y && middle.Y < high.Y;
        }

        // Whoever sits before a register or a plate looks at it, when the back of the seat is on its far side. A stool has no back, and tells nothing.
        bool IsReader(Piece seat)
        {
            if (!seat.IsSeat) return false;
            var (foot, top) = Solid.Bounds(seat.Body);
            var middle = (foot + top) / 2;
            var back = Solid.Points(seat.Body).Where(p => p.Z > top.Z - Rest * (top.Z - foot.Z)).Aggregate(Vector3.Zero, (sum, p) => sum + Level(Vector3.Normalize(p - middle)));
            return back.Length() > 0 && Vector3.Dot(Vector3.Normalize(back), Vector3.Normalize(Level(centre - middle))) <= -Faces;
        }
        static Vector3 Level(Vector3 way) => new(way.X, way.Y, 0);

        (float Room, int Blocker) Open(Vector3 way)
        {
            var hit = space.Cast(centre, way, float.PositiveInfinity, index);
            return (hit.Distance - piece.Body.Max(p => Vector3.Dot(p - centre, way)), hit.Owner);
        }
    }

    /// <summary>Which pieces hang from what holds them, as the <see cref="Mount.Hung"/> mount asks: held by a piece of the same enable parent
    /// that is either reviewed <see cref="Mount.Ceiling"/> or <see cref="Mount.Wall"/> and held by it, or a rod or a leg on its own feet (<see cref="Review.Bears"/>), or a <see cref="Mount.Ceiling"/> piece held by another such piece, or itself hung
    /// and held, or a <see cref="Mount.Span"/> that
    /// meets a wall. Two pieces hold each other when they
    /// touch: sample points of one, cast along the axes, meet the other within <see cref="Touch"/> units, or lie inside it no deeper than
    /// <see cref="Sunk"/>.</summary>
    sealed class Hanging(PlacementCheck check)
    {
        const float Touch = 6;
        static readonly Vector3[] Ways = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
        readonly IReadOnlyList<Piece> pieces = check.pieces;

        public IReadOnlySet<int> Held()
        {
            var mounts = Enumerable.Range(0, pieces.Count).Select(i => check.hidden.Contains(i) ? null : check.reviews[pieces[i].Model]?.Mount).ToList();
            var held = new HashSet<int>();
            foreach (var family in Enumerable.Range(0, pieces.Count).Where(i => mounts[i] is Mount.Hung or Mount.Ceiling or Mount.Wall or Mount.Span || IsSpit(i)).GroupBy(i => pieces[i].Parent ?? ""))
            {
                var ceiling = family.Where(i => mounts[i] == Mount.Ceiling).ToLookup(check.IsHeld);
                // A chandelier too low for its own chain hangs from a longer one.
                var hung = family.Where(i => mounts[i] is Mount.Hung or Mount.Span).Concat(ceiling[false]).ToList();
                if (hung.Count == 0) continue;
                var spans = hung.Where(i => mounts[i] == Mount.Span && MeetsWall(i, IsWall)).ToList();
                var holding = ceiling[true].Concat(family.Where(i => (mounts[i] == Mount.Wall || IsSpit(i)) && check.IsHeld(i) || IsLeg(i) && check.Lies(i, pieces[i]))).Concat(spans).ToList();
                held.UnionWith(spans);
                hung.RemoveAll(spans.Contains);
                for (bool grew = true; grew;)
                {
                    var reached = hung.Where(h => holding.Any(g => Touches(h, g))).ToList();
                    grew = reached.Count > 0;
                    holding = reached;
                    held.UnionWith(reached);
                    hung.RemoveAll(reached.Contains);
                }
            }
            return held;

            bool IsLeg(int i) => mounts[i] == Mount.Hung && check.reviews[pieces[i].Model].Bears;
            bool IsSpit(int i) => mounts[i] == Mount.Stands && check.reviews[pieces[i].Model].Bears;
            bool IsWall(int i) => !check.hidden.Contains(i) && !pieces[i].IsBox && (mounts[i] == Mount.Room || (!pieces[i].IsOurs && mounts[i] != Mount.Free));
        }

        /// A wall that the piece runs into or through, end to end along its longest side, or that it lies against.
        bool MeetsWall(int index, Func<int, bool> isWall)
        {
            var piece = pieces[index];
            var (low, high) = Solid.Bounds(piece.Mesh.Body);
            var size = high - low;
            var axis = size.X >= size.Y && size.X >= size.Z ? Vector3.UnitX : size.Y >= size.Z ? Vector3.UnitY : Vector3.UnitZ;
            var half = axis * Vector3.Dot(size, axis) / 2;
            var (from, to) = (piece.ToRoom((low + high) / 2 - half), piece.ToRoom((low + high) / 2 + half));
            var way = Vector3.Normalize(to - from);
            return Runs(from - way * Touch, way) || Runs(to + way * Touch, -way) || Enumerable.Range(0, pieces.Count).Any(i => isWall(i) && Touches(index, i));

            bool Runs(Vector3 start, Vector3 direction)
            {
                for (float left = Vector3.Distance(from, to) + 2 * Touch; left > 0;)
                {
                    var hit = check.space.Cast(start, direction, left, index);
                    if (hit.Owner < 0) return false;
                    if (isWall(hit.Owner)) return true;
                    start += direction * (hit.Distance + 1);
                    left -= hit.Distance + 1;
                }
                return false;
            }
        }

        bool Touches(int one, int other)
        {
            var (low, high) = Solid.Bounds(pieces[one].Body);
            var (otherLow, otherHigh) = Solid.Bounds(pieces[other].Body);
            var margin = new Vector3(Touch);
            bool near = Vector3.Max(low - margin, otherLow) is var start && Vector3.Min(high + margin, otherHigh) is var end && start.X <= end.X && start.Y <= end.Y && start.Z <= end.Z;
            return near && (Meets(one, other) || Meets(other, one));
        }

        /// Sample points of one piece reach the other. Only the points near the other are sampled: a bone touches its chain at its tip.
        bool Meets(int from, int to)
        {
            var shape = check.overlaps.Shape(pieces[to]);
            var (low, high) = Solid.Bounds(pieces[to].Body);
            var margin = new Vector3(Touch);
            var near = Solid.Points(pieces[from].Body).Where(p => Vector3.Clamp(p, low - margin, high + margin) == p).ToList();
            // Cast from a little behind the point, so that a face right on it counts.
            return Spread(near).Any(p => Ways.Any(way => shape.Cast(p - way * Touch, way, 2 * Touch).Owner >= 0)
                || (check.overlaps.IsInside(p, pieces[to]) && Ways.Min(way => shape.Cast(p, way).Distance) <= Sunk));
        }
    }

    static List<Vector3> Spread(List<Vector3> points, int most = Samples) =>
        points.Count <= most ? points : Enumerable.Range(0, most).Select(i => points[(int)((long)i * points.Count / most)]).ToList();

    /// <summary>Where a direction of the room points, for people.</summary>
    public static string Name(Vector3 way)
    {
        var size = Vector3.Abs(way);
        if (size.Z > size.X && size.Z > size.Y) return way.Z > 0 ? "the ceiling" : "the floor";
        return size.X > size.Y ? way.X > 0 ? "the east" : "the west" : way.Y > 0 ? "the north" : "the south";
    }
}
