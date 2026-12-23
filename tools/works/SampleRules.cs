using System.Globalization;
using System.Numerics;
using CastleScenery;

namespace CastleWorks;

/// <summary>Room that a stand has for one piece at its full size, in units: across, deep and high. Null where it shows nothing of the kind.</summary>
/// <param name="Stands">What stands on the floor or on the platform.</param>
/// <param name="OnTop">What stands on the furniture.</param>
/// <param name="Hangs">What hangs on a wall.</param>
/// <param name="Lies">A rug, across and deep.</param>
/// <param name="FromCeiling">What hangs from a ceiling.</param>
/// <param name="HasPosts">Beams and pipes stand upright there, and cross over two posts.</param>
sealed record SampleRoom(Vector3 Stands, Vector3? OnTop, Vector3? Hangs, Vector3 Lies, Vector3? FromCeiling, bool HasPosts)
{
    public static SampleRoom Of(Stand stand) => (stand.Display, stand.IsOnWall) switch
    {
        (Display.Dais, true) => new(new(80, 80, 300), null, new(125, 60, 140), new(160, 150, 12), null, true),
        (Display.Dais, false) => new(new(115, 115, 130), null, null, new(190, 190, 12), null, false),
        (Display.Table, _) => new(new(80, 80, 95), new(55, 40, 60), null, new(150, 150, 12), null, false),
        (_, true) => new(new(80, 80, 330), new(24, 50, 60), new(125, 60, 140), new(160, 160, 12), stand.Rack > 0 ? new(80, 80, 110) : null, false),
        _ => new(new(120, 120, 130), new(20, 26, 60), null, new(160, 160, 12), stand.Rack > 0 ? new(80, 80, 135) : null, false),
    };
}

/// <summary>What the <c>sample</c> list of an element must respect. Within these limits the stand comes out right whatever the samples are
/// (<see cref="PileMaker"/>); outside, the sample at fault is named, with what to change.</summary>
static class SampleRules
{
    /// <summary>Different solid models that an element names.</summary>
    public const int Fewest = 3, Most = 6;

    /// <summary>A sample is shown whole, or as a model of itself down to this scale: it may be four times as large as its place.</summary>
    public const float LeastScale = 0.25f;

    /// <summary>Lights of an element on its stand, and how far one shines: base and reference together.</summary>
    public const int MostLights = 1;
    public const float LightRadius = ThemePlanner.SampleLightRadius;

    /// <summary>A flame or a light belongs to the solid sample that it is over: no further than this from its axis.</summary>
    public const float SameSpot = 10;

    /// <param name="Key">Of the sample in the theme file.</param>
    /// <param name="Source">Null for a light.</param>
    /// <param name="Radius">Of a light, base and reference together.</param>
    public sealed record Sample(string Key, Vector3 At, PileSource Source, float Radius = 0);

    /// <param name="alone">Scale of the largest piece that the stand shows of a sample when it has nothing else to show, null when it shows none.</param>
    /// <param name="made">What the stand shows of all of them.</param>
    public static IEnumerable<string> Problems(string element, int number, Stand stand, IReadOnlyList<Sample> samples, StandModels models, Func<PileSource, float?> alone, IReadOnlyList<PiledPiece> made)
    {
        string where = $"of {element}, stand {number}";
        bool IsLoose(Sample sample) => sample.Source == null || models.Reviews[sample.Source.Model] is { Mount: Mount.Free };
        var solid = samples.Where(s => !IsLoose(s)).ToList();
        int different = solid.DistinctBy(s => s.Source.Skin).Count();
        if (different is < Fewest or > Most) yield return $"{element}, stand {number}, names {different} different solid models, {Fewest} to {Most} are needed: {(solid.Count == 0 ? "none" : string.Join(", ", solid.Select(s => s.Key)))}";
        foreach (var twins in solid.GroupBy(s => s.Source.Skin).Where(g => g.Count() > 1))
            foreach (var twin in twins.Skip(1)) yield return $"sample {twin.Key} {where} is the model of {twins.First().Key} again: the stand repeats it by itself";

        foreach (var sample in solid.DistinctBy(s => s.Source.Skin))
            if (Fault(sample.Source) is { } fault) yield return $"sample {sample.Key} {where} ({Path.GetFileName(sample.Source.Model)}) {fault}";

        int lights = 0;
        foreach (var loose in samples.Where(IsLoose))
        {
            string name = $"sample {loose.Key} {where}";
            if (loose.Source == null && ++lights > MostLights) yield return $"{name} is light number {lights}: {MostLights} at most";
            if (loose.Radius > LightRadius) yield return $"{name} lights {Units(loose.Radius)} around, {Units(LightRadius)} at most";
            if (!solid.Any(s => MathF.Abs(s.At.X - loose.At.X) < SameSpot && MathF.Abs(s.At.Y - loose.At.Y) < SameSpot))
                yield return $"{name} burns over nothing: give it the x and y of a solid sample, within {Units(SameSpot)}";
        }

        string Fault(PileSource source)
        {
            if (models.WhyNot(source.Model) is { } never) return $"is never shown: {never}";
            if ((alone(source) ?? made.Where(p => p.Source.Skin == source.Skin).Select(p => (float?)p.Scale).Max()) is { } scale)
                return scale > LeastScale - PileMaker.Step ? null : $"is {Size(source.Model)}, and would be shown at {scale.ToString("0.##", CultureInfo.InvariantCulture)} of its size, {LeastScale.ToString(CultureInfo.InvariantCulture)} at least: {Room(source)}";
            return $"is {Size(source.Model)}, and finds no place: {Room(source)}";
        }

        string Size(string model)
        {
            var (low, high) = Solid.Bounds(models.Meshes[model].Body);
            return Text(high - low);
        }

        string Room(PileSource source)
        {
            var room = SampleRoom.Of(stand);
            return models.Reviews[source.Model].Mount switch
            {
                Mount.Wall or Mount.Flat when source.Lies => $"a rug has {Text(room.Lies)} there",
                Mount.Wall or Mount.Flat => room.Hangs is { } hangs ? $"what hangs has {Text(hangs)} there" : "no wall there, what hangs goes to stands 1, 2, 6, 10, 11, 13 to 15, 21 to 25 and 27",
                Mount.Ceiling => room.FromCeiling is { } above ? $"what hangs from a ceiling has {Text(above)} there" : "nothing hangs from a ceiling there, only on stands 5, 8 and 14",
                Mount.Span => room.HasPosts ? $"a pipe stands upright there, {Text(room.Stands)}" : "a pipe goes to stands 1, 21 to 25 and 27",
                _ => $"what stands has {Text(room.Stands)} on the floor{(room.OnTop is { } top ? $" and {Text(top)} on the furniture" : "")}, and nothing under 45 high and 110 across lies on the floor",
            };
        }
    }

    static string Text(Vector3 size) => $"{Units(size.X)} x {Units(size.Y)} x {Units(size.Z)}";

    static string Units(float value) => MathF.Round(value).ToString(CultureInfo.InvariantCulture);
}
