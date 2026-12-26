using System.Numerics;

namespace CastleScenery;

/// <summary>Finds the hung cloths that go through something while they sway: a wall, a pillar, a board of weapons, a suit on its stand.</summary>
/// <remarks>The other checks look at one moment and forgive a fifth of a piece: a banner half a hand into its wall passes there, and the player sees it cut. Here the whole
/// animation counts, and nothing is forgiven but the rod that the cloth goes over.</remarks>
sealed class ClothCheck(IReadOnlyList<Piece> pieces, Reviews reviews, OverlapCheck shapes, IReadOnlySet<int> hidden)
{
    public const string Rule = "cloth";

    /// How far from the origin of a cloth, which is the middle of its top, its rod may be.
    const float Grip = 12;
    /// How far in front of a buried cloth the face that hides it is looked for.
    const float Buried = 45;

    /// <summary>The cloths among our pieces.</summary>
    public IEnumerable<Piece> Cloths => Enumerable.Range(0, pieces.Count).Where(IsCloth).Select(i => pieces[i]);

    /// <summary>One line for each thing that a cloth goes through, with the share of the cloth at the worst moment.</summary>
    public IEnumerable<Defect> Find() => Enumerable.Range(0, pieces.Count).Where(IsCloth).AsParallel().AsOrdered().SelectMany(Judge);

    bool IsCloth(int index) => !hidden.Contains(index) && pieces[index].IsOurs && pieces[index].Mesh.Sway.Count > 0 && reviews[pieces[index].Model] is not { Cloth: false };

    IEnumerable<Defect> Judge(int index)
    {
        var cloth = pieces[index];
        var moments = cloth.Mesh.Sway.Select(m => m.Select(cloth.ToRoom).ToArray()).ToList();
        var (low, high) = Solid.Bounds(moments.SelectMany(m => m));
        var front = reviews[cloth.Model]?.FrontAxis is { } axis ? cloth.Direction(axis) : (Vector3?)null;
        for (int other = 0; other < pieces.Count; other++)
        {
            if (other == index || !Stops(other) || !(Solid.Bounds(pieces[other].Body) is var (from, to) && Touch(low, high, from, to)) || IsRodOf(pieces[other], cloth)) continue;
            var shape = shapes.Shape(pieces[other]);
            float worst = moments.AsParallel().Max(m => Share(m, shape, front));
            if (worst > 0) yield return new(Rule, $"{cloth}: as it sways, {worst:0.#%} of its cloth goes through {pieces[other]}", true, worst, worst, cloth, pieces[other]);
        }
    }

    /// Whether a cloth cannot go through it: not what bends, burns or cannot be seen.
    bool Stops(int index) => !hidden.Contains(index) && !pieces[index].IsBox && pieces[index].Mesh.HasBody && !pieces[index].Mesh.IsLeaves && reviews[pieces[index].Model] is not { Mount: Mount.Free };

    /// <summary>Whether it is the rod or the post that a cloth goes over. Any other rod is in its way.</summary>
    public bool IsRodOf(Piece rod, Piece cloth) => reviews[rod.Model] is { Bears: true } && shapes.Shape(rod).Nearest(cloth.Position, Grip * cloth.Scale, _ => true).Owner >= 0;

    /// The part of the threads of a cloth that a piece cuts or hides from the front.
    static float Share(Vector3[] corners, Space shape, Vector3? front)
    {
        var threads = new HashSet<(Vector3, Vector3)>();
        for (int i = 0; i < corners.Length; i += 3)
            foreach (var (a, b) in new[] { (corners[i], corners[i + 1]), (corners[i + 1], corners[i + 2]), (corners[i + 2], corners[i]) })
                if (a != b && !threads.Contains((b, a))) threads.Add((a, b));
        return threads.Count == 0 ? 0 : (float)threads.Count(t => IsCut(t.Item1, t.Item2)) / threads.Count;

        bool IsCut(Vector3 from, Vector3 to) => shape.Cast(from, Vector3.Normalize(to - from), Vector3.Distance(from, to)).Owner >= 0
            || (front is { } way && shape.Cast(from, way, Buried) is { Owner: >= 0, IsBehind: true });
    }

    static bool Touch(Vector3 low, Vector3 high, Vector3 otherLow, Vector3 otherHigh) =>
        low.X < otherHigh.X && otherLow.X < high.X && low.Y < otherHigh.Y && otherLow.Y < high.Y && low.Z < otherHigh.Z && otherLow.Z < high.Z;
}
