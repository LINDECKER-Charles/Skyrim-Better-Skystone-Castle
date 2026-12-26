using System.Numerics;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Counts the lamps that reach each large piece of a room. The game draws a limited number of lights on one piece: past it, a lamp goes out on that
/// wall as the player walks.</summary>
sealed class LampCheck
{
    /// <summary>Lamps that may reach one large piece.</summary>
    public const int MostLamps = 7;

    /// A piece is large from this width on. The last hundredths of the reach of a lamp light nothing.
    const float LeastWidth = 200, Lit = .97f;

    /// The rooms built to this rule. The others are told, and refused nothing.
    static readonly IReadOnlySet<string> Held = new HashSet<string> { "BSC_DeepArmory" };

    /// <param name="Reach">The radius of its base, plus what its reference adds.</param>
    public sealed record Lamp(string Name, Vector3 Position, float Reach)
    {
        /// <returns>Null when the reference is no lamp.</returns>
        public static Lamp Of(IPlacedObjectGetter reference, ILightGetter light) => light == null || reference.Placement is not { Position: var at } ? null
            : new($"{light.EditorID} [{reference.FormKey}]", new(at.X, at.Y, at.Z), light.Radius + (reference.Radius ?? 0));
    }

    readonly string cell;
    readonly int lamps;
    readonly List<(Piece Piece, List<string> Lamps)> lit;

    public LampCheck(string cell, IEnumerable<Piece> pieces, IReadOnlyList<Lamp> lamps)
    {
        (this.cell, this.lamps) = (cell, lamps.Count);
        lit = [.. pieces.Where(p => !p.IsBox && IsLarge(p)).Select(p => (p, new List<string>()))];
        var space = new Space(lit.Select((l, i) => (i, l.Piece.Body)));
        foreach (var lamp in lamps)
        {
            var met = new HashSet<int>();
            space.Around(lamp.Position, lamp.Reach * Lit, i => !met.Contains(i), met);
            foreach (int i in met) lit[i].Lamps.Add(lamp.Name);
        }
    }

    IEnumerable<(Piece Piece, List<string> Lamps)> Crowded => lit.Where(l => l.Lamps.Count > MostLamps).OrderByDescending(l => l.Lamps.Count);

    /// <summary>What the room has, whether it is held to the rule or not.</summary>
    public string Line => $"lamps {cell}: {lamps}, at most {lit.Select(l => l.Lamps.Count).DefaultIfEmpty().Max()} on one of {lit.Count} large pieces, {Crowded.Count()} with more than {MostLamps}";

    public IReadOnlyList<string> Problems => Held.Contains(cell)
        ? Crowded.Select(l => $"{l.Piece}: {l.Lamps.Count} lamps reach it, more than {MostLamps}: {string.Join(", ", l.Lamps)}").ToList() : [];

    static bool IsLarge(Piece piece)
    {
        if (piece.Body.Count == 0) return false;
        var (low, high) = Solid.Bounds(piece.Body);
        return MathF.Max(high.X - low.X, high.Y - low.Y) >= LeastWidth;
    }
}
