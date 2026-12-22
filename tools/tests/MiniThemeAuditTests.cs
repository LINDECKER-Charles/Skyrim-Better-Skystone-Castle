using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The checks of the decoration themes, rules 1 to 16 of the specification: each test breaks one thing of <see cref="MiniThemeAudit"/>
/// and expects to see it reported.</summary>
public class MiniThemeAuditTests
{
    readonly MiniThemeAudit themes = new();

    /// Other problems may come with it: one defect can break several rules.
    void Finds(string text) => Assert.Contains(themes.Problems(), p => p.Contains(text));

    void FindsNothingAbout(string text) => Assert.DoesNotContain(themes.Problems(), p => p.Contains(text));

    static void Disable(PlacedObject placed) => placed.MajorRecordFlagsRaw |= 0x800;

    static void Enable(PlacedObject placed) => placed.MajorRecordFlagsRaw &= ~0x800;

    static void Fill(FormList list, params FormKey[] items)
    {
        list.Items.Clear();
        list.Items.AddRange(items.Select(i => i.ToLink<ISkyrimMajorRecordGetter>()));
    }

    static void Add(FormList list, FormKey item) => list.Items.Add(item.ToLink<ISkyrimMajorRecordGetter>());

    static void Follow(PlacedObject piece, PlacedObject marker) => piece.EnableParent = PluginBuilder.Follow(marker.FormKey);

    [Fact]
    public void Sound_themes_have_no_problem() => Assert.Empty(themes.Problems());

    [Fact]
    public void The_themes_are_counted() =>
        Assert.Contains(themes.Run().Notes, n => n.Contains("decoration themes: Hunters 2 elements, Imperial 2 elements; 6 layers, 2 fixtures, 8 pieces of decoration"));

    // ---- 1. Controller

    [Fact]
    public void No_controller()
    {
        themes.Controller.VirtualMachineAdapter = null;
        Finds("0 references carry BSC_DecorThemes");
    }

    [Fact]
    public void Two_controllers()
    {
        themes.Castle.Hall.Persistent.Add(new PlacedObject(new FormKey(themes.Main.ModKey, 0x02F800), SkyrimRelease.SkyrimSE)
        {
            Placement = new Placement { Position = MiniCastle.Here }, MajorRecordFlagsRaw = 0x400, VirtualMachineAdapter = themes.Controller.VirtualMachineAdapter.DeepCopy(),
        });
        Finds("2 references carry BSC_DecorThemes");
    }

    [Fact]
    public void A_controller_that_its_script_would_not_find()
    {
        var moved = (PlacedObject)themes.Controller.Duplicate(new FormKey(themes.Main.ModKey, Themes.ControllerId + 0xFF));
        themes.Remove(themes.Controller);
        themes.Castle.Hall.Persistent.Add(moved);
        Finds("is not where BSC_DecorThemes.Get() looks for it");
    }

    // ---- 2. Global

    [Fact]
    public void An_active_theme_that_starts_at_nothing()
    {
        themes.ActiveTheme.Data = 0;
        Finds("BSC_DecorTheme, is not a short global that starts at 1");
    }

    [Fact]
    public void An_active_theme_that_is_not_short()
    {
        var real = new GlobalFloat(new FormKey(themes.Main.ModKey, 0x02F801), SkyrimRelease.SkyrimSE) { EditorID = "BSC_DecorThemeFloat", Data = 1 };
        themes.Main.Globals.Add(real);
        MiniThemeAudit.Give(themes.Controller, "Theme", real.FormKey);
        Finds("BSC_DecorThemeFloat, is not a short global that starts at 1");
    }

    // ---- 3. Themes

    [Fact]
    public void Themes_out_of_order()
    {
        Fill(themes.Themes, themes.Imperial.Reference.FormKey, themes.Hunters.Reference.FormKey);
        Finds("the controller's Themes do not hold the 2 BSC_Theme references numbered 1 to 2 in order");
    }

    [Fact]
    public void A_theme_missing_from_the_controller()
    {
        Fill(themes.Themes, themes.Hunters.Reference.FormKey);
        Finds("the controller's Themes do not hold the 2 BSC_Theme references");
    }

    [Fact]
    public void A_theme_without_a_title()
    {
        MiniCastle.Property<ScriptStringProperty>(themes.Imperial.Reference, "Title").Data = " ";
        Finds("theme Imperial has no title");
    }

    [Fact]
    public void Two_themes_with_one_title()
    {
        MiniCastle.Property<ScriptStringProperty>(themes.Imperial.Reference, "Title").Data = themes.Hunters.Title;
        Finds("themes Hunters and Imperial are both titled \"Hall of the Dragon Hunters\"");
    }

    [Fact]
    public void A_theme_short_of_an_element()
    {
        themes.Hunters.Elements.Items.RemoveAt(1);
        Finds("theme Hunters has 1 elements, not 2");
    }

    [Fact]
    public void An_element_of_no_theme()
    {
        themes.Hunters.Elements.Items.RemoveAt(1);
        Finds("BSC_ThemeHuntersDragonRef is in the Elements of no theme");
    }

    [Fact]
    public void An_element_in_two_themes()
    {
        Add(themes.Imperial.Elements, themes.Dragon.Reference.FormKey);
        Finds("BSC_ThemeHuntersDragonRef is listed 2 times, in Hunters and Imperial");
    }

    [Fact]
    public void An_element_that_names_another_theme()
    {
        MiniCastle.Property<ScriptIntProperty>(themes.Dragon.Reference, "Theme").Data = 2;
        Finds("Hunters.Dragon: its Theme is 2, but theme 1 lists it");
    }

    [Fact]
    public void A_list_of_elements_that_holds_something_else_stops_the_check()
    {
        Add(themes.Hunters.Elements, themes.Castle.Boards.FormKey);
        Finds("the check of the decoration themes stopped: theme Hunters:");
    }

    // ---- 4. Elements

    [Fact]
    public void Two_elements_with_one_title()
    {
        MiniCastle.Property<ScriptStringProperty>(themes.Dragon.Reference, "Title").Data = "Mead-hall runner";
        Finds("theme Hunters: Hunters.HallRug and Hunters.Dragon are both titled \"Mead-hall runner\"");
    }

    [Fact]
    public void A_price_off_the_step()
    {
        MiniCastle.Property<ScriptIntProperty>(themes.Dragon.Reference, "Price").Data = 2010;
        Finds("Hunters.Dragon costs 2010, not a multiple of 50 from 250 to 20000");
    }

    [Fact]
    public void A_price_out_of_range()
    {
        MiniCastle.Property<ScriptIntProperty>(themes.Senate.Reference, "Price").Data = 25000;
        Finds("Imperial.Senate costs 25000, not a multiple of 50 from 250 to 20000");
    }

    [Fact]
    public void Themes_of_very_different_prices()
    {
        MiniCastle.Property<ScriptIntProperty>(themes.Court.Reference, "Price").Data = 3000;
        Finds("theme Imperial costs 4500 in all, more than 10% from the mean of the themes, 3750");
    }

    [Fact]
    public void Two_elements_paid_for_at_once()
    {
        MiniThemeAudit.Give(themes.Dragon.Reference, "Owned", MiniCastle.Property<ScriptObjectProperty>(themes.HallRug.Reference, "Owned").Object.FormKey);
        Finds("two purchases share their global variable");
    }

    [Fact]
    public void An_element_owned_from_the_start()
    {
        ((GlobalShort)themes.Main.Globals[MiniCastle.Property<ScriptObjectProperty>(themes.Dragon.Reference, "Owned").Object.FormKey]).Data = 1;
        Finds("The hanging dragon starts paid for");
    }

    [Fact]
    public void An_offer_that_cannot_be_tried()
    {
        var offer = themes.Main.Messages[MiniCastle.Property<ScriptObjectProperty>(themes.Dragon.Reference, "Offer").Object.FormKey];
        offer.MenuButtons.RemoveAt(1);
        Finds($"{offer} does not fit BSC_ThemeElement");
    }

    [Fact]
    public void An_offer_that_does_not_say_its_price()
    {
        var offer = themes.Main.Messages[MiniCastle.Property<ScriptObjectProperty>(themes.Dragon.Reference, "Offer").Object.FormKey];
        offer.Description = "Hang it?";
        Finds($"{offer} does not fit BSC_ThemeElement");
    }

    [Theory]
    [InlineData("Carries")]
    [InlineData("Replaces")]
    [InlineData("Needs")]
    public void A_list_left_to_none(string list)
    {
        MiniThemeAudit.Give(themes.Dragon.Reference, list, FormKey.Null);
        Finds($"BSC_ThemeHuntersDragonRef: {list} is None, where the list must be, even empty");
    }

    [Fact]
    public void A_list_property_that_is_gone()
    {
        themes.Dragon.Script.Properties.RemoveAll(p => p.Name == "Needs");
        var problems = themes.Problems();
        Assert.Contains(problems, p => p.Contains("BSC_ThemeHuntersDragonRef: Needs is None"));
        Assert.DoesNotContain(problems, p => p.Contains("stopped"));
    }

    /// What lies behind several boards needs each of them: the ledger asks for them all.
    [Fact]
    public void An_element_may_need_two_sections()
    {
        Add(themes.Senate.Needs, themes.Castle.Vips.Section.FormKey);
        FindsNothingAbout("Imperial.Senate needs");
    }

    [Fact]
    public void An_element_that_needs_a_section_twice()
    {
        Add(themes.Senate.Needs, themes.Castle.Section.FormKey);
        Finds("Imperial.Senate needs BSC_SectionCellarRef 2 times");
    }

    /// <summary>The baths of the castle wait behind the boards of the Company Hall: an element that shows only there, and needs nothing, could be
    /// bought on a new game and seen nowhere.</summary>
    [Fact]
    public void An_element_wholly_behind_boards_that_needs_nothing()
    {
        themes.Senate.Piece.Placement.Position = new P3Float(5900, 2000, -200);
        FindsNothingAbout("Imperial.Senate lies wholly behind boards");
        Fill(themes.Senate.Needs);
        Finds("Imperial.Senate lies wholly behind boards, in CompanyHall, but needs nothing");
    }

    [Fact]
    public void An_element_that_shows_something_at_once_needs_nothing()
    {
        Fill(themes.Senate.Needs);
        FindsNothingAbout("Imperial.Senate lies wholly behind boards");
    }

    [Fact]
    public void An_element_that_needs_something_else_than_a_section()
    {
        Fill(themes.Senate.Needs, themes.Castle.Boards.FormKey);
        Finds($"Imperial.Senate needs {themes.Castle.Boards.FormKey}, which is not a section of the works");
    }

    // ---- 5. Element markers

    [Fact]
    public void An_element_marker_on_from_the_start()
    {
        Enable(themes.Dragon.Marker);
        Finds("Hunters.Dragon: its marker BSC_ThemeHuntersDragonMarker is not a persistent XMarker that starts off");
    }

    [Fact]
    public void An_element_marker_that_is_no_marker()
    {
        themes.Dragon.Marker.Base.SetTo(themes.Bones);
        Finds("Hunters.Dragon: its marker BSC_ThemeHuntersDragonMarker is not a persistent XMarker that starts off");
    }

    [Fact]
    public void A_piece_that_hides_when_its_element_shows()
    {
        themes.Dragon.Piece.EnableParent.Flags = EnableParent.Flag.SetEnableStateToOppositeOfParent;
        Finds($"{themes.Dragon.Piece} hides when Hunters.Dragon shows");
    }

    [Fact]
    public void A_piece_outside_the_block_of_its_theme()
    {
        var stray = themes.Place(themes.KeepOverride, new FormKey(themes.Main.ModKey, 0x02F900), themes.Bones, MiniThemeAudit.Throne);
        Follow(stray, themes.Dragon.Marker);
        Finds($"{stray} follows Hunters.Dragon but lies outside the FormIDs of theme Hunters");
    }

    [Fact]
    public void A_piece_that_the_player_would_use()
    {
        themes.Dragon.Piece.Base.SetTo(themes.Chair);
        Finds($"{themes.Dragon.Piece} follows Hunters.Dragon but its base is no static, light, tree or sound");
    }

    [Fact]
    public void An_element_that_shows_nothing()
    {
        themes.Remove(themes.Senate.Piece);
        themes.RemoveKey("Imperial", "piece:Senate:bones");
        Finds("Imperial.Senate shows nothing: no piece follows its marker, and it carries no layer");
    }

    [Fact]
    public void A_pending_element_that_shows_nothing_is_only_noted()
    {
        themes.Remove(themes.Senate.Piece);
        themes.RemoveKey("Imperial", "piece:Senate:bones");
        var report = Audit.Run(themes.Set(), MiniCastle.Sorted, MiniThemeAudit.Rules with { Pending = new Dictionary<string, string> { ["Imperial.Senate"] = "pieces, sample" } });
        Assert.Empty(report.Problems);
        Assert.Contains("pending: Imperial.Senate: pieces, sample", report.Notes);
    }

    // ---- 6. Carries

    [Fact]
    public void A_carried_entry_that_is_no_layer()
    {
        Add(themes.HallRug.Carries, themes.NaveBuilt.FormKey);
        Finds("Hunters.HallRug carries BSC_Fixture_Built_ThroneNave, which is not a layer marker");
    }

    [Fact]
    public void A_layer_carried_twice_in_a_theme()
    {
        Add(themes.Dragon.Carries, themes.RugsCommon.FormKey);
        Finds("theme Hunters carries BSC_Layer_Carpets_Common_ThroneRoom 2 times");
    }

    [Fact]
    public void A_layer_shared_by_two_themes_is_sound()
    {
        Assert.Contains(themes.RugsCommon.FormKey, themes.HallRug.Carries.Items.Select(i => i.FormKey));
        Assert.Contains(themes.RugsCommon.FormKey, themes.Court.Carries.Items.Select(i => i.FormKey));
        FindsNothingAbout("Carpets_Common");
    }

    [Fact]
    public void Built_and_a_variant_on_the_same_spots()
    {
        Add(themes.HallRug.Carries, themes.RugsRed.FormKey);
        Finds("theme Hunters shows Built and Red of Carpets in ThroneRoom: two family styles on the same spots");
    }

    [Fact]
    public void Built_and_a_restyle_on_the_same_spots()
    {
        Add(themes.HallRug.Carries, themes.BannersBuilt.FormKey);
        Finds("theme Hunters shows Built and restyle of Heraldry in ThroneRoom");
    }

    [Fact]
    public void Chandeliers_restyled_where_their_fixture_stays()
    {
        themes.Copy(themes.HallRug, KeyFiles.Restyle, themes.Chandelier, themes.Chandelier.Base.FormKey);
        Finds("Hunters.HallRug restyles the chandeliers of ThroneNave without replacing Fixture.Built@ThroneNave");
    }

    [Fact]
    public void Chandeliers_restyled_with_their_fixture_replaced()
    {
        themes.Copy(themes.Dragon, KeyFiles.Restyle, themes.Chandelier, themes.Chandelier.Base.FormKey);
        FindsNothingAbout("restyles the chandeliers");
    }

    [Fact]
    public void A_restyle_of_something_outside_the_families()
    {
        var copy = themes.Copy(themes.HallRug, KeyFiles.Restyle, themes.PlainRug, themes.Bones);
        Finds($"{copy} restyles {themes.PlainRug.FormKey}, which is no piece of a family of the castle's decoration");
    }

    [Fact]
    public void Banner_posts_without_banners()
    {
        themes.RemoveKey("Hunters", $"restyle:Dragon:{themes.Banner.FormKey}");
        Finds("theme Hunters shows the banner posts of ThroneRoom without banners");
    }

    [Fact]
    public void Banners_without_their_posts()
    {
        Fill(themes.Court.Carries, themes.RugsRed.FormKey, themes.RugsCommon.FormKey, themes.BannersBuilt.FormKey);
        Finds("theme Imperial shows banners in ThroneRoom without their posts");
    }

    // ---- 7. Replaces

    [Fact]
    public void A_replaced_entry_that_is_no_fixture()
    {
        Add(themes.Dragon.Replaces, themes.RugsBuilt.FormKey);
        Finds("Hunters.Dragon replaces BSC_Layer_Carpets_Built_ThroneRoom, which is not a fixture marker");
    }

    [Fact]
    public void A_fixture_that_starts_off()
    {
        Disable(themes.NaveBuilt);
        Finds("the fixture BSC_Fixture_Built_ThroneNave does not start on");
    }

    [Fact]
    public void A_fixture_that_the_controller_does_not_know()
    {
        Fill(themes.Fixtures, themes.ThroneLights.FormKey);
        Finds("the fixture BSC_Fixture_Built_ThroneNave is missing from the controller's Fixtures");
    }

    // ---- 8. Relight

    [Fact]
    public void A_relit_light_away_from_its_original()
    {
        themes.DragonTorch.Placement.Position += new P3Float(0, 0, 5);
        Finds($"{themes.DragonTorch} does not stand exactly where {themes.Torch}, the light it replaces, stands");
    }

    [Fact]
    public void A_light_relit_twice_in_a_theme()
    {
        themes.Copy(themes.HallRug, KeyFiles.Relight, themes.Torch, themes.WarmLight);
        Finds($"theme Hunters relights {themes.Torch.FormKey} 2 times");
    }

    [Fact]
    public void A_light_relit_in_two_themes_is_sound()
    {
        themes.Copy(themes.Court, KeyFiles.Relight, themes.Torch, themes.WarmLight);
        FindsNothingAbout("relights");
    }

    [Fact]
    public void A_light_left_dark()
    {
        var lamp = themes.Lazz(themes.Torch.Base.FormKey, MiniThemeAudit.Throne + new P3Float(-200, 0, 200), themes.ThroneLights);
        Finds($"Hunters.Dragon replaces BSC_Lights_ThroneRoom but leaves {lamp} dark: no copy of it");
    }

    [Fact]
    public void A_relit_light_that_casts_shadows()
    {
        themes.DragonTorch.Base.SetTo(themes.ShadowLight);
        Finds($"{themes.DragonTorch} casts shadows: ShadowLight must not");
    }

    [Fact]
    public void A_relight_of_a_light_that_does_not_exist()
    {
        var gone = new PlacedObject(new FormKey(themes.Torch.FormKey.ModKey, 0x000AFF), SkyrimRelease.SkyrimSE) { Placement = new Placement { Position = themes.Torch.Placement.Position } };
        var copy = themes.Copy(themes.Dragon, KeyFiles.Relight, gone, themes.WarmLight);
        Finds($"{copy} relights {gone.FormKey}, which does not exist");
    }

    // ---- 9. Controller lists

    [Fact]
    public void A_marker_that_the_controller_does_not_apply()
    {
        themes.Markers.Items.RemoveAll(i => i.FormKey == themes.Dragon.Marker.FormKey);
        Finds("the controller's Markers lacks BSC_ThemeHuntersDragonMarker");
    }

    [Fact]
    public void An_idle_layer_among_the_markers()
    {
        Add(themes.Markers, themes.BooksIdle.FormKey);
        Finds("the controller's Markers holds BSC_Layer_Books_Common_ThroneRoom, which does not belong there");
        Finds("BSC_Layer_Books_Common_ThroneRoom is both in the controller's Markers and in its IdleLayers");
    }

    [Fact]
    public void A_layer_among_the_fixtures()
    {
        Add(themes.Fixtures, themes.RugsBuilt.FormKey);
        Finds("the controller's Fixtures holds BSC_Layer_Carpets_Built_ThroneRoom, which does not belong there");
    }

    [Fact]
    public void An_idle_layer_left_out()
    {
        themes.Idle.Items.Clear();
        Finds("the controller's IdleLayers lacks BSC_Layer_Books_Common_ThroneRoom");
        Finds("BSC_Layer_Books_Common_ThroneRoom is neither in the controller's Markers nor in its IdleLayers");
    }

    [Fact]
    public void A_carried_layer_among_the_idle()
    {
        Add(themes.Idle, themes.RugsBuilt.FormKey);
        Finds("the controller's IdleLayers holds BSC_Layer_Carpets_Built_ThroneRoom, which does not belong there");
    }

    [Fact]
    public void A_marker_on_at_the_start_that_the_controller_thinks_off()
    {
        themes.StartsOn.Items.RemoveAll(i => i.FormKey == themes.NaveBuilt.FormKey);
        Finds("the controller's StartsOn lacks BSC_Fixture_Built_ThroneNave");
    }

    [Fact]
    public void A_marker_off_at_the_start_that_the_controller_thinks_on()
    {
        Add(themes.StartsOn, themes.Imperial.Set.FormKey);
        Finds("the controller's StartsOn holds BSC_ThemeImperialShowroomMarker, which does not belong there");
    }

    // ---- 10. Bare castle

    [Fact]
    public void A_piece_of_the_castle_that_no_layer_holds()
    {
        themes.Remove(themes.Ours(themes.PlainRug));
        Finds($"{themes.PlainRug} (Carpets of ThroneRoom) shows in a new game: it follows no marker");
    }

    [Fact]
    public void A_layer_on_from_the_start()
    {
        Enable(themes.RugsBuilt);
        Finds("BSC_Layer_Carpets_Built_ThroneRoom is on in a new game");
        Finds($"{themes.Rug} (Carpets of ThroneRoom) shows in a new game: BSC_Layer_Carpets_Built_ThroneRoom is on");
    }

    [Fact]
    public void A_piece_that_shows_once_the_controller_runs()
    {
        Follow(themes.Ours(themes.Rug), themes.Hunters.Set);
        Disable(themes.Hunters.Set);
        Finds($"{themes.Rug} (Carpets of ThroneRoom) shows in the bare castle: BSC_ThemeHuntersShowroomMarker is on");
    }

    [Fact]
    public void A_piece_that_the_rooms_show_and_hide()
    {
        Follow(themes.Ours(themes.PlainRug), themes.Castle.SectionMarker);
        FindsNothingAbout("shows in");
    }

    [Fact]
    public void A_piece_that_the_rooms_move_and_leave_free()
    {
        themes.Ours(themes.PlainRug).EnableParent = null;
        FindsNothingAbout("shows in");
    }

    [Fact]
    public void Heraldry_of_the_armory_alcoves_left_free()
    {
        themes.AlcoveBanner.EnableParent = null;
        Finds($"{themes.AlcoveBanner} (Heraldry of ThroneRoom) shows in a new game: it follows no marker");
    }

    /// A gem under a layer would wait for a theme that shows that layer: in the bare castle and in every other theme, the player cannot take it.
    [Fact]
    public void An_item_the_player_takes_hidden_with_a_layer()
    {
        var gem = new FormKey(themes.Game.ModKey, 0x000EF0);
        themes.Game.MiscItems.Add(new MiscItem(gem, SkyrimRelease.SkyrimSE) { EditorID = "GemRuby" });
        var placed = themes.Lazz(gem, MiniThemeAudit.Throne + new P3Float(0, -300, 80), themes.RugsBuilt);
        Assert.Contains(themes.Problems(), p => p.Contains(placed.FormKey.ToString()) && p.Contains("follows BSC_Layer_Carpets_Built_ThroneRoom, but the player takes it"));
    }

    [Fact]
    public void A_rug_of_the_works_stays_neutral()
    {
        Assert.Null(themes.WorksRug.EnableParent);
        FindsNothingAbout(themes.WorksRug.FormKey.ToString());
    }

    [Fact]
    public void A_piece_of_our_rooms_from_before_the_works()
    {
        var rug = themes.Place(themes.Castle.Hall, new FormKey(themes.Main.ModKey, 0x000E00), themes.Rug.Base.FormKey, MiniCastle.Here);
        Finds($"{rug} (Carpets of CollectionHall) shows in a new game: it follows no marker");
    }

    // ---- 11. Showroom

    [Fact]
    public void The_first_catalogue_hidden_at_the_start()
    {
        Disable(themes.Hunters.Set);
        Finds("the showroom set of theme Hunters starts off");
    }

    [Fact]
    public void Another_catalogue_shown_at_the_start()
    {
        Enable(themes.Imperial.Set);
        Finds("the showroom set of theme Imperial starts on");
    }

    [Fact]
    public void A_catalogue_that_does_not_exist()
    {
        themes.Remove(themes.Imperial.Set);
        var problems = themes.Problems();
        Assert.Contains(problems, p => p.Contains("the showroom set of theme Imperial does not exist"));
        Assert.DoesNotContain(problems, p => p.Contains("stopped"));
    }

    [Fact]
    public void An_element_without_its_ledger()
    {
        themes.Dragon.Ledger.VirtualMachineAdapter = null;
        Finds("Hunters.Dragon has 0 ledgers, not one");
    }

    [Fact]
    public void An_element_with_two_ledgers()
    {
        themes.Dragon.Sample.VirtualMachineAdapter = themes.Dragon.Ledger.VirtualMachineAdapter.DeepCopy();
        Finds("Hunters.Dragon has 2 ledgers, not one");
    }

    [Fact]
    public void A_ledger_out_of_its_catalogue()
    {
        Follow(themes.Dragon.Ledger, themes.Imperial.Set);
        Finds($"the ledger {themes.Dragon.Ledger} of Hunters.Dragon does not follow the showroom set of theme Hunters");
    }

    [Fact]
    public void A_ledger_named_after_something_else()
    {
        themes.Main.Activators[themes.Dragon.Ledger.Base.FormKey].Name = "Dragon";
        Finds($"the ledger {themes.Dragon.Ledger} is named \"Dragon\", not after Hunters.Dragon, \"The hanging dragon\"");
    }

    [Fact]
    public void A_ledger_away_from_the_stand_of_its_rank()
    {
        themes.Court.Ledger.Placement.Position += new P3Float(0, 100, 0);
        Finds("the ledgers of element 1 of the themes do not stand on one stand");
    }

    [Fact]
    public void Two_ranks_on_one_stand()
    {
        themes.Dragon.Ledger.Placement.Position = themes.HallRug.Ledger.Placement.Position;
        themes.Senate.Ledger.Placement.Position = themes.Court.Ledger.Placement.Position;
        Finds("elements 1 and 2 have their ledgers on the same stand");
    }

    [Fact]
    public void A_sample_that_follows_something_else()
    {
        Follow(themes.Dragon.Sample, themes.Court.Marker);
        Finds($"{themes.Dragon.Sample}, of theme Hunters in the showroom, follows BSC_ThemeImperialCourtMarker rather than its showroom set or an element of the theme");
    }

    [Fact]
    public void A_showroom_without_its_controller()
    {
        themes.Glazier.VirtualMachineAdapter = null;
        Finds("0 references carry BSC_Showroom, not one");
    }

    [Fact]
    public void A_controller_of_the_showroom_that_its_script_does_not_find()
    {
        themes.Remove(themes.Glazier);
        var moved = themes.Place(themes.Showroom, new FormKey(themes.Main.ModKey, PileWriter.ControllerId + 1), PluginBuilder.Marker, themes.Glazier.Placement.Position);
        moved.VirtualMachineAdapter = themes.Glazier.VirtualMachineAdapter.DeepCopy();
        Finds($"BSC_Showroom.Get looks for another reference than {moved}");
    }

    [Fact]
    public void A_controller_of_the_showroom_that_can_be_hidden()
    {
        Follow(themes.Glazier, themes.Hunters.Set);
        Finds($"{themes.Glazier} must be persistent, always enabled and in the showroom");
    }

    [Fact]
    public void A_stand_without_a_spot_for_the_sign_of_a_trial()
    {
        themes.Spots.Items.RemoveAt(1);
        Finds("the sign of a trial has 1 spots in the showroom for 2 stands");
    }

    [Fact]
    public void A_sign_of_a_trial_that_is_always_there()
    {
        themes.TrialSign.MajorRecordFlagsRaw = 0x400;
        Finds("the sign of a trial must be a persistent reference of the showroom that starts disabled");
    }

    [Fact]
    public void A_theme_without_a_list_of_its_glass()
    {
        themes.Casts.Items.RemoveAt(1);
        Finds("the controller of the showroom lists the glass of 1 themes, not of 2");
    }

    [Fact]
    public void An_element_without_its_glass_marker()
    {
        themes.List(themes.Casts.Items[0].FormKey).Items.RemoveAt(1);
        Finds("theme Hunters has 1 glass markers for 2 elements");
    }

    [Fact]
    public void Two_elements_with_one_glass_marker()
    {
        var list = themes.List(themes.Casts.Items[0].FormKey);
        Fill(list, themes.Dragon.GlassMarker.FormKey, themes.Dragon.GlassMarker.FormKey);
        Finds("two elements of theme Hunters share the glass marker BSC_ThemeHuntersDragonGlassMarker");
    }

    /// <summary>The glass of the three themes stands on the same stands: all of it starts off.</summary>
    [Fact]
    public void A_glass_marker_that_starts_on()
    {
        themes.Dragon.GlassMarker.MajorRecordFlagsRaw = 0x400;
        Finds("the glass marker BSC_ThemeHuntersDragonGlassMarker of theme Hunters must be a persistent reference of the showroom that starts disabled");
    }

    [Fact]
    public void A_glass_marker_that_the_controller_of_the_themes_applies()
    {
        Add(themes.Markers, themes.Dragon.GlassMarker.FormKey);
        Finds("the glass marker BSC_ThemeHuntersDragonGlassMarker of theme Hunters must be a persistent reference");
    }

    [Fact]
    public void A_piece_of_glass_that_stays_stone()
    {
        themes.Dragon.Glass[1].VirtualMachineAdapter = null;
        Finds($"{themes.Dragon.Glass[1]} would stay stone");
    }

    [Fact]
    public void A_piece_of_glass_in_its_own_colours()
    {
        themes.Dragon.Glass[1].Base.SetTo(themes.Bones);
        Finds($"{themes.Dragon.Glass[1]} does not wear BSC_CastStone from end to end");
    }

    [Fact]
    public void A_piece_of_glass_without_its_real_piece()
    {
        themes.Dragon.Glass[1].Placement.Position += new P3Float(0, 5, 0);
        Finds($"{themes.Dragon.Glass[1]} is glass of nothing");
    }

    [Fact]
    public void A_poor_stand()
    {
        foreach (var piece in themes.Dragon.Glass.Skip(1)) themes.Remove(piece);
        Finds("the stand of Hunters.Dragon looks empty: 4 pieces and 1 of glass");
    }

    [Fact]
    public void A_platform_with_a_ceiling_and_nothing_under_it()
    {
        var ledger = themes.Dragon.Ledger.Placement.Position;
        var platform = new Static(themes.ThemeId("Hunters", "stat:Platform"), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Static_Platform", Model = new Model { File = StandChecks.DaisModel } };
        themes.Main.Statics.Add(platform);
        themes.Place(themes.Showroom, themes.ThemeId("Hunters", "platform"), platform.FormKey, new(ledger.X, ledger.Y, 0)).EnableParent = PluginBuilder.Follow(themes.Hunters.Set.FormKey);
        themes.BonesCast.ObjectBounds = PluginBuilder.Bounds(-5, -5, -10, 5, 5, 0);
        void Hang(float height) { foreach (var piece in themes.Dragon.Pile.Concat(themes.Dragon.Glass)) piece.Placement.Position = new(piece.Placement.Position.X, piece.Placement.Position.Y, height); }

        Hang(PileMaker.EyeLevel + 9);
        Assert.DoesNotContain(themes.Problems(), p => p.Contains("looks empty"));
        Hang(PileMaker.EyeLevel + 11);
        Finds("the platform of Hunters.Dragon looks empty: all of its glass hangs more than 150 above it");
    }

    [Fact]
    public void A_piece_of_glass_that_shows_when_its_marker_is_off()
    {
        themes.Dragon.Glass[1].EnableParent.Flags |= EnableParent.Flag.SetEnableStateToOppositeOfParent;
        Finds($"{themes.Dragon.Glass[1]} hides when the glass of its stand shows");
    }

    [Fact]
    public void A_piece_on_a_stand_that_the_player_could_use()
    {
        themes.Dragon.Pile[2].Base.SetTo(themes.Chair);
        Finds($"{themes.Dragon.Pile[2]} is on the stand of Hunters.Dragon but its base is no static, light or tree");
    }

    [Fact]
    public void Too_much_glass()
    {
        for (int i = 0; i <= StandChecks.MostGlass; i++) More(themes.Dragon.Glass[0], $"showroom:Dragon:more:{i}");
        Finds($"theme Hunters has {StandChecks.MostGlass + 9} pieces of glass in the showroom, more than {StandChecks.MostGlass}");
    }

    [Fact]
    public void Too_many_references_and_lights_in_the_showroom()
    {
        for (int i = 0; i <= StandChecks.MostLights; i++) More(themes.Dragon.Pile[0], $"showroom:Dragon:light:{i}").Base.SetTo(themes.WarmLight);
        Finds($"theme Hunters has {StandChecks.MostLights + 1} lights in the showroom, more than {StandChecks.MostLights}");
        for (int i = 0; i < StandChecks.MostReferences; i++) More(themes.Dragon.Pile[0], $"showroom:Dragon:more:{i}");
        Finds("references in the showroom, more than 600");
    }

    PlacedObject More(PlacedObject piece, string key)
    {
        var more = themes.Place(themes.Showroom, themes.ThemeId("Hunters", key), piece.Base.FormKey, piece.Placement.Position);
        more.EnableParent = piece.EnableParent.DeepCopy();
        more.VirtualMachineAdapter = piece.VirtualMachineAdapter?.DeepCopy();
        return more;
    }

    // ---- 12. Selector

    [Fact]
    public void No_lectern_to_choose_the_theme()
    {
        themes.Selector.VirtualMachineAdapter = null;
        Finds("0 references carry BSC_ThemeSelector");
    }

    [Fact]
    public void A_lectern_that_comes_and_goes()
    {
        Follow(themes.Selector, themes.Hunters.Set);
        Finds($"the theme selector {themes.Selector} follows BSC_ThemeHuntersShowroomMarker: it must always be there");
    }

    [Fact]
    public void A_selector_menu_without_a_button_per_theme()
    {
        themes.Main.Messages.Single(m => m.EditorID == "BSC_ThemeSelectorMenu").MenuButtons.RemoveAt(2);
        Finds("the menu of the theme selector needs 3 buttons, a title per theme then Leave, and 2 %.0f");
    }

    [Fact]
    public void A_selector_menu_that_does_not_count_the_elements()
    {
        themes.Main.Messages.Single(m => m.EditorID == "BSC_ThemeSelectorMenu").Description = "Which theme?";
        Finds("the menu of the theme selector needs 3 buttons");
    }

    // ---- 13. Blocks

    [Fact]
    public void A_record_past_every_block()
    {
        var stray = themes.Place(themes.KeepOverride, new FormKey(themes.Main.ModKey, FormKeyStore.ThemesEnd), themes.Bones, MiniThemeAudit.Throne);
        Finds($"{stray} lies outside every block of FormIDs");
    }

    [Fact]
    public void A_record_among_the_looked_up_that_no_script_looks_up()
    {
        var stray = new GlobalShort(new FormKey(themes.Main.ModKey, Themes.ControllerId + 0xFFF), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Stray" };
        themes.Main.Globals.Add(stray);
        Finds($"{stray} lies among the FormIDs that scripts look up, from 0F0000, but no script looks it up");
    }

    [Fact]
    public void A_next_FormID_inside_the_blocks_of_the_themes()
    {
        themes.Main.ModHeader.Stats.NextFormID = 0x030000;
        Finds("the plugin's next FormID is 030000, below 048000");
    }

    [Fact]
    public void A_next_FormID_already_given()
    {
        themes.Place(themes.KeepOverride, new FormKey(themes.Main.ModKey, FormKeyStore.ThemesEnd), themes.Bones, MiniThemeAudit.Throne);
        Finds("the plugin's next FormID is 048000, not past 048000");
    }

    /// What Mutagen gives a plugin built from its text, which keeps no next FormID: the record after the controller.
    [Fact]
    public void A_next_FormID_among_the_looked_up_ones()
    {
        themes.Main.ModHeader.Stats.NextFormID = themes.Controller.FormKey.ID + 1;
        Finds($"the plugin's next FormID is {themes.Controller.FormKey.ID + 1:X6}, among the FormIDs that scripts look up, from 0F0000");
    }

    [Fact]
    public void The_looked_up_FormIDs_stay_above_the_next_one()
    {
        Assert.True(themes.Controller.FormKey.ID > themes.Main.ModHeader.Stats.NextFormID);
        FindsNothingAbout("next FormID");
    }

    [Fact]
    public void A_key_of_the_main_file_in_a_theme_block()
    {
        themes.AddMainKey("stray", 0x030500);
        Finds("stray, a key of the main file, has 030500: past the main block");
    }

    [Fact]
    public void A_key_of_a_theme_in_the_main_file()
    {
        themes.AddMainKey("theme:Hunters:stray", 0x020500);
        Finds("theme:Hunters:stray is in the main file of FormIDs, not in the file of its theme");
    }

    [Fact]
    public void A_key_of_a_theme_outside_its_block()
    {
        themes.AddKey("Hunters", "stray", 0x038100);
        Finds("theme:Hunters:stray has 038100, outside the block of theme Hunters");
    }

    [Fact]
    public void A_key_of_a_theme_without_its_prefix()
    {
        themes.AddRawKey("Hunters", "stray", 0x030F00);
        Finds("stray is in the file of theme Hunters without its prefix");
    }

    [Fact]
    public void A_file_of_FormIDs_for_a_theme_the_plugin_lacks()
    {
        themes.AddKey("Dwemer", "theme", 0x040000);
        Finds("formkeys/Dwemer.json holds the FormIDs of a theme that the plugin does not have");
    }

    [Fact]
    public void A_record_in_a_theme_block_that_the_works_did_not_make()
    {
        themes.RemoveKey("Hunters", "piece:Dragon:bones");
        Finds($"{themes.Dragon.Piece} lies in the block of theme Hunters without a key in its file of FormIDs");
    }

    [Fact]
    public void Without_the_files_of_FormIDs_their_checks_are_only_noted()
    {
        var report = Audit.Run(themes.Set(withKeys: false), MiniCastle.Sorted, MiniThemeAudit.Rules);
        Assert.Empty(report.Problems);
        Assert.Contains("FormID blocks: no FormID files given, so the keys are not checked", report.Notes);
        Assert.Contains("decoration themes: no FormID files given, so the restyle and relight copies are not checked", report.Notes);
    }

    [Fact]
    public void Keys_are_read_from_the_main_file_and_the_folder_beside_it()
    {
        string folder = Directory.CreateTempSubdirectory("bsc-keys-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "formkeys.json"), "{ \"works\": 131902 }");
            Directory.CreateDirectory(Path.Combine(folder, KeyFiles.Folder));
            File.WriteAllText(Path.Combine(folder, KeyFiles.Folder, "Hunters.json"), $"{{ \"theme:Hunters:relight:Dragon:000A07:SkystoneCastle.esp\": {0x030010} }}");
            var keys = KeyFiles.Load(Path.Combine(folder, "formkeys.json"));
            Assert.Equal(131902u, keys.Main["works"]);
            Assert.Equal(new KeyFiles.Copy("Hunters", "Dragon", KeyFiles.Relight, 0x030010, FormKey.Factory("000A07:SkystoneCastle.esp")), Assert.Single(keys.Copies(KeyFiles.Relight)));
            Assert.Equal("works", keys.Names[131902]);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // ---- 14. Orphans

    [Fact]
    public void A_reference_of_a_theme_that_belongs_to_nothing()
    {
        var stray = themes.Place(themes.KeepOverride, themes.ThemeId("Hunters", "stray"), themes.Bones, MiniThemeAudit.Throne);
        Finds($"{stray} lies in the block of theme Hunters but is neither its reference, an element, one of its markers, nor a piece that follows them");
    }

    [Fact]
    public void A_reference_in_the_block_of_a_theme_the_plugin_lacks()
    {
        var stray = themes.Place(themes.KeepOverride, new FormKey(themes.Main.ModKey, FormKeyStore.BlockOf(3).First), themes.Bones, MiniThemeAudit.Throne);
        Finds($"{stray} lies in the block of theme 3, which the plugin does not have");
    }

    // ---- 15. Menu

    [Fact]
    public void A_page_of_the_menu_that_is_not_the_title_of_its_theme() =>
        Assert.Contains(WithMenu(text => text.Replace("\"Imperial Court\"", "\"Court\"")),
            p => p.Contains("BSC_ConfigMenu.Theme2Page is \"Court\", not the title of theme Imperial, \"Imperial Court\""));

    [Fact]
    public void A_menu_without_the_page_of_a_theme() =>
        Assert.Contains(WithMenu(text => string.Join("\r\n", text.Split("\r\n").Where(l => !l.Contains("Theme1Page =")))),
            p => p.Contains("BSC_ConfigMenu.Theme1Page is missing, not the title of theme Hunters"));

    IReadOnlyList<string> WithMenu(Func<string, string> change)
    {
        var folder = Directory.CreateTempSubdirectory("bsc-scripts-").FullName;
        try
        {
            foreach (var file in Directory.GetFiles(MiniThemeScripts.Folder, "*.psc")) File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            string menu = Path.Combine(folder, ThemeChecks.ConfigScript + ".psc");
            File.WriteAllText(menu, change(File.ReadAllText(menu).ReplaceLineEndings("\r\n")));
            return themes.Problems(folder);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // ---- 16. Purchases

    [Fact]
    public void The_elements_are_purchases() => Assert.Contains("7 purchases", themes.Run().Notes);

    [Fact]
    public void Another_offer_with_a_trial()
    {
        var offer = themes.Main.Messages.Single(m => m.EditorID == "BSC_OfferSectionCellar");
        offer.MenuButtons.Add(new MessageButton { Text = "Try it" });
        Finds($"{offer} does not fit BSC_Section");
    }

    [Fact]
    public void An_element_of_no_theme_is_still_a_purchase()
    {
        themes.Hunters.Elements.Items.RemoveAt(1);
        FindsNothingAbout("the quest does not list every purchase");
    }

    // ---- The walls dressed again

    [Fact]
    public void Walls_dressed_again_have_no_problem()
    {
        themes.DressFloor();
        Assert.True(themes.Problems().Count == 0, string.Join("\n", themes.Problems()));
    }

    [Fact]
    public void A_hidden_floor_without_a_copy()
    {
        var floor = themes.DressFloor();
        var second = themes.Lazz(floor.Original.Base.FormKey, MiniThemeAudit.Throne + new P3Float(256, 0, 0), floor.Marker);
        Finds($"Hunters.HallRug hides {themes.Ours(second)}, a wall of ThroneRoom, and shows no copy of it");
    }

    [Fact]
    public void A_copy_of_a_floor_that_stands_elsewhere()
    {
        themes.DressFloor().Copy.Placement.Position += new P3Float(0, 0, 8);
        Finds("a wall of ThroneRoom, and shows no copy of it");
    }

    [Fact]
    public void A_copy_of_a_floor_turned_or_scaled_otherwise()
    {
        var floor = themes.DressFloor();
        floor.Copy.Placement.Rotation = new P3Float(0, 0, 1.57f);
        Finds("a wall of ThroneRoom, and shows no copy of it");
        floor.Copy.Placement.Rotation = default;
        floor.Copy.Scale = 1.1f;
        Finds("a wall of ThroneRoom, and shows no copy of it");
    }

    [Fact]
    public void A_copy_of_a_floor_that_never_shows()
    {
        Disable(themes.DressFloor().Copy);
        Finds("a wall of ThroneRoom, and shows no copy of it");
    }

    /// <summary>The bare floor has its witness on the same spot: two copies would pass, three do not.</summary>
    [Fact]
    public void A_floor_copied_more_often_than_it_stands()
    {
        var floor = themes.DressFloor();
        Assert.DoesNotContain(themes.Problems(), p => p.Contains("copies of one wall"));
        foreach (uint id in new uint[] { 0x030F00, 0x030F01 })
        {
            var more = floor.Copy.Duplicate(new FormKey(themes.Main.ModKey, id));
            themes.KeepOverride.Temporary.Add(more);
        }
        Finds("shows 3 copies of one wall of ThroneRoom");
    }

    [Fact]
    public void A_floor_hidden_and_its_copy_not_carried()
    {
        themes.DressFloor();
        themes.HallRug.Carries.Items.RemoveAt(themes.HallRug.Carries.Items.Count - 1);
        Finds("a wall of ThroneRoom, and shows no copy of it");
        Finds("BSC_ThemeShell_Hunters_ThroneRoom is carried by no element");
    }

    [Fact]
    public void Walls_shown_over_those_of_the_castle()
    {
        themes.DressFloor();
        themes.HallRug.Replaces.Items.RemoveAt(themes.HallRug.Replaces.Items.Count - 1);
        Finds("Hunters.HallRug shows walls in ThroneRoom without replacing Shell@ThroneRoom");
    }

    [Fact]
    public void Two_elements_that_dress_the_same_walls()
    {
        var floor = themes.DressFloor();
        Add(themes.Dragon.Replaces, floor.Marker.FormKey);
        Finds("theme Hunters dresses the walls of ThroneRoom twice: Hunters.HallRug and Hunters.Dragon");
    }

    [Fact]
    public void The_walls_of_another_theme()
    {
        var floor = themes.DressFloor();
        Add(themes.Court.Carries, floor.CopyMarker.FormKey);
        Finds("Imperial.Court carries BSC_ThemeShell_Hunters_ThroneRoom, the walls of another theme");
    }

    [Fact]
    public void Walls_that_the_controller_does_not_wait_for()
    {
        themes.DressFloor();
        themes.ShellMarkers.Items.RemoveAt(1);
        Finds("BSC_ThemeShells.Markers lacks BSC_ThemeShell_Hunters_ThroneRoom");
        Finds("BSC_ThemeShells has 1 markers and 2 lists of witnesses");
    }

    [Fact]
    public void A_witness_that_is_not_persistent()
    {
        themes.DressFloor().Copy.MajorRecordFlagsRaw &= ~0x400;
        Finds("of BSC_ThemeShell_Hunters_ThroneRoom is not a persistent piece that follows it");
    }

    [Fact]
    public void Shells_that_their_script_would_not_find()
    {
        themes.Shells.VirtualMachineAdapter = null;
        Finds("0 references carry BSC_ThemeShells");
    }

    // ---- What an element hides of the bare castle

    [Fact]
    public void A_thing_hidden_alone_has_no_problem()
    {
        themes.HideThing();
        Assert.True(themes.Problems().Count == 0, string.Join("\n", themes.Problems()));
    }

    [Fact]
    public void A_hidden_thing_that_somebody_uses()
    {
        themes.HideThing(themes.Chair);
        Finds("its base is no static, light or sound: somebody uses it");
    }

    /// <summary>A model that also makes walls may go only where nobody walks.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(-400, false)]
    public void A_hidden_floor_that_people_walk_on(float height, bool isWalked)
    {
        var floor = new Static(new FormKey(themes.Game.ModKey, 0x000A15), SkyrimRelease.SkyrimSE)
        {
            Model = new Model { File = @"Lazz\Castle\LA_Ceiling01SS.nif" }, ObjectBounds = PluginBuilder.Bounds(-100, -100, -10, 100, 100, 0),
        };
        themes.Game.Statics.Add(floor);
        WalkOver(themes.HideThing(floor.FormKey).Thing, height);
        Assert.Equal(isWalked, themes.Problems().Any(p => p.Contains("goes with a theme, but people walk on it")));
    }

    /// <summary>A model that makes no walls: only those who stand on it count, not those who walk around it.</summary>
    [Theory]
    [InlineData(20, true)]
    [InlineData(0, false)]
    public void A_hidden_platform_that_people_stand_on(float height, bool isStoodOn)
    {
        var platform = new MoveableStatic(new FormKey(themes.Game.ModKey, 0x000A16), SkyrimRelease.SkyrimSE)
        {
            Model = new Model { File = @"Clutter\Platform.nif" }, ObjectBounds = PluginBuilder.Bounds(-200, -200, 0, 200, 200, 20),
        };
        themes.Game.MoveableStatics.Add(platform);
        WalkOver(themes.HideThing(platform.FormKey).Thing, height);
        Assert.Equal(isStoodOn, themes.Problems().Any(p => p.Contains("goes with a theme, but people stand on it")));
    }

    void WalkOver(PlacedObject thing, float height)
    {
        var data = new NavigationMeshData();
        foreach (var corner in new P3Float[] { new(-50, -50, height), new(50, -50, height), new(0, 50, height) }) data.Vertices.Add(thing.Placement.Position + corner);
        data.Triangles.Add(new NavmeshTriangle { Vertices = new P3Int16(0, 1, 2) });
        themes.KeepOverride.NavigationMeshes.Add(new NavigationMesh(new FormKey(themes.Main.ModKey, 0x02F800), SkyrimRelease.SkyrimSE) { Data = data });
    }

    [Fact]
    public void A_hidden_thing_that_nothing_hides()
    {
        var hidden = themes.HideThing();
        themes.HallRug.Replaces.Items.RemoveAt(themes.HallRug.Replaces.Items.Count - 1);
        Finds($"{hidden.Marker.EditorID} is replaced by no element");
    }

    [Fact]
    public void Two_things_that_go_with_the_marker_of_one()
    {
        var hidden = themes.HideThing();
        themes.Lazz(hidden.Thing.Base.FormKey, MiniThemeAudit.Throne + new P3Float(-900, 100, 0), hidden.Marker);
        Finds($"{hidden.Marker.EditorID} has 2 followers, not the one thing it hides");
    }

    [Fact]
    public void A_hidden_thing_that_a_reference_names()
    {
        var hidden = themes.HideThing();
        themes.WorksRug.LinkedReferences.Add(new LinkedReferences { Reference = hidden.Thing.FormKey.ToLink<IPlacedGetter>() });
        Finds("goes with a theme, but something looks for it");
    }

    [Fact]
    public void A_hidden_thing_that_the_game_keeps_in_mind()
    {
        themes.HideThing().Thing.MajorRecordFlagsRaw |= 0x400;
        Finds("goes with a theme, but something looks for it");
    }

    [Fact]
    public void A_zone_that_the_script_would_not_pair()
    {
        themes.DressFloor();
        themes.ShellZones.Items.RemoveAt(1);
        Finds("BSC_ThemeShells.Zones does not give the castle's own walls");
    }

    // ---- The walls outside

    [Fact]
    public void Walls_outside_dressed_again_have_no_problem()
    {
        themes.DressOutside();
        Assert.True(themes.Problems().Count == 0, string.Join("\n", themes.Problems()));
    }

    [Fact]
    public void A_copy_of_a_tower_that_nobody_sees_from_the_road()
    {
        themes.DressOutside().Tower.Copy.MajorRecordFlagsRaw &= ~Exterior.FullLod;
        Finds("is not seen from as far as");
    }

    [Fact]
    public void A_copy_drawn_from_afar_whose_original_is_not()
    {
        themes.DressOutside().Court.Copy.MajorRecordFlagsRaw |= Exterior.FullLod;
        Finds("is not seen from as far as");
    }

    /// <summary>As the castle has some: two walls on one spot, of which one is drawn from afar.</summary>
    [Fact]
    public void A_wall_that_stands_twice_needs_a_copy_seen_like_each()
    {
        var tower = themes.DressOutside().Tower;
        var world = themes.Main.Worldspaces.Single().TopCell;
        var near = tower.Wall.Duplicate(new FormKey(tower.Wall.FormKey.ModKey, 0x0FFF00));
        var nearCopy = tower.Copy.Duplicate(new FormKey(themes.Main.ModKey, 0x030F02));
        near.MajorRecordFlagsRaw &= ~Exterior.FullLod;
        nearCopy.MajorRecordFlagsRaw &= ~Exterior.FullLod;
        world.Persistent.Add(near);
        world.Persistent.Add(nearCopy);
        Assert.DoesNotContain(themes.Problems(), p => p.Contains("is not seen from as far as"));
        nearCopy.MajorRecordFlagsRaw |= Exterior.FullLod;
        Finds("is not seen from as far as");
    }

    [Fact]
    public void Half_of_the_outside_dressed_again()
    {
        var court = themes.DressOutside().Court;
        themes.HallRug.Carries.Items.RemoveAll(i => i.FormKey == court.CopyMarker.FormKey);
        themes.HallRug.Replaces.Items.RemoveAll(i => i.FormKey == court.Marker.FormKey);
        Finds("Hunters.HallRug dresses the walls of Skyline and not of Courtyard");
    }

    [Fact]
    public void A_door_that_would_go_with_the_walls()
    {
        themes.DressOutside().Tower.Wall.TeleportDestination = new TeleportDestination();
        Finds("is no mere wall");
    }

    /// <summary>In the castle's own plugin or in ours: a button that opens a wall, a list that a script reads.</summary>
    [Fact]
    public void A_wall_outside_that_something_looks_for()
    {
        var (tower, court) = themes.DressOutside();
        var link = new LinkedReferences();
        link.Reference.SetTo(tower.Wall.FormKey);
        court.Copy.LinkedReferences.Add(link);
        Finds($"names the wall {tower.Wall.FormKey}");
        court.Copy.LinkedReferences.Clear();
        Fill(themes.HallRug.Carries, court.Wall.FormKey);
        Finds($"names the wall {court.Wall.FormKey}");
    }

    [Fact]
    public void A_tower_that_the_controller_does_not_know()
    {
        var tower = themes.DressOutside().Tower;
        Fill(tower.Told, tower.Marker.FormKey);
        Finds("every wall of Skyline that is drawn from afar");
    }

    [Fact]
    public void A_cell_of_the_courtyard_without_a_witness()
    {
        var (tower, court) = themes.DressOutside();
        Fill(court.Told, tower.Wall.FormKey);
        Finds("0 witnesses for the 1 walls of Courtyard in the cell");
    }

    [Fact]
    public void Witnesses_that_do_not_go_one_by_one()
    {
        var (tower, court) = themes.DressOutside();
        Fill(tower.CopyTold, court.Copy.FormKey);
        Finds("the witnesses of BSC_ThemeShell_Hunters_Skyline do not go one by one with those of BSC_Shell_Skyline");
    }

    [Fact]
    public void Walls_outside_that_the_script_takes_for_a_room()
    {
        themes.DressOutside();
        themes.ShellsOutside.Items.RemoveAt(0);
        Finds("BSC_ThemeShells.Outside does not name the walls outside");
        MiniThemeAudit.Give(themes.Shells, "World", Exterior.PersistentCell);
        Finds("BSC_ThemeShells.World is not the world of the castle");
    }

    // ---- The air of the rooms

    [Fact]
    public void A_room_that_takes_its_fog_from_its_template()
    {
        themes.KeepOverride.Lighting.Inherits |= CellLighting.Inherit.FogColor;
        Finds("00Skystone takes its fog from its lighting template");
    }

    [Fact]
    public void A_room_under_the_sky()
    {
        themes.KeepOverride.Flags |= Cell.Flag.ShowSky;
        Finds("00Skystone shows the sky");
    }

    [Fact]
    public void A_room_that_forgets_its_fog_as_built()
    {
        themes.KeepOverride.Lighting.FogNearColor = System.Drawing.Color.FromArgb(0, 1, 2, 3);
        Finds("BSC_Air_00Skystone_Bare: FogColors is not what 00Skystone has as built");
    }

    [Theory]
    [InlineData("FogNear")]
    [InlineData("FogFar")]
    [InlineData("FogPower")]
    [InlineData("Template")]
    public void A_room_that_forgets_the_rest_of_its_air_as_built(string what)
    {
        var light = themes.KeepOverride.Lighting;
        switch (what)
        {
            case "FogNear": light.FogNear += 1; break;
            case "FogFar": light.FogFar += 1; break;
            case "FogPower": light.FogPower += 1; break;
            case "Template": themes.KeepOverride.LightingTemplate.SetTo(new FormKey(themes.Game.ModKey, 0x000A17)); break;
        }
        Finds($"BSC_Air_00Skystone_Bare: {what} is not what 00Skystone has as built");
    }

    [Fact]
    public void Two_airs_of_one_theme_for_a_room()
    {
        Add(themes.KeepAirs, themes.CourtAir.FormKey);
        Finds("theme Imperial gives 00Skystone 2 airs");
    }

    [Fact]
    public void A_room_without_its_air_as_built()
    {
        themes.KeepAirs.Items.RemoveAt(0);
        Finds("the airs of 00Skystone are not the room as built, then one per theme");
    }

    [Fact]
    public void An_air_without_a_script()
    {
        themes.CourtAir.VirtualMachineAdapter = null;
        Finds("the airs of 00Skystone hold BSC_Air_00Skystone_Imperial, which has no BSC_Air");
    }

    [Fact]
    public void An_air_of_no_element()
    {
        ((ScriptObjectProperty)themes.CourtAir.VirtualMachineAdapter.Scripts[0].Properties.Single(p => p.Name == "Element")).Object.SetTo(themes.KeepAir.FormKey);
        Finds("BSC_Air_00Skystone_Imperial belongs to no element of a theme");
    }

    [Fact]
    public void A_fog_of_one_colour()
    {
        ((ScriptIntListProperty)themes.CourtAir.VirtualMachineAdapter.Scripts[0].Properties.Single(p => p.Name == "FogColors")).Data.RemoveAt(0);
        Finds("does not have two colours of three parts");
    }

    [Fact]
    public void A_room_that_the_quest_does_not_know()
    {
        themes.Main.FormLists.Single(l => l.EditorID == "BSC_AirRooms").Items.Clear();
        Finds("is not in Rooms");
    }

    [Fact]
    public void No_quest_of_the_air()
    {
        themes.Main.Quests.Remove(new FormKey(themes.Main.ModKey, AirWriter.QuestId));
        Finds("0 quests carry BSC_Atmosphere, not one");
    }
}
