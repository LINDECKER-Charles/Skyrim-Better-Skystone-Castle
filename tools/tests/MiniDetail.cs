using System.Text.RegularExpressions;
using CastleWorks;

namespace CastleTests;

/// <summary>A small castle for the levels of detail, played by the real scripts: three themes, the layers they carry and the sets that thin them, and the glass
/// books of the Great Library. What each marker and each model really shows is kept here, apart from what the scripts believe.</summary>
/// <param name="hall">With the rooms of the Collection Hall, that close without their patch.</param>
/// <param name="edit">Changes the text of a script before it runs, to break a rule: the name of the script, then its text.</param>
sealed partial class MiniDetail : Papyrus.IHost
{
    /// <summary>A save was made here, and the call never came back from it.</summary>
    public sealed class Cut : Exception;

    public sealed class Marker(string name)
    {
        public string Name { get; } = name;
        public bool On { get; set; }
        public override string ToString() => Name;
    }

    public sealed class Setting { public int Value { get; set; } }

    public sealed record Element(int Theme, Papyrus.Instance Script, Setting Owned, Marker Marker, Marker[] Carries, Marker[] Replaces);

    /// <summary>The empty place of a book: a script, a model, and the one shape of it.</summary>
    public sealed class Place
    {
        public Papyrus.Instance Script { get; set; }
        public string State { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public bool HasModel { get; set; }
        public bool Visible { get; set; }
    }

    sealed record List(params object[] Items);
    public sealed record Room(string Name);
    sealed record Inside(Room Room);
    sealed record Text(string Name);
    static readonly object Player = "the player", Sign = "the sign", Works = "the works", OtherActivator = "a lever";

    /// <summary>The thinned layers, those of big books first. The last one is carried by no element.</summary>
    public const int Books = 3, Clutter = 5, Idle = Books + Clutter;

    public static readonly Room Library = new("BSC_GreatLibrary"), Hall = new("00Skystone");

    readonly Func<string, string, string> edit;
    readonly Dictionary<string, Papyrus.Instance> libraries = [];
    readonly Dictionary<int, object> records = [];
    readonly List<object> updates = [];
    readonly List<Papyrus.Instance> elements = [];
    readonly Dictionary<Papyrus.Instance, Place> placeOf = [];
    readonly HashSet<string> menus = [];
    readonly Papyrus.Instance works;
    readonly Marker[] always = Many("Always", 3), fixtures = Many("Fixture", 4), showrooms = Many("Showroom", 3), layers = Many("Layer", Idle + 1), quarter = Many("A", Idle + 1), half = Many("B", Idle + 1), rest = Many("C", Books);
    readonly Setting theme = new() { Value = 1 };
    Papyrus.Instance trying;
    double trialEnds;
    int depth;

    public MiniDetail(int seed = 1, bool hasRecords = true, bool isOlderSave = false, int places = 6, int perTheme = 5, Func<string, string, string> edit = null, HallPlan hall = null)
    {
        this.edit = edit ?? ((_, text) => text);
        var random = new Random(seed);
        Elements = Enumerable.Range(1, 3).SelectMany(t => Enumerable.Range(0, perTheme).Select(e =>
        {
            var marker = new Marker($"Element {t}.{e}");
            var (carried, replaced, owned) = (Some(layers.Take(Idle)), Some(fixtures), new Setting());
            var script = new Papyrus.Instance([Source("BSC_Purchase"), Source("BSC_ThemeElement")], this);
            (script["Theme"], script["Owned"], script["Marker"], script["Carries"], script["Replaces"]) = (t, owned, marker, new List(carried), new List(replaced));
            return new Element(t, script, owned, marker, carried, replaced);
        })).ToList();

        Marker[] older = [.. showrooms, .. fixtures, .. Elements.Select(e => e.Marker), .. layers.Take(Idle)];
        Marker[] all = hasRecords ? [.. older, .. quarter, .. half, .. rest, .. always] : older;
        if (hall != null) all = [.. all, .. BuildHall(hall, all, random)];
        All = [.. all, layers[Idle]];
        Controller = new(Source("BSC_DecorThemes"), this);
        (Controller["Markers"], Controller["Fixtures"], Controller["IdleLayers"]) = (new List([.. all.OrderBy(_ => random.Next())]), new List([.. fixtures]), new List(layers[Idle]));
        Controller["StartsOn"] = new List([.. fixtures, .. hasRecords ? always : [], .. pairs.Where(p => StartsOn(p.Value.Layer)).Select(p => p.Key)]);
        (Controller["Theme"], Controller["TryingMessage"]) = (theme, new Text("Trying"));
        Controller["Themes"] = new List([.. Enumerable.Range(1, 3).Select(t =>
        {
            var script = new Papyrus.Instance(Source("BSC_Theme"), this);
            (script["Number"], script["Showroom"], script["Elements"]) = (t, showrooms[t - 1], new List([.. Elements.Where(e => e.Theme == t).Select(e => e.Script)]));
            return script;
        })]);
        foreach (var marker in fixtures.Concat(always).Concat(pairs.Where(p => StartsOn(p.Value.Layer)).Select(p => p.Key))) marker.On = true;

        records[0x0F0001] = Controller;
        records[0x0F0074] = new Inside(Library);
        if (hasRecords)
        {
            records[0x0F00B0] = LevelRecord;
            (records[0x0F00B1], records[0x0F00B2], records[0x0F00B3]) = (new List([.. layers]), new List([.. always]), new List([.. quarter]));
            (records[0x0F00B4], records[0x0F00B5], records[0x0F00B6]) = (new List([.. half]), new List([.. rest]), new Text("The glass stays"));
        }

        Places = Enumerable.Range(0, places).Select(_ => new Place()).ToList();
        foreach (var place in Places)
        {
            place.Script = new(Source("BSC_LibraryPlace"), this);
            var vault = new Papyrus.Instance("Int Property Missing = 0 AutoReadOnly\nInt Property Placed = 1 AutoReadOnly\nInt Property Needed = 2 AutoReadOnly", this);
            (place.Script["Vault"], place.Script["Shelved"], place.Script["NotCarriedMessage"], place.Script["NeededMessage"]) = (vault, place, new Text("NotCarried"), new Text("Needed"));
            placeOf[place.Script] = place;
        }

        works = new(Source("BSC_Works"), this);
        var household = new Papyrus.Instance("BSC_Purchase[] Property Staff Auto\nBSC_GuestRoom[] Property Rooms Auto", this);
        (household["Staff"], household["Rooms"]) = (Array.Empty<object>(), Array.Empty<object>());
        (works["Sections"], works["Merchants"], works["Household"]) = (Array.Empty<object>(), Array.Empty<object>(), household);

        if (!isOlderSave) return;
        // As the version before the levels leaves it, some elements bought: its lists knew none of the new markers.
        foreach (var element in Elements.Where(_ => random.Next(2) == 0)) element.Owned.Value = 1;
        foreach (var marker in older) marker.On = Wants(marker);
        Controller["Refreshed"] = seed % 4 == 0 ? 4 : hall != null ? 5 : Controller["Release"]; // some come from a version that had the pieces under other markers
        (Controller["Applied"], Controller["AppliedOn"]) = (older.ToArray<object>(), older.Select(m => (object)m.On).ToArray());
        // Each piece of a pair hung on its layer then, and the save holds the state that this gave it.
        foreach (var (marker, pair) in pairs) pieces[marker] = pair.Layer.On;

        Marker[] Some(IEnumerable<Marker> from) => [.. from.Where(_ => random.Next(3) == 0)];
    }

    static Marker[] Many(string name, int count) => [.. Enumerable.Range(0, count).Select(i => new Marker($"{name} {i}"))];

    public Papyrus.Instance Controller { get; }
    public IReadOnlyList<Element> Elements { get; }
    public IReadOnlyList<Marker> All { get; }
    public IReadOnlyList<Place> Places { get; }
    public Setting LevelRecord { get; } = new();
    public int Level => records.ContainsKey(0x0F00B0) && LevelRecord.Value is >= 0 and <= 3 ? LevelRecord.Value : 0;
    public int Theme => theme.Value;
    public bool Extender { get; set; } = true;

    /// <summary>The Extender does not give the references that are disabled.</summary>
    public bool FindsOnlyEnabled { get; set; }

    /// <summary>Whether a loaded game tells the places around the player that their model is new: it does not always.</summary>
    public bool LoadTellsPlaces { get; set; } = true;
    public Room Where { get; private set; } = Hall;
    public double Now { get; private set; }
    public List<string> Said { get; } = [];

    /// <summary>Where a save catches a pass: while it works out what it wants, while the sign darkens the screen, right before a marker turns, or once it has turned and the
    /// sign hears of it. Another script may have run for long in all of them but the third. For the rooms of the hall: while the game answers a question, and right before it turns.</summary>
    public enum Moment { Thinking, Darkening, Turning, Stepping, Asking, Walling }

    /// <summary>What happens at that moment, the given number of times later.</summary>
    public (int Turns, Moment At, Action Happens)? Interruption { get; set; }

    void Interrupt(Moment at)
    {
        if (Interruption is not { } next || next.At != at) return;
        Interruption = next.Turns == 0 ? null : next with { Turns = next.Turns - 1 };
        if (next.Turns == 0) next.Happens();
    }

    /// <summary>Markers told the state that they had already.</summary>
    public int Useless { get; private set; }
    public int Turned { get; private set; }

    /// <summary>Steps that the sign was told of, and steps that came.</summary>
    public int Announced { get; private set; }
    public int Stepped { get; private set; }
    public bool SignIsClosed => depth == 0;

    /// <summary>Other works begin.</summary>
    public void OpenSign() => depth++;

    /// <summary>One entry per call that the game makes into a script: each waits on its own, all share the instructions of a frame.</summary>
    public List<Stack> Stacks { get; } = [];
    readonly Stack<Stack> running = new();

    public sealed class Stack(string name)
    {
        public string Name { get; } = name;
        public int Instructions { get; set; }
        public ScriptTime Time { get; } = new();
    }

    // ---- What is asked for, worked out apart from the scripts

    public bool Wants(Marker marker)
    {
        if (pairs.TryGetValue(marker, out var pair)) return Wants(pair.Layer) && RoomMarkers[pair.Room].On;
        if (fixtures.Contains(marker)) return !Shown.Any(e => e.Replaces.Contains(marker));
        if (Array.IndexOf(showrooms, marker) is >= 0 and var number) return number + 1 == Theme;
        if (Array.IndexOf(always, marker) is >= 0 and var last) return Level <= last;
        if (Array.IndexOf(layers, marker) is >= 0 and var layer) return Carried(layer) && !(Level switch { 0 => false, 1 => layer < Books, _ => true });
        if (Array.IndexOf(quarter, marker) is >= 0 and var a) return Carried(a) && (Level >= 2 || Level == 1 && a < Books);
        if (Array.IndexOf(half, marker) is >= 0 and var b) return Carried(b) && (Level == 2 || Level == 1 && b < Books);
        if (Array.IndexOf(rest, marker) is >= 0 and var c) return Carried(c) && Level == 1;
        return Shown.Any(e => e.Marker == marker);
    }

    IEnumerable<Element> Shown => Elements.Where(e => e.Theme == Theme && (e.Owned.Value == 1 || e.Script == trying && Now < trialEnds));

    bool Carried(int layer) => Shown.Any(e => e.Carries.Contains(layers[layer]));

    public void IsAsWanted()
    {
        var wrong = All.Where(m => m.On != Wants(m)).Select(m => $"{m} is {(m.On ? "on" : "off")}").ToList();
        Assert.True(wrong.Count == 0, $"level {Level}, theme {Theme}: {string.Join(", ", wrong)}");
        Assert.True(SignIsClosed, "the sign is still up");
    }

    // ---- What the player does

    /// <summary>In the menu, then he closes it.</summary>
    public void ChooseLevel(int level)
    {
        Run("SetLevel", () => Real("BSC_Detail").Call("SetLevel", level));
        CloseMenu();
    }

    public void ChooseTheme(int number)
    {
        if ((bool)Controller.Call("Pick", number)) trying = null;
        CloseMenu();
    }

    /// <summary>What a menu writes, before any pass has seen it.</summary>
    public void Write(int level, int number, Element element)
    {
        LevelRecord.Value = level;
        if ((bool)Controller.Call("Pick", number)) trying = null;
        element.Owned.Value = 1 - element.Owned.Value;
    }

    public void CloseMenu()
    {
        works.Call("ApplySoon");
        Deliver();
    }

    public void Try(Element element)
    {
        (trying, trialEnds) = (element.Script, Now + 2 / 24.0);
        Controller.Call("Try", element.Script);
        Deliver();
    }

    public void Buy(Element element)
    {
        element.Owned.Value = 1;
        trying = null;
        element.Script.Call("Apply");
        Deliver();
    }

    public void TakeBack(Element element)
    {
        element.Owned.Value = 0;
        CloseMenu();
    }

    /// <summary>The end of a trial is told; <paramref name="told"/> is false when the game was closed meanwhile.</summary>
    public void WaitHours(double hours, bool told = true)
    {
        Now += hours / 24;
        if (trying == null || Now < trialEnds) return;
        trying = null;
        if (told) Controller.Call("OnUpdateGameTime");
        Deliver();
    }

    /// <summary>What the loader does, and the pass of the works a second later. The models around the player are new.</summary>
    public void Load()
    {
        BeginLoad();
        FinishLoad();
    }

    public void BeginLoad()
    {
        depth = 0;
        updates.Remove(works);
        menus.Clear(); // the worst case: SKSE keeps them
        if (Where == Library) Build(LoadTellsPlaces);
        Walls?.Call("Loaded");
        works.Call("Loaded");
    }

    public void FinishLoad() => Deliver();

    /// <param name="inMemory">The game still holds the room as it was left: its models are not new, and nobody is told.</param>
    /// <param name="waits">What scripts asked to be called for comes later, as in the middle of something else.</param>
    public void Enter(Room room, bool inMemory = false, bool waits = false)
    {
        bool wasInHall = Where == Collections;
        Where = room;
        if (Walls != null && wasInHall != (room == Collections)) Walls.Call(wasInHall ? "OnCellDetach" : "OnCellAttach");
        if (room == Library && !inMemory) Build(true);
        if (menus.Contains("Loading Menu")) Run("OnMenuClose", () => Controller.Call("OnMenuClose", "Loading Menu"));
        if (!waits) Deliver();
    }

    void Build(bool told)
    {
        foreach (var place in Places) (place.HasModel, place.Visible) = (place.Enabled, place.Enabled);
        if (told) foreach (var place in Places.Where(p => p.Enabled)) Tell(place, "OnLoad");
    }

    /// <summary>A book leaves its shelf, or comes to it.</summary>
    public void SetBook(Place place, bool isThere)
    {
        place.Enabled = !isThere;
        if (Where != Library) return;
        (place.HasModel, place.Visible) = (!isThere, !isThere);
        if (!isThere) Tell(place, "OnLoad");
        Deliver();
    }

    public void Activate(Place place) => Tell(place, "OnActivate", Player);

    /// <summary>An event reaches a script by its state first. The machine knows no states: here the handlers of one bear its name.</summary>
    void Tell(Place place, string name, params object[] arguments)
    {
        foreach (string handler in place.State == "" ? new[] { name } : [$"{place.State}_{name}", name])
            if (Regex.IsMatch(Source("BSC_LibraryPlace"), $@"\b(Event|Function) {handler}\("))
            {
                Run(name, () => place.Script.Call(handler, arguments));
                return;
            }
    }

    public void Deliver()
    {
        while (updates.Count > 0)
        {
            var next = updates[0];
            updates.RemoveAt(0);
            if (next is Papyrus.Instance script && placeOf.TryGetValue(script, out var place)) Tell(place, "OnUpdate");
            else Run(next == Walls ? "the walls" : "OnUpdate", () => ((Papyrus.Instance)next).Call("OnUpdate"));
        }
    }

    void Run(string name, Action call)
    {
        var stack = new Stack(name);
        Stacks.Add(stack);
        running.Push(stack);
        try { call(); }
        finally { running.Pop(); }
    }

    // ---- The game

    readonly Dictionary<string, string> texts = [];

    string Source(string script)
    {
        if (texts.TryGetValue(script, out var known)) return known;
        string text = edit(script, File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n"));
        return texts[script] = Regex.Replace(text, @"^State (\w+)\n(.*?)^EndState$", m => Regex.Replace(m.Groups[2].Value, @"\b(Event|Function) (?=\w+\()", $"$1 {m.Groups[1].Value}_"), RegexOptions.Multiline | RegexOptions.Singleline);
    }

    Papyrus.Instance Real(string script) => libraries.TryGetValue(script, out var known) ? known : libraries[script] = new(Source(script), this);

    public void Spend(int instructions)
    {
        if (!running.TryPeek(out var stack)) return;
        stack.Instructions += instructions;
        stack.Time.Ran(instructions);
    }

    public object Cast(object value, string type) => type switch
    {
        "BSC_LibraryPlace" => value is Papyrus.Instance script && placeOf.ContainsKey(script) ? value : null,
        "GlobalVariable" => value as Setting,
        "FormList" => value as List,
        "Message" => value as Text,
        _ => value,
    };

    void Turn(Marker marker, bool on, bool waits)
    {
        Interrupt(Moment.Turning);
        Turned++;
        if (!waits && marker.On == on) Useless++;
        if (waits || marker.On != on) pieces[marker] = on;
        marker.On = on;
    }

    public object Call(object target, string function, object[] arguments)
    {
        if (target is Papyrus.Library { Name: "BSC_Detail" or "BSC_Glass" or "BSC_Library" or "BSC_Hall" or "BSC_HallRooms" } ours && function is not ("LeaveObservatory" or "BringPlayerBack")) return Real(ours.Name).Call(function, arguments);
        if (running.TryPeek(out var stack)) stack.Time.Asked(function);
        switch (target, function)
        {
            case (Papyrus.Library { Name: "BSC_DecorThemes" }, "Get"): return Controller;
            case (Papyrus.Library { Name: "BSC_Progress" }, "Get"): return Sign;
            case (Papyrus.Library { Name: "BSC_ThemeShells" }, "Get"): return "the walls";
            case ("the walls", "Stand"): return null;
            case (Papyrus.Library { Name: "BSC_Atmosphere" or "BSC_TableService" }, "Get"): return null;
            case (Papyrus.Library { Name: "BSC_Additions" }, "LaterPurchases" or "LaterMerchants"): return null;
            case (Papyrus.Library { Name: "BSC_Bather" }, "Wake"): return null;
            case (Papyrus.Library { Name: "BSC_Showroom" }, "Changed"): return null;
            // What the menu tells: MenuPageTests and ProgressTests look at it.
            case (Papyrus.Library { Name: "BSC_Tally" }, "ReadAll" or "CountOwned"): return null;
            case (Papyrus.Library { Name: "BSC_Hall" }, _): return null;
            case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"):
                if ((string)arguments[1] != "BetterSkystoneCastle.esp") return OfOthers((string)arguments[1]);
                return records.GetValueOrDefault((int)arguments[0]);
            case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
            case (Papyrus.Library { Name: "SKSE" }, "GetPluginVersion"): return Extender ? 6 : -1;
            case (Papyrus.Library { Name: "PO3_SKSEFunctions" }, _) when !Extender: throw new InvalidOperationException($"{function} does not exist without the Extender");
            case (Papyrus.Library { Name: "PO3_SKSEFunctions" }, "FindAllReferencesOfFormType"):
                Assert.Equal((Player, 24), (arguments[0], arguments[1]));
                // The books themselves are activators as well.
                return Where != Library ? [OtherActivator] : Places.Where(p => p.Enabled || !FindsOnlyEnabled).SelectMany(p => new object[] { p.Script, OtherActivator }).ToArray();
            case (Papyrus.Library { Name: "PO3_SKSEFunctions" }, "ToggleChildNode"):
                var glass = placeOf[(Papyrus.Instance)arguments[0]];
                if (glass.HasModel && (string)arguments[1] == "Glass 0") glass.Visible = !(bool)arguments[2];
                return null;
            case (Papyrus.Library { Name: "Utility" }, "GetCurrentGameTime"):
                Interrupt(Moment.Thinking);
                return Now;
            case (Papyrus.Library { Name: "Utility" }, _) when Regex.IsMatch(function, "^Create(Bool|Form)Array$"):
                return Enumerable.Repeat(function == "CreateBoolArray" ? (object)false : null, (int)arguments[0]).ToArray();
            case ("the sign", "Begin"):
                (depth, Announced) = (depth + 1, Announced + (int)arguments[1]);
                Interrupt(Moment.Darkening);
                return null;
            case ("the sign", "Step"):
                Stepped++;
                Interrupt(Moment.Stepping);
                return null;
            case ("the sign", "Finish"): depth = Math.Max(0, depth - 1); return null;
            case ("the sign", "Percent"): return depth > 0 ? 50 : -1;
            case (Setting setting, "GetValueInt"): return setting.Value;
            case (Setting setting, "SetValueInt"): setting.Value = (int)arguments[0]; return null;
            case (Text text, "Show"): Said.Add(text.Name); return 0;
            case (List list, "GetSize"): return list.Items.Length;
            case (List list, "GetAt"): return list.Items.ElementAtOrDefault((int)arguments[0]);
            case (List list, "ToArray"): return list.Items.ToArray();
            case (Marker wall, _) when IsWall(wall): return AnswerWall(wall, function);
            case (Papyrus.Instance script, _) when script == Walls && function != "RegisterForSingleUpdate": return AnswerHall(function);
            case (Dropped piece, "GetPositionX"): return piece.X;
            case (Dropped piece, "GetPositionY"): return piece.Y;
            case (Papyrus.Library { Name: "Math" }, "Abs"): return Math.Abs(Convert.ToDouble(arguments[0]));
            case (Room cell, "IsAttached"):
                if (cell == Collections) Interrupt(Moment.Asking);
                return Where == cell;
            case (Room, "GetNumRefs"): return 0;
            case (Papyrus.Library { Name: "SKSE" }, "GetVersion"): return 2;
            case (Papyrus.Library { Name: "Game" }, "IsPluginInstalled"): return IsInstalled((string)arguments[0]);
            case (Papyrus.Library { Name: "Utility" }, "Wait"): return null;
            case (string or Other, "GetFormID"): return 0x04000001;
            case (string, "GetNumItems"): return 0;
            case (Marker marker, "EnableNoWait" or "DisableNoWait"): Turn(marker, function[0] == 'E', false); return null;
            case (Marker marker, "Enable" or "Disable"): Turn(marker, function == "Enable", true); return null;
            case (Papyrus.Instance script, "GoToState") when placeOf.TryGetValue(script, out var place): place.State = (string)arguments[0]; return null;
            case (Papyrus.Instance script, "Is3DLoaded"): return placeOf[script].HasModel;
            case (Papyrus.Instance, "Offer"): return 0;
            case (Papyrus.Instance, "IsRunning"): return true;
            case (Papyrus.Instance script, "RegisterForSingleUpdate"):
                updates.Remove(script);
                updates.Add(script);
                return null;
            case (Papyrus.Instance, "RegisterForSingleUpdateGameTime"): return null;
            case (Papyrus.Instance script, "RegisterForMenu") when script == Controller: menus.Add((string)arguments[0]); return null;
            case (Papyrus.Instance script, "UnregisterForMenu") when script == Controller: menus.Remove((string)arguments[0]); return null;
            case (Inside there, "GetParentCell"): return there.Room;
            case (string, "GetParentCell") when target == Player: return Where;
            default: throw new NotSupportedException($"{target}.{function}");
        }
    }

    public bool ListensToDoors => menus.Count > 0;
}
