using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What the audit asks of the water of the castle: the fountain of its courtyard, whose statue pours the water.</summary>
public class WaterAuditTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Disabled = 0x800;
    static readonly P3Float Foot = new(-12110, -25934, -5172), Jug = new(-12109, -25941, -4946);

    readonly MiniCastle castle = new();
    readonly SkyrimMod lazz;
    readonly Static goddess;
    readonly PlacedObject statue;
    readonly Cell court = new(Exterior.PersistentCell, Release);
    uint next = 0x0A0000;

    public WaterAuditTests()
    {
        lazz = castle.Plugins.Single(m => m.ModKey.Name == "SkystoneCastle");
        lazz.Worldspaces.Add(new Worldspace(Exterior.WorldKey, Release) { EditorID = Exterior.World, TopCell = court });
        goddess = new Static(Key(lazz), Release) { EditorID = "Goddess", ObjectBounds = PluginBuilder.Bounds(-28, -29, 0, 36, 33, 242) };
        lazz.Statics.Add(goddess);
        var fall = new MoveableStatic(Key(lazz), Release) { EditorID = "Fall", Model = new Model { File = @"Effects\FXWaterfallThinLeakSm.nif" }, ObjectBounds = PluginBuilder.Bounds(-20, -20, -200, 20, 20, 0) };
        lazz.MoveableStatics.Add(fall);
        court.Persistent.Add(Placed(lazz, fall, Jug));
        court.Persistent.Add(statue = Placed(lazz, goddess, Foot));
    }

    [Fact]
    public void Water_pours_from_a_statue_that_is_always_there() => Assert.Empty(Problems());

    [Fact]
    public void Water_does_not_run_without_the_statue_that_the_player_has_not_bought()
    {
        statue.EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey);
        Assert.Contains("the water would fall out of nothing", Assert.Single(Problems()));
    }

    [Fact]
    public void Water_does_not_run_without_a_statue_that_is_taken_out()
    {
        statue.MajorRecordFlagsRaw |= Disabled;
        Assert.Single(Problems());
    }

    [Fact]
    public void Another_statue_on_the_same_spot_pours_the_water_too()
    {
        statue.EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey);
        var world = new Worldspace(Exterior.WorldKey, Release) { EditorID = Exterior.World, TopCell = new Cell(Exterior.PersistentCell, Release) };
        world.TopCell.Persistent.Add(Placed(castle.Main, goddess, Foot));
        castle.Main.Worldspaces.Add(world);
        Assert.Empty(Problems());
    }

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        WaterChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    FormKey Key(SkyrimMod mod) => new(mod.ModKey, next++);

    PlacedObject Placed(SkyrimMod mod, IPlaceableObjectGetter piece, P3Float at)
    {
        var placed = new PlacedObject(Key(mod), Release) { Placement = new Placement { Position = at } };
        placed.Base.SetTo(piece);
        return placed;
    }
}
