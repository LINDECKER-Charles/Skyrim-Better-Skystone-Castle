using System.Numerics;

namespace CastleContainers.Charts;

/// <summary>Our own capitals, all straight strokes like carved ones: no font to ship, none to find on the machine that builds.</summary>
static class Lettering
{
    /// Heights of a first letter and of the others, and the room between two letters and two words, in the units of the strokes below.
    const float Tall = 6, Small = 0.78f, Between = 1.7f, Space = 3;

    static readonly Dictionary<char, (float Width, float[][] Strokes)> Letters = new()
    {
        ['A'] = (3.8f, [[0, 0, 1.9f, 6, 3.8f, 0], [0.63f, 2, 3.17f, 2]]),
        ['B'] = (3.2f, [[0, 3.1f, 2, 3.1f, 2.9f, 3.9f, 2.9f, 5.2f, 2, 6, 0, 6, 0, 0, 2.2f, 0, 3.2f, 0.9f, 3.2f, 2.2f, 2.2f, 3.1f]]),
        ['C'] = (3.4f, [[3.4f, 5, 2.4f, 6, 1.2f, 6, 0, 4.7f, 0, 1.3f, 1.2f, 0, 2.4f, 0, 3.4f, 1]]),
        ['D'] = (3.5f, [[0, 0, 0, 6, 2, 6, 3.5f, 4.4f, 3.5f, 1.6f, 2, 0, 0, 0]]),
        ['E'] = (2.9f, [[2.9f, 6, 0, 6, 0, 0, 2.9f, 0], [0, 3.1f, 2.4f, 3.1f]]),
        ['F'] = (2.8f, [[2.8f, 6, 0, 6, 0, 0], [0, 3.1f, 2.3f, 3.1f]]),
        ['G'] = (3.5f, [[3.4f, 5, 2.4f, 6, 1.2f, 6, 0, 4.7f, 0, 1.3f, 1.2f, 0, 2.4f, 0, 3.5f, 1, 3.5f, 2.8f, 2.1f, 2.8f]]),
        ['H'] = (3.5f, [[0, 0, 0, 6], [3.5f, 0, 3.5f, 6], [0, 3.1f, 3.5f, 3.1f]]),
        ['I'] = (0, [[0, 0, 0, 6]]),
        ['J'] = (2.2f, [[2.2f, 6, 2.2f, 1.2f, 1.2f, 0, 0, 0.6f]]),
        ['K'] = (3.4f, [[0, 0, 0, 6], [3.2f, 6, 0, 2.6f], [1.2f, 3.8f, 3.4f, 0]]),
        ['L'] = (2.7f, [[0, 6, 0, 0, 2.7f, 0]]),
        ['M'] = (4.4f, [[0, 0, 0.4f, 6, 2.2f, 1.8f, 4, 6, 4.4f, 0]]),
        ['N'] = (3.5f, [[0, 0, 0, 6, 3.5f, 0, 3.5f, 6]]),
        ['O'] = (3.8f, [[1.3f, 0, 0, 1.4f, 0, 4.6f, 1.3f, 6, 2.5f, 6, 3.8f, 4.6f, 3.8f, 1.4f, 2.5f, 0, 1.3f, 0]]),
        ['P'] = (3.1f, [[0, 0, 0, 6, 2.1f, 6, 3.1f, 5.1f, 3.1f, 3.7f, 2.1f, 2.8f, 0, 2.8f]]),
        ['R'] = (3.3f, [[0, 0, 0, 6, 2.1f, 6, 3.1f, 5.1f, 3.1f, 3.7f, 2.1f, 2.8f, 0, 2.8f], [1.6f, 2.8f, 3.3f, 0]]),
        ['S'] = (3.1f, [[3, 5.1f, 2.1f, 6, 1, 6, 0, 5.1f, 0, 4.1f, 0.8f, 3.3f, 2.3f, 2.7f, 3.1f, 1.9f, 3.1f, 0.9f, 2.1f, 0, 1, 0, 0, 0.9f]]),
        ['T'] = (3.6f, [[0, 6, 3.6f, 6], [1.8f, 6, 1.8f, 0]]),
        ['U'] = (3.5f, [[0, 6, 0, 1.3f, 1.2f, 0, 2.3f, 0, 3.5f, 1.3f, 3.5f, 6]]),
        ['V'] = (3.8f, [[0, 6, 1.9f, 0, 3.8f, 6]]),
        ['W'] = (5, [[0, 6, 1.1f, 0, 2.5f, 4.6f, 3.9f, 0, 5, 6]]),
        ['Y'] = (3.6f, [[0, 6, 1.8f, 3, 3.6f, 6], [1.8f, 3, 1.8f, 0]]),
    };

    /// <summary>The strokes of a text, its first letters taller than the others.</summary>
    /// <param name="height">Of a first letter.</param>
    /// <returns>Lines around the middle of the text, and the width of it.</returns>
    public static (IReadOnlyList<Vector2[]> Strokes, float Width) Write(string text, float height)
    {
        var strokes = new List<Vector2[]>();
        float at = 0, unit = height / Tall;
        bool isFirst = true;
        foreach (char letter in text)
        {
            if (letter == ' ')
            {
                at += Space - Between;
                isFirst = true;
                continue;
            }
            if (!Letters.TryGetValue(char.ToUpperInvariant(letter), out var drawn)) throw new InvalidOperationException($"no letter {letter} to write {text} with");
            float size = isFirst ? 1 : Small;
            strokes.AddRange(drawn.Strokes.Select(s => s.Chunk(2).Select(p => new Vector2(at + p[0] * size, p[1] * size)).ToArray()));
            at += drawn.Width * size + Between;
            isFirst = false;
        }
        float width = at - Between;
        return (strokes.Select(s => s.Select(p => (p - new Vector2(width / 2, Tall / 2)) * unit).ToArray()).ToList(), width * unit);
    }
}
