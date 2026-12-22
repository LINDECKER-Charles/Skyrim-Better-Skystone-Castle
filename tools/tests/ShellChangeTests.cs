using System.Text.RegularExpressions;
using CastleWorks;

namespace CastleTests;

/// <summary>The change of the walls, played on the text of the real scripts: whatever is asked and however late the models come, there is always
/// something under the player's feet. Four spots of one zone, each with a wall per look, whose model comes a while after its marker.</summary>
public class ShellChangeTests
{
    const string Grey = "Grey", Hunters = "Hunters", Imperial = "Imperial", Rug = "Rug";
    const double Never = double.PositiveInfinity;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_former_walls_go_once_the_new_ones_stand(bool outside)
    {
        var castle = new Castle(outside) { Delays = { [Hunters] = 3 } };
        castle.Show(Hunters);
        Assert.Equal([Hunters], castle.Standing);
        Assert.False(castle.Fell);
        Assert.Equal(4, castle.Now); // and a second for the walls between the witnesses
        Assert.Null(castle.Retry);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Walls_that_never_come_leave_the_former_ones(bool outside)
    {
        var castle = new Castle(outside) { Delays = { [Hunters] = Never } };
        castle.Show(Hunters);
        Assert.Equal([Grey, Hunters], castle.Standing);
        Assert.False(castle.Fell);
        Assert.Equal(5.0, castle.Retry);
        castle.Delays[Hunters] = 0;
        castle.Show(Hunters);
        Assert.Equal([Hunters], castle.Standing);
        Assert.False(castle.Fell);
    }

    /// <summary>Only some cells of the castle are around the player: what has no model there is not missed, and what has one is.</summary>
    [Fact]
    public void Outside_a_wall_is_missed_only_where_the_former_one_stands()
    {
        var castle = new Castle(true) { Delays = { [Hunters] = 2 }, Loaded = { [0] = false, [3] = false } };
        castle.Show(Hunters);
        Assert.Equal([Hunters], castle.Standing);
        Assert.False(castle.Fell);
        Assert.Equal(3, castle.Now);
    }

    /// <summary>After a change that timed out, two looks stand and one of them never got its model: the other alone carries the player.</summary>
    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 3)]
    [InlineData(true, Never)]
    [InlineData(false, Never)]
    public void Another_theme_after_a_change_that_timed_out(bool outside, double delay)
    {
        var castle = new Castle(outside) { Delays = { [Hunters] = Never, [Imperial] = delay } };
        castle.Show(Hunters);
        castle.Show(Imperial);
        Assert.False(castle.Fell);
        Assert.Equal(delay == Never ? [Grey, Hunters, Imperial] : [Imperial], castle.Standing);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Never)]
    public void Everything_taken_back(double delay)
    {
        var castle = new Castle(true) { Delays = { [Hunters] = delay, [Grey] = 2 } };
        castle.Show(Hunters);
        castle.Show(Grey);
        Assert.False(castle.Fell);
        Assert.Equal([Grey], castle.Standing);
    }

    /// <summary>No cell of the castle is around him: nothing would ever get a model.</summary>
    [Theory]
    [InlineData(60000, true)]
    [InlineData(0, false)]
    public void Far_from_the_castle_or_in_another_world_nobody_waits(double away, bool inWorld)
    {
        var castle = new Castle(true) { Delays = { [Hunters] = Never } };
        castle.Leave(away, inWorld);
        castle.Show(Hunters);
        Assert.Equal([Hunters], castle.Standing);
        Assert.Equal(0, castle.Now);
    }

    /// <summary>The distance does not come from a wall: those that have just been turned on may not have one yet.</summary>
    [Fact]
    public void A_wall_just_turned_on_is_not_asked_how_far_it_is()
    {
        var castle = new Castle(true) { Delays = { [Hunters] = 3 } };
        castle.Show(Hunters);
        Assert.False(castle.Measured);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(60000, true)]
    public void A_refresh_leaves_alone_the_walls_around_the_player(double away, bool cycled)
    {
        var castle = new Castle(true);
        castle.Leave(away, true);
        castle.Controller["Refreshed"] = 0;
        castle.Show(Grey);
        Assert.False(castle.Fell);
        Assert.Equal([Grey], castle.Standing);
        Assert.Contains(Rug, castle.Cycled);
        Assert.Equal(cycled, castle.Cycled.Contains(Grey));
        Assert.Equal(cycled, castle.Cycled.Contains(Hunters));
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(1, 60000, false)]
    [InlineData(0, 0, false)]
    public void Walls_that_wait_until_he_has_left(int whenAway, double away, bool waits)
    {
        var castle = new Castle(true) { WhenAway = whenAway };
        castle.Leave(away, true);
        Assert.Equal(waits, castle.PutOff(Hunters));
    }

    /// <summary>The point that the script measures from is the corner that the four cells of the castle share, and a player whose nearest cells are
    /// loaded by the largest setting that it names is near.</summary>
    [Fact]
    public void The_script_knows_where_the_castle_is()
    {
        const int CellSize = 4096;
        var shells = new Castle(true).Shells;
        Assert.Equal(((double)Exterior.CastleCells.Keys.Max(c => c.X) * CellSize, (double)Exterior.CastleCells.Keys.Max(c => c.Y) * CellSize), ((double)shells["CastleX"], (double)shells["CastleY"]));
        Assert.True((double)shells["Reach"] > (1 + 7 / 2 + 1) * CellSize);
    }

    sealed class Castle : Papyrus.IHost
    {
        sealed record List(params object[] Items);
        sealed record Setting(int Value);
        sealed record Marker(string Name)
        {
            public bool On { get; set; }
            public double Since { get; set; }
        }
        sealed record Wall(Marker Look, int Spot);

        const int Spots = 4;
        static readonly object Player = "the player", World = "the world", Room = "the room";
        // The castle's own walls first, as in the plugin: a search from the end finds a theme before them.
        static readonly string[] Looks = [Grey, Hunters, Imperial];

        readonly Marker[] markers = Looks.Append(Rug).Select(n => new Marker(n) { On = n == Grey, Since = -1000 }).ToArray();
        readonly Dictionary<Marker, List> walls;
        readonly object[] all;
        readonly bool outside;
        double away;
        bool inWorld = true;

        public Castle(bool outside)
        {
            this.outside = outside;
            all = markers;
            walls = markers.Take(Looks.Length).ToDictionary(m => m, m => new List(Enumerable.Range(0, Spots).Select(s => (object)new Wall(m, s)).ToArray()));
            Shells = new(Source("BSC_ThemeShells"), this);
            Shells["Markers"] = new List(walls.Keys.ToArray<object>());
            Shells["Witnesses"] = new List(walls.Values.ToArray<object>());
            Shells["Zones"] = new List(walls.Keys.Select(_ => (object)markers[0]).ToArray());
            Shells["Outside"] = new List(outside ? [markers[0]] : []);
            Shells["World"] = World;
            Controller = new(Source("BSC_DecorThemes"), this);
            Controller["Markers"] = new List(all);
            Controller["StartsOn"] = new List(markers[0]);
            Controller["IdleLayers"] = new List();
        }

        static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

        public Papyrus.Instance Shells { get; }
        public Papyrus.Instance Controller { get; }

        /// <summary>Seconds between a marker and the models of its walls; none when not named.</summary>
        public Dictionary<string, double> Delays { get; } = [];

        /// <summary>Whether the cell of each spot is around the player.</summary>
        public bool[] Loaded { get; } = [true, true, true, true];

        public int WhenAway { init => Shells["WhenAway"] = new Setting(value); }
        public double Now { get; private set; }
        public double? Retry { get; private set; }
        public bool Fell { get; private set; }
        public bool Measured { get; private set; }
        public HashSet<string> Cycled { get; } = [];
        public IEnumerable<string> Standing => markers.Where(m => m.On).Select(m => m.Name);

        public void Leave(double by, bool stays)
        {
            (away, inWorld) = (by, stays);
            if (by > 0 || !stays) Array.Fill(Loaded, false);
        }

        /// <summary>What <c>Update</c> does once it knows what is wanted.</summary>
        public void Show(string look)
        {
            Retry = null;
            var was = Controller.Call("States", [all]);
            Controller.Call("Switch", Controller["Run"], all, Shells, Shells.Call("Numbers", [all]), was, Wanted(look), null);
        }

        public bool PutOff(string look) => (bool)Controller.Call("PutOff", Shells, Shells.Call("Numbers", [all]), Controller.Call("States", [all]), Wanted(look));

        object[] Wanted(string look) => markers.Select(m => (object)(m.Name == look)).ToArray();

        bool HasModel(Wall wall) => wall.Look.On && Loaded[wall.Spot] && Now - wall.Look.Since >= Delays.GetValueOrDefault(wall.Look.Name);

        void Turn(Marker marker, bool on)
        {
            if (marker.On != on) (marker.On, marker.Since) = (on, Now);
            if (Enumerable.Range(0, Spots).Any(s => Loaded[s] && !walls.Values.Any(w => HasModel((Wall)w.Items[s])))) Fell = true;
        }

        public object Call(object target, string function, object[] arguments)
        {
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "BSC_Atmosphere" }, "Get"): return null;
                case (Papyrus.Library { Name: "Math" }, "Abs"): return Math.Abs(Convert.ToDouble(arguments[0]));
                case (Papyrus.Library { Name: "Utility" }, "Wait"): Now += (double)arguments[0]; return null;
                case (Papyrus.Library { Name: "Utility" }, _) when Regex.IsMatch(function, "^Create(Bool|Int|Form)Array$"):
                    return Enumerable.Repeat(arguments.Length > 1 ? arguments[1] : function switch { "CreateBoolArray" => false, "CreateIntArray" => 0, _ => null }, (int)arguments[0]).ToArray();
                case (Papyrus.Instance, "RegisterForSingleUpdate"): Retry = (double)arguments[0]; return null;
                case (Setting setting, "GetValueInt"): return setting.Value;
                case (List list, "GetSize"): return list.Items.Length;
                case (List list, "GetAt"): return list.Items.ElementAtOrDefault((int)arguments[0]);
                case (List list, "HasForm"): return list.Items.Contains(arguments[0]);
                case (List list, "ToArray"): return list.Items.ToArray();
                case (Marker marker, "EnableNoWait"): Turn(marker, true); return null;
                case (Marker marker, "DisableNoWait"): Turn(marker, false); return null;
                case (Marker marker, "Enable" or "Disable"): Cycled.Add(marker.Name); Turn(marker, function == "Enable"); return null;
                case (Wall wall, "Is3DLoaded"): return HasModel(wall);
                case (Wall, "GetParentCell"): return Room;
                case (string, "IsAttached") when target == Room: return !outside;
                case (string, "GetWorldSpace") when target == Player: return inWorld && outside ? World : null;
                case (string, "GetPositionX") when target == Player: return (double)Shells["CastleX"] + away;
                case (string, "GetPositionY") when target == Player: return Shells["CastleY"];
                case (string, "GetDistance") when target == Player: Measured = true; return away;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
