using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>Statics and lights of this mod that look like an object of the game: the patches and the themes name them by number.</summary>
public sealed class OwnObjectsTests : IDisposable
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    readonly string folder = Directory.CreateTempSubdirectory("objects").FullName;
    readonly SkyrimMod game = new(ModKey.FromFileName("Skyrim.esm"), Release), mod = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    readonly OwnObjects.Data data;

    public OwnObjectsTests()
    {
        var bounds = new ObjectBounds { First = new P3Int16(-10, -10, 0), Second = new P3Int16(10, 10, 80) };
        game.Statics.Add(new Static(new(game.ModKey, 0x801), Release) { EditorID = "Plinth", ObjectBounds = bounds.DeepCopy(), Model = new Model { File = @"test\plinth.nif" }, MaxAngle = 45 });
        game.Activators.Add(new Mutagen.Bethesda.Skyrim.Activator(new(game.ModKey, 0x802), Release) { EditorID = "Shrine", ObjectBounds = bounds.DeepCopy(), Model = new Model { File = @"test\shrine.nif" } });
        game.Lights.Add(new Light(new(game.ModKey, 0x803), Release) { EditorID = "Candle", Radius = 256, FadeValue = 1, Color = System.Drawing.Color.White });
        data = new(new() { ["Gold"] = new(@"clutter\gold01.dds", @"clutter\gold01_n.dds") }, new() { ["000801:Skyrim.esm"] = ["Foot", "Rope", "Top"] },
            [new("PlinthGold", "0F0100", "000801:Skyrim.esm", ["Gold", null, "Gold"]), new("ShrineShown", "0F0101", "000802:Skyrim.esm")],
            [new("CandleRed", "0F0102", "000803:Skyrim.esm", [255, 40, 20], 1.5f)]);
    }

    public void Dispose() => Directory.Delete(folder, true);

    void Write(OwnObjects.Data written) =>
        OwnObjects.Write(mod, new FormKeyStore(Path.Combine(folder, "formkeys.json"), mod.ModKey), new[] { (ISkyrimModGetter)game }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>(), written);

    string Refusal(OwnObjects.Data written) => Assert.Throws<InvalidOperationException>(() => Write(written)).Message;

    [Fact]
    public void A_static_takes_the_model_and_the_bounds_and_changes_the_shapes_it_names()
    {
        Write(data);
        var made = mod.Statics[new FormKey(mod.ModKey, 0x0F0100)];
        Assert.Equal((@"test\plinth.nif", (short)80, 45f), (made.Model.File.GivenPath, made.ObjectBounds.Second.Z, made.MaxAngle));
        Assert.Equal([(0, "Foot"), (2, "Top")], made.Model.AlternateTextures.Select(t => (t.Index, t.Name)));
        var skin = Assert.Single(mod.TextureSets);
        Assert.All(made.Model.AlternateTextures, t => Assert.Equal(skin.FormKey, t.NewTexture.FormKey));
        Assert.InRange(skin.FormKey.ID, FormKeyStore.First, FormKeyStore.MainLast);
    }

    [Fact]
    public void What_the_player_uses_becomes_a_static_that_only_shows()
    {
        Write(data);
        Assert.Equal(@"test\shrine.nif", mod.Statics[new FormKey(mod.ModKey, 0x0F0101)].Model.File.GivenPath);
        Assert.Empty(mod.Activators);
    }

    [Fact]
    public void A_light_keeps_its_radius_and_takes_another_colour()
    {
        Write(data);
        var made = mod.Lights[new FormKey(mod.ModKey, 0x0F0102)];
        Assert.Equal((256u, 1.5f, (byte)40), (made.Radius, made.FadeValue, made.Color.G));
    }

    [Fact]
    public void What_does_not_fit_is_refused()
    {
        Assert.Contains("is not a FormID from 0F0100", Refusal(data with { Statics = [data.Statics[0] with { Id = "0F0002" }] }));
        Assert.Contains("2 skins, 000801:Skyrim.esm has 3 shapes", Refusal(data with { Statics = [data.Statics[0] with { Skins = ["Gold", null] }] }));
        Assert.Contains("which is not a skin", Refusal(data with { Statics = [data.Statics[0] with { Skins = ["Silver", null, null] }] }));
        Assert.Contains("which no master has", Refusal(data with { Statics = [data.Statics[0] with { Like = "000999:Skyrim.esm" }] }));
    }

    [Fact]
    public void Two_objects_never_share_a_number() =>
        Assert.Contains("belongs to", Refusal(data with { Statics = [data.Statics[0], data.Statics[1] with { Id = data.Statics[0].Id }] }));

    [Fact]
    public void The_file_gives_each_number_and_each_name_once()
    {
        var file = OwnObjects.Read();
        Assert.Equal(file.Statics.Length + file.Lights.Length, OwnObjects.Ids(file).Count);
        Assert.Equal(file.Statics.Length + file.Lights.Length, file.Statics.Select(s => s.Key).Concat(file.Lights.Select(l => l.Key)).Distinct().Count());
        Assert.All(file.Statics.Where(s => s.Skins != null), s => Assert.Equal(file.Shapes[s.Like].Length, s.Skins.Length));
        Assert.Empty(file.Skins.Keys.Except(file.Statics.SelectMany(s => s.Skins ?? []).Where(s => s != null)));
    }

    /// The patches are text that nobody writes by hand twice: a pedestal of theirs that names a number this plugin does not make would be empty.
    [Fact]
    public void Every_object_that_a_patch_names_is_made()
    {
        var made = OwnObjects.Ids(OwnObjects.Read());
        var named = Directory.EnumerateFiles(Repository.Plugins, "*.yaml", SearchOption.AllDirectories).Where(f => f.Contains("BetterSkystoneCastle-"))
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"\b0F01[0-9A-F]{2}(?=:BetterSkystoneCastle\.esp)")).Select(m => Convert.ToUInt32(m.Value, 16)).Distinct();
        Assert.Empty(named.Except(made));
    }
}
