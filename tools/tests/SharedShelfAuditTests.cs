using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The bookcases of the library of the Crafting Wing: one storage, whichever the player opens.</summary>
public sealed class SharedShelfAuditTests
{
    const string Case = @"BSC\Containers\Case.nif";

    readonly MiniThemeAudit themed = new();
    readonly PlacedObject shelf;

    MiniCastle castle => themed.Castle;

    public SharedShelfAuditTests()
    {
        (castle.Bin.Name, castle.Bin.Model) = ("Books", new Model { File = Case });
        var bin = castle.Main.EnumerateMajorRecords<PlacedObject>().First(p => p.EditorID == castle.Bin.EditorID + "Ref");
        var look = castle.Builder.Activator("test:shelf", "BSC_TestShelf", "Books", "Open", Case, PluginBuilder.Bounds(-40, -15, 0, 40, 15, 200));
        shelf = castle.Builder.Place(castle.Hall, "test:shelf:ref", look, bin.Placement.Position + new P3Float(90, 0, 0), default, editorId: "BSC_TestShelfRef");
        shelf.VirtualMachineAdapter = Scripts.Attach("BSC_RegisterStand", Scripts.Of("Register", bin.FormKey));
    }

    Mutagen.Bethesda.Skyrim.Activator Look => castle.Main.Activators[shelf.Base.FormKey];

    void Finds(string text) => Assert.Contains(themed.Problems(), p => p.Contains("BSC_TestShelfRef") && p.Contains(text));

    [Fact]
    public void One_that_reads_like_its_container_passes() => Assert.DoesNotContain(themed.Problems(), p => p.Contains("BSC_TestShelfRef"));

    [Fact]
    public void Another_name()
    {
        Look.Name = "Old books";
        Finds("one storage has one name");
    }

    [Fact]
    public void Another_prompt()
    {
        Look.ActivateTextOverride = "Consult";
        Finds("a container says \"Open\"");
    }

    [Fact]
    public void Another_look()
    {
        Look.Model.File = "shelf.nif";
        Finds("does not look like");
    }

    [Fact]
    public void One_that_opens_nothing()
    {
        shelf.VirtualMachineAdapter = null;
        Finds("looks like a container and opens none");
    }

    /// <summary>The script calls the container itself: its menu opens for whoever used the shelf.</summary>
    [Fact]
    public void One_in_another_room()
    {
        castle.Hall.Temporary.Remove(shelf);
        castle.Main.EnumerateMajorRecords<Cell>().First(c => c.FormKey != castle.Hall.FormKey).Temporary.Add(shelf);
        Finds("is in another room");
    }
}
