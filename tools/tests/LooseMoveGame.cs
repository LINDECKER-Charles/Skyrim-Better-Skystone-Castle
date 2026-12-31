namespace CastleTests;

/// <summary>A room that a script of <c>BSC_LastVisit</c> empties, once, of what the player left lying about there, played on the text of the real scripts: what lies where,
/// who is there, and a script that may die at any of its calls. The carrier of the script stands where whoever comes in arrives, and its <c>Chest</c> is the corner where
/// things are laid.</summary>
abstract class LooseMoveGame : Papyrus.IHost
{
    public sealed class Cut : Exception;

    public sealed class Thing(string name)
    {
        public string Name => name;
        public int Type { get; init; }
        public int Id { get; init; }
        public (double X, double Y, double Z) At { get; set; }
        /// <summary>It lies there, but the game has not loaded its model yet.</summary>
        public bool Undrawn { get; set; }
        /// <summary>For someone, where the save first met them: what <c>DefaultStayAtEditorLocation</c> brings them back to.</summary>
        public (double X, double Y, double Z)? Home { get; init; }
        /// <summary>The reference that a piece leaves behind when a script lets go of it and puts it into this container.</summary>
        public string PutInto { get; set; }
        /// <summary>Times that someone was told to look at what to do again.</summary>
        public int Told { get; set; }
        public bool On { get; set; } = true;
        public bool Moved { get; set; }
        public bool IsMannequin { get; set; }
        public Thing Hung { get; set; }
    }

    sealed record Cell;

    protected const int Ours = 0x05 << 24, Castle = 0x04 << 24;
    readonly Cell room = new();
    readonly Thing carrier;
    (string Function, Action Do) next;

    /// <param name="script">Extends <c>BSC_LastVisit</c>.</param>
    /// <param name="moveId">The fixed number of its carrier in the main plugin.</param>
    protected LooseMoveGame(string script, uint moveId, (double X, double Y, double Z) arrival, (double X, double Y, double Z) laid)
    {
        carrier = new("move") { Id = Ours + (int)moveId, At = arrival };
        Place = new("place") { Id = Ours + 1, At = laid };
        Move = new([Source("BSC_LastVisit"), Source(script)], this) { ["Chest"] = Place };
        Player = Person("player", 0, 0, 0);
        Things.Add(Scenery = new("scenery") { Type = 41, Id = Ours + 0x20001 });
    }

    public static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

    public Papyrus.Instance Move { get; }
    public Thing Place { get; }
    public Thing Player { get; }
    public Thing Scenery { get; }
    public List<Thing> Things { get; } = [];
    public List<string> Said { get; } = [];
    public bool Inside { get; set; }
    public int Skse { get; set; } = 2;
    public int Calls { get; private set; }
    /// <summary>The script dies there: this call is not made.</summary>
    public int CutAt { get; set; }

    public IEnumerable<string> Laid => Things.Where(t => t.Moved && t.Type != 43).Select(t => t.Name).Order(StringComparer.Ordinal);

    public void After(string function, Action act) => next = (function, act);

    public Thing Drop(int type, string name, double x, double y, double z)
    {
        var thing = new Thing(name) { Type = type, Id = unchecked((int)0xFF000800) + Things.Count, At = (x, y, z) };
        Things.Add(thing);
        return thing;
    }

    /// <summary>A piece that a script let go of there, then put into a container: the room still has its reference, deleted. As in a save of 2026-12-31, where 78 of 83 were such.</summary>
    public Thing DropInto(string container, int type, string name, double x, double y, double z)
    {
        var thing = Drop(type, name, x, y, z);
        thing.PutInto = container;
        return thing;
    }

    /// <param name="id">Its FormID; one of the game by default.</param>
    /// <param name="home">Where the save first met it; where it stands by default.</param>
    public Thing Person(string name, double x, double y, double z, int id = 0, (double X, double Y, double Z)? home = null)
    {
        var who = new Thing(name) { Type = 43, Id = id != 0 ? id : 0x14 + Things.Count, At = (x, y, z), Home = home ?? (x, y, z) };
        Things.Add(who);
        return who;
    }

    public void Visit()
    {
        Inside = true;
        Move.Call("OnCellAttach");
        if (Inside) Leave();
    }

    public void Leave()
    {
        Inside = false;
        Move.Call("OnCellDetach");
    }

    public virtual object Cast(object value, string type) => type.ToLowerInvariant() switch
    {
        "mannequinactivatorscript" => value is Thing { IsMannequin: true } ? value : null,
        _ => value,
    };

    public object Call(object target, string function, object[] arguments)
    {
        Calls++;
        if (CutAt > 0 && --CutAt == 0) throw new Cut();
        var answer = Answer(target is Papyrus.Instance ? carrier : target, function, arguments);
        if (next.Function != function) return answer;
        var act = next.Do;
        next = default;
        act();
        return answer;
    }

    /// <summary>What the room of one script has of its own; false for what any room answers.</summary>
    protected virtual bool Answers(object target, string function, object[] arguments, out object answer)
    {
        answer = null;
        return false;
    }

    object Answer(object target, string function, object[] arguments)
    {
        if (Answers(target, function, arguments, out var own)) return own;
        var thing = target as Thing;
        switch (target, function)
        {
            case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
            case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return (int)arguments[0] == 0x3EEDE2 ? new Thing("castle") { Id = Castle + 0x3EEDE2 } : null;
            case (Papyrus.Library { Name: "Utility" }, "Wait"): return null;
            case (Papyrus.Library { Name: "SKSE" }, "GetVersion"): return Skse;
            case (Papyrus.Library { Name: "Debug" }, "Notification"): Said.Add((string)arguments[0]); return null;
            case (Cell, "IsAttached"): return Inside;
            case (Cell, "GetNumRefs"): return OfType(arguments[0]).Count();
            case (Cell, "GetNthRef"): return OfType(arguments[1]).ElementAtOrDefault((int)arguments[0]);
            case (Thing, "GetParentCell"): return thing != Player || Inside ? room : null;
            case (Thing, "GetFormID"): return thing.Id;
            case (Thing, "GetNumItems"): return 0;
            case (Thing, "IsDisabled"): return !thing.On;
            case (Thing, "IsDeleted"): return thing.PutInto != null;
            case (Thing, "Is3DLoaded"): return Inside && thing.On && thing.PutInto == null && !thing.Undrawn;
            case (Thing, "EvaluatePackage"): thing.Told++; return null;
            case (Thing, "SetMotionType"): return null;
            case (Thing, "GetPositionX"): return thing.At.X;
            case (Thing, "GetPositionY"): return thing.At.Y;
            case (Thing, "GetPositionZ"): return thing.At.Z;
            case (Thing, "RegisterForSingleUpdate"): Move.Call("OnUpdate"); return null;
            case (Thing, "MoveTo"):
                var to = (arguments[0] as Thing ?? carrier).At;
                double By(int i) => arguments.Length > i ? Convert.ToDouble(arguments[i]) : 0;
                // What his save shows: the piece comes out of its container, lies in the room, and belongs to the container: stolen.
                thing.PutInto = null;
                (thing.At, thing.Moved) = ((to.X + By(1), to.Y + By(2), to.Z + By(3)), true);
                return null;
            default: throw new NotSupportedException($"{target}.{function}");
        }
    }

    IEnumerable<Thing> OfType(object type) => Inside && Skse > 0 ? Things.Where(t => t.Type == (int)type) : [];
}
