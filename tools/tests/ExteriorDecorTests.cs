using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>Lazz's decoration outside goes bare as the one inside does.</summary>
public class ExteriorDecorTests
{
    static readonly FormKey Banner = FormKey.Factory("812C44:SkystoneCastle.esp"), Goddess = FormKey.Factory("08F965:Skyrim.esm");
    readonly MiniWorld world = new();

    [Fact]
    public void What_the_castle_hung_outside_follows_a_layer_and_its_lights_can_be_relit()
    {
        Model(world.Castle, Banner, @"lazz\castle\la_bannerskystoneblack01.nif");
        Model(world.Game, Goddess, @"clutter\statues\statuedibella.nif");
        var court = world.Castle.EnumerateMajorRecords<ICell>().Single(c => c.FormKey == Exterior.CastleCells[Exterior.GridOf(MiniWorld.Court)]);
        var (banner, goddess) = (Put(court, 0x000B01, Banner), Put(court, 0x000B02, Goddess));
        var cache = world.Masters.Append(world.Main).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var decor = new CastleDecorWriter(world.Builder, world.Keys, cache, world.Castle, Layout.Zones(),
            (name, id, disabled) => world.Builder.PlaceHidden(world.Builder.OwnCell(Exterior.World), MiniWorld.Court, name, id, disabled), [], []);
        decor.Write();

        Assert.Equal(["Heraldry.Built@Courtyard", "Statuary.Common@Courtyard"], decor.Layers.Keys.Select(g => g.Name).Order());
        var followers = world.Main.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => p.EnableParent != null).ToDictionary(p => p.FormKey, p => p.EnableParent.Reference.FormKey);
        foreach (var piece in new[] { banner, goddess }) Assert.Contains(followers[piece], decor.Layers.Values);
        Assert.Equal((MiniWorld.FormerBrazier, "Courtyard"), Assert.Single(decor.Lamps.Select(l => (l.FormKey, l.Zone))));
    }

    static void Model(SkyrimMod mod, FormKey key, string file) => mod.Statics.Add(new Static(key, SkyrimRelease.SkyrimSE) { EditorID = Path.GetFileNameWithoutExtension(file), Model = new Model { File = file } });

    FormKey Put(ICell cell, uint id, FormKey piece)
    {
        var placed = new PlacedObject(new FormKey(world.Castle.ModKey, id), SkyrimRelease.SkyrimSE) { Placement = new Placement { Position = MiniWorld.Court } };
        placed.Base.SetTo(piece);
        cell.Temporary.Add(placed);
        return placed.FormKey;
    }
}
