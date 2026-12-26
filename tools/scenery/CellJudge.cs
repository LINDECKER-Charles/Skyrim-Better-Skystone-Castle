namespace CastleScenery;

/// <summary>Judges one cell in every state of the decoration themes.</summary>
/// <remarks>
/// Placement is judged as a new game, with everything bought and no element, then with each theme whole, a piece once: two themes may use one
/// place, two elements of a theme may not. Then each element alone on the bare castle, with its own pieces judged again: a piece that rests on
/// the piece of another element floats there. The bare castle is sorted once; each element only adds its pieces and hides the fixtures it
/// replaces. Then what only the player's progress shows, a book, a crystal, a contract: with everything found, then what is wrong there once more
/// without the rest, since two such things may never show together. Reach is judged as a new game against the bare castle, then in each theme. Contact is
/// judged with the placement, in the same states. A cloth is judged in every state, even one that is not among those asked for: what an element adds may stand in its way.
/// </remarks>
sealed class CellJudge(SceneReader reader, string cell, Reviews reviews, CollisionLayers layers, Func<Piece, bool> judged = null, Accepted leftAsIs = null)
{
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

    /// <summary>Our pieces judged that only the player's progress shows.</summary>
    public int ProgressPieces { get; private set; }

    /// <summary>Our cloths that sway, all of them judged.</summary>
    public HashSet<string> Cloths { get; } = new();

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
        var everything = cell == Outside.World ? [] : Read(new ThemeState.Found());
        var replacing = states.Skip(2).Select(s => rooms[s]).Concat(alone.Select(a => a.Room)).Append(everything).SelectMany(r => r).Where(p => p.IsOurs).Select(p => p.Position);
        var accepted = CheckOf(asBuilt).Accepted(replacing);

        var (touching, steady) = (new HashSet<string>(), new HashSet<string>());
        foreach (var state in states)
        {
            Take(Judge(CheckOf(rooms[state]), _ => true, Known, touching, steady));
            Sway(CheckOf(rooms[state]));
        }
        var onBare = CheckOf(bare);
        foreach (var (element, own, room) in alone)
        {
            var check = onBare.With(room);
            Take(Judge(check, p => own.Contains(p.Parent), [], [], []));
            Sway(check);
        }

        if (everything.Count > 0) Sway(onBare.With(everything));
        Progress();

        var known = Known;
        ThemePieces = rooms.Values.Concat(alone.Select(a => a.Room)).SelectMany(r => r).Where(p => known.Contains(p.Id) && reader.IsThemePiece(p)).Select(p => p.Id).Distinct().Count();
        return found.ToList();

        // Judged with everything found, so that a meal may rest on its tray. What fails there has to fail with its own family alone too: two dishes of one
        // table never show together.
        void Progress()
        {
            var late = everything.Where(p => p.IsOurs && !p.IsBox && !Known.Contains(p.Id) && !steady.Contains(p.Id)).Select(p => p.Id).ToHashSet();
            if (late.Count == 0) return;
            var doubtful = Judge(onBare.With(everything), p => late.Contains(p.Id), [], [], []).SelectMany(d => d.On).Select(p => p.Id).Where(late.Contains).ToHashSet();
            foreach (var family in everything.Where(p => doubtful.Contains(p.Id)).GroupBy(reader.ShownBy))
            {
                var ids = family.Select(p => p.Id).ToHashSet();
                Take(Judge(onBare.With(Read(new ThemeState.Found(family.Key))), p => ids.Contains(p.Id), [], [], []));
            }
            ProgressPieces = late.Count;
            Known.UnionWith(everything.Where(p => late.Contains(p.Id) && IsJudged(p)).Select(p => p.Id));
        }

        // The pieces that are left out of the judgement may not reach over an edge either: that asks nothing of their models.
        IReadOnlyList<Defect> Judge(PlacementCheck check, Func<Piece, bool> some, HashSet<string> known, HashSet<string> touching, HashSet<string> steady) =>
        [
            .. check.Defects(known, accepted, p => some(p) && IsJudged(p)),
            .. check.Contacts(touching, accepted, p => some(p) && IsJudged(p), IsFixed),
            .. judged == null ? [] : check.Defects(steady, accepted, p => some(p) && !IsJudged(p), onlyUnsteady: true),
        ];

        void Sway(PlacementCheck check)
        {
            Cloths.UnionWith(check.Cloth.Cloths.Select(p => p.Id));
            Take(check.Cloth.Find());
        }

        void Take(IEnumerable<Defect> defects)
        {
            foreach (var defect in defects)
                if (leftAsIs?.For(cell, defect) is { } line) LeftAsIs.Add($"{defect.Text} ({line.Why})");
                else found.Add(defect.Text);
        }
    }

    /// <summary>What someone looked at and left as it is, each with the reason.</summary>
    public HashSet<string> LeftAsIs { get; } = new();

    /// The castle and the walls of a room of ours. The walls that an element adds have to hold to these.
    bool IsFixed(Piece piece) => !piece.IsOurs || (!reader.IsThemePiece(piece) && reviews[piece.Model] is { Mount: Mount.Room });

    bool IsJudged(Piece piece) => judged?.Invoke(piece) != false;

    /// Without our second ones of some walls: they stand in the first ones, on purpose.
    IReadOnlyList<Piece> Read(ThemeState state) => reader.Read(cell, state, withBoxes: true).Where(p => !twins.Contains(p.Id)).ToList();

    /// <summary>The lamps of the bare room on its large pieces. After <see cref="Problems"/>.</summary>
    public LampCheck Lamps()
    {
        var bare = new ThemeState.Bare();
        return new(cell, rooms[bare], [.. reader.Shown(cell, bare).Select(r => LampCheck.Lamp.Of(r, reader.BaseOf(r) as Mutagen.Bethesda.Skyrim.ILightGetter)).Where(l => l != null)]);
    }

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
                .Select(r => Budget.Lamp.Of(r.Reference, r.Light, r.Reference.EnableParent is { } parent && marked.Contains(reader.Themes.Hall.StandsFor(parent.Reference.FormKey)))).ToList();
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
