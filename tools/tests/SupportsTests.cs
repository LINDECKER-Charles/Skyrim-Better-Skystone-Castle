using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The pedestals of the collections in the dress of each theme: the text that <c>tools/supports.ps1</c> writes, and the audit of the result.</summary>
public class SupportsTests
{
    const string Plugin = "BetterSkystoneCastle-Ducks.esp";

    static readonly OwnObjects.Data Objects = new([], [],
        [new("Pedestal01Bare", "0F0100", ""), new("Pedestal02Bare", "0F0101", ""), new("Pedestal01Hunters", "0F0102", ""), new("Pedestal02Hunters", "0F0103", ""),
            new("Pedestal01Imperial", "0F0104", ""), new("Pedestal02Imperial", "0F0105", ""), new("GoldenSun", "0F0111", "")], []);

    static readonly string[] Main =
    [
        "Persistent:\n" + Marker("021500", "BSC_Shell_CollectionHall") + Marker("021501", "BSC_Shell_Forge"),
        "Persistent:\n" + Marker("030399", "BSC_ThemeShell_Hunters_Forge") + Marker("030400", "BSC_ThemeShell_Hunters_CollectionHall") + Marker("038001", "BSC_ThemeShell_Imperial_Forge"),
    ];

    static readonly IReadOnlyList<Supports.Dress> Dresses = Supports.Dresses(Objects, Supports.Markers(Main));

    static string Marker(string id, string name) =>
        $"- MutagenObjectType: PlacedObject\n  FormKey: {id}:BetterSkystoneCastle.esp\n  MajorRecordFlagsRaw: 1024\n  EditorID: {name}\n  SkyrimMajorRecordFlags:\n  - 0x400\n  Base: 00003B:Skyrim.esm\n";

    static string Windows(string text) => text.Replace("\n", "\r\n");

    static string Pedestal(string id, string look, string at, string marker = null) =>
        $"- MutagenObjectType: PlacedObject\n  FormKey: {id}:{Plugin}\n  Base: {look}:BetterSkystoneCastle.esp\n  Scale: 0.9\n"
        + (marker == null ? "" : $"  EnableParent:\n    Reference: {marker}:BetterSkystoneCastle.esp\n    Unknown: 0x000000\n") + $"  Placement:\n    Position: {at}\n";

    static string Room(params string[] temporary) =>
        $"FormKey: 000800:BetterSkystoneCastle.esp\nEditorID: BSC_CollectionHall\nPersistent:\n- MutagenObjectType: PlacedObject\n  FormKey: 000801:{Plugin}\n  Base: 00003B:Skyrim.esm\nTemporary:\n" + string.Concat(temporary);

    static Supports.Result Dressed(string room, params uint[] used) => Supports.Dressed(Objects, room, Plugin, used, Dresses);

    [Fact]
    public void Only_the_themes_that_dress_the_hall_dress_its_pedestals() =>
        Assert.Equal([("Bare", "021500:BetterSkystoneCastle.esp"), ("Hunters", "030400:BetterSkystoneCastle.esp")], Dresses.Select(d => (d.Name, d.Marker)));

    [Fact]
    public void Without_the_walls_of_the_hall_nothing_is_dressed() =>
        Assert.Contains("write the works and synchronize every plugin first", Assert.Throws<InvalidOperationException>(() => Supports.Dresses(Objects, Supports.Markers(Main[1..]))).Message);

    [Fact]
    public void The_markers_are_read_as_Spriggit_writes_them() =>
        Assert.Equal(Supports.Markers(Main).OrderBy(m => m.Key, StringComparer.Ordinal), Supports.Markers(Main.Select(Windows)).OrderBy(m => m.Key, StringComparer.Ordinal));

    [Fact]
    public void The_text_that_Spriggit_writes_is_dressed_as_that_of_a_checkout()
    {
        string room = Room(Pedestal("000802", "0F0100", "1, 2, 3"), Pedestal("000803", "0F0101", "4, 5, 6"));
        var (checkout, spriggit) = (Dressed(room, 0x803), Dressed(Windows(room), 0x803));
        Assert.Equal((2, 2, 2), (spriggit.Pedestals, spriggit.Copies, spriggit.Added));
        Assert.Equal(checkout.Text, spriggit.Text);
        var again = Dressed(Windows(spriggit.Text), 0x805);
        Assert.Equal((spriggit.Text, 2, 0), (again.Text, again.Copies, again.Added));
    }

    [Fact]
    public void A_pedestal_that_is_not_understood_stops_the_tool() =>
        Assert.Contains("names 2 pedestals, 1 were understood", Assert.Throws<InvalidOperationException>(() =>
            Dressed(Room(Pedestal("000802", "0F0100", "1, 2, 3"), Pedestal("000803", "0F0101", "4, 5, 6").Replace("  Base", "    Base")))).Message);

    [Fact]
    public void The_copies_of_a_theme_that_leaves_the_hall_go()
    {
        string pedestal = Pedestal("000802", "0F0100", "1, 2, 3", "021500"), hunters = Pedestal("000803", "0F0102", "1, 2, 3", "030400");
        var result = Dressed(Room(pedestal, hunters, Pedestal("000804", "0F0104", "1, 2, 3", "038400")), 0x804);
        Assert.Equal((Room(pedestal, hunters), 1), (result.Text, result.Removed));
    }

    [Fact]
    public void A_pedestal_follows_the_bare_walls_and_its_copy_those_of_the_theme()
    {
        string other = $"- MutagenObjectType: PlacedObject\n  FormKey: 000803:{Plugin}\n  Base: 000900:{Plugin}\n  Placement:\n    Position: 1, 2, 3\n";
        var result = Dressed(Room(Pedestal("000802", "0F0101", "1, 2, 3"), other), 0x801, 0x802, 0x803, 0x900);
        Assert.Equal(Room(Pedestal("000802", "0F0101", "1, 2, 3", "021500"), other, Pedestal("000901", "0F0103", "1, 2, 3", "030400")), result.Text);
        Assert.Equal((1, 1), (result.Pedestals, result.Added));
    }

    [Fact]
    public void Run_again_it_changes_nothing()
    {
        string once = Dressed(Room(Pedestal("000802", "0F0100", "1, 2, 3"), Pedestal("000803", "0F0101", "4, 5, 6")), 0x803).Text;
        Assert.Equal((once, 0), (Dressed(once, 0x805).Text, Dressed(once, 0x805).Added));
    }

    [Fact]
    public void The_copy_of_a_pedestal_that_moved_joins_it_with_its_FormID()
    {
        string once = Dressed(Room(Pedestal("000802", "0F0100", "1, 2, 3")), 0x802).Text;
        string moved = once.Replace(Pedestal("000802", "0F0100", "1, 2, 3", "021500"), Pedestal("000802", "0F0100", "7, 8, 9", "021500"));
        Assert.Equal(Room(Pedestal("000802", "0F0100", "7, 8, 9", "021500"), Pedestal("000803", "0F0102", "7, 8, 9", "030400")), Dressed(moved, 0x803).Text);
    }

    [Fact]
    public void A_copy_without_its_pedestal_is_refused() =>
        Assert.Contains("stand under no collection", Assert.Throws<InvalidOperationException>(() => Dressed(Room(Pedestal("000802", "0F0100", "1, 2, 3"), Pedestal("000803", "0F0102", "1, 2, 3", "030400"), Pedestal("000804", "0F0102", "5, 5, 5", "030400")))).Message);

    [Fact]
    public void A_light_plugin_has_no_FormID_past_its_last() =>
        Assert.Contains("no FormID left", Assert.Throws<InvalidOperationException>(() => Dressed(Room(Pedestal("000802", "0F0100", "1, 2, 3")), 0xFFF)).Message);

    [Fact]
    public void A_room_without_pedestals_stays_as_it_is() => Assert.Equal(Room(), Dressed(Room()).Text);

    // ---- The audit

    sealed class Shown
    {
        public readonly MiniCastle Castle = new();
        public readonly PlacedObject Bare, Hunters, Pedestal, Copy;
        readonly Cell room;
        readonly FormKey bare, hunters;
        uint next = 0x000A00;

        public Shown()
        {
            room = Castle.Patch.EnumerateMajorRecords<Cell>().Single(c => c.FormKey == Castle.Hall.FormKey);
            (bare, hunters) = (Look(0x0F0100, "BSC_Pedestal01Bare"), Look(0x0F0102, "BSC_Pedestal01Hunters"));
            (Bare, Hunters) = (Marker(Castle.Hall, 0x000A10, "BSC_Shell_CollectionHall"), Marker(Castle.Hall, 0x000A11, "BSC_ThemeShell_Hunters_CollectionHall"));
            (Pedestal, Copy) = (Place(bare, Bare), Place(hunters, Hunters));
        }

        FormKey Look(uint id, string name)
        {
            var look = new Static(new FormKey(Castle.Main.ModKey, id), SkyrimRelease.SkyrimSE) { EditorID = name };
            Castle.Main.Statics.Add(look);
            return look.FormKey;
        }

        PlacedObject Marker(Cell cell, uint id, string name)
        {
            var marker = new PlacedObject(new FormKey(Castle.Main.ModKey, id), SkyrimRelease.SkyrimSE) { EditorID = name, Placement = new Placement(), MajorRecordFlagsRaw = 0x400 };
            marker.Base.SetTo(PluginBuilder.Marker);
            cell.Persistent.Add(marker);
            return marker;
        }

        PlacedObject Place(FormKey look, PlacedObject marker)
        {
            var placed = new PlacedObject(new FormKey(Castle.Patch.ModKey, next++), SkyrimRelease.SkyrimSE) { Placement = new Placement { Position = new P3Float(1, 2, 3) }, Scale = .9f };
            placed.Base.SetTo(look);
            placed.EnableParent = PluginBuilder.Follow(marker.FormKey);
            room.Temporary.Add(placed);
            return placed;
        }

        public PlacedObject Again() => Place(hunters, Hunters);

        public void Remove(PlacedObject placed) => room.Temporary.Remove(placed);

        /// <summary>The hall without the walls of the theme.</summary>
        public void Undress() => Castle.Hall.Persistent.Remove(Hunters);

        public IReadOnlyList<string> Problems(bool draft = false)
        {
            var report = new Report();
            SupportChecks.Run(Castle.Set(), draft, report);
            return report.Problems;
        }

        public IReadOnlyList<string> Links(bool draft)
        {
            var report = new Report();
            RecordChecks.Run(Castle.Set(), draft, report);
            return report.Problems;
        }
    }

    [Fact]
    public void One_pedestal_per_dress_is_right() => Assert.Empty(new Shown().Problems());

    [Fact]
    public void Marble_is_no_problem_while_no_theme_dresses_the_hall()
    {
        var shown = new Shown();
        shown.Remove(shown.Copy);
        shown.Pedestal.EnableParent = null;
        shown.Undress();
        Assert.Empty(shown.Problems());
    }

    [Fact]
    public void Marble_between_the_walls_of_a_theme_is_found_but_on_a_draft()
    {
        var shown = new Shown();
        shown.Remove(shown.Copy);
        shown.Pedestal.EnableParent = null;
        Assert.Contains("keep their marble while the walls of the hall change", Assert.Single(shown.Problems()));
        Assert.Empty(shown.Problems(draft: true));
    }

    [Fact]
    public void The_copy_of_a_theme_that_left_the_hall_is_found_but_on_a_draft()
    {
        var shown = new Shown();
        shown.Undress();
        Assert.Contains(shown.Problems(), p => p.Contains("whose walls the hall does not have"));
        Assert.Empty(shown.Problems(draft: true));
    }

    /// <summary>Its pedestals name a marker that is gone until <c>tools/supports.ps1</c> has run, and that runs after the works.</summary>
    [Fact]
    public void A_draft_of_the_works_may_undress_the_hall_before_the_pedestals()
    {
        var shown = new Shown();
        shown.Undress();
        Assert.Contains(shown.Links(draft: false), p => p.EndsWith($"{shown.Hunters.FormKey} does not exist"));
        Assert.DoesNotContain(shown.Links(draft: true), p => p.Contains(shown.Hunters.FormKey.ToString()));
        shown.Castle.Hall.Persistent.Remove(shown.Bare);
        shown.Pedestal.Base.SetTo(PluginBuilder.Marker);
        Assert.Contains(shown.Links(draft: true), p => p.EndsWith($"{shown.Bare.FormKey} does not exist"));
    }

    [Fact]
    public void A_theme_without_its_copy_is_found()
    {
        var shown = new Shown();
        shown.Remove(shown.Copy);
        Assert.Contains("has 0 copies for Hunters", Assert.Single(shown.Problems()));
    }

    [Fact]
    public void A_draft_of_the_works_may_dress_the_hall_before_the_pedestals()
    {
        var shown = new Shown();
        shown.Remove(shown.Copy);
        Assert.Empty(shown.Problems(draft: true));
    }

    [Fact]
    public void Two_copies_in_one_place_are_found()
    {
        var shown = new Shown();
        shown.Again();
        Assert.Contains("has 2 copies for Hunters", Assert.Single(shown.Problems()));
    }

    [Fact]
    public void A_copy_that_follows_the_wrong_walls_is_found()
    {
        var shown = new Shown();
        shown.Copy.EnableParent = PluginBuilder.Follow(shown.Bare.FormKey);
        Assert.Contains("does not show with the walls of Hunters", Assert.Single(shown.Problems()));
    }

    [Fact]
    public void A_copy_left_behind_by_its_pedestal_is_found()
    {
        var shown = new Shown();
        shown.Pedestal.Placement.Position = new P3Float(9, 9, 9);
        Assert.Contains(shown.Problems(), p => p.Contains("stands where no pedestal of the bare hall does"));
    }

    [Fact]
    public void The_pedestal_of_Hearthfire_is_refused()
    {
        var shown = new Shown();
        shown.Again().Base.SetTo(FormKey.Factory("00A8F1:HearthFires.esm"));
        Assert.Contains("as the game has it", Assert.Single(shown.Problems()));
    }
}
