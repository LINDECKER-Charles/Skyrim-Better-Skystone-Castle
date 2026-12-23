using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The rules of the levels of detail: each test breaks one thing of <see cref="MiniLevels"/> and expects to see it reported.</summary>
public class DetailAuditTests
{
    readonly MiniLevels levels = new();

    void Finds(string text) => Assert.Contains(levels.Themes.Problems(), p => p.Contains(text));

    PlacedObject FirstCopy => levels.Followers(levels.Marker(Detail.First, 0))[0];

    PlacedObject Until(int level) => levels.Marker(Detail.Always, level - 1);

    [Fact]
    public void Sound_levels_have_no_problem() => Assert.Empty(levels.Themes.Problems());

    [Fact]
    public void A_castle_without_levels_is_sound() => Assert.Contains(new MiniThemeAudit().Run().Notes, n => n.Contains("no level of detail"));

    [Fact]
    public void A_list_under_another_number()
    {
        levels.List(Detail.Rest).EditorID = "BSC_Other";
        levels.Themes.Main.FormLists.Add(new FormList(new FormKey(levels.Themes.Main.ModKey, 0x02FFF0), SkyrimRelease.SkyrimSE) { EditorID = Detail.Rest, Items = { levels.List("BSC_Other").Items[0] } });
        Finds("BSC_DetailC is not the record 0F00B5, where the scripts look for it");
    }

    [Fact]
    public void A_new_game_that_starts_thinned()
    {
        ((GlobalShort)levels.Themes.Main.Globals.Single(g => g.EditorID == Detail.Level)).Data = 2;
        Finds("BSC_DetailLevel does not start at 0");
    }

    [Fact]
    public void A_set_that_starts_on()
    {
        levels.Marker(Detail.First, 0).MajorRecordFlagsRaw &= ~0x800;
        Finds("is not a persistent XMarker that starts off, as level 0 wants it");
    }

    [Fact]
    public void A_level_that_starts_off()
    {
        Until(2).MajorRecordFlagsRaw |= 0x800;
        Finds("is not a persistent XMarker that starts on, as level 0 wants it");
    }

    [Fact]
    public void A_marker_named_twice()
    {
        var half = levels.List(Detail.Half);
        half.Items[0] = levels.List(Detail.First).Items[0];
        Finds("2 times");
    }

    [Fact]
    public void A_layer_that_no_element_carries()
    {
        levels.Themes.Dragon.Carries.Items.RemoveAll(i => i.FormKey == levels.Themes.BooksIdle.FormKey);
        Finds("which no element carries");
    }

    [Fact]
    public void An_element_that_decides_of_a_level()
    {
        MiniLevels.Add(levels.Themes.Dragon.Replaces, Until(1).FormKey);
        Finds("which only a level of detail decides");
    }

    /// The controller would leave a hole where the layer was.
    [Theory]
    [InlineData(Detail.First)]
    [InlineData(Detail.Half)]
    [InlineData(Detail.Rest)]
    [InlineData(Detail.Always)]
    public void A_marker_that_the_controller_does_not_know(string list)
    {
        var marker = levels.Marker(list, 0);
        levels.Themes.Markers.Items.RemoveAll(i => i.FormKey == marker.FormKey);
        Finds($"the controller's Markers lacks {marker.EditorID}");
    }

    [Fact]
    public void A_thing_to_use_that_goes()
    {
        levels.Followers(Until(2)).First(p => levels.Cups.Contains(p)).Base.SetTo(levels.Themes.Chair);
        Finds("the player could use it");
    }

    [Fact]
    public void A_piece_with_a_script_that_goes()
    {
        levels.Followers(Until(2)).First(p => levels.Cups.Contains(p)).VirtualMachineAdapter = Scripts.Attach("BSC_Glass");
        Finds("but has a script or a link");
    }

    /// The pages of the hiring boards went with the books, and left their triggers behind.
    [Fact]
    public void A_page_that_goes_and_leaves_its_trigger()
    {
        var cup = levels.Followers(Until(2)).First(p => levels.Cups.Contains(p));
        var read = levels.Themes.Castle.Builder.Activator("page:cup", "BSC_PageCup", "Cup", "Read", PluginBuilder.ClickTrigger);
        var trigger = levels.Themes.MainPiece("contract:cup", read, cup.Placement.Position + new P3Float(0, -2.25f, 0));
        Assert.DoesNotContain(levels.Themes.Problems(), p => p.Contains("stands over it and stays"));
        trigger.VirtualMachineAdapter = Scripts.Attach("BSC_Contract");
        Finds("stands over it and stays");
    }

    [Fact]
    public void A_light_without_shadow_that_forgets_never_to_fade()
    {
        var fire = levels.Themes.Placed(levels.Fire.FormKey);
        var twin = levels.Followers(Until(2)).Single(p => p.EnableParent.Flags != 0);
        const int neverFades = (int)PlacedObject.LightMajorFlag.NeverFades;
        Assert.Equal(neverFades, fire.MajorRecordFlagsRaw & neverFades);
        Assert.Equal(neverFades, twin.MajorRecordFlagsRaw & neverFades);
    }

    [Fact]
    public void A_fire_that_goes_out_for_good()
    {
        levels.Followers(Until(2)).Single(p => p.EnableParent.Flags != 0).Placement.Position += new P3Float(50, 0, 0);
        Finds("and no light takes its place");
    }

    [Fact]
    public void A_light_that_still_casts_shadows()
    {
        levels.Themes.Main.Lights.Single(l => l.EditorID == "BSC_Detail_FireShadow").Flags |= Light.Flag.ShadowSpotlight;
        Finds("is no light without shadow");
    }

    [Fact]
    public void A_piece_that_left_the_marker_of_a_published_version()
    {
        var gone = levels.Followers(Until(2)).First(p => levels.Cups.Contains(p));
        levels.Themes.DeliveredDetail = new Dictionary<FormKey, int> { [gone.FormKey] = 2 };
        Assert.Empty(levels.Themes.Problems());
        gone.EnableParent = null;
        Finds("a save made at level 2 never shows it again");
    }

    [Fact]
    public void A_layer_that_loses_more_than_its_share()
    {
        FirstCopy.EnableParent = PluginBuilder.Follow(levels.Marker(Detail.Rest, 0).FormKey);
        Finds("level 3 keeps 1 of the 8 pieces");
        Finds("is a copy of the set A and follows");
    }

    [Fact]
    public void A_book_that_level_1_loses()
    {
        levels.Themes.Remove(levels.Followers(levels.Marker(Detail.Rest, 0))[0]);
        Finds("level 1 shows 7 of the 8 pieces");
    }

    [Fact]
    public void A_copy_without_a_key()
    {
        var copy = FirstCopy;
        copy.EnableParent = null;
        var stray = levels.Themes.Place(levels.Themes.KeepOverride, new FormKey(levels.Themes.Main.ModKey, 0x02FFF1), copy.Base.FormKey, copy.Placement.Position);
        stray.EnableParent = PluginBuilder.Follow(levels.Marker(Detail.First, 0).FormKey);
        Finds("nothing tells what it stands for");
    }

    [Fact]
    public void A_piece_copied_twice()
    {
        var copies = levels.Followers(levels.Marker(Detail.First, 0));
        levels.Themes.ChangeMainKey(copies[0].FormKey.ID, Detail.CopyKey('A', levels.Books[0].FormKey));
        levels.Themes.ChangeMainKey(levels.Followers(levels.Marker(Detail.Half, 0))[0].FormKey.ID, Detail.CopyKey('B', levels.Books[0].FormKey));
        Finds("is copied twice for the levels of detail");
    }

    [Fact]
    public void A_copy_of_something_else()
    {
        levels.Themes.ChangeMainKey(FirstCopy.FormKey.ID, Detail.CopyKey('A', levels.Cups[0].FormKey));
        Finds("which is no piece of");
    }

    [Fact]
    public void A_copy_that_shows_when_its_set_is_off()
    {
        var copy = FirstCopy;
        copy.EnableParent = PluginBuilder.Follow(copy.EnableParent.Reference.FormKey, opposite: true);
        Finds("shows when");
    }

    [Fact]
    public void A_copy_that_looks_like_something_else()
    {
        FirstCopy.Base.SetTo(levels.Cups[0].Base.FormKey);
        Finds("is not its lighter model");
    }

    [Fact]
    public void A_copy_beside_its_place()
    {
        FirstCopy.Placement.Position += new P3Float(0, 0, 3);
        Finds("whose place it takes");
    }

    [Fact]
    public void A_copy_of_another_size()
    {
        FirstCopy.Scale = 1;
        Finds("whose place it takes");
    }
}
