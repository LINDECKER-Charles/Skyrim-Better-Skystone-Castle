namespace CastleScenery;

/// <summary>Judges one cell in every state of the decoration themes.</summary>
/// <remarks>
/// Placement is judged as a new game, with everything bought and no element, then with each theme whole, a piece once: two themes may use one
/// place, two elements of a theme may not. Then each element alone on the bare castle, with its own pieces judged again: a piece that rests on
/// the piece of another element floats there. The bare castle is sorted once; each element only adds its pieces and hides the fixtures it
/// replaces. Reach is judged as a new game against the bare castle, then in each theme. Contact is judged with the placement, in the same states.
/// </remarks>
sealed class CellJudge(SceneReader reader, string cell, Reviews reviews, CollisionLayers layers, Func<Piece, bool> judged = null, Accepted leftAsIs = null)
{
    /// The walls that a theme dresses again stand exactly where the castle's stand (the audit sees to it): they hold and hide the other pieces, and
    /// are not judged themselves.
    readonly HashSet<string> copies = SceneReader.Parents(reader.Themes.Shells.Keys).ToHashSet();
    readonly HashSet<string> twins = reader.Themes.Witnesses.Where(w => w.ModKey.Name == SceneReader.MainName).Select(w => w.ToString()).ToHashSet();

    readonly List<(IReadOnlySet<string> Ids, PlacementCheck Check)> checks = new();
    Dictionary<ThemeState, IReadOnlyList<Piece>> rooms;
    IReadOnlyList<Piece> asBuilt;

    /// <summary>Our pieces that were judged.</summary>
    public HashSet<string> Known { get; } = new();

    /// <summary>Our boxes in the bare castle.</summary>
    public int Boxes { get; private set; }

    /// <summary>Our pieces judged that an element shows.</summary>
    public int ThemePieces { get; private set; }

    public IReadOnlyList<string> Problems()
    {
        var states = reader.Judged;
        rooms = states.ToDictionary(s => s, s => Read(s));
        var (newGame, bare) = (rooms[new ThemeState.NewGame()], rooms[new ThemeState.Bare()]);
        Boxes = bare.Count(p => p.IsOurs && p.IsBox);
        var found = new HashSet<string>();

        // Outside, only a part of the ground is read: nobody can walk it from door to door.
        if (cell == Outside.World) foreach (var state in states) found.UnionWith(new ExteriorCheck(reader, reviews).Problems(state, rooms[state].ToList(), IsJudged));
        else
        {
            var arrivals = reader.Arrivals(cell);
            found.UnionWith(ReachCheck.Problems(newGame, bare, arrivals, layers, judged));
            foreach (var room in Distinct(states.OfType<ThemeState.Theme>().Select(s => rooms[s]), bare))
                found.UnionWith(new ReachCheck(room, layers: layers).Problems(arrivals, judged));
            if (judged == null) found.UnionWith(new SealCheck(bare, new ReachCheck(bare, layers: layers).Standing(arrivals)).Problems());
        }

        var placed = reader.Placed(cell);
        var alone = reader.Themes.Alone.Select(s => (State: s, Element: reader.Themes.ThemeNumbered(s.Number).Elements.Single(e => e.Key == s.Element)))
            .Where(a => a.Element.Carries.Append(a.Element.Marker).SelectMany(reader.Followers).Any(f => placed.Contains(f.FormKey)))
            .Select(a => (a.Element, Own: SceneReader.Parents(a.Element.Carries.Append(a.Element.Marker)), Room: Read(a.State)))
            .Where(a => a.Room.Any(p => p.IsOurs && !p.IsBox && a.Own.Contains(p.Parent))).ToList();
        asBuilt = Read(new ThemeState.AsBuilt());
        // What takes the place of a piece of the castle may hang where it hangs: the copies of the styles and of the restyles.
        var replacing = states.Skip(2).Select(s => rooms[s]).Concat(alone.Select(a => a.Room)).SelectMany(r => r).Where(p => p.IsOurs).Select(p => p.Position);
        var accepted = CheckOf(asBuilt).Accepted(replacing);

        var touching = new HashSet<string>();
        foreach (var state in states)
        {
            found.UnionWith(CheckOf(rooms[state]).Problems(Known, accepted, IsJudged));
            Contacts(CheckOf(rooms[state]), touching, IsJudged);
        }
        var onBare = CheckOf(bare);
        foreach (var (element, own, room) in alone)
        {
            var check = onBare.With(room);
            found.UnionWith(check.Problems(new HashSet<string>(), accepted, p => own.Contains(p.Parent) && IsJudged(p)));
            Contacts(check, new HashSet<string>(), p => own.Contains(p.Parent) && IsJudged(p));
        }

        var known = Known;
        ThemePieces = rooms.Values.Concat(alone.Select(a => a.Room)).SelectMany(r => r).Where(p => known.Contains(p.Id) && reader.IsThemePiece(p)).Select(p => p.Id).Distinct().Count();
        return found.ToList();

        void Contacts(PlacementCheck check, ISet<string> known, Func<Piece, bool> judged)
        {
            foreach (var defect in check.Contacts(known, accepted, judged, IsFixed))
                if (leftAsIs?.For(cell, defect) is { } line) AcceptedContacts.Add($"{defect.Text} ({line.Why})");
                else found.Add(defect.Text);
        }
    }

    /// <summary>The pieces that touch nothing and were left as they are, each with the reason.</summary>
    public HashSet<string> AcceptedContacts { get; } = new();

    /// The castle, its walls dressed again, and the walls of a room of ours. The walls that an element adds have to hold to these.
    bool IsFixed(Piece piece) => !piece.IsOurs || (piece.Parent != null && copies.Contains(piece.Parent)) || (!reader.IsThemePiece(piece) && reviews[piece.Model] is { Mount: Mount.Room });

    bool IsJudged(Piece piece) => (piece.Parent == null || !copies.Contains(piece.Parent)) && judged?.Invoke(piece) != false;

    /// Without our second copies of some walls: they stand in the first ones, on purpose. The copies of a theme are all there.
    IReadOnlyList<Piece> Read(ThemeState state) => reader.Read(cell, state, withBoxes: true).Where(p => !twins.Contains(p.Id) || (p.Parent != null && copies.Contains(p.Parent))).ToList();

    /// <summary>Adds the budget of the cell for each theme. After <see cref="Problems"/>.</summary>
    /// <remarks>A room of ours has no castle to be compared with: only its triangles count, against <see cref="Budget.MostTrianglesInCell"/>. People
    /// are no pieces: the mannequins, and what they wear, come on top.</remarks>
    public void Count(Budget budget)
    {
        if (cell == Outside.World)
        {
            var outside = new ExteriorCheck(reader, reviews);
            foreach (var theme in rooms.Keys.OfType<ThemeState.Theme>())
            {
                Console.WriteLine(outside.Line(theme, rooms[theme]));
                foreach (string only in outside.OnlyNear(theme, rooms[theme])) Console.WriteLine("NOTE " + only);
            }
            return;
        }
        if (!reader.Themes.HasThemes) return;
        if (reader.IsOurs(cell))
        {
            foreach (var theme in reader.Themes.Themes)
            {
                var shown = Budget.Count.Of(rooms[new ThemeState.Theme(theme.Number)]);
                budget.Cell(cell, theme.Number, shown, shown, [], 0);
            }
            return;
        }
        var built = Budget.Count.Of(asBuilt);
        int bareLights = reader.Shown(cell, new ThemeState.Bare()).Count(r => reader.BaseOf(r) is Mutagen.Bethesda.Skyrim.ILightGetter);
        foreach (var theme in reader.Themes.Themes)
        {
            var state = new ThemeState.Theme(theme.Number);
            var marked = theme.Elements.Select(e => e.Marker).ToHashSet();
            var lamps = reader.Shown(cell, state).Select(r => (Reference: r, Light: reader.BaseOf(r) as Mutagen.Bethesda.Skyrim.ILightGetter)).Where(r => r.Light != null)
                .Select(r => Budget.Lamp.Of(r.Reference, r.Light, r.Reference.EnableParent is { } parent && marked.Contains(parent.Reference.FormKey))).ToList();
            budget.Cell(cell, theme.Number, Budget.Count.Of(rooms[state]), built, lamps, bareLights);
        }
    }

    /// <summary>One check per set of pieces: states that show the same pieces share it.</summary>
    PlacementCheck CheckOf(IReadOnlyList<Piece> room)
    {
        var ids = room.Select(p => p.Id).ToHashSet();
        foreach (var (known, check) in checks)
            if (known.SetEquals(ids)) return check;
        var made = new PlacementCheck(room, reviews);
        checks.Add((ids, made));
        return made;
    }

    /// <summary>The rooms that differ from one another and from the one given.</summary>
    static IEnumerable<IReadOnlyList<Piece>> Distinct(IEnumerable<IReadOnlyList<Piece>> rooms, IReadOnlyList<Piece> but)
    {
        var seen = new List<HashSet<string>> { but.Select(p => p.Id).ToHashSet() };
        foreach (var room in rooms)
        {
            var ids = room.Select(p => p.Id).ToHashSet();
            if (seen.Any(s => s.SetEquals(ids))) continue;
            seen.Add(ids);
            yield return room;
        }
    }
}
