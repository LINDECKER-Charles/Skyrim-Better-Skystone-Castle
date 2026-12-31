using CastleWorks;

namespace CastleTests;

/// <summary>Nobody, and nothing of the player's, stays behind a wall of the Collection Hall: played on the text of the real scripts.</summary>
public partial class HallRoomsSweepTests
{
    const string Script = "BSC_HallRooms";

    static readonly string[] All = [.. HallPlan.Read().Patches];

    /// <summary>In the banquet, in the passage between the dolls and the books of Lovecraft, and in the court.</summary>
    static readonly (double X, double Y) Banquet = (100, 1700), BetweenDollsAndBooks = (-1522, 700), Court = (300, -300);

    [Fact]
    public void What_he_left_in_a_room_that_closed_comes_to_the_chest() => Left(null);

    static void Left(Func<string, string> edit)
    {
        var game = new Game(edit);
        game.Settle(All);
        game.Lay("sword", 41, Banquet);
        game.Lay("bow", 41, BetweenDollsAndBooks);
        game.Lay("axe", 41, Court);
        game.Lay("scenery", 41, Banquet, id: 0x05001234);
        game.Visit();
        Assert.Empty(game.Beside);
        Assert.Equal(0, game.Counted); // nothing closed: nothing is asked
        game.Settle("GoldenEggs");
        Assert.Empty(game.Beside);
        game.Visit();
        Assert.Equal(["bow", "sword"], game.Beside);
        Assert.Single(game.Said);
        int counted = game.Counted;
        game.Visit();
        Assert.Equal((counted, 1), (game.Counted, game.Said.Count));
    }

    [Fact]
    public void Whoever_waits_there_comes_to_the_entrance() => People(null);

    static void People(Func<string, string> edit)
    {
        var game = new Game(edit);
        var (follower, guest, mannequin) = (game.Lay("follower", 43, Banquet), game.Lay("guest", 43, Court), game.Lay("mannequin", 43, Banquet));
        game.Settle();
        game.Visit();
        Assert.Equal((game.Entrance, null, null), (follower.MovedTo, guest.MovedTo, mannequin.MovedTo));
        Assert.Empty(game.Said); // nothing was laid by the chest
    }

    /// <summary>He goes out before the end: the next visit starts again, and only the one that finds nothing more is the last.</summary>
    [Fact]
    public void A_sweep_that_he_interrupts_starts_again() => Interrupted(null);

    static void Interrupted(Func<string, string> edit)
    {
        var game = new Game(edit);
        game.Settle();
        game.Lay("sword", 41, Banquet);
        game.Enter(() => game.Leave());
        Assert.Empty(game.Beside);
        game.Visit();
        Assert.Equal(["sword"], game.Beside);
    }

    [Fact]
    public void A_room_that_closes_again_is_swept_again() => Again(null);

    static void Again(Func<string, string> edit)
    {
        var game = new Game(edit);
        game.Settle();
        game.Visit();
        game.Settle("UniqueTreasures");
        game.Lay("sword", 41, Banquet);
        game.Visit();
        Assert.Empty(game.Beside);
        game.Settle();
        game.Visit();
        Assert.Equal(["sword"], game.Beside);
    }

    /// <summary>A save made in the hall sends no OnCellAttach.</summary>
    [Fact]
    public void A_save_made_in_the_hall_is_swept_too() => Inside(null);

    static void Inside(Func<string, string> edit)
    {
        var game = new Game(edit);
        game.Settle();
        game.Lay("sword", 41, Banquet);
        game.Enter(() => game.Leave());
        game.IsHere = true;
        game.Settle();
        Assert.Equal(["sword"], game.Beside);
    }

    public static TheoryData<string, string, string> Broken => new()
    {
        { "left", "\tReturn East <=", "\tReturn False && East <=" },
        { "left", "\tIndex = DoorwaysOn.Length\n", "\tIndex = 0\n" },
        { "left", "What == Swept ||", "False ||" },
        { "people", "\tSendPeople(akRoom, aiVisit)\n", "" },
        { "people", "\tIf Laid > 0\n", "\tIf True\n" },
        { "interrupted", "\tIf Done\n\t\tSwept", "\tIf True\n\t\tSwept" },
        { "again", "Closed += (!abOn) as Int", "Closed = 1" },
        { "again", "\tDone = False\n\tBegin()", "\tBegin()" },
        { "inside", "\tIf IsAttachedHere()\n\t\tSweep() ;", "\tIf False\n\t\tSweep() ;" },
        { "cut", "\tDone = False\n\tBegin()\n\tIf Done\n\t\tSwept = What", "\tSwept = What\n\tDone = False\n\tBegin()\n\tIf Done\n\t\tSwept = What" },
        { "cut", "; Between what the former hall and", TakesFirst + "; Between what the former hall and" },
    };

    [Theory, MemberData(nameof(Broken))]
    public void A_broken_rule_is_found(string check, string rule, string broken)
    {
        string Edit(string text)
        {
            Assert.Contains(rule, text);
            return text.Replace(rule, broken);
        }
        Action<Func<string, string>> run = check switch { "left" => Left, "people" => People, "interrupted" => Interrupted, "again" => Again, "inside" => Inside, "cut" => Cuts, _ => throw new ArgumentException(check) };
        var failure = Record.Exception(() => run(Edit));
        Assert.True(failure != null, "nothing noticed");
        Assert.False(failure is Xunit.Sdk.ContainsException, "the rule is not written that way any more");
    }

    sealed class Thing(string name, int type, (double X, double Y) at, int id)
    {
        public string Name => name;
        public int Type => type;
        public int Id => id;
        public (double X, double Y) At { get; set; } = at;
        public object MovedTo { get; set; }

        /// <summary>A script took it out of the world and has not put it back.</summary>
        public bool Gone { get; set; }
    }

    sealed class Game : Papyrus.IHost
    {
        const string Hall = "the hall", Chest = "the chest", Player = "the player";

        sealed class Marker { public bool On = true; }

        readonly Papyrus.Instance script;
        readonly List<Thing> things = [];
        HashSet<string> installed = [];
        Action meanwhile;

        public Game(Func<string, string> edit)
        {
            string Source(string name) => File.ReadAllText(Path.Combine(Repository.Scripts, name + ".psc")).ReplaceLineEndings("\n");
            var plan = HallPlan.Read();
            object[] Markers(int count) => [.. Enumerable.Range(0, count).Select(_ => new Marker())];
            script = new([Source("BSC_LastVisit"), (edit ?? (t => t))(Source(Script))], this) { ["Chest"] = Chest };
            (script["Rooms"], script["Visited"]) = (Markers(plan.Closable.Count(r => !r.New)), Markers(plan.Closable.Count(r => !r.New)));
            script["Doorways"] = Markers(plan.ClosingDoorways.Count(d => !plan.IsNew(d)));
        }

        /// <summary>Everything that was laid down, with where it is now.</summary>
        public IReadOnlyList<Thing> Things => things;

        /// <summary>What the script asked of the game so far, and the question at which it dies. 0: never.</summary>
        public int Asked { get; private set; }
        public int CutAt { get; set; }

        public string Entrance => "the entrance";
        public bool IsHere { get; set; }

        /// <summary>How many times the game was asked what the hall holds.</summary>
        public int Counted { get; private set; }
        public List<string> Said { get; } = [];
        public IEnumerable<string> Beside => things.Where(t => (string)t.MovedTo == Chest).Select(t => t.Name).Order(StringComparer.Ordinal);

        public Thing Lay(string name, int type, (double X, double Y) at, int id = unchecked((int)0xFF000900))
        {
            var thing = new Thing(name, type, at, id);
            things.Add(thing);
            return thing;
        }

        /// <summary>A game is loaded with these patches.</summary>
        public void Settle(params string[] patches)
        {
            installed = [.. patches];
            script.Call("Loaded");
        }

        /// <param name="then">Happens during the first wait of the sweep.</param>
        public void Enter(Action then = null)
        {
            (IsHere, meanwhile) = (true, then);
            script.Call("OnCellAttach");
        }

        public void Leave()
        {
            IsHere = false;
            script.Call("OnCellDetach");
        }

        public void Visit()
        {
            Enter();
            Leave();
        }

        public object Cast(object value, string type) => type == "MannequinActivatorSCRIPT" ? (value as Thing)?.Name == "mannequin" ? value : null : value;

        IEnumerable<Thing> OfType(object type) => IsHere ? things.Where(t => t.Type == (int)type) : [];

        public object Call(object target, string function, object[] arguments)
        {
            if (++Asked == CutAt) throw new Cut();
            switch (target, function)
            {
                case (Papyrus.Library { Name: "SKSE" }, "GetVersion"): return 2;
                case (Papyrus.Library { Name: "Game" }, "IsPluginInstalled"): return installed.Contains(((string)arguments[0])["BetterSkystoneCastle-".Length..^".esp".Length]);
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return (int)arguments[0] switch { (int)GalleryWriter.EntranceId => Entrance, 0x3EEDE2 => new Thing("castle", 0, default, 0x043EEDE2), 0x800 or 0x804 => null, var id => throw new NotSupportedException($"{id:X}") };
                case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return "BetterSkystoneCastle.esp";
                case (Papyrus.Library { Name: "BSC_DecorThemes" }, "Get"): return null;
                case (Papyrus.Library { Name: "Math" }, "Abs"): return Math.Abs(Convert.ToDouble(arguments[0]));
                case (Papyrus.Library { Name: "Debug" }, "Notification"): Said.Add((string)arguments[0]); return null;
                case (Papyrus.Library { Name: "Utility" }, "CreateBoolArray"): return Enumerable.Repeat((object)false, (int)arguments[0]).ToArray();
                case (Papyrus.Library { Name: "Utility" }, "Wait"):
                    var then = meanwhile;
                    meanwhile = null;
                    then?.Invoke();
                    return null;
                case (object[] list, "ToArray"): return list.ToArray();
                case (Marker marker, "SetValueInt"): return null;
                case (Marker marker, "IsDisabled"): return !marker.On;
                case (Marker marker, "EnableNoWait" or "DisableNoWait"): marker.On = function[0] == 'E'; return null;
                case (Papyrus.Instance, "RegisterForSingleUpdate"): script.Call("OnUpdate"); return null;
                case (Papyrus.Instance, "GetParentCell"): return Hall;
                case (Papyrus.Instance, "GetFormID"): return 0x050F039F;
                case (Papyrus.Instance, "GetPositionX" or "GetPositionY"): return 1000.0; // wherever the hall stands in its cell
                case (Hall, "IsAttached"): return IsHere;
                case (Hall, "GetNumRefs"): Counted++; return OfType(arguments[0]).Count();
                case (Hall, "GetNthRef"): return OfType(arguments[1]).ElementAtOrDefault((int)arguments[0]);
                case (Chest, "GetNumItems"): return 0;
                case (Thing thing, "GetFormID"): return thing.Id;
                case (Thing thing, "IsDisabled"): return thing.Gone;
                case (Thing, "IsDeleted"): return false;
                case (Thing thing, "Disable" or "Enable"): thing.Gone = function[0] == 'D'; return null;
                case (Thing, "SetMotionType"): return null;
                case (Thing thing, "GetPositionX"): return thing.At.X + 1000;
                case (Thing thing, "GetPositionY"): return thing.At.Y + 1000;
                case (Thing thing, "MoveTo"):
                    (thing.MovedTo, thing.At) = (arguments[0], (500, -3000));
                    return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
