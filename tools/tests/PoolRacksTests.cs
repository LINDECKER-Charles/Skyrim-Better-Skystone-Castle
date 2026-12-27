namespace CastleTests;

/// <summary>Runs the real BSC_PoolRacks: the weapon racks leave the bath of the Company Hall in a save that keeps them there, and nothing that hangs on them is left behind.</summary>
public class PoolRacksTests
{
    [Fact]
    public void A_weapon_follows_its_rack()
    {
        var game = new Game(hung: [0, 3]);
        game.Visit();
        game.AssertMoved();
        Assert.Equal([0, 3], game.Placed);
        game.Visit();
        Assert.Equal([0, 3], game.Placed); // Once.
    }

    /// <summary>A save made elsewhere than in the hall does not say where the racks stand: they are by the wall as it loads, and what hung on them is still in the bath.</summary>
    [Fact]
    public void Racks_that_came_without_their_weapons()
    {
        var game = new Game(hung: [1, 4]);
        game.Load();
        game.Visit();
        game.AssertMoved();
        Assert.Equal([1, 4], game.Placed);
        game.Visit();
        Assert.Equal([1, 4], game.Placed);
    }

    /// <summary>The rack remembers a weapon that the player took back: in his bag, in his hand elsewhere, or laid on a table of the same room.</summary>
    [Theory]
    [InlineData(null, 0)]
    [InlineData("elsewhere", 0)]
    [InlineData("hall", 900)]
    [InlineData("hall", -900)]
    public void A_weapon_taken_since(string cell, double at)
    {
        var game = new Game(hung: [1]);
        (game.Weapons[1].Cell, game.Weapons[1].At) = (cell, at);
        game.Visit();
        game.AssertMoved(but: 1);
        Assert.Equal((cell, at), (game.Weapons[1].Cell, game.Weapons[1].At));
        Assert.Empty(game.Placed);
    }

    /// <summary>The player leaves, or the game is saved and closed, at any step: the next visit finishes, and no weapon stays in the water.</summary>
    [Fact]
    public void A_visit_cut_anywhere()
    {
        int steps = new Game(hung: [0, 1, 2, 3, 4]).Visit();
        Assert.InRange(steps, 20, 200);
        for (int step = 1; step <= steps; step++)
        {
            var game = new Game(hung: [0, 1, 2, 3, 4]) { CutAt = step };
            game.Visit();
            game.CutAt = 0;
            game.Visit();
            game.AssertMoved();
        }
    }

    /// <summary>A new game: they are where they should be.</summary>
    [Fact]
    public void Racks_by_the_wall_already()
    {
        var game = new Game(hung: [2], moved: true);
        game.Visit();
        Assert.Empty(game.Placed);
        game.AssertMoved();
    }

    sealed class Game : Papyrus.IHost
    {
        public sealed class Thing(string cell, double at)
        {
            public string Cell { get; set; } = cell;
            public double At { get; set; } = at;
        }

        sealed class Cut : Exception;

        /// One axis is enough: the racks 32 apart in the bath, then by the wall, far from there.
        const int Count = 5;
        const double Wall = 5000;

        readonly Thing carrier = new("hall", -2400);
        readonly Thing[] supports, racks, spots;
        readonly Papyrus.Instance[] scripts;
        readonly Papyrus.Instance move;
        int calls;

        public Game(int[] hung, bool moved = false)
        {
            Thing[] Row(double from) => [.. Enumerable.Range(0, Count).Select(i => new Thing("hall", from + 32 * i))];
            (spots, supports, racks) = (Row(Wall), Row(moved ? Wall : 0), Row(moved ? Wall : 0));
            Weapons = [.. supports.Select(s => new Thing("hall", s.At + 5))];
            scripts = [.. Enumerable.Range(0, Count).Select(i => new Papyrus.Instance("ScriptName Rack\nObjectReference Property PlayersDroppedWeapon Auto", this) { ["PlayersDroppedWeapon"] = hung.Contains(i) ? Weapons[i] : null })];
            move = new(File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_PoolRacks.psc")), this) { ["Supports"] = supports, ["Racks"] = scripts, ["Spots"] = spots, ["Bath"] = new Thing("hall", 32 * (Count - 1) / 2) };
            Hung = hung;
        }

        public Thing[] Weapons { get; }
        int[] Hung { get; }
        public List<int> Placed { get; } = [];
        public int CutAt { get; set; }

        /// The racks as the plugin has them.
        public void Load()
        {
            for (int i = 0; i < Count; i++) supports[i].At = racks[i].At = spots[i].At;
        }

        public int Visit()
        {
            calls = 0;
            try { move.Call("OnCellAttach"); }
            catch (Cut) { }
            return calls;
        }

        public void AssertMoved(int but = -1)
        {
            for (int i = 0; i < Count; i++)
            {
                Assert.Equal((spots[i].At, spots[i].At), (supports[i].At, racks[i].At));
                if (Hung.Contains(i) && i != but) Assert.Equal(spots[i].At + 5, Weapons[i].At);
            }
        }

        public object Cast(object value, string type) => value;

        public object Call(object target, string function, object[] arguments)
        {
            if (++calls == CutAt) throw new Cut();
            var thing = target is Papyrus.Instance script ? script == move ? carrier : racks[Array.IndexOf(scripts, script)] : target as Thing;
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Utility" }, "Wait"): return null;
                case (_, "RegisterForSingleUpdate"): move.Call("OnUpdate"); return null;
                case (string cell, "IsAttached"): return cell == "hall";
                case (_, "GetParentCell"): return thing.Cell;
                case (_, "GetDistance"): return Math.Abs(thing.At - Place(arguments[0]).At);
                case (_, "MoveTo"): thing.At = Place(arguments[0]).At; return null;
                case (Papyrus.Instance, "HandleWeaponPlacement"):
                    int index = Array.IndexOf(racks, thing);
                    Placed.Add(index);
                    Weapons[index].At = supports[index].At + 5;
                    return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }

        Thing Place(object of) => of is Papyrus.Instance script ? racks[Array.IndexOf(scripts, script)] : (Thing)of;
    }
}
