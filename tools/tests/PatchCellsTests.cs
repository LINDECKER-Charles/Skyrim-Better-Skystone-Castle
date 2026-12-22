using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>A theme gives a room a fog of its own in the main plugin: a patch that loads later must say the same of that room.</summary>
public sealed class PatchCellsTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("bsc-patches-").FullName;
    readonly MiniCastle castle = new MiniThemeAudit().Castle;
    readonly ISkyrimModGetter lazz;

    public PatchCellsTests() => lazz = castle.Plugins.Single(p => p.ModKey.Name == "SkystoneCastle");

    public void Dispose() => Directory.Delete(folder, true);

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        PatchCellChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    void GiveFog() => castle.Main.EnumerateMajorRecords<Cell>().Single(c => c.FormKey == castle.ShardRoom.FormKey).Lighting = new CellLighting { FogNear = 300, FogFar = 4000 };

    [Fact]
    public void A_room_changed_in_the_main_plugin_is_changed_in_the_patch_and_keeps_what_stands_in_it()
    {
        GiveFog();
        Assert.Contains(Problems(), p => p.Contains("the patch would change the room"));
        var pieces = castle.ShardRoom.Persistent.Concat(castle.ShardRoom.Temporary).Select(p => p.FormKey).ToList();

        var changed = Assert.Single(PatchCells.Follow(castle.Patch, lazz, castle.Main));

        Assert.Equal(castle.ShardRoom.FormKey, changed.FormKey);
        Assert.Empty(Problems());
        Assert.NotEmpty(pieces);
        Assert.Equal(pieces, castle.ShardRoom.Persistent.Concat(castle.ShardRoom.Temporary).Select(p => p.FormKey));
    }

    [Fact]
    public void Rooms_that_agree_are_left_alone() => Assert.Empty(PatchCells.Follow(castle.Patch, lazz, castle.Main));

    [Fact]
    public void A_written_patch_keeps_its_masters_and_its_pieces()
    {
        var order = castle.Plugins.Select(p => p.ModKey).ToList();
        string before = Path.Combine(folder, castle.Patch.ModKey.FileName), after = Directory.CreateDirectory(Path.Combine(folder, "after")).FullName;
        castle.Patch.IsSmallMaster = true;
        castle.Patch.WriteToBinary(before, new BinaryWriteParameters
        {
            MastersListOrdering = new MastersListOrderingByLoadOrder(order), LowerRangeDisallowedHandler = new NoCheckIfLowerRangeDisallowed(), NextFormID = NextFormIDOption.NoCheck,
        });
        PatchCells.Write([before], lazz, castle.Main, order.Where(k => k != castle.Main.ModKey && k != castle.Patch.ModKey).ToList(), after);
        string written = Path.Combine(after, Path.GetFileName(before));
        Assert.Equal(File.ReadAllBytes(before), File.ReadAllBytes(written));

        GiveFog();
        PatchCells.Write([before], lazz, castle.Main, order.Where(k => k != castle.Main.ModKey && k != castle.Patch.ModKey).ToList(), after);
        using var old = SkyrimMod.CreateFromBinaryOverlay(before, SkyrimRelease.SkyrimSE);
        using var made = SkyrimMod.CreateFromBinaryOverlay(written, SkyrimRelease.SkyrimSE);
        Assert.True(made.IsSmallMaster);
        Assert.Equal(old.ModHeader.MasterReferences.Select(m => m.Master), made.ModHeader.MasterReferences.Select(m => m.Master));
        Assert.Equal(old.ModHeader.Stats.NextFormID, made.ModHeader.Stats.NextFormID);
        Assert.Equal(old.EnumerateMajorRecords().Select(r => r.FormKey), made.EnumerateMajorRecords().Select(r => r.FormKey));
        Assert.Equal(300, made.EnumerateMajorRecords<ICellGetter>().Single(c => c.FormKey == castle.ShardRoom.FormKey).Lighting.FogNear);
    }
}
