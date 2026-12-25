using System.Text.Json;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>What the works write for the show of a sorting, and one defect at a time that the audit must see.</summary>
public class SortShowAuditTests
{
    readonly MiniCastle castle = new();

    PlacedObject Marker => castle.Placed("BSC_ShowCart");
    PlacedObject Sword => castle.Placed("BSC_ShowCart_Sword");

    void Finds(string text) => Assert.Contains(castle.Problems(), p => p.Contains(text));

    [Fact]
    public void The_cart_has_its_show_and_the_places_that_are_not_there_have_none()
    {
        Assert.Equal(SortShowWriter.CartId, Marker.FormKey.ID);
        Assert.Contains(Marker, castle.Hall.Persistent);
        Assert.Equal(castle.SortChest.FormKey, MiniCastle.Property<ScriptObjectProperty>(Marker, "Source").Object.FormKey);
        Assert.Equal(6, MiniCastle.Property<ScriptObjectListProperty>(Marker, "Goods").Objects.Count);
        Assert.DoesNotContain(castle.Main.EnumerateMajorRecords<PlacedObject>(), p => p.EditorID is "BSC_ShowBookReturn" or "BSC_ShowCollectionHall" or "BSC_ShowDeepArmory");
        Assert.DoesNotContain(castle.Problems(), p => p.Contains("BSC_Show"));
    }

    /// <summary>The lid of the cart, heard from the cart. The script looks for it by number.</summary>
    [Fact]
    public void The_cart_closes_at_the_end()
    {
        var closing = castle.Main.SoundMarkers.Single(s => s.FormKey.ID == Marker.FormKey.ID + SortShowWriter.ToClosing);
        var heard = castle.Main.SoundDescriptors[closing.SoundDescriptor.FormKey];
        Assert.All(heard.SoundFiles, f => Assert.Contains("Crate_Close", f.GivenPath));
        Assert.Equal(2, heard.SoundFiles.Count);
        Assert.Equal(SortShowWriter.Around, heard.OutputModel.FormKey);
    }

    /// <summary>The registers and the book return share one sound: each has a number of its own, to be found by.</summary>
    [Fact]
    public void A_register_closes_like_a_book()
    {
        castle.Builder.Place(castle.Hall, "test:register", castle.Boards.Base.FormKey, MiniCastle.Here, default, editorId: "BSC_HallRegisterRef", persistent: true);
        castle.Builder.Place(castle.Hall, "test:armory", castle.Boards.Base.FormKey, MiniCastle.Here, default, editorId: "BSC_ArmoryRegisterRef", persistent: true);
        Assert.DoesNotContain(castle.Problems(), p => p.Contains("BSC_Show"));
        var closings = castle.Main.SoundMarkers.Where(s => s.FormKey.ID is SortShowWriter.CollectionHallId + SortShowWriter.ToClosing or SortShowWriter.DeepArmoryId + SortShowWriter.ToClosing).ToList();
        Assert.Equal(2, closings.Count);
        Assert.All(castle.Main.SoundDescriptors[closings.Select(s => s.SoundDescriptor.FormKey).Distinct().Single()].SoundFiles, f => Assert.Contains("Book_Close", f.GivenPath));
    }

    [Fact]
    public void A_show_that_ends_in_silence()
    {
        castle.Main.SoundMarkers.Remove(castle.Main.SoundMarkers.Single(s => s.EditorID == "BSC_ShowCart_Closing").FormKey);
        Finds("ends in silence: 0F0350 is no sound");
    }

    [Fact]
    public void A_closing_without_a_file()
    {
        castle.Main.SoundDescriptors.Single(s => s.EditorID == "BSC_ClosingLid").SoundFiles.Clear();
        Finds("has no file");
    }

    /// <summary>A register comes with a later version: its show follows without anything to change.</summary>
    [Fact]
    public void A_register_gets_its_show_once_it_is_there()
    {
        castle.Builder.Place(castle.Hall, "test:register", castle.Boards.Base.FormKey, MiniCastle.Here, default, editorId: "BSC_HallRegisterRef", persistent: true);
        Assert.DoesNotContain(castle.Problems(), p => p.Contains("BSC_Show") || p.Contains("BSC_HallRegisterRef"));
        Assert.Equal(SortShowWriter.CollectionHallId, castle.Placed("BSC_ShowCollectionHall").FormKey.ID);
    }

    [Fact]
    public void A_place_that_sorts_without_a_show()
    {
        castle.Hall.Persistent.Remove(Marker);
        Finds("BSC_SortChestRef sorts, and 0F0340 is no BSC_SortShow");
        Finds("is made for a show that does not have it");
    }

    [Fact]
    public void A_show_over_something_else()
    {
        MiniCastle.Give(Marker, "Source", castle.Boards.FormKey);
        Finds("does not stand over BSC_SortChestRef");
    }

    [Fact]
    public void A_show_in_another_room()
    {
        var marker = Marker;
        castle.Hall.Persistent.Remove(marker);
        castle.Library.Persistent.Add(marker);
        Finds("is not in the room of BSC_SortChestRef");
    }

    [Fact]
    public void Goods_that_hang_in_the_air()
    {
        Sword.MajorRecordFlagsRaw &= ~(int)PluginBuilder.DisabledFlag;
        Finds("hangs in the air from the start");
    }

    [Fact]
    public void Goods_that_may_collide()
    {
        castle.Main.Activators[Sword.Base.FormKey].Model.File = @"weapons\steel\steelsword.nif";
        Finds("may collide");
    }

    [Fact]
    public void Goods_that_can_be_used()
    {
        castle.Main.Activators[Sword.Base.FormKey].Name = "Sword";
        Finds("can be used");
    }

    [Fact]
    public void Goods_that_the_game_does_not_move()
    {
        Sword.Base.SetTo(PluginBuilder.Marker);
        Finds("is no activator");
    }

    [Fact]
    public void Goods_that_follow_something_else()
    {
        Sword.EnableParent = new();
        Sword.EnableParent.Reference.SetTo(castle.SectionMarker.FormKey);
        Finds("shows with something else");
    }

    [Fact]
    public void Goods_that_are_shown_twice_or_lack_a_noise()
    {
        var goods = MiniCastle.Property<ScriptObjectListProperty>(Marker, "Goods").Objects;
        goods.Add(goods[0].DeepCopy());
        Finds("is shown twice");
        Finds("has 6 noises for 7 goods");
    }

    [Fact]
    public void Goods_that_fly_off()
    {
        MiniCastle.Property<ScriptFloatProperty>(Marker, "Rise").Data = 900;
        Finds("they would fly off");
    }

    [Fact]
    public void Goods_that_start_far_away()
    {
        Sword.Placement.Position += new Noggog.P3Float(200, 0, 0);
        Finds("starts far from");
    }

    /// <summary>The recipes ask for no collision: left out, a recipe gets a box around it.</summary>
    [Fact]
    public void Every_model_of_a_show_is_built_without_collision()
    {
        var recipes = Directory.GetFiles(Path.Combine(Repository.Meshes, "Show"), "*.json");
        Assert.Equal(SortShowWriter.Places.SelectMany(p => p.Goods).Distinct().Order(), recipes.Select(Path.GetFileNameWithoutExtension).Order());
        foreach (string recipe in recipes)
        {
            using var text = JsonDocument.Parse(File.ReadAllText(recipe));
            Assert.Equal(0, text.RootElement.GetProperty("collision").GetArrayLength());
        }
    }

    [Fact]
    public void A_model_that_collides_is_refused()
    {
        castle.Builder.Place(castle.Hall, "test:return", castle.Boards.Base.FormKey, MiniCastle.Here, default, editorId: "BSC_Library_DropChest", persistent: true);
        Assert.Contains("collides", Assert.Throws<InvalidOperationException>(() => SortShowWriter.Write(castle.Builder, _ => new([], [default]), SortShowWriter.Places[1..2])).Message);
    }

    /// <summary>Numbers that a save and the other scripts know.</summary>
    [Fact]
    public void The_script_and_the_works_agree_on_the_numbers()
    {
        string script = File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_SortShow.psc")).ReplaceLineEndings("\n");
        foreach (var place in SortShowWriter.Places) Assert.Contains($"Int Function {place.Key}() Global\n\tReturn 0x{place.Id:X6}\n", script);
    }
}
