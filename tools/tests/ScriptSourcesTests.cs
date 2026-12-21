using CastleAudit;

namespace CastleTests;

/// <summary>What the audit reads in the Papyrus sources.</summary>
public sealed class ScriptSourcesTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("bsc-scripts-").FullName;
    readonly ScriptSources sources;

    public ScriptSourcesTests()
    {
        File.WriteAllText(Path.Combine(folder, "Base.psc"), "ScriptName Base Extends ObjectReference\r\nInt Property Price Auto\r\nInt Property Kind = 3 AutoReadOnly Hidden\r\nint property chosen = 0 auto hidden\r\n");
        File.WriteAllText(Path.Combine(folder, "Shop.psc"), "scriptname Shop extends Base\n{Comment}\nObjectReference[] Property Doors Auto\n{Which doors.}\nInt Counter = 0\nForm A = Game.GetFormFromFile(0x7992C1, \"Castle.esp\")\nForm B = Game.GetFormFromFile(0x000800, PluginName())\n");
        sources = new ScriptSources(folder);
    }

    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void Properties_come_with_the_inherited_ones()
    {
        var properties = sources.PropertiesOf("Shop");
        Assert.Equal(new[] { "Doors", "Price" }, properties.Keys.Order());
        Assert.Equal("ObjectReference[]", properties["doors"]);
    }

    [Fact]
    public void A_script_extends_everything_up_to_the_native_type()
    {
        Assert.True(sources.Extends("Shop", "ObjectReference"));
        Assert.True(sources.Extends("shop", "base"));
        Assert.False(sources.Extends("Base", "Shop"));
    }

    [Fact]
    public void Records_of_a_plugin_named_in_full_are_looked_up()
    {
        var (script, record) = Assert.Single(sources.Lookups);
        Assert.Equal(("Shop", "7992C1:Castle.esp"), (script, record.ToString()));
    }

    [Fact]
    public void A_script_without_a_file_is_unknown() => Assert.False(sources.Knows("ObjectReference"));
}
