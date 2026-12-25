using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The pedestals of the collections, the same in every theme: the text that <c>tools/supports.ps1</c> writes, and the audit of the result.</summary>
public class SupportsTests
{
    const string Plugin = "BetterSkystoneCastle-Ducks.esp", Walls = "021438";

    static readonly OwnObjects.Data Objects = new([], [], [new("Pedestal01Bare", "0F0100", ""), new("Pedestal02Bare", "0F0101", ""), new("Pedestal01Hunters", "0F0102", ""),
        new("Pedestal02Imperial", "0F0105", ""), new("GoldenSun", "0F0111", "")], []);

    static string Pedestal(string id, string look, string marker = null) =>
        $"- MutagenObjectType: PlacedObject\n  FormKey: {id}:{Plugin}\n  Base: {look}:BetterSkystoneCastle.esp\n  Scale: 0.9\n"
        + (marker == null ? "" : $"  EnableParent:\n    Reference: {marker}:BetterSkystoneCastle.esp\n    Unknown: 0x000000\n") + "  Placement:\n    Position: 1, 2, 3\n";

    static string Room(params string[] temporary) =>
        $"FormKey: 000800:BetterSkystoneCastle.esp\nEditorID: BSC_CollectionHall\nPersistent:\n- MutagenObjectType: PlacedObject\n  FormKey: 000801:{Plugin}\n  Base: 00003B:Skyrim.esm\nTemporary:\n" + string.Concat(temporary);

    static Supports.Result Alone(string room) => Supports.Alone(Objects, room, Plugin);

    [Fact]
    public void The_copies_go_and_the_pedestal_keeps_following_the_walls()
    {
        string other = $"- MutagenObjectType: PlacedObject\n  FormKey: 000805:{Plugin}\n  Base: 000900:{Plugin}\n  EnableParent:\n    Reference: 021500:BetterSkystoneCastle.esp\n    Unknown: 0x000000\n  Placement:\n    Position: 1, 2, 3\n";
        var result = Alone(Room(Pedestal("000802", "0F0100", Walls), other, Pedestal("000803", "0F0102", "030400"), Pedestal("000804", "0F0105", "038400")));
        Assert.Equal((Room(Pedestal("000802", "0F0100", Walls), other), 1, 2), (result.Text, result.Pedestals, result.Removed));
    }

    /// <summary>A save may hold the pedestal as disabled: only its marker turns it on again.</summary>
    [Theory]
    [InlineData(null), InlineData("021500")]
    public void A_pedestal_that_lost_its_marker_gets_it_back(string marker) =>
        Assert.Equal(Room(Pedestal("000802", "0F0100", Walls), Pedestal("000803", "0F0101", Walls)), Alone(Room(Pedestal("000802", "0F0100", marker), Pedestal("000803", "0F0101", Walls))).Text);

    [Fact]
    public void Run_again_it_changes_nothing()
    {
        string once = Alone(Room(Pedestal("000802", "0F0100", "021500"), Pedestal("000803", "0F0102", "030400"))).Text;
        Assert.Equal((once, 0), (Alone(once).Text, Alone(once).Removed));
    }

    [Fact]
    public void The_text_that_Spriggit_writes_gives_the_same_as_that_of_a_checkout()
    {
        string room = Room(Pedestal("000802", "0F0100", "021500"), Pedestal("000803", "0F0102", "030400"));
        Assert.Equal(Alone(room), Alone(room.Replace("\n", "\r\n")));
    }

    [Theory]
    [InlineData("0F0100"), InlineData("0F0102")]
    public void A_pedestal_that_is_not_understood_stops_the_tool(string look) =>
        Assert.Contains("names 2 pedestals, 1 were understood", Assert.Throws<InvalidOperationException>(() =>
            Alone(Room(Pedestal("000802", look), Pedestal("000803", look).Replace("  Base", "    Base")))).Message);

    // ---- Two pedestals side by side

    static string At(string id, string x, string y, string z = "8272", string turn = "0", string look = "0F0101") =>
        Pedestal(id, look, Walls).Replace("Position: 1, 2, 3\n", $"Position: {x}, {y}, {z}\n    Rotation: 0, 0, {turn}\n");

    static Supports.Pedestal[] Standing(string room) => [.. System.Text.RegularExpressions.Regex.Matches(room, @"Scale: (\S+)[^-]*?Position: (\S+), (\S+), (\S+)\n    Rotation: 0, 0, (\S+)")
        .Select(m => m.Groups.Values.Skip(1).Select(g => float.Parse(g.Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).Select(n => new Supports.Pedestal(n[1], n[2], n[3], n[4], n[0]))];

    /// <summary>Their tops touch, the pair keeps its middle, and no two faces of theirs share a plane.</summary>
    [Theory]
    [InlineData("0", "145", "0"), InlineData("1.5707964", "0", "-145"), InlineData("0.785398", "102.53", "-102.53"), InlineData("2.3561945", "-102.53", "-102.53")]
    public void Two_pedestals_side_by_side_close_up(string turn, string x, string y)
    {
        var result = Alone(Room(At("000802", "0", "0", turn: turn), At("000803", x, y, turn: turn)));
        var (a, b) = (Standing(result.Text)[0], Standing(result.Text)[1]);
        Assert.Equal(1, result.Closed);
        Assert.Equal(152.3f * .9f, MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)), .05f);
        Assert.Equal(float.Parse(x, System.Globalization.CultureInfo.InvariantCulture) / 2, (a.X + b.X) / 2, .01f);
        Assert.Equal(float.Parse(y, System.Globalization.CultureInfo.InvariantCulture) / 2, (a.Y + b.Y) / 2, .01f);
        Assert.True(Supports.Joint.Closed(a, b));
        Assert.Equal((result.Text, 0), (Alone(result.Text).Text, Alone(result.Text).Closed));
    }

    /// <summary>One above the other, one behind the other, one far along the wall, and the small square ones.</summary>
    [Theory]
    [InlineData("145", "0", "8232", "0F0101"), InlineData("0", "29", "8272", "0F0101"), InlineData("290", "0", "8272", "0F0101"), InlineData("145", "0", "8272", "0F0100")]
    public void Any_other_neighbours_stay(string x, string y, string z, string look)
    {
        string room = Room(At("000802", "0", "0", look: look), At("000803", x, y, z, look: look));
        Assert.Equal((room, 0), (Alone(room).Text, Alone(room).Closed));
    }

    [Fact]
    public void A_room_without_pedestals_stays_as_it_is() => Assert.Equal(new(Room(), 0, 0), Alone(Room()));

    /// <summary>The patches and the saves name them.</summary>
    [Fact]
    public void Every_number_of_a_pedestal_stays_and_all_have_the_look_of_the_game()
    {
        var pedestals = OwnObjects.Read().Statics.Where(s => s.Key.StartsWith("Pedestal", StringComparison.Ordinal)).ToList();
        Assert.Equal(Enumerable.Range(0x0F0100, 8).Select(i => i.ToString("X6")), pedestals.Select(p => p.Id).Order(StringComparer.Ordinal));
        Assert.All(pedestals, p => Assert.Null(p.Skins));
    }

    // ---- The audit

    sealed class Shown
    {
        readonly MiniCastle castle = new();
        readonly Cell room;
        readonly FormKey bare, hunters;
        uint next = 0x000A00;
        public readonly PlacedObject Pedestal, Walls;

        public Shown(uint standing = 0x0F0100, string name = "BSC_Pedestal01Bare")
        {
            room = castle.Patch.EnumerateMajorRecords<Cell>().Single(c => c.FormKey == castle.Hall.FormKey);
            (bare, hunters) = (Look(standing, name), Look(0x0F0102, "BSC_Pedestal01Hunters"));
            Pedestal = Another();
            Walls = new PlacedObject(FormKey.Factory(Supports.Marker), SkyrimRelease.SkyrimSE) { EditorID = Supports.MarkerName, Placement = new Placement() };
            castle.Hall.Persistent.Add(Walls);
        }

        FormKey Look(uint id, string name)
        {
            var look = new Static(new FormKey(castle.Main.ModKey, id), SkyrimRelease.SkyrimSE) { EditorID = name };
            castle.Main.Statics.Add(look);
            return look.FormKey;
        }

        public PlacedObject Another(bool dressed = false)
        {
            var placed = new PlacedObject(new FormKey(castle.Patch.ModKey, next++), SkyrimRelease.SkyrimSE) { Placement = new Placement { Position = new P3Float(1, 2, 3) }, Scale = .9f, EnableParent = PluginBuilder.Follow(FormKey.Factory(Supports.Marker)) };
            placed.Base.SetTo(dressed ? hunters : bare);
            room.Temporary.Add(placed);
            return placed;
        }

        public IReadOnlyList<string> Problems(bool draft = false)
        {
            var report = new Report();
            SupportChecks.Run(castle.Set(), draft, report);
            return report.Problems;
        }

        public IReadOnlyList<string> Links(bool draft)
        {
            var report = new Report();
            RecordChecks.Run(castle.Set(), draft, report);
            return report.Problems;
        }
    }

    [Fact]
    public void A_pedestal_that_follows_the_walls_is_right() => Assert.Empty(new Shown().Problems());

    [Fact]
    public void A_pedestal_beside_another_is_right()
    {
        var shown = new Shown();
        shown.Another().Placement.Position = new P3Float(9, 2, 3);
        Assert.Empty(shown.Problems());
    }

    [Fact]
    public void An_open_joint_is_found_but_on_a_draft()
    {
        var shown = new Shown(0x0F0101, "BSC_Pedestal02Bare");
        var other = shown.Another();
        other.Placement.Position = new P3Float(146, 2, 3);
        Assert.Contains("a groove between their tops", Assert.Single(shown.Problems()));
        Assert.Empty(shown.Problems(draft: true));
        other.Placement.Position = new P3Float(1 + 152.3f * .9f, 2, 3);
        Assert.Empty(shown.Problems());
    }

    [Fact]
    public void Two_pedestals_in_one_place_are_found()
    {
        var shown = new Shown();
        shown.Another();
        Assert.Contains("stands 2 times in one place", Assert.Single(shown.Problems(draft: true)));
    }

    [Fact]
    public void The_copy_of_a_theme_is_found_but_on_a_draft()
    {
        var shown = new Shown();
        shown.Another(dressed: true);
        Assert.Contains("dressed for Hunters", Assert.Single(shown.Problems()));
        Assert.Empty(shown.Problems(draft: true));
    }

    [Theory]
    [InlineData("without"), InlineData("another"), InlineData("opposite")]
    public void A_pedestal_that_does_not_follow_the_walls_is_found_but_on_a_draft(string how)
    {
        var shown = new Shown();
        if (how == "without") shown.Pedestal.EnableParent = null;
        else if (how == "another") shown.Pedestal.EnableParent = PluginBuilder.Follow(FormKey.Factory("021500:BetterSkystoneCastle.esp"));
        else shown.Pedestal.EnableParent.Flags = EnableParent.Flag.SetEnableStateToOppositeOfParent;
        Assert.Contains("does not follow BSC_Shell_CollectionHall", Assert.Single(shown.Problems()));
        Assert.Empty(shown.Problems(draft: true));
    }

    [Fact]
    public void A_pedestal_that_starts_disabled_is_found()
    {
        var shown = new Shown();
        shown.Pedestal.MajorRecordFlagsRaw |= 0x800;
        Assert.Contains("is disabled", Assert.Single(shown.Problems(draft: true)));
    }

    /// <summary>Its pedestals name a marker that is gone until <c>tools/supports.ps1</c> has run, and that runs after the works.</summary>
    [Fact]
    public void A_draft_of_the_works_may_undress_the_hall_before_the_pedestals()
    {
        const string Gone = "030400:BetterSkystoneCastle.esp";
        var shown = new Shown();
        var copy = shown.Another(dressed: true);
        copy.EnableParent = PluginBuilder.Follow(FormKey.Factory(Gone));
        Assert.Contains(shown.Links(draft: false), p => p.EndsWith($"{Gone} does not exist"));
        Assert.DoesNotContain(shown.Links(draft: true), p => p.Contains(Gone));
        copy.Base.SetTo(PluginBuilder.Marker);
        Assert.Contains(shown.Links(draft: true), p => p.EndsWith($"{Gone} does not exist"));
    }

    [Fact]
    public void A_number_that_is_no_longer_the_marker_of_the_walls_is_found()
    {
        var shown = new Shown();
        shown.Walls.EditorID = "BSC_Shell_Another";
        Assert.Contains("which is not BSC_Shell_CollectionHall", Assert.Single(shown.Problems(draft: true)));
    }

    [Fact]
    public void The_pedestal_of_Hearthfire_is_refused()
    {
        var shown = new Shown();
        shown.Pedestal.Base.SetTo(FormKey.Factory("00A8F1:HearthFires.esm"));
        Assert.Contains("the pedestal of Hearthfire itself", Assert.Single(shown.Problems()));
    }
}
