using System.Text.Json;

namespace CastleScenery;

/// <summary>A defect that someone drew, looked at and left as it is.</summary>
/// <param name="Pieces">EditorIDs of the bases that have a part in it. Every one of the defect must be there.</param>
/// <param name="UpTo">The measure of the defect when it was looked at: one that has grown is refused again.</param>
/// <param name="Why">What makes it acceptable.</param>
/// <param name="Cell">The only cell where it holds, null for all of them.</param>
sealed record Acceptance(string Rule, IReadOnlyList<string> Pieces, float UpTo, string Why, string Cell = null)
{
    public bool Covers(string cell, Defect defect) => defect.Rule == Rule && (Cell ?? cell) == cell && defect.Measure <= UpTo
        && defect.On.Length > 0 && defect.On.All(w => Pieces.Contains(w.Piece.Name));
}

/// <summary>The defects left as they are, each with its reason: whatever is not there is refused.</summary>
sealed class Accepted(IReadOnlyList<Acceptance> lines)
{
    static readonly JsonSerializerOptions Format = new() { PropertyNameCaseInsensitive = true };
    readonly HashSet<Acceptance> used = [];

    /// <exception cref="InvalidOperationException">A line has no piece, no limit or no reason.</exception>
    public static Accepted Load(string file)
    {
        var lines = JsonSerializer.Deserialize<List<Acceptance>>(File.ReadAllText(file), Format);
        if (lines.Find(l => string.IsNullOrWhiteSpace(l.Rule) || l.Pieces is not { Count: > 0 } || l.UpTo <= 0 || string.IsNullOrWhiteSpace(l.Why)) is { } bad)
            throw new InvalidOperationException($"{Path.GetFileName(file)}: a line needs a rule, pieces, a limit and a reason: {JsonSerializer.Serialize(bad)}");
        return new(lines);
    }

    /// <returns>The line that accepts the defect, null when it is refused.</returns>
    public Acceptance For(string cell, Defect defect)
    {
        var line = lines.FirstOrDefault(l => l.Covers(cell, defect));
        if (line != null) used.Add(line);
        return line;
    }

    /// <summary>The lines that nothing needed: what they accept is gone.</summary>
    public IEnumerable<Acceptance> Unused => lines.Where(l => !used.Contains(l));
}
