using System.Numerics;
using System.Text.Json;

namespace CastleContainers.Charts;

/// <summary>A relief map of a province and the sky chart above it: the Skyshard Observatory. Everything of it is built from this one file and
/// from the land of the game, so that map, sky and crystals always agree.</summary>
/// <param name="Centre">Place of the world, x and y, in the middle of the map.</param>
/// <param name="Scale">Units of the world per unit of the map.</param>
/// <param name="Floor">Width and depth of the whole picture, in units of the map: the floor of the room.</param>
/// <param name="Sea">Height of the water in the world.</param>
/// <param name="Heights">How high the land stands, 1 being its true height at this scale.</param>
/// <param name="Lines">Borders, frontiers and coasts by name: x and y in the world. Holds share them, so that no gap shows between two.</param>
sealed record Chart(float[] Centre, float Scale, float[] Floor, float Sea, float Heights, SkyPlace Sky, IReadOnlyDictionary<string, float[][]> Lines, IReadOnlyList<Hold> Holds)
{
    public static Chart Load(string file)
    {
        var chart = JsonSerializer.Deserialize<Chart>(File.ReadAllText(file), Recipe.Format);
        chart.Check(file);
        return chart;
    }

    void Check(string file)
    {
        void Need(bool isGood, string what)
        {
            if (!isGood) throw new InvalidOperationException($"{file}: {what}");
        }
        Need(Centre is { Length: 2 } && Scale > 0 && Floor is { Length: 2 } && Floor.All(f => f > 0) && Heights > 0, "a chart needs a centre, a scale, a floor and heights");
        Need(Sky is { At.Length: 3, Scale: > 0 }, "\"sky\" needs a place of three numbers and a scale");
        Need(Lines is { Count: > 0 } && Lines.Values.All(l => l.Length >= 2 && l.All(p => p.Length == 2)), "a line needs two points or more, of two numbers each");
        Need(Holds is { Count: > 0 }, "a chart needs holds");
        foreach (var hold in Holds)
        {
            Need(hold.Name != null && hold.Title != null && hold.Colour is { Length: 3 } && hold.TitleAt is { Length: 2 }, $"{hold.Name} needs a title, its place and a colour");
            Need(hold.Outline is { Length: > 0 } && hold.Outline.All(l => Lines.ContainsKey(l.TrimStart('-'))), $"{hold.Name} has an outline of unknown lines");
            Need(hold.Capital is { Name: not null, At.Length: 2, Model.Length: > 0 }, $"{hold.Name} needs a capital with its place and its model");
            Need(hold.Shards is { Length: > 1 } && hold.Shards.All(s => s.Length == 2), $"{hold.Name} needs its Skyshards");
            var ends = hold.Outline.Select(Ends).ToList();
            for (int i = 0; i < ends.Count; i++)
                Need(ends[i].Last.SequenceEqual(ends[(i + 1) % ends.Count].First), $"the outline of {hold.Name} is open after {hold.Outline[i]}");
        }
    }

    (float[] First, float[] Last) Ends(string name) => name[0] == '-' ? (Lines[name[1..]][^1], Lines[name[1..]][0]) : (Lines[name][0], Lines[name][^1]);

    /// <summary>From the world to the map: x to the east, y to the north, the middle of the map at the origin.</summary>
    public Vector2 OnMap(float[] world) => new((world[0] - Centre[0]) / Scale, (world[1] - Centre[1]) / Scale);

    /// <summary>A line as it is drawn: its corners rounded, its ends where they are.</summary>
    public IReadOnlyList<Vector2> Line(string name)
    {
        IReadOnlyList<Vector2> line = Lines[name.TrimStart('-')].Select(OnMap).ToList();
        for (int round = 0; round < 2; round++) line = Rounded(line);
        return name[0] == '-' ? line.Reverse().ToList() : line;
    }

    /// <summary>The closed outline of a hold, without its first point again at the end.</summary>
    public IReadOnlyList<Vector2> Outline(Hold hold) => hold.Outline.SelectMany(l => Line(l).SkipLast(1)).ToList();

    /// Chaikin's corner cutting.
    static List<Vector2> Rounded(IReadOnlyList<Vector2> line)
    {
        var rounded = new List<Vector2> { line[0] };
        for (int i = 0; i + 1 < line.Count; i++)
        {
            if (i > 0) rounded.Add(Vector2.Lerp(line[i], line[i + 1], 0.25f));
            if (i + 2 < line.Count) rounded.Add(Vector2.Lerp(line[i], line[i + 1], 0.75f));
        }
        rounded.Add(line[^1]);
        return rounded;
    }
}

/// <summary>Where the sky chart hangs, in the frame of the map on the floor.</summary>
/// <param name="At">Its middle.</param>
/// <param name="Tilt">Degrees between the chart and the floor. The north is its top, and its top leans towards the south, where the visitor comes in.</param>
/// <param name="Scale">Its size, 1 being that of the map.</param>
sealed record SkyPlace(float[] At, float Tilt, float Scale)
{
    /// <summary>Angle around x of the reference that shows the sky chart, in radians, as a record holds it.</summary>
    public float TurnX => (Tilt - 180) * MathF.PI / 180;

    public Vector3 Up => new(0, -MathF.Cos(Tilt * MathF.PI / 180), MathF.Sin(Tilt * MathF.PI / 180));

    /// <summary>From a place on the sky chart to the frame of the map on the floor.</summary>
    public Vector3 Place(Vector2 onMap) => new Vector3(At[0], At[1], At[2]) + Scale * (onMap.X * Vector3.UnitX + onMap.Y * Up);
}

/// <param name="Name">As in the EditorIDs of the Skyshards.</param>
/// <param name="Title">As it is written on the map.</param>
/// <param name="Colour">Red, green and blue, from 0 to 255.</param>
/// <param name="Outline">Lines that go around it, clockwise or not. A minus sign: from its end to its start.</param>
/// <param name="TitleAt">Middle of its name, in the world.</param>
/// <param name="Shards">Where its Skyshards are in the world, in the order of their numbers.</param>
sealed record Hold(string Name, string Title, int[] Colour, string[] Outline, float[] TitleAt, Capital Capital, float[][] Shards)
{
    public Vector3 Light => new Vector3(Colour[0], Colour[1], Colour[2]) / 255;
}

/// <param name="NameAt">How high its name stands above the foot of the map: the further from the door, the higher, so that no name hides another.</param>
/// <param name="Model">Pieces of the base game that stand for it, seen from the south.</param>
sealed record Capital(string Name, float[] At, float NameAt, Miniature[] Model);

/// <param name="Mesh">Path under meshes, without the extension.</param>
/// <param name="Turn">Degrees around z, clockwise from above.</param>
/// <param name="At">Where its middle goes, in the units of the first piece.</param>
sealed record Miniature(string Mesh, float Turn = 0, float[] At = null, float Size = 1);
