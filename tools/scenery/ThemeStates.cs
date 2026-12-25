using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>A state of the decoration themes that the checks judge, or that a render shows.</summary>
/// <remarks>Text forms, as <c>-State</c> takes them: <c>NewGame</c>, <c>Bare</c>, <c>AsBuilt</c>, <c>Theme1</c>..<c>Theme3</c>,
/// <c>Found</c>, <c>Alone:&lt;t&gt;:&lt;Element&gt;</c>, <c>Owned:&lt;t&gt;:&lt;E1&gt;,&lt;E2&gt;...</c>. Any of them at a lower level of detail, 1 to 3, with <c>@&lt;level&gt;</c>
/// behind it: <c>Theme1@3</c>. Any of them with only some rooms of the Collection Hall, behind all the rest: <c>Theme1~banquet,treasury</c>, and <c>Theme1~</c> with none
/// of those that may close.</remarks>
abstract record ThemeState
{
    /// <summary>The level of detail that shows the least.</summary>
    public const int LowestLevel = 3;

    const char LevelMark = '@', RoomsMark = '~';

    /// <summary>Level of detail: 0, the castle as it is, to <see cref="LowestLevel"/>.</summary>
    public int Level { get; init; }

    /// <summary>Keys of the rooms of the Collection Hall that show, by commas, among those that may close (<see cref="HallRooms"/>). Null for all of them.</summary>
    public string Rooms { get; init; }

    /// <summary>The state without its level nor its rooms.</summary>
    protected abstract string Name { get; }

    public sealed override string ToString() => $"{Name}{(Level == 0 ? "" : $"{LevelMark}{Level}")}{(Rooms == null ? "" : RoomsMark + Rooms)}";

    /// <summary>As the plugin starts: theme 1, nothing owned, the other purchases as the plugin starts them.</summary>
    public sealed record NewGame : ThemeState { protected override string Name => nameof(NewGame); }

    /// <summary>Every other purchase bought, no element: the fixtures and showroom set 1 only.</summary>
    public sealed record Bare : ThemeState { protected override string Name => nameof(Bare); }

    /// <summary>Lazz's castle as he built it, for reference only: the fixtures and every layer of originals.</summary>
    public sealed record AsBuilt : ThemeState { protected override string Name => nameof(AsBuilt); }

    /// <summary>The bare castle, with what the player finds, collects or hires: see <see cref="SceneReader.Progress"/>.</summary>
    /// <param name="Only">The one thing that shows. Everything at once when null, even what a game never shows together.</param>
    public sealed record Found(FormKey? Only = null) : ThemeState { protected override string Name => Only is { } key ? $"{nameof(Found)}:{key}" : nameof(Found); }

    /// <summary>Theme <paramref name="Number"/> active, its 20 elements owned.</summary>
    public sealed record Theme(int Number) : ThemeState { protected override string Name => $"Theme{Number}"; }

    /// <summary>Theme <paramref name="Number"/> active, only <paramref name="Element"/> owned.</summary>
    public sealed record Alone(int Number, string Element) : ThemeState { protected override string Name => $"Alone:{Number}:{Element}"; }

    /// <summary>Theme <paramref name="Number"/> active, those elements owned: the fill sequences of the renders.</summary>
    public sealed record Owned(int Number, IReadOnlyList<string> Elements) : ThemeState
    {
        protected override string Name => $"Owned:{Number}:{string.Join(",", Elements)}";

        public bool Equals(Owned other) => other != null && Level == other.Level && Rooms == other.Rooms && Number == other.Number && Elements.SequenceEqual(other.Elements);

        public override int GetHashCode() => HashCode.Combine(Level, Number, Elements.Count);
    }

    /// <summary>The other purchases are all bought, rather than as the plugin starts them.</summary>
    public bool OthersBought => this is not NewGame;

    public static ThemeState Parse(string text)
    {
        if (text?.IndexOf(RoomsMark) is >= 0 and var rooms) return Parse(text[..rooms]) with { Rooms = text[(rooms + 1)..] };
        int mark = text?.LastIndexOf(LevelMark) ?? -1;
        if (mark < 0) return Whole(text);
        return int.TryParse(text[(mark + 1)..], out int level) && level is >= 0 and <= LowestLevel ? Whole(text[..mark]) with { Level = level }
            : throw new InvalidOperationException($"\"{text}\": a level of detail is 0 to {LowestLevel}");
    }

    static ThemeState Whole(string text)
    {
        var parts = (text ?? "").Split(':');
        return parts switch
        {
            [nameof(NewGame)] => new NewGame(),
            [nameof(Bare)] => new Bare(),
            [nameof(AsBuilt)] => new AsBuilt(),
            [nameof(Found)] => new Found(),
            [nameof(Found), var id, var plugin] when FormKey.TryFactory($"{id}:{plugin}", out var only) => new Found(only),
            [var theme] when theme.StartsWith(nameof(Theme), StringComparison.Ordinal) && int.TryParse(theme[nameof(Theme).Length..], out int n) && n > 0 => new Theme(n),
            [nameof(Alone), var n, var element] when int.TryParse(n, out int number) && number > 0 && element.Length > 0 => new Alone(number, element),
            [nameof(Owned), var n, var elements] when int.TryParse(n, out int number) && number > 0 && elements.Length > 0 => new Owned(number, elements.Split(',')),
            _ => throw new InvalidOperationException($"\"{text}\" is not a state: NewGame, Bare, AsBuilt, Found, Found:<FormKey>, Theme<n>, Alone:<n>:<Element> or Owned:<n>:<E1>,<E2>..., with @<level> behind it for less detail, and ~<room>,<room>... for some rooms of the hall only"),
        };
    }
}

/// <summary>Which marker of the decoration themes is on in each <see cref="ThemeState"/>. Worked out once, here, for the scenery, the
/// navigation meshes and the audit: Mutagen and FormKeys only.</summary>
/// <remarks>
/// The themes are found by their scripts' names, <see cref="ControllerScript"/>, <see cref="ThemeScript"/> and <see cref="ElementScript"/>, never
/// by guessing from a property: a renamed script fails loudly. A layer tells its kind, style and zone by its EditorID,
/// <c>BSC_Layer_&lt;Kind&gt;_&lt;Style&gt;_&lt;Zone&gt;</c>; a fixture by <c>BSC_Fixture_Built_&lt;Zone&gt;</c>, <c>BSC_Fixture_Common_&lt;Zone&gt;</c>,
/// <c>BSC_Lights_&lt;Zone&gt;</c> or <c>BSC_Hidden_&lt;Zone&gt;_&lt;FormID&gt;</c>. These follow <c>CastleWorks.CastleDecor.Group</c> and
/// <c>Fixture</c>, which write them. The castle's own walls, <c>BSC_Shell_&lt;Zone&gt;</c>, show in every state; their spare ones, <c>BSC_Spare_&lt;Zone&gt;</c>, in
/// none: they only carry the player while an older save loads (<c>CastleWorks.ShellWriter</c>).
/// The rule, with <c>t</c> the active theme: an element marker is on when its element is effective; a layer when an effective element of
/// <c>t</c> carries it; a fixture unless an effective element of <c>t</c> replaces it, hiding winning; showroom set <c>k</c> when <c>k == t</c>.
/// Then the level of detail (<see cref="Levels"/>), read from the lists that <c>CastleWorks.DetailWriter</c> writes: a layer that is thinned gives way to its sets of copies,
/// and each marker of what goes is on until its level.
/// </remarks>
sealed class ThemeStates
{
    public const string ControllerScript = "BSC_DecorThemes", ThemeScript = "BSC_Theme", ElementScript = "BSC_ThemeElement", ShellScript = "BSC_ThemeShells";

    const string WallStart = "BSC_Shell_", SpareStart = "BSC_Spare_", LayerStart = "BSC_Layer_", ThemeStart = "BSC_Theme", RefEnd = "Ref";
    const string HiddenPart = "Hidden", HiddenStart = "BSC_" + HiddenPart + "_";
    static readonly string[] FixtureStarts = ["BSC_Fixture_Built_", "BSC_Fixture_Common_", "BSC_Lights_"];
    static readonly string[] Originals = ["Common", "Built", "Posts"];

    /// <param name="Key">Element key, read from the EditorID <c>BSC_Theme&lt;T&gt;&lt;E&gt;Ref</c>; the EditorID itself when it does not fit.</param>
    /// <param name="Theme">Its <c>Theme</c> property.</param>
    public sealed record Element(FormKey Reference, string Key, int Theme, FormKey Marker, IReadOnlyList<FormKey> Carries, IReadOnlyList<FormKey> Replaces, IReadOnlyList<FormKey> Needs);

    /// <param name="Key">Theme key, read from the EditorID <c>BSC_Theme&lt;T&gt;Ref</c>.</param>
    /// <param name="Showroom">Marker of its showroom set.</param>
    /// <param name="Elements">In the order of its <c>Elements</c> list.</param>
    public sealed record Theme(FormKey Reference, int Number, string Key, string Title, FormKey Showroom, IReadOnlyList<Element> Elements);

    public sealed record Layer(string Kind, string Style, string Zone)
    {
        public bool IsOriginal => Originals.Contains(Style);
    }

    /// <param name="Part"><c>Built</c>, <c>Common</c>, <c>Lights</c>, or <c>Hidden</c> for one thing alone.</param>
    public sealed record Fixture(string Part, string Zone);

    /// <summary>The lists of the levels of detail, that go side by side. Empty in a plugin without levels: every level then shows the same.</summary>
    /// <param name="Layers">The layers that are thinned. The first ones, as many as <paramref name="Rest"/>, are those whose books have a lighter twin: from level 1 on, their
    /// copies take their place.</param>
    /// <param name="Until">What goes at levels 1, 2 and 3.</param>
    /// <param name="First">Copies that every level shows, for each layer.</param>
    /// <param name="Half">Copies that level 3 no longer shows.</param>
    /// <param name="Rest">Copies that level 1 only shows.</param>
    public sealed record Detail(IReadOnlyList<FormKey> Layers, IReadOnlyList<FormKey> Until, IReadOnlyList<FormKey> First, IReadOnlyList<FormKey> Half, IReadOnlyList<FormKey> Rest)
    {
        public static readonly Detail None = new([], [], [], [], []);

        /// <summary>EditorIDs of the lists, in the same order.</summary>
        public static readonly string[] Lists = ["BSC_DetailLayers", "BSC_DetailAlways", "BSC_DetailA", "BSC_DetailB", "BSC_DetailC"];

        /// <summary>The markers that only a level decides.</summary>
        public IEnumerable<FormKey> Markers => Until.Concat(First).Concat(Half).Concat(Rest);

        public static Detail Read(IReadOnlyDictionary<string, IReadOnlyList<FormKey>> lists)
        {
            var found = Lists.Select(l => lists.GetValueOrDefault(l)).ToList();
            if (found.All(l => l == null)) return None;
            if (found.IndexOf(null) is >= 0 and var missing) throw new InvalidOperationException($"the levels of detail have no {Lists[missing]}");
            if (found[1].Count != ThemeState.LowestLevel || found[2].Count != found[0].Count || found[3].Count != found[0].Count || found[4].Count > found[0].Count)
                throw new InvalidOperationException("the lists of the levels of detail do not go side by side");
            return new(found[0], found[1], found[2], found[3], found[4]);
        }

        /// <summary>Applies a level to what a state wants of the layers.</summary>
        public void Apply(IDictionary<FormKey, bool> wanted, int level)
        {
            for (int i = 0; i < Until.Count; i++) wanted[Until[i]] = level <= i;
            for (int i = 0; i < Layers.Count; i++)
            {
                bool shown = wanted.TryGetValue(Layers[i], out bool on) && on, thinned = shown && (level > 1 || level == 1 && i < Rest.Count);
                wanted[First[i]] = thinned;
                wanted[Half[i]] = thinned && level < 3;
                if (i < Rest.Count) wanted[Rest[i]] = thinned && level == 1;
                if (thinned) wanted[Layers[i]] = false;
            }
        }
    }

    ThemeStates(FormKey? controller, IReadOnlyList<Theme> themes, IReadOnlyDictionary<FormKey, Layer> layers, IReadOnlyDictionary<FormKey, Fixture> fixtures,
        IReadOnlyDictionary<FormKey, string> walls, IReadOnlyDictionary<FormKey, string> spares)
    {
        (Walls, Spares) = (walls, spares);
        Controller = controller;
        Themes = themes;
        Layers = layers;
        Fixtures = fixtures;
        Markers = themes.Select(t => t.Showroom).Concat(themes.SelectMany(t => t.Elements).SelectMany(e => e.Carries.Concat(e.Replaces).Append(e.Marker)))
            .Concat(layers.Keys).Concat(fixtures.Keys).Concat(walls.Keys).Concat(spares.Keys).Where(k => !k.IsNull).ToHashSet();
    }

    /// <summary>The <see cref="ControllerScript"/> reference; null in a plugin without themes.</summary>
    public FormKey? Controller { get; }

    public bool HasThemes => Controller != null;

    /// <summary>In the order of their numbers.</summary>
    public IReadOnlyList<Theme> Themes { get; }

    /// <summary>Layer markers, idle ones included, by their EditorID.</summary>
    public IReadOnlyDictionary<FormKey, Layer> Layers { get; }

    /// <summary>Fixture markers, by their EditorID.</summary>
    public IReadOnlyDictionary<FormKey, Fixture> Fixtures { get; }

    /// <summary>Markers of the castle's own walls, and the zone of each. The controller does not know them.</summary>
    public IReadOnlyDictionary<FormKey, string> Walls { get; }

    /// <summary>Markers of the spare walls, and the zone of each.</summary>
    public IReadOnlyDictionary<FormKey, string> Spares { get; }

    /// <summary>What tells <see cref="ShellScript"/> that the walls of a marker stand: a second one of some walls, on the very same spot.</summary>
    public IReadOnlySet<FormKey> Witnesses { get; private init; } = new HashSet<FormKey>();

    /// <summary>The levels of detail.</summary>
    public Detail Levels { get; private init; } = Detail.None;

    /// <summary>The rooms of the Collection Hall that may close.</summary>
    public HallRooms Hall { get; private init; } = HallRooms.None;

    /// <summary>Every marker that the themes decide: showroom sets, element markers, layers, fixtures and walls. Those of <see cref="Levels"/> and <see cref="Hall"/> are not among them.</summary>
    public IReadOnlySet<FormKey> Markers { get; }

    /// <summary>States that the scenery judges in every cell: <c>NewGame</c>, <c>Bare</c>, then each theme with all its elements.</summary>
    public IEnumerable<ThemeState> Judged => new ThemeState[] { new ThemeState.NewGame(), new ThemeState.Bare() }.Concat(Themes.Select(t => new ThemeState.Theme(t.Number)));

    /// <summary>Each element alone on the bare castle.</summary>
    public IEnumerable<ThemeState.Alone> Alone => Themes.SelectMany(t => t.Elements.Select(e => new ThemeState.Alone(t.Number, e.Key)));

    /// <summary>Reads the themes of the main plugin. A plugin without the controller has no themes, and every state decides nothing.</summary>
    public static ThemeStates Read(ISkyrimModGetter main)
    {
        var placed = main.EnumerateMajorRecords<IPlacedObjectGetter>().ToList();
        var lists = main.FormLists.ToDictionary(l => l.FormKey, l => (IReadOnlyList<FormKey>)l.Items.Select(i => i.FormKey).ToList());
        var layers = new Dictionary<FormKey, Layer>();
        var fixtures = new Dictionary<FormKey, Fixture>();
        var walls = new Dictionary<FormKey, string>();
        var spares = new Dictionary<FormKey, string>();
        foreach (var marker in placed)
            if (ParseLayer(marker.EditorID) is { } layer) layers[marker.FormKey] = layer;
            else if (ParseFixture(marker.EditorID) is { } fixture) fixtures[marker.FormKey] = fixture;
            else if (ParseZone(marker.EditorID, WallStart) is { } wall) walls[marker.FormKey] = wall;
            else if (ParseZone(marker.EditorID, SpareStart) is { } spare) spares[marker.FormKey] = spare;

        var controllers = placed.Where(p => ScriptOf(p, ControllerScript) != null).ToList();
        if (controllers.Count > 1) throw new InvalidOperationException($"{controllers.Count} references carry {ControllerScript}");
        if (controllers.Count == 0) return new(null, [], layers, fixtures, walls, spares);

        var elements = placed.Select(p => (Placed: p, Script: ScriptOf(p, ElementScript))).Where(p => p.Script != null).ToDictionary(p => p.Placed.FormKey);
        var themes = new List<Theme>();
        foreach (var reference in placed)
        {
            if (ScriptOf(reference, ThemeScript) is not { } script) continue;
            string key = Between(reference.EditorID, ThemeStart, RefEnd) ?? reference.EditorID ?? reference.FormKey.ToString();
            var members = List(lists, script, "Elements").Select(e => elements.TryGetValue(e, out var element) ? element
                : throw new InvalidOperationException($"theme {key}: {e} is not a {ElementScript} reference")).Select(e => new Element(e.Placed.FormKey,
                    Between(e.Placed.EditorID, ThemeStart + key, RefEnd) ?? e.Placed.EditorID ?? e.Placed.FormKey.ToString(), Int(e.Script, "Theme"), Object(e.Script, "Marker"),
                    List(lists, e.Script, "Carries"), List(lists, e.Script, "Replaces"), List(lists, e.Script, "Needs"))).ToList();
            themes.Add(new Theme(reference.FormKey, Int(script, "Number"), key, String(script, "Title"), Object(script, "Showroom"), members));
        }
        return new(controllers[0].FormKey, themes.OrderBy(t => t.Number).ToList(), layers, fixtures, walls, spares)
        {
            Witnesses = placed.Select(p => ScriptOf(p, ShellScript)).Where(s => s != null).SelectMany(s => List(lists, s, "Witnesses"))
                .SelectMany(l => lists.TryGetValue(l, out var pieces) ? pieces : []).ToHashSet(),
            Levels = Detail.Read(main.FormLists.Where(l => l.EditorID != null).GroupBy(l => l.EditorID).ToDictionary(g => g.Key, g => lists[g.First().FormKey])),
            Hall = HallRooms.Read(placed, lists),
        };
    }

    /// <summary>The states of <see cref="Judged"/> that a level of detail thins: everything bought with no element at the lowest level, then each theme with all its elements at each
    /// level. None without levels.</summary>
    public IEnumerable<ThemeState> Thinned => Levels == Detail.None ? [] : new ThemeState[] { new ThemeState.Bare { Level = ThemeState.LowestLevel } }
        .Concat(Themes.SelectMany(t => Enumerable.Range(1, ThemeState.LowestLevel).Select(level => new ThemeState.Theme(t.Number) { Level = level })));

    /// <summary>On or off, for every marker of <see cref="Markers"/>, <see cref="Levels"/> and <see cref="Hall"/>.</summary>
    public IReadOnlyDictionary<FormKey, bool> Of(ThemeState state)
    {
        if (!HasThemes) return new Dictionary<FormKey, bool>();
        var wanted = state switch
        {
            ThemeState.NewGame or ThemeState.Bare or ThemeState.Found => Wanted(1, _ => false),
            ThemeState.AsBuilt => AsBuilt(),
            ThemeState.Theme { Number: var n } => Wanted(n, _ => true),
            ThemeState.Alone { Number: var n, Element: var key } => Wanted(n, e => e.Key == Find(n, key).Key),
            ThemeState.Owned { Number: var n, Elements: var keys } => Wanted(n, e => keys.Select(k => Find(n, k).Key).Contains(e.Key)),
            _ => throw new InvalidOperationException($"no rule for {state}"),
        };
        Levels.Apply(wanted, state.Level);
        Hall.Apply(wanted, state.Rooms);
        return wanted;
    }

    /// <summary>The markers that a state shows.</summary>
    public IReadOnlySet<FormKey> On(ThemeState state) => Of(state).Where(p => p.Value).Select(p => p.Key).ToHashSet();

    public Theme ThemeNumbered(int number) => Themes.FirstOrDefault(t => t.Number == number) ?? throw new InvalidOperationException($"there is no theme {number}");

    Element Find(int theme, string key) => ThemeNumbered(theme).Elements.FirstOrDefault(e => e.Key == key) ?? throw new InvalidOperationException($"theme {theme} has no element {key}");

    Dictionary<FormKey, bool> Wanted(int number, Func<Element, bool> effective)
    {
        var theme = ThemeNumbered(number);
        var wanted = Markers.ToDictionary(m => m, m => Fixtures.ContainsKey(m) || Walls.ContainsKey(m));
        wanted[theme.Showroom] = true;
        var shown = theme.Elements.Where(effective).ToList();
        foreach (var element in shown)
        {
            wanted[element.Marker] = true;
            foreach (var layer in element.Carries) wanted[layer] = true;
        }
        foreach (var hidden in shown.SelectMany(e => e.Replaces)) wanted[hidden] = false;
        return wanted;
    }

    Dictionary<FormKey, bool> AsBuilt()
    {
        var wanted = Markers.ToDictionary(m => m, m => Fixtures.ContainsKey(m) || Walls.ContainsKey(m) || (Layers.TryGetValue(m, out var layer) && layer.IsOriginal));
        if (Themes.Count > 0) wanted[ThemeNumbered(1).Showroom] = true;
        return wanted;
    }

    static Layer ParseLayer(string editorId)
    {
        if (editorId?.StartsWith(LayerStart, StringComparison.Ordinal) != true) return null;
        var parts = editorId[LayerStart.Length..].Split('_');
        return parts.Length == 3 && parts.All(p => p.Length > 0) ? new Layer(parts[0], parts[1], parts[2]) : null;
    }

    /// <summary>The zone after the start of an EditorID; null when it starts otherwise.</summary>
    static string ParseZone(string editorId, string start) =>
        editorId?.StartsWith(start, StringComparison.Ordinal) == true && editorId.Length > start.Length && !editorId[start.Length..].Contains('_') ? editorId[start.Length..] : null;

    /// <summary>True for the EditorID of a marker of the castle's own walls, or of spare ones.</summary>
    public static bool IsWall(string editorId) => (ParseZone(editorId, WallStart) ?? ParseZone(editorId, SpareStart)) != null;

    static Fixture ParseFixture(string editorId)
    {
        if (editorId?.StartsWith(HiddenStart, StringComparison.Ordinal) == true)
            return editorId[HiddenStart.Length..].Split('_') is [{ Length: > 0 } zone, { Length: > 0 }] ? new Fixture(HiddenPart, zone) : null;
        foreach (string start in FixtureStarts)
            if (ParseZone(editorId, start) is { } zone) return new Fixture(start.Split('_')[^2], zone);
        return null;
    }

    static string Between(string text, string start, string end) =>
        text != null && text.Length > start.Length + end.Length && text.StartsWith(start, StringComparison.Ordinal) && text.EndsWith(end, StringComparison.Ordinal)
            ? text[start.Length..^end.Length] : null;

    static IScriptEntryGetter ScriptOf(IPlacedObjectGetter reference, string name) =>
        reference.VirtualMachineAdapter?.Scripts.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    static IScriptPropertyGetter Property(IScriptEntryGetter script, string name) =>
        script.Properties.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidOperationException($"{script.Name} has no property {name}");

    static FormKey Object(IScriptEntryGetter script, string name) =>
        Property(script, name) is IScriptObjectPropertyGetter o ? o.Object.FormKey : throw new InvalidOperationException($"{script.Name}.{name} is not an object");

    static int Int(IScriptEntryGetter script, string name) =>
        Property(script, name) is IScriptIntPropertyGetter i ? i.Data : throw new InvalidOperationException($"{script.Name}.{name} is not an Int");

    static string String(IScriptEntryGetter script, string name) =>
        Property(script, name) is IScriptStringPropertyGetter s ? s.Data : throw new InvalidOperationException($"{script.Name}.{name} is not a String");

    /// <summary>Items of the FormList a property names; empty when the property names none.</summary>
    static IReadOnlyList<FormKey> List(Dictionary<FormKey, IReadOnlyList<FormKey>> lists, IScriptEntryGetter script, string name)
    {
        var list = Object(script, name);
        if (list.IsNull) return [];
        return lists.TryGetValue(list, out var items) ? items : throw new InvalidOperationException($"{script.Name}.{name} names {list}, which is not a FormList of the plugin");
    }
}
