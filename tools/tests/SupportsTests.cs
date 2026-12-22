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
    const string Plugin = "BetterSkystoneCastle-Ducks.esp";

    static readonly OwnObjects.Data Objects = new([], [], [new("Pedestal01Bare", "0F0100", ""), new("Pedestal02Bare", "0F0101", ""), new("Pedestal01Hunters", "0F0102", ""),
        new("Pedestal02Imperial", "0F0105", ""), new("GoldenSun", "0F0111", "")], []);

    static string Pedestal(string id, string look, string marker = null) =>
        $"- MutagenObjectType: PlacedObject\n  FormKey: {id}:{Plugin}\n  Base: {look}:BetterSkystoneCastle.esp\n  Scale: 0.9\n"
        + (marker == null ? "" : $"  EnableParent:\n    Reference: {marker}:BetterSkystoneCastle.esp\n    Unknown: 0x000000\n") + "  Placement:\n    Position: 1, 2, 3\n";

    static string Room(params string[] temporary) =>
        $"FormKey: 000800:BetterSkystoneCastle.esp\nEditorID: BSC_CollectionHall\nPersistent:\n- MutagenObjectType: PlacedObject\n  FormKey: 000801:{Plugin}\n  Base: 00003B:Skyrim.esm\nTemporary:\n" + string.Concat(temporary);

    static Supports.Result Alone(string room) => Supports.Alone(Objects, room, Plugin);

    [Fact]
    public void The_copies_go_and_the_pedestal_stands_by_itself()
    {
        string other = $"- MutagenObjectType: PlacedObject\n  FormKey: 000805:{Plugin}\n  Base: 000900:{Plugin}\n  EnableParent:\n    Reference: 021500:BetterSkystoneCastle.esp\n    Unknown: 0x000000\n  Placement:\n    Position: 1, 2, 3\n";
        var result = Alone(Room(Pedestal("000802", "0F0100", "021500"), other, Pedestal("000803", "0F0102", "030400"), Pedestal("000804", "0F0105", "038400")));
        Assert.Equal((Room(Pedestal("000802", "0F0100"), other), 1, 2), (result.Text, result.Pedestals, result.Removed));
    }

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
        public readonly PlacedObject Pedestal;

        public Shown()
        {
            room = castle.Patch.EnumerateMajorRecords<Cell>().Single(c => c.FormKey == castle.Hall.FormKey);
            (bare, hunters) = (Look(0x0F0100, "BSC_Pedestal01Bare"), Look(0x0F0102, "BSC_Pedestal01Hunters"));
            Pedestal = Another();
        }

        FormKey Look(uint id, string name)
        {
            var look = new Static(new FormKey(castle.Main.ModKey, id), SkyrimRelease.SkyrimSE) { EditorID = name };
            castle.Main.Statics.Add(look);
            return look.FormKey;
        }

        public PlacedObject Another(bool dressed = false)
        {
            var placed = new PlacedObject(new FormKey(castle.Patch.ModKey, next++), SkyrimRelease.SkyrimSE) { Placement = new Placement { Position = new P3Float(1, 2, 3) }, Scale = .9f };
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
    }

    [Fact]
    public void A_pedestal_alone_is_right() => Assert.Empty(new Shown().Problems());

    [Fact]
    public void A_pedestal_beside_another_is_right()
    {
        var shown = new Shown();
        shown.Another().Placement.Position = new P3Float(9, 2, 3);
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

    [Fact]
    public void A_pedestal_that_follows_the_walls_is_found_but_on_a_draft()
    {
        var shown = new Shown();
        shown.Pedestal.EnableParent = PluginBuilder.Follow(FormKey.Factory("021500:BetterSkystoneCastle.esp"));
        Assert.Contains("does not always show", Assert.Single(shown.Problems()));
        Assert.Empty(shown.Problems(draft: true));
    }

    [Fact]
    public void The_pedestal_of_Hearthfire_is_refused()
    {
        var shown = new Shown();
        shown.Pedestal.Base.SetTo(FormKey.Factory("00A8F1:HearthFires.esm"));
        Assert.Contains("the pedestal of Hearthfire itself", Assert.Single(shown.Problems()));
    }
}
