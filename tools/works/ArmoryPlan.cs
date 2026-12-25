using System.Numerics;
using CastleScenery;

namespace CastleWorks;

/// <summary>The plan of the Deep Armory by sections, from <c>armoryplan.json</c>: four storeys around a shaft, where each part of the collection has one place of its own.</summary>
/// <remarks>Nothing of it is written in the plugin before the room is rebuilt. It is kept outside <c>layouts/deeparmory</c>, whose files all belong to the present room.</remarks>
static class ArmoryPlan
{
    /// <param name="Built">False as long as the plugin still holds the room of the strata: the audit then says what it would refuse, without refusing it.</param>
    /// <param name="Voids">Where there is no floor, between the storey that it opens and the one below.</param>
    /// <param name="Walls">Invisible boxes above the rails: nobody jumps down the shaft.</param>
    /// <param name="Desks">The register of each section.</param>
    /// <param name="Coffers">The six chests of the collection, which hold what they always held.</param>
    /// <param name="Own">What the player puts his own things in and that changes place. All the rest stays where it is.</param>
    /// <param name="Shell">Floors, walls, vaults, stairs and rails.</param>
    public sealed record Room(bool Built, Storey[] Storeys, Section[] Sections, Void[] Voids, Flight[] Flights, Layout.Box[] Walls, Desk[] Desks, Coffer[] Coffers, Layout.Piece[] Own, Layout.Piece[] Shell, Bay[] Bays)
    {
        /// <summary>The section that a point is in. Null in a stair, on the balcony or in the armourer's room.</summary>
        public Section SectionAt(Vector3 at) => Sections.FirstOrDefault(s => s.Boxes.Any(b => Holds(b, at, 0)));

        /// <summary>The bays as the packer reads them: a section stands for a stratum.</summary>
        public IReadOnlyList<DeepArmoryWriter.Bay> ToFill => Bays.Select(b => new DeepArmoryWriter.Bay(b.Key, b.Kind, b.Section, b.At, b.Size, b.Turn, b.From, b.Holds, b.Spots, b.Lean, b.Scale)).ToList();
    }

    public sealed record Storey(string Name, float Floor, float Ceiling);

    /// <param name="Key">A theme of the catalogue.</param>
    /// <param name="Like">Place of Skyrim whose look it borrows.</param>
    /// <param name="Boxes">Two opposite corners each.</param>
    public sealed record Section(string Key, int Storey, string Like, float[][] Boxes);

    public sealed record Void(string Key, float[] Box);

    /// <param name="At">Middle of its upper edge.</param>
    /// <param name="Heading">Where one goes down to: 0 for +Y, 180 for -Y.</param>
    public sealed record Flight(string Key, float[] At, float Heading, float Rise, float Run, float Wide)
    {
        public float[] Box => Heading == 0 ? [At[0] - Wide / 2, At[1], At[2] - Rise, At[0] + Wide / 2, At[1] + Run, At[2]] : [At[0] - Wide / 2, At[1] - Run, At[2] - Rise, At[0] + Wide / 2, At[1], At[2]];
    }

    public sealed record Desk(string Section, float[] At, float[] Turn = null);

    public sealed record Coffer(string Stratum, float[] At, float[] Turn = null);

    /// <summary>A <see cref="DeepArmoryWriter.Bay"/> that belongs to a section.</summary>
    public sealed record Bay(string Key, string Kind, string Section, float[] At, float[] Size, float[] Turn = null, float From = 0, string[] Holds = null, float[][] Spots = null, float Lean = 0, float Scale = 1)
    {
        /// <summary>The four corners that it covers, seen from above. What hangs needs no floor.</summary>
        public Vector2[] Corners => new[] { (-.5f, 0f), (.5f, 0f), (.5f, -1f), (-.5f, -1f) }.Select(c => Vector3.Transform(new(c.Item1 * Size[0], c.Item2 * Size[1], 0), Piece.Rotation(0, 0, (Turn?[2] ?? 0) * Geometry.Degree)))
            .Select(p => new Vector2(p.X + At[0], p.Y + At[1])).ToArray();

        public float Low => At[2] + From;
        public float High => At[2] + From + Size[2];
    }

    /// <summary>An item shown, wherever: in the plugin or on the plan.</summary>
    public sealed record Shown(string Key, string Theme, Vector3 At);

    public static Room Read() => Layout.Read<Room>("armoryplan");

    /// <summary>The rule: an item is shown in the section of its theme.</summary>
    public static IReadOnlyList<string> Misplaced(Room plan, IEnumerable<Shown> shown) => shown.Select(s => (Shown: s, Section: plan.SectionAt(s.At)?.Key)).Where(s => s.Section != s.Shown.Theme)
        .Select(s => $"{s.Shown.Key} belongs to the section {s.Shown.Theme} and is shown {(s.Section == null ? "in no section" : "in " + s.Section)}, at {s.Shown.At.X:0}, {s.Shown.At.Y:0}, {s.Shown.At.Z:0}").ToList();

    /// <summary>Everything in the plan that contradicts itself. The models are not needed for that.</summary>
    public static IReadOnlyList<string> Problems(Room plan, Uniques.Catalogue catalogue)
    {
        var wrong = new List<string>();
        var themes = catalogue.Themes.Select(t => t.Key).ToList();
        foreach (string theme in themes.Where(t => plan.Sections.Count(s => s.Key == t) != 1)) wrong.Add($"the theme {theme} has {plan.Sections.Count(s => s.Key == theme)} sections");
        foreach (var section in plan.Sections.Where(s => !themes.Contains(s.Key))) wrong.Add($"the section {section.Key} is no theme of the catalogue");
        foreach (string theme in themes.Where(t => plan.Desks.Count(d => d.Section == t) != 1)) wrong.Add($"the section {theme} needs one register");
        foreach (var stratum in catalogue.Strata.Where(s => plan.Coffers.Count(c => c.Stratum == s.Key) != 1)) wrong.Add($"the chest of {stratum.Key} has no place, or several");

        var boxes = plan.Sections.SelectMany(s => s.Boxes.Select(b => (s.Key, Box: b))).ToList();
        foreach (var (a, b) in Pairs(boxes).Where(p => p.First.Key != p.Second.Key && Cross(p.First.Box, p.Second.Box))) wrong.Add($"the sections {a.Key} and {b.Key} overlap");

        foreach (var bay in plan.Bays)
        {
            var section = plan.Sections.FirstOrDefault(s => s.Key == bay.Section);
            if (section == null) wrong.Add($"the place {bay.Key} is in {bay.Section}, which is no section");
            else if (!section.Boxes.Any(b => bay.Corners.All(c => Holds(b, new(c, bay.Low), 1) && Holds(b, new(c, bay.High), 1)))) wrong.Add($"the place {bay.Key} leaves its section {bay.Section}");
            foreach (var hole in plan.Voids.Where(v => Crosses(bay, v.Box))) wrong.Add($"the place {bay.Key} is over the void {hole.Key}");
            foreach (var flight in plan.Flights.Where(f => Crosses(bay, f.Box))) wrong.Add($"the place {bay.Key} is in the stair {flight.Key}");
        }
        foreach (var (a, b) in Pairs(plan.Bays).Where(p => Overlap(p.First, p.Second))) wrong.Add($"the places {a.Key} and {b.Key} overlap");

        // The stairs lead from each storey of the shaft to the next one.
        foreach (var (above, below) in plan.Storeys.Take(plan.Flights.Length + 1).Zip(plan.Storeys.Skip(1)).Take(plan.Flights.Length))
            if (!plan.Flights.Any(f => f.At[2] == above.Floor && f.At[2] - f.Rise == below.Floor)) wrong.Add($"no stair goes from {above.Name} to {below.Name}");
        return wrong;
    }

    static IEnumerable<(T First, T Second)> Pairs<T>(IReadOnlyList<T> all) => all.SelectMany((a, i) => all.Skip(i + 1).Select(b => (a, b)));

    static bool Holds(float[] box, Vector3 at, float slack) =>
        at.X >= box[0] - slack && at.Y >= box[1] - slack && at.Z >= box[2] - slack && at.X <= box[3] + slack && at.Y <= box[4] + slack && at.Z <= box[5] + slack;

    static bool Cross(float[] a, float[] b) => Enumerable.Range(0, 3).All(i => a[i] < b[i + 3] - 1 && b[i] < a[i + 3] - 1);

    /// How far above a hole, in units, something still needs a floor there: what stands on the storey that the hole opens.
    const float Standing = 8;

    static bool Crosses(Bay bay, float[] box) => bay.Low < box[5] + Standing && bay.High > box[2] + 1 && Overlap(bay.Corners, [new(box[0], box[1]), new(box[3], box[1]), new(box[3], box[4]), new(box[0], box[4])]);

    static bool Overlap(Bay a, Bay b) => a.Low < b.High - 1 && b.Low < a.High - 1 && Overlap(a.Corners, b.Corners);

    /// <summary>Two rectangles, turned as they may be, share more than an edge.</summary>
    static bool Overlap(Vector2[] a, Vector2[] b) => new[] { a, b }.SelectMany(r => new[] { r[1] - r[0], r[3] - r[0] }).Select(Vector2.Normalize)
        .All(axis => a.Max(p => Vector2.Dot(p, axis)) > b.Min(p => Vector2.Dot(p, axis)) + 1 && b.Max(p => Vector2.Dot(p, axis)) > a.Min(p => Vector2.Dot(p, axis)) + 1);
}
