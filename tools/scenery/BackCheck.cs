using System.Numerics;

namespace CastleScenery;

/// <summary>What people see from where they can stand: the back of a face that has only a front, which the game does not draw, so that they look into the
/// model or through it, and the void between two pieces.</summary>
sealed class BackCheck
{
    /// Height of the eyes, and places looked from at most: spread over the room, not every step of the walk.
    const float Eyes = 112;
    const int MostPlaces = 220;
    /// Directions looked in from each place, all around.
    const int Looks = 2048;
    /// Smallest part of what one sees from one place, in square degrees, that shows a back: a fist held out is about 50.
    public const float LeastBack = 80;
    /// Same for the void, which is black and still where the rest is lit.
    public const float LeastVoid = 80;
    /// A closer one is inside something the walk goes through: the leaf of a door that counts as open.
    const float Near = 40;
    const float WholeSphere = 41253;
    /// Share of all that one sees from a place that may be backs and void: beyond it, the walk went through a wall and looks at the room from outside,
    /// unless as many places as this say the same.
    const float Outside = 0.06f, MostOutside = 0.4f;
    /// Places that must see it: fewer are steps of the walk too close to something.
    const int LeastPlaces = 4;

    readonly IReadOnlyList<Worn> room;
    readonly Space space;
    /// Sky, water, beams and mist: they close a hole as well as a wall does.
    readonly Space veils;
    readonly IReadOnlyList<Vector3> eyes;
    /// What each place inside the walls sees of backs and of void.
    readonly Lazy<IReadOnlyList<(Vector3 Eye, IReadOnlyList<(Vector3 Way, float Distance, int Owner)> Holes)>> inside;

    /// <param name="standing">Every place where people can stand.</param>
    public BackCheck(IReadOnlyList<Worn> room, IReadOnlyList<Vector3> standing)
    {
        this.room = room;
        // Twice the number of the shape, and one more for the faces that show from both sides.
        space = new(room.SelectMany((w, i) => w.Shape.Look.IsEffect ? [] : Split(w, i)));
        veils = new(room.Select((w, i) => (Owner: i, w)).Where(w => w.w.Shape.Look.IsEffect).Select(w => (w.Owner, (IReadOnlyList<Vector3>)w.w.Corners)));
        eyes = Spread(standing).Select(p => p + Vector3.UnitZ * Eyes).ToList();
        inside = new(Inside);
    }

    public int Places => eyes.Count;

    /// <summary>Places that nothing is looked at from: they are outside the walls.</summary>
    public int LeftOut => eyes.Count - inside.Value.Count;

    static IEnumerable<(int, IReadOnlyList<Vector3>)> Split(Worn worn, int index)
    {
        // Seen through, or with holes: what lies behind cannot be told, and it hides nothing for sure.
        if (worn.Shape.Look.IsDoubleSided || !worn.IsSolid) return [(2 * index + 1, worn.Corners)];
        var corners = worn.Corners;
        var ways = new HashSet<(Vector3, Vector3, Vector3)>();
        for (int i = 0; i + 2 < corners.Length; i += 3) ways.Add(Turned(corners[i], corners[i + 1], corners[i + 2]));
        var (one, both) = (new List<Vector3>(), new List<Vector3>());
        for (int i = 0; i + 2 < corners.Length; i += 3)
            (ways.Contains(Turned(corners[i], corners[i + 2], corners[i + 1])) ? both : one).AddRange([corners[i], corners[i + 1], corners[i + 2]]);
        return [(2 * index, one), (2 * index + 1, both)];
    }

    /// The same face whatever corner it starts with, but not turned over.
    static (Vector3, Vector3, Vector3) Turned(Vector3 a, Vector3 b, Vector3 c)
    {
        static bool Before(Vector3 p, Vector3 q) => p.X != q.X ? p.X < q.X : p.Y != q.Y ? p.Y < q.Y : p.Z < q.Z;
        return Before(a, b) && Before(a, c) ? (a, b, c) : Before(b, a) && Before(b, c) ? (b, c, a) : (c, a, b);
    }

    static IEnumerable<Vector3> Spread(IReadOnlyList<Vector3> standing)
    {
        for (float step = 64; ; step *= 1.25f)
        {
            var places = standing.DistinctBy(p => ((int)MathF.Floor(p.X / step), (int)MathF.Floor(p.Y / step), (int)MathF.Floor(p.Z / 128))).ToList();
            if (places.Count <= MostPlaces) return places;
        }
    }

    /// <summary>Whether someone sees a point of a face that looks along the normal. Without any place to stand, whether it has air before it.</summary>
    public bool IsSeen(Vector3 at, Vector3 normal)
    {
        const float Far = 3000, Off = FlickerCheck.Apart + 0.3f, Air = 24;
        var from = at + normal * Off;
        if (eyes.Count == 0) return float.IsInfinity(space.Cast(from, normal, Air).Distance);
        return inside.Value.Select(i => i.Eye).Where(e => Vector3.Distance(e, at) < Far && Vector3.Dot(e - at, normal) > 0.05f * Vector3.Distance(e, at)).OrderBy(e => Vector3.DistanceSquared(e, at)).Any(e => IsClear(from, e));
    }

    /// Only a face turned to the eye hides something from it: the others are not drawn. One seen through, or with holes, hides nothing for sure: the look goes on,
    /// for the roots of a plant may stand inside a slab.
    bool IsClear(Vector3 from, Vector3 eye)
    {
        const int Leaves = 64;
        for (int passed = 0; passed < Leaves; passed++)
        {
            float left = Vector3.Distance(from, eye);
            var way = (eye - from) / left;
            var hit = space.Cast(from, way, left);
            if (hit.Owner < 0) return true;
            if ((hit.IsBehind || (hit.Owner & 1) == 1) && room[hit.Owner / 2].IsSolid) return false;
            from += way * (hit.Distance + 0.05f);
        }
        return false;
    }

    IReadOnlyList<(Vector3, IReadOnlyList<(Vector3, float, int)>)> Inside()
    {
        var ways = Enumerable.Range(0, Looks).Select(Way).ToArray();
        var seen = eyes.AsParallel().AsOrdered().Select(eye => (Eye: eye, Holes: (IReadOnlyList<(Vector3, float, int)>)ways.Select(way => (Way: way, Hit: space.Cast(eye, way)))
            .Where(s => s.Hit.Owner < 0 ? veils.Cast(eye, s.Way).Owner < 0 : (s.Hit.Owner & 1) == 0 && s.Hit.IsBehind && s.Hit.Distance > Near)
            .Select(s => (s.Way, s.Hit.Distance, s.Hit.Owner < 0 ? -1 : s.Hit.Owner / 2)).ToList())).ToList();
        var kept = seen.Where(s => s.Holes.Count <= Looks * Outside).ToList();
        return kept.Count < seen.Count * (1 - MostOutside) ? seen : kept;
    }

    public IEnumerable<Defect> Find()
    {
        var found = inside.Value.SelectMany(s => s.Holes.GroupBy(h => h.Owner)
            .Select(g => (Owner: g.Key, s.Eye, Part: g.Count() * WholeSphere / Looks, At: s.Eye + g.First().Way * (g.Key < 0 ? 1000 : g.First().Distance)))).ToList();
        foreach (var same in found.GroupBy(f => f.Owner).OrderBy(g => g.Key))
        {
            var worst = same.MaxBy(s => s.Part);
            float least = same.Key < 0 ? LeastVoid : LeastBack;
            int places = same.Count(s => s.Part >= least);
            if (places < Math.Min(LeastPlaces, eyes.Count)) continue;
            string from = $"from {FlickerCheck.Place(worst.Eye)}, towards {FlickerCheck.Place(worst.At)}, over {worst.Part:0} square degrees; from {places} of {eyes.Count} places";
            if (same.Key < 0) yield return new("void", $"nothing stands there, {from}", room.Any(w => w.Piece.IsOurs), worst.Part, worst.Part);
            else
            {
                var worn = room[same.Key];
                yield return new("back", $"{worn.Label} is seen from behind, where it has no face, {from}", worn.Piece.IsOurs || GameFiles.IsOurs(worn.Piece.Model), worst.Part, worst.Part, worn.Piece);
            }
        }
    }

    /// Directions spread evenly over a sphere.
    static Vector3 Way(int number)
    {
        float z = 1 - 2 * (number + 0.5f) / Looks, turn = number * 2.399963f, flat = MathF.Sqrt(1 - z * z);
        return new(flat * MathF.Cos(turn), flat * MathF.Sin(turn), z);
    }
}
