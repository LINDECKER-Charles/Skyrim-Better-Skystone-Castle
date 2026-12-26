using System.Numerics;

namespace CastleScenery;

/// <summary>Where a bone or a node stands in its parent.</summary>
readonly record struct Stance(Vector3 At, Quaternion Turn, float Scale)
{
    public Matrix4x4 Matrix => Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromQuaternion(Turn) * Matrix4x4.CreateTranslation(At);
}

/// <summary>How an animation moves a node: its keys, each kind by the time. What has no key stays as it is.</summary>
/// <param name="Still">Where the node stands without keys.</param>
/// <param name="Angles">Turns about X, Y and Z kept apart, in radians, when the file gives them so instead of <paramref name="Turns"/>.</param>
sealed record Move(Stance Still, IReadOnlyList<(float Time, Quaternion Value)> Turns, IReadOnlyList<IReadOnlyList<(float Time, float Value)>> Angles,
    IReadOnlyList<(float Time, Vector3 Value)> Places, IReadOnlyList<(float Time, float Value)> Scales)
{
    /// <summary>Straight from key to key: the curve that some files draw between two keys strays little from it.</summary>
    public Stance At(float time)
    {
        var turn = Angles == null ? Between(Turns, time, Quaternion.Lerp, Still.Turn)
            : Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateRotationX(Angle(0)) * Matrix4x4.CreateRotationY(Angle(1)) * Matrix4x4.CreateRotationZ(Angle(2)));
        return new(Between(Places, time, Vector3.Lerp, Still.At), turn, Between(Scales, time, float.Lerp, Still.Scale));

        float Angle(int axis) => Between(Angles[axis], time, float.Lerp, 0);
    }

    static T Between<T>(IReadOnlyList<(float Time, T Value)> keys, float time, Func<T, T, float, T> mix, T none)
    {
        if (keys == null || keys.Count == 0) return none;
        int next = 0;
        while (next < keys.Count && keys[next].Time < time) next++;
        if (next == 0) return keys[0].Value;
        if (next == keys.Count) return keys[^1].Value;
        var (from, to) = (keys[next - 1], keys[next]);
        return mix(from.Value, to.Value, (time - from.Time) / (to.Time - from.Time));
    }
}

/// <summary>A shape that bones carry.</summary>
/// <param name="Points">In the frame of the skin.</param>
/// <param name="Holds">Four bones per point and how much each one holds it.</param>
/// <param name="FromSkin">For each bone, from the frame of the skin to its own.</param>
sealed record Skin(IReadOnlyList<Vector3> Points, IReadOnlyList<(int Bone, float Share)[]> Holds, IReadOnlyList<Matrix4x4> FromSkin)
{
    /// <param name="bones">Where each bone stands in the model.</param>
    public Vector3[] Posed(IReadOnlyList<Matrix4x4> bones)
    {
        var moves = FromSkin.Select((from, i) => from * bones[i]).ToArray();
        return Points.Select((point, i) =>
        {
            var (sum, shares) = (Vector3.Zero, 0f);
            foreach (var (bone, share) in Holds[i])
            {
                if (share == 0) continue;
                sum += Vector3.Transform(point, moves[bone]) * share;
                shares += share;
            }
            return shares == 0 ? point : sum / shares;
        }).ToArray();
    }
}
