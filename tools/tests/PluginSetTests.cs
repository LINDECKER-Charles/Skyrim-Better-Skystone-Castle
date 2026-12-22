using CastleAudit;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>Reading the plugins from a folder: an incomplete folder must stop the audit, never pass it.</summary>
public sealed class PluginSetTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("bsc-plugins-").FullName;
    /// The audit refuses a castle without its decoration themes.
    readonly MiniCastle castle = new MiniThemeAudit().Castle;

    public PluginSetTests()
    {
        foreach (var mod in castle.Plugins)
            mod.WriteToBinary(Path.Combine(folder, mod.ModKey.FileName), new BinaryWriteParameters
            {
                MastersListOrdering = new MastersListOrderingByLoadOrder(castle.Plugins.Select(p => p.ModKey)),
                // The game itself uses the low FormIDs.
                LowerRangeDisallowedHandler = new NoCheckIfLowerRangeDisallowed(),
                // As the works write it: past the blocks of the themes, below the FormIDs that scripts look up.
                NextFormID = NextFormIDOption.NoCheck,
            });
    }

    public void Dispose() => Directory.Delete(folder, true);

    PluginSet Load() => PluginSet.Load(folder, Repository.Scripts);

    [Fact]
    public void Plugins_come_after_their_masters()
    {
        using var plugins = Load();
        Assert.Equal(new[] { "Skyrim", "SkystoneCastle" }, plugins.Masters.Select(m => m.ModKey.Name));
        Assert.Equal(new[] { "BetterSkystoneCastle", "BetterSkystoneCastle-Ducks" }, plugins.Ours.Select(m => m.ModKey.Name));
    }

    [Fact]
    public void A_sound_castle_is_still_sound_once_written()
    {
        using var plugins = Load();
        Assert.Empty(Audit.Run(plugins, MiniCastle.Sorted, MiniThemeAudit.Rules).Problems);
    }

    [Theory]
    [InlineData("Skyrim.esm")]
    [InlineData("SkystoneCastle.esp")]
    [InlineData("BetterSkystoneCastle.esp")]
    public void A_missing_plugin_stops_the_audit(string name)
    {
        File.Delete(Path.Combine(folder, name));
        Assert.Contains("missing", Assert.Throws<InvalidOperationException>(Load).Message);
    }
}
