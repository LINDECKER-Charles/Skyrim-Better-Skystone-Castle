using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>What the player left lying about in the Deep Armory of 0.3.0, once the room goes down around its shaft: played on the text of the real scripts.</summary>
public class ShaftMoveTests
{
    /// <summary>What lies on a floor that is gone, under a wall of today, and beside the door.</summary>
    static Game Furnished()
    {
        var game = new Game();
        game.Drop(41, "axe", -600, -1819, -482);
        game.Drop(27, "book", 0, 351, -468);
        game.Drop(32, "gold", 200, -900, -360);
        game.Drop(26, "ring", -100, -2200, 0);
        return game;
    }

    static readonly string[] Everything = ["axe", "book", "gold", "ring"];

    [Fact]
    public void What_lay_about_is_by_the_entrance()
    {
        var game = Furnished();
        game.Visit();
        Assert.Equal(Everything, game.Laid);
        Assert.Equal(true, game.Move["Done"]);
        Assert.Contains("to the right of the register", Assert.Single(game.Said));
        Assert.Equal(4, game.Things.Where(t => game.Laid.Contains(t.Name)).Select(t => t.At).Distinct().Count());
        Assert.False(game.Scenery.Moved);
    }

    /// <summary>The racks are where they were: the weapon of the player goes on hanging there.</summary>
    [Fact]
    public void What_hangs_on_a_rack_stays()
    {
        var game = Furnished();
        var sword = game.Drop(41, "sword", 256, -2303, -230);
        game.Racks[3].Hung = sword;
        game.Visit();
        Assert.False(sword.Moved);
        Assert.Equal(Everything, game.Laid);
        Assert.Equal(true, game.Move["Done"]);
    }

    [Fact]
    public void It_works_once()
    {
        var game = Furnished();
        game.Visit();
        var later = game.Drop(41, "bow", 0, -1000, -1080);
        game.Visit();
        Assert.False(later.Moved);
        Assert.Single(game.Said);
    }

    [Fact]
    public void Whoever_left_nothing_there_hears_nothing()
    {
        var game = new Game();
        game.Visit();
        Assert.Empty(game.Said);
        Assert.Equal(true, game.Move["Done"]);
    }

    /// <summary>The move dies at each of its calls in turn: nothing goes into anything, so each thing is where it was or by the entrance, and the next visit ends the work.</summary>
    [Fact]
    public void A_move_that_dies_anywhere_loses_nothing()
    {
        var whole = Furnished();
        whole.Visit();
        for (int call = 1; call <= whole.Calls; call++)
        {
            var game = Furnished();
            game.CutAt = call;
            Assert.Throws<Game.Cut>(game.Visit);
            Assert.Equal(Everything, game.Things.Where(t => t.On).Select(t => t.Name).Intersect(Everything).Order());
            game.CutAt = 0;
            game.Visit();
            Assert.Equal(Everything, game.Laid);
        }
    }

    [Fact]
    public void Leaving_in_the_middle_is_taken_up_again()
    {
        var game = Furnished();
        game.After("MoveTo", () => game.Leave());
        game.Visit();
        Assert.Equal(false, game.Move["Done"]);
        game.Visit();
        Assert.Equal(Everything, game.Laid);
        Assert.Equal(2, game.Said.Count);
    }

    /// <summary>A save made inside: he may stand where a wall is now.</summary>
    [Fact]
    public void Whoever_loads_inside_stands_at_the_entrance_again()
    {
        var game = Furnished();
        game.Inside = true;
        game.Move.Call("Loaded");
        Assert.Equal((0, -2170, 0), game.Player.At);
        Assert.Equal(Everything, game.Laid);

        game.Player.At = (0, 0, -1080);
        game.Move.Call("Loaded");
        Assert.Equal((0, 0, -1080), game.Player.At); // once is enough
    }

    [Fact]
    public void Whoever_loads_elsewhere_stays_there()
    {
        var game = Furnished();
        game.Player.At = (9000, 0, 0);
        game.Move.Call("Loaded");
        Assert.Equal((9000, 0, 0), game.Player.At);
        Assert.Empty(game.Laid);
    }

    [Fact]
    public void People_come_to_the_entrance_and_mannequins_stay()
    {
        var game = new Game();
        var (follower, body) = (game.Person("follower", 0, 351, -468), game.Person("mannequin", 60, -2201, -360));
        body.IsMannequin = true;
        game.Visit();
        Assert.Equal((0, -2170, 0), follower.At);
        Assert.False(body.Moved);
    }

    /// <summary>A save older than 0.2.0 meets both rooms at once.</summary>
    [Fact]
    public void It_waits_until_the_former_move_is_over()
    {
        var game = Furnished();
        game.FormerWorks = 7;
        game.After("IsWorking", () => Assert.Empty(game.Laid));
        game.Visit();
        Assert.Equal(0, game.FormerWorks);
        Assert.Equal(Everything, game.Laid);
    }

    /// <summary>A move that died with its saved game stays marked at work for good.</summary>
    [Fact]
    public void A_former_move_that_never_ends_does_not_stop_it()
    {
        var game = Furnished();
        game.FormerWorks = int.MaxValue;
        game.Visit();
        Assert.Equal(Everything, game.Laid);
    }

    [Fact]
    public void Without_SKSE_nothing_moves_and_it_says_so()
    {
        var game = Furnished();
        game.Skse = 0;
        game.Visit();
        Assert.Empty(game.Laid);
        Assert.Contains("SKSE64", Assert.Single(game.Said));
        game.Skse = 2;
        game.Visit();
        Assert.Equal(Everything, game.Laid);
    }

    [Fact]
    public void Its_messages_hold_on_a_line() =>
        Assert.All(System.Text.RegularExpressions.Regex.Matches(Game.Source("BSC_ShaftMove"), @"Notification\(""([^""]+)""\)").Select(m => m.Groups[1].Value), text => Assert.InRange(text.Length, 1, 100));

    /// <summary>Where things are laid, a hundred of them: on the floor before the stair, out of the way of whoever comes in, and never through the railing.</summary>
    [Fact]
    public void What_is_laid_lies_on_free_floor()
    {
        var shaft = DeepArmoryWriter.Read();
        var game = new Game();
        for (int i = 0; i < 100; i++) game.Drop(41, $"sword {i:000}", 0, -1000, -900);
        game.Visit();
        var laid = game.Things.Where(t => t.Name.StartsWith("sword", StringComparison.Ordinal)).Select(t => t.At).ToList();
        Assert.Equal(100, laid.Distinct().Count());
        var solid = shaft.Pieces.Where(p => p.At[2] is > -20 and < 100 && !p.Key.StartsWith("landing") && !p.Key.StartsWith("balcony") && !p.Key.StartsWith("rail:") && !p.Key.StartsWith("post:")).Concat([shaft.Register.Lectern, shaft.Arrival, shaft.MoveChest])
            .Concat(shaft.Coffers.Select(c => new Layout.Piece(c.Stratum, null, c.At))).Concat(shaft.Desks.Select(d => new Layout.Piece(d.Section, null, d.At))).Where(p => p.At[2] < 100 && p.At[2] > -20);
        var posts = shaft.Pieces.Where(p => p.At[2] == 0 && p.Key.StartsWith("post:")).ToList();
        Assert.All(laid, at =>
        {
            Assert.DoesNotContain(ArmoryPlan.Read().Voids, v => v.Box[2] < 0 && v.Box[5] > 0 && at.X > v.Box[0] - 10 && at.X < v.Box[3] + 10 && at.Y > v.Box[1] - 10 && at.Y < v.Box[4] + 10);
            Assert.DoesNotContain(solid, p => Math.Abs(p.At[0] - at.X) < 60 && Math.Abs(p.At[1] - at.Y) < 60);
            Assert.DoesNotContain(posts, p => Math.Abs(p.At[0] - at.X) < 16 && Math.Abs(p.At[1] - at.Y) < 16);
        });
    }

    sealed class Game : Papyrus.IHost
    {
        public sealed class Cut : Exception;

        public sealed class Thing(string name)
        {
            public string Name => name;
            public int Type { get; init; }
            public int Id { get; init; }
            public (double X, double Y, double Z) At { get; set; }
            public bool On { get; set; } = true;
            public bool Moved { get; set; }
            public bool IsMannequin { get; set; }
            public Thing Hung { get; set; }
        }

        sealed class List(IReadOnlyList<Thing> items) { public IReadOnlyList<Thing> Items => items; }
        sealed record Cell;
        sealed record Former;

        const int Ours = 0x05 << 24, Castle = 0x04 << 24;
        readonly Cell room = new();
        readonly Thing carrier, place;
        (string Function, Action Do) next;

        public Game()
        {
            var shaft = DeepArmoryWriter.Read();
            carrier = new("move") { Id = Ours + 0x0F03B1, At = (shaft.Arrival.At[0], shaft.Arrival.At[1], 0) };
            place = new("place") { Id = Ours + 1, At = (shaft.Laid.At[0], shaft.Laid.At[1], shaft.Laid.At[2]) };
            Racks = [.. Enumerable.Range(0, 28).Select(i => new Thing($"rack {i}") { Id = Ours + 2 + i })];
            Move = new([Source("BSC_LastVisit"), Source("BSC_ShaftMove")], this) { ["Chest"] = place, ["Racks"] = new List(Racks) };
            Player = Person("player", 0, 0, 0);
            Things.Add(Scenery = new("scenery") { Type = 41, Id = Ours + 0x20001 });
        }

        public static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

        public Papyrus.Instance Move { get; }
        public Thing Player { get; }
        public Thing Scenery { get; }
        public Thing[] Racks { get; }
        public List<Thing> Things { get; } = [];
        public List<string> Said { get; } = [];
        public bool Inside { get; set; }
        public int Skse { get; set; } = 2;
        /// <summary>How often the move of 0.2.0 still says that it is at work.</summary>
        public int FormerWorks { get; set; }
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

        public Thing Person(string name, double x, double y, double z)
        {
            var who = new Thing(name) { Type = 43, Id = 0x14 + Things.Count, At = (x, y, z) };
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

        public object Cast(object value, string type) => type.ToLowerInvariant() switch
        {
            "mannequinactivatorscript" => value is Thing { IsMannequin: true } ? value : null,
            "weaponrackactivatescript" => value is Thing thing && Racks.Contains(thing) && Array.IndexOf(Racks, thing) % 2 == 1 ? new Papyrus.Instance("ScriptName R\nObjectReference Property PlayersDroppedWeapon Auto", this) { ["PlayersDroppedWeapon"] = thing.Hung } : null,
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

        object Answer(object target, string function, object[] arguments)
        {
            var thing = target as Thing;
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return (int)arguments[0] == 0x3EEDE2 ? new Thing("castle") { Id = Castle + 0x3EEDE2 } : null;
                case (Papyrus.Library { Name: "BSC_ArmoryMove" }, "Get"): return new Former();
                case (Former, "IsWorking"): return FormerWorks > 0 && FormerWorks-- > 0;
                case (Papyrus.Library { Name: "Utility" }, "Wait"): return null;
                case (Papyrus.Library { Name: "SKSE" }, "GetVersion"): return Skse;
                case (Papyrus.Library { Name: "Debug" }, "Notification"): Said.Add((string)arguments[0]); return null;
                case (Cell, "IsAttached"): return Inside;
                case (Cell, "GetNumRefs"): return OfType(arguments[0]).Count();
                case (Cell, "GetNthRef"): return OfType(arguments[1]).ElementAtOrDefault((int)arguments[0]);
                case (List list, "GetSize"): return list.Items.Count;
                case (List list, "GetAt"): return list.Items[(int)arguments[0]];
                case (Thing, "GetParentCell"): return thing != Player || Inside ? room : null;
                case (Thing, "GetFormID"): return thing.Id;
                case (Thing, "GetNumItems"): return 0;
                case (Thing, "IsDisabled"): return !thing.On;
                case (Thing, "SetMotionType"): return null;
                case (Thing, "GetPositionX"): return thing.At.X;
                case (Thing, "GetPositionY"): return thing.At.Y;
                case (Thing, "GetPositionZ"): return thing.At.Z;
                case (Thing, "RegisterForSingleUpdate"): Move.Call("OnUpdate"); return null;
                case (Thing, "MoveTo"):
                    var to = (arguments[0] as Thing ?? carrier).At;
                    double By(int i) => arguments.Length > i ? Convert.ToDouble(arguments[i]) : 0;
                    (thing.At, thing.Moved) = ((to.X + By(1), to.Y + By(2), to.Z + By(3)), true);
                    return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }

        IEnumerable<Thing> OfType(object type) => Inside && Skse > 0 ? Things.Where(t => t.Type == (int)type) : [];
    }
}

/// <summary>What the audit says of the move, as the works write it, then one defect at a time.</summary>
public class ShaftMoveAuditTests
{
    readonly MiniCastle castle = new();

    public ShaftMoveAuditTests()
    {
        var room = castle.Builder.AddCell("DeepArmory", "BSC_DeepArmory", "Deep Armory", castle.Hall);
        var rack = castle.Builder.Place(room, "rack", FormKey.Factory("06A4A3:Skyrim.esm"), default, default, persistent: true);
        new ShaftMoveWriter(castle.Builder, castle.Keys, room).Write([rack], default, new("arrival", "000034:Skyrim.esm", [0, -500, 2]), new("laid", "000034:Skyrim.esm", [100, -400, 0]));
    }

    PlacedObject Move => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey.ID == ShaftMoveWriter.MoveId);

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        ShaftMoveChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    [Fact]
    public void What_the_works_write_has_no_problem() => Assert.Empty(Problems());

    [Fact]
    public void Nobody_gathers_what_lies_about()
    {
        Move.VirtualMachineAdapter = null;
        Assert.Contains("0 references carry BSC_ShaftMove", Assert.Single(Problems()));
    }

    [Fact]
    public void Things_laid_nowhere()
    {
        MiniCastle.Give(Move, "Chest", FormKey.Factory("000801:Skyrim.esm"));
        Assert.Contains("has no place in its room", Assert.Single(Problems()));
    }

    [Fact]
    public void A_rack_that_it_would_empty()
    {
        castle.Main.FormLists.Single(l => l.EditorID == ShaftMoveWriter.RacksName).Items.Clear();
        Assert.Contains("does not know the rack", Assert.Single(Problems()));
    }
}
