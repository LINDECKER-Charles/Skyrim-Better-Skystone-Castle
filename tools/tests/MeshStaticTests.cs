using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>The static that a model of mere scenery becomes.</summary>
public class MeshStaticTests
{
    readonly SkyrimMod game = new(ModKey.FromFileName("Skyrim.esm"), SkyrimRelease.SkyrimSE), main = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
    readonly PluginBuilder builder;

    public MeshStaticTests() =>
        builder = new(main, new FormKeyStore("no such file", main.ModKey), new ISkyrimModGetter[] { game }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>());

    FormKey Of(string model) => builder.BaseOf(new("piece", model, [0, 0, 0]));

    /// <summary>The iron and the ebony helmets of the game share a file name: one name for both broke the works.</summary>
    [Fact]
    public void Two_models_of_one_file_name_get_two_statics()
    {
        var iron = Of(@"armor\iron\male\helmetgnd.nif");
        var ebony = Of(@"armor\ebony\m\helmetgnd.nif");
        Assert.NotEqual(iron, ebony);
        Assert.Equal(["BSC_Static_helmetgnd", "BSC_Static_m_helmetgnd"], main.Statics.Select(s => s.EditorID).Order());
    }

    [Fact]
    public void One_model_is_one_static_whatever_its_spelling()
    {
        Assert.Equal(Of(@"armor\iron\male\helmetgnd.nif"), Of(@"Armor\Iron\Male\HelmetGnd.nif"));
        Assert.Single(main.Statics);
    }

    /// <summary>The rooms of the crafting wing spell their paths in lower case: the basket of the gardens and the bookcase of the library got
    /// new FormIDs, and theirs were dropped.</summary>
    [Fact]
    public void A_published_static_keeps_its_FormID_whatever_the_spelling_of_its_model()
    {
        string file = Path.Combine(Path.GetTempPath(), $"bsc-keys-{Guid.NewGuid()}.json");
        File.WriteAllText(file, """{ "stat:Basket05": 146090 }""");
        try
        {
            var published = new PluginBuilder(main, new FormKeyStore(file, main.ModKey), new ISkyrimModGetter[] { game }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>());
            var basket = published.BaseOf(new("piece", @"clutter\basket05.nif", [0, 0, 0]));
            Assert.Equal(new FormKey(main.ModKey, 146090), basket);
            Assert.Equal("BSC_Static_Basket05", Assert.Single(main.Statics).EditorID);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
