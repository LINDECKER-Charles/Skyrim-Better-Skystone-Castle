namespace CastleTests;

/// <summary>A glass cast in a save of another version, played on the text of its scripts: it goes to the marker of its piece, and ends there held still and in glass, whatever the game does of its
/// 3D meanwhile.</summary>
public sealed class SpotScriptTests
{
    public static TheoryData<string> Casts => ["BSC_CollectionSpot", "BSC_UniqueSpot"];

    public static TheoryData<string, Reload> Reloads
    {
        get
        {
            var all = new TheoryData<string, Reload>();
            foreach (string script in new[] { "BSC_CollectionSpot", "BSC_UniqueSpot" })
                foreach (var reload in Enum.GetValues<Reload>()) all.Add(script, reload);
            return all;
        }
    }

    /// <summary>When the game says that it has made the 3D of a moved piece anew. Nobody has seen which one it does.</summary>
    public enum Reload { Never, DuringTheMove, AfterTheMove, OnceGlazed }

    [Theory, MemberData(nameof(Reloads))]
    public void A_cast_left_behind_goes_to_its_marker(string script, Reload reload)
    {
        foreach (bool attachedFirst in new[] { true, false })
        {
            var game = new Room(script) { Away = 1411, Reloads = reload };
            game.Enter(attachedFirst);
            Assert.Equal((0, 1), (game.Away, game.Moves));
            Assert.True(game.IsHeld && game.IsGlass);
            // As on any visit: once for its 3D, once more when the cell comes last, and once more when the game changes the 3D after the glass.
            Assert.InRange(game.Glazings, 1, attachedFirst ? 1 : reload == Reload.OnceGlazed ? 3 : 2);
            game.Enter(attachedFirst);
            Assert.Equal(1, game.Moves);
        }
    }

    /// <summary>Its piece shows: it has no 3D, and only its cell tells it that the player is there.</summary>
    [Theory, MemberData(nameof(Casts))]
    public void A_cast_out_of_sight_goes_too(string script)
    {
        var game = new Room(script) { Away = 1411, IsShown = false };
        game.Enter();
        Assert.Equal((0, 1, 0), (game.Away, game.Moves, game.Glazings));
        game.Show();
        Assert.Equal(1, game.Moves);
        Assert.True(game.IsHeld && game.IsGlass);
    }

    /// <summary>What Havok held reads 270 where the plugin says -90: 81 casts of the player's armory. Moving one costs its glass, for nothing.</summary>
    [Theory]
    [InlineData("BSC_CollectionSpot", 270, -90), InlineData("BSC_UniqueSpot", 270, -90), InlineData("BSC_UniqueSpot", 180, -180), InlineData("BSC_UniqueSpot", 359.8, 0), InlineData("BSC_UniqueSpot", 0, 359.8)]
    public void A_cast_in_its_place_stays(string script, double angle, double wanted)
    {
        var game = new Room(script) { Angle = angle, Wanted = wanted };
        game.Enter();
        Assert.Equal((0, 1), (game.Moves, game.Glazings));
    }

    [Theory, MemberData(nameof(Casts))]
    public void A_cast_that_never_moved_has_no_marker(string script)
    {
        var game = new Room(script) { Away = 1411, HasMarker = false };
        game.Enter();
        Assert.Equal(0, game.Moves);
        Assert.True(game.IsHeld && game.IsGlass);
    }

    [Theory, MemberData(nameof(Casts))]
    public void A_cast_turned_in_place_is_turned_back(string script)
    {
        var game = new Room(script) { Angle = 90 };
        game.Enter();
        Assert.Equal((1, 0.0), (game.Moves, game.Angle));
    }

    /// <summary>A later version gives the pair another marker.</summary>
    [Theory, MemberData(nameof(Casts))]
    public void A_new_marker_is_gone_to_as_well(string script)
    {
        var game = new Room(script) { Away = 1411 };
        game.Enter();
        game.MoveMarker(turnedTo: 90);
        game.Enter();
        Assert.Equal((2, 90.0), (game.Moves, game.Angle));
    }

    /// <summary>It drops as long as nothing holds it: one of the player's had sunk by four units. It is held before anything else is asked.</summary>
    [Theory, MemberData(nameof(Reloads))]
    public void It_does_not_fall_once_it_is_there(string script, Reload reload)
    {
        foreach (bool attachedFirst in new[] { true, false })
        {
            var game = new Room(script) { Away = 1411, Drop = 4, Reloads = reload };
            game.Enter(attachedFirst);
            Assert.Equal((0, 1), (game.Away, game.Moves));
            Assert.True(game.IsHeld && game.IsGlass);
        }
    }

    /// <summary>An angle that the game reads back otherwise, and a place that it would not let it have: neither is tried for ever, and the cast is still held and in glass.</summary>
    [Theory, MemberData(nameof(Reloads))]
    public void Nothing_moves_it_for_ever(string script, Reload reload)
    {
        var turning = new Room(script) { Angle = 90, KeepsItsAngle = true, Reloads = reload };
        turning.Enter(attachedFirst: false);
        turning.Enter(attachedFirst: false);
        Assert.Equal(1, turning.Moves);
        Assert.True(turning.IsHeld && turning.IsGlass);

        var refused = new Room(script) { Away = 1411, Lands = 4, Reloads = reload };
        refused.Enter();
        Assert.Equal((4, 1), (refused.Away, refused.Moves));
        Assert.True(refused.IsHeld && refused.IsGlass);
    }

    /// <summary>The game runs so many instructions of all scripts together in each frame, and a menu waits behind them: 335 casts are at it at once in the Deep Armory. What the marker adds must stay
    /// well under what their glass costs already.</summary>
    [Fact]
    public void A_visit_costs_little()
    {
        var plain = new Room("BSC_UniqueSpot") { HasMarker = false };
        plain.Enter();
        int glass = plain.Enter().Ran;
        var game = new Room("BSC_UniqueSpot") { Away = 1411, Reloads = Reload.AfterTheMove };
        int first = game.Enter().Ran, next = game.Enter().Ran;
        // Measured on 2026-12-26: 181, 228 and 203.
        Assert.InRange(first - glass, 1, glass / 3);
        Assert.InRange(next - glass, 1, glass / 6);
    }

    [Theory, MemberData(nameof(Casts))]
    public void No_variable_relies_on_an_initial_value(string script) => Assert.DoesNotMatch(@"(?m)^(?!\s)\w+(?:\[\])? \w+ *=", Source(script));

    static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n");

    /// <summary>One cast in its room. Only what its scripts may ask of the game: anything else fails the test.</summary>
    sealed class Room : Papyrus.IHost
    {
        readonly Papyrus.Instance cast;
        readonly Dictionary<string, Papyrus.Instance> libraries;
        object marker = new();
        bool toLoad, hasModel;
        ScriptTime time = new();
        int ran;

        public Room(string script)
        {
            cast = new(script == "BSC_CollectionSpot" ? [Source(script)] : [Source("BSC_CollectionSpot"), Source(script)], this);
            cast["Vault"] = new Chest();
            libraries = new[] { "BSC_Fixture", "BSC_Glass" }.ToDictionary(l => l, l => new Papyrus.Instance(Source(l), this));
        }

        sealed class Chest;
        sealed class Template;
        sealed class Skin;

        public double Away { get; set; }
        public double Angle { get; set; }
        public double Wanted { get; set; }
        public bool HasMarker { get; init; } = true;
        public bool IsShown { get; set; } = true;
        public bool KeepsItsAngle { get; init; }

        /// How far from its marker the game puts it.
        public double Lands { get; init; }

        /// How far it falls while the scripts ask for something and nothing holds it.
        public double Drop { get; init; }
        public Reload Reloads { get; init; }
        public int Moves { get; private set; }
        public int Glazings { get; private set; }
        public bool IsHeld { get; private set; }
        public bool IsGlass { get; private set; }

        /// <summary>The player comes in.</summary>
        /// <param name="attachedFirst">The cell tells the cast before its 3D is there.</param>
        /// <returns>How long the cast was at it.</returns>
        public (ScriptTime Time, int Ran) Enter(bool attachedFirst = true)
        {
            (IsHeld, IsGlass, hasModel, time, ran) = (false, false, false, new(), 0);
            if (attachedFirst) cast.Call("OnCellAttach");
            if (IsShown) Load();
            if (!attachedFirst) cast.Call("OnCellAttach");
            Settle();
            return (time, ran);
        }

        /// <summary>Its piece was taken back.</summary>
        public void Show()
        {
            IsShown = true;
            Load();
        }

        public void MoveMarker(double turnedTo) => (marker, Wanted) = (new(), turnedTo);

        /// The game puts the 3D there anew: neither held nor glass any more.
        void Load()
        {
            (IsHeld, IsGlass, hasModel) = (false, false, true);
            cast.Call("OnLoad");
            Settle();
        }

        /// What the game had still to say once the scripts have nothing left to do.
        void Settle()
        {
            for (int i = 0; toLoad; i++)
            {
                Assert.True(i < 20, "it is loaded for ever");
                (toLoad, hasModel) = (false, true);
                if (Reloads == Reload.OnceGlazed) (IsHeld, IsGlass) = (false, false);
                cast.Call("OnLoad");
            }
        }

        void Move(object to)
        {
            Assert.Same(marker, to);
            Assert.True(++Moves < 20, "it is moved for ever");
            Away = Lands;
            if (!KeepsItsAngle) Angle = Wanted;
            if (!hasModel) return;
            (IsHeld, IsGlass) = (false, false);
            if (Reloads == Reload.DuringTheMove) cast.Call("OnLoad");
            else if (Reloads != Reload.Never) (toLoad, hasModel) = (true, Reloads == Reload.OnceGlazed);
        }

        public void Spend(int instructions)
        {
            time.Ran(instructions);
            ran += instructions;
        }

        public object Cast(object value, string type) => type.ToLowerInvariant() switch
        {
            "objectreference" => value as Template,
            "textureset" => value as Skin,
            _ => throw new NotSupportedException($"as {type}"),
        };

        public object Call(object target, string function, object[] arguments)
        {
            if (target is Papyrus.Library { Name: var name } && libraries.TryGetValue(name, out var ours)) return ours.Call(function, arguments);
            time.Asked(function);
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Math" }, "abs"): return Math.Abs(Convert.ToDouble(arguments[0]));
                case (Papyrus.Library { Name: "SKSE" }, "GetPluginVersion"): return 6;
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return (int)arguments[0] == 0x898 ? new Skin() : new Template();
                case (Papyrus.Library { Name: "PO3_SKSEFunctions" }, "SetShaderType"):
                    if (arguments[2] is "" && arguments[3] is 1)
                    {
                        Assert.True(IsHeld, "glass that is not held still");
                        (IsGlass, Glazings) = (true, Glazings + 1);
                    }
                    return null;
                case (Skin, "GetNthTexturePath"): return "clear.dds";
                case (Template, "Is3DLoaded"): return true;
                case (Chest, "GetLinkedRef"): return null;
                case (Papyrus.Instance, "Is3DLoaded"): return hasModel;
                case (Papyrus.Instance, "GetLinkedRef"): return HasMarker ? marker : null;
                case (Papyrus.Instance, "GetDistance"):
                    if (hasModel && !IsHeld) Away += Drop;
                    return Away;
                case (Papyrus.Instance, "GetAngleZ"): return Angle;
                case (_, "GetAngleZ") when target == marker: return Wanted;
                case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return "BetterSkystoneCastle.esp";
                // Two answers of the game.
                case (Papyrus.Library { Name: "BSC_Hall" }, "Freeze"):
                    time.Asked("SetMotionType");
                    IsHeld |= hasModel;
                    return null;
                case (Papyrus.Instance, "MoveTo"): Move(arguments[0]); return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
