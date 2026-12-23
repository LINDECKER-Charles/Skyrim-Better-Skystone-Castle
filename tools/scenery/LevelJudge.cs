namespace CastleScenery;

/// <summary>Judges one cell at the levels of detail, each against the same state with everything in it.</summary>
/// <remarks>The state without its level is judged by <see cref="CellJudge"/>. A copy stands where its original stands, which <c>tools/audit</c> checks: here only what goes matters.</remarks>
sealed class LevelJudge(SceneReader reader, string cell, Reviews reviews, CollisionLayers layers)
{
    readonly Dictionary<ThemeState, IReadOnlyList<Piece>> rooms = new();

    /// <param name="states">With their levels.</param>
    /// <param name="budget">Takes what every state shows.</param>
    public IReadOnlyList<string> Problems(IEnumerable<ThemeState> states, LevelBudget budget)
    {
        var found = new List<string>();
        foreach (var state in states.GroupBy(s => s with { Level = 0 }))
        {
            var whole = Read(state.Key);
            var levels = state.OrderBy(s => s.Level).ToList();
            budget.Add(cell, state.Key, Enumerable.Range(0, ThemeState.LowestLevel + 1).Select(level => LevelBudget.Count.Of(reader, cell, state.Key with { Level = level }, Read(state.Key with { Level = level }))).ToList());
            if (levels.All(s => IsSame(whole, Read(s)))) continue;
            var arrivals = cell == Outside.World ? [] : reader.Arrivals(cell);
            var known = cell == Outside.World ? [] : new ReachCheck(whole, layers: layers).Problems(arrivals).ToHashSet();
            var placed = new PlacementCheck(whole, reviews);
            foreach (var level in levels)
            {
                var room = Read(level);
                found.AddRange(placed.Loosened(placed.With(room)).Select(p => $"[{level}] {p}"));
                if (cell != Outside.World) found.AddRange(new ReachCheck(room, layers: layers).Problems(arrivals).Where(p => !known.Contains(p)).Select(p => $"[{level}] {p}"));
                var before = Read(level with { Level = level.Level - 1 }).ToLookup(p => p.Position);
                found.AddRange(room.Where(p => !before.Contains(p.Position)).Select(p => $"[{level}] {p}: it was not there at level {level.Level - 1}"));
            }
        }
        return found.Distinct().ToList();
    }

    IReadOnlyList<Piece> Read(ThemeState state) => rooms.TryGetValue(state, out var room) ? room : rooms[state] = reader.Read(cell, state, withBoxes: true);

    static bool IsSame(IReadOnlyList<Piece> one, IReadOnlyList<Piece> other) => one.Select(p => p.Id).ToHashSet().SetEquals(other.Select(p => p.Id));
}

/// <summary>What each level of detail leaves to draw. A level never costs more than the one before, and never puts out a light.</summary>
sealed class LevelBudget
{
    /// <param name="Shapes">What the game draws one by one.</param>
    /// <param name="Lights">Lights, and how many of them cast shadows.</param>
    public sealed record Count(int References, int Shapes, long Triangles, int Lights, int Shadows)
    {
        const Mutagen.Bethesda.Skyrim.Light.Flag Casting = Mutagen.Bethesda.Skyrim.Light.Flag.ShadowSpotlight | Mutagen.Bethesda.Skyrim.Light.Flag.ShadowHemisphere
            | Mutagen.Bethesda.Skyrim.Light.Flag.ShadowOmnidirectional;

        public static Count Of(SceneReader reader, string cell, ThemeState state, IEnumerable<Piece> room)
        {
            var shown = room.Where(p => p.Model != "" && p.Mesh.Parts.Count > 0).ToList();
            var lights = reader.Shown(cell, state).Select(reader.BaseOf).OfType<Mutagen.Bethesda.Skyrim.ILightGetter>().ToList();
            return new(shown.Count, shown.Sum(p => p.Mesh.Parts.Count), shown.Sum(p => (long)p.Mesh.Parts.Sum(part => part.Corners.Length / 3)), lights.Count, lights.Count(l => (l.Flags & Casting) != 0));
        }
    }

    readonly List<string> lines = new(), problems = new();

    public IReadOnlyList<string> Lines => lines;
    public IReadOnlyList<string> Problems => problems;

    /// <param name="counts">What the state shows at each level, 0 first.</param>
    public void Add(string cell, ThemeState state, IReadOnlyList<Count> counts)
    {
        lines.Add($"level {cell} {state}: " + string.Join(" | ", counts.Select(c => $"{c.References} references, {c.Shapes} shapes, {c.Triangles} triangles, {c.Lights} lights ({c.Shadows} with shadows)")));
        for (int level = 1; level < counts.Count; level++)
        {
            var (more, less) = (counts[level - 1], counts[level]);
            if (less.References > more.References || less.Shapes > more.Shapes || less.Triangles > more.Triangles || less.Shadows > more.Shadows)
                problems.Add($"{cell} in {state}: level {level} costs more than level {level - 1}: {less.References} references, {less.Shapes} shapes, {less.Triangles} triangles, {less.Shadows} shadows, against "
                    + $"{more.References}, {more.Shapes}, {more.Triangles} and {more.Shadows}");
            if (less.Lights != more.Lights) problems.Add($"{cell} in {state}: level {level} has {less.Lights} lights, and level {level - 1} {more.Lights}");
        }
    }
}
