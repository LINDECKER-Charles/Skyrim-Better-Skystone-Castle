using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What a piece becomes outside: which cell holds it, how far it is seen, and the way it cuts.</summary>
public class ExteriorTests
{
    const int Persistent = 0x400;
    readonly MiniWorld world = new();

    [Fact]
    public void In_the_courtyard_a_piece_is_temporary_in_the_cell_it_stands_in()
    {
        var placed = world.Place("statue", MiniWorld.Statue, MiniWorld.Court);
        Assert.Equal((0, Exterior.CastleCells[new P2Int(-3, -7)]), (placed.MajorRecordFlagsRaw, world.HomeOf(placed)));
        Assert.Equal(world.Marker, placed.EnableParent.Reference.FormKey);
    }

    [Fact]
    public void On_the_skyline_a_large_piece_is_persistent_and_seen_from_afar()
    {
        foreach (var at in new[] { MiniWorld.Roof, MiniWorld.Bend })
        {
            var placed = world.Place($"statue{at.X}", MiniWorld.Statue, at);
            Assert.Equal((Persistent | Exterior.FullLod, Exterior.PersistentCell), (placed.MajorRecordFlagsRaw, world.HomeOf(placed)));
        }
    }

    [Fact]
    public void On_the_skyline_a_small_piece_or_a_light_is_not_drawn_from_afar()
    {
        foreach (var piece in new[] { MiniWorld.Pebble, MiniWorld.Flame })
        {
            Assert.Equal((0, Exterior.CastleCells[new P2Int(-4, -6)]), Kept(world.Place($"roof{piece}", piece, MiniWorld.Roof)));
            Assert.Equal((Persistent, Exterior.PersistentCell), Kept(world.Place($"bend{piece}", piece, MiniWorld.Bend)));
        }
        Assert.Equal(Persistent | Exterior.FullLod, world.Place("boulder", MiniWorld.Pebble, MiniWorld.Roof, scale: 8).MajorRecordFlagsRaw);

        (int, FormKey) Kept(PlacedObject placed) => (placed.MajorRecordFlagsRaw, world.HomeOf(placed));
    }

    /// <summary>The roof 055126 starts 768 over its origin: on the back tower, the origin is far under the roof of the tower.</summary>
    [Fact]
    public void A_piece_is_judged_from_where_it_stands_not_from_its_origin()
    {
        P3Float tower = new(-12118, -28402, -3764), foot = new(0, 0, 768);
        Assert.Equal(Persistent | Exterior.FullLod, world.Place("roof", MiniWorld.Dome, tower - foot).MajorRecordFlagsRaw);
        // Hung by its top, the origin over the walls and the piece in the courtyard.
        Assert.Equal(0, world.Place("low", MiniWorld.Dome, MiniWorld.Court - foot).MajorRecordFlagsRaw);
        // Upside down, the same model hangs under its origin.
        var turned = world.Builder.Place(world.Builder.OwnCell(Exterior.World), "turned", MiniWorld.Dome, tower + new P3Float(0, 0, 1088), new(MathF.PI, 0, 0));
        Assert.Equal(Persistent | Exterior.FullLod, turned.MajorRecordFlagsRaw);
    }

    [Fact]
    public void A_piece_named_by_its_model_has_its_size()
    {
        Assert.Equal(Persistent | Exterior.FullLod, world.Place("giant", @"BSC\Giant.nif", MiniWorld.Roof).MajorRecordFlagsRaw);
        Assert.Equal(0, world.Place("prop", @"BSC\Prop.nif", MiniWorld.Roof).MajorRecordFlagsRaw);
        world.Place("court", @"BSC\Giant.nif", MiniWorld.Court);
        Assert.Equal(1, world.Builder.CutWays().Outside);
        var cut = world.Main.EnumerateMajorRecords<IPlacedObjectGetter>().Single(p => p.CollisionLayer == (uint)BoxLayer.Path);
        Assert.Equal(new P3Float(120 + 32, 80 + 32, 300 + 96), cut.Primitive.Bounds);
    }

    [Fact]
    public void What_is_asked_to_be_persistent_stays_in_the_persistent_cell()
    {
        var board = world.Builder.Place(world.Builder.OwnCell(Exterior.World), "board", MiniWorld.Statue, MiniWorld.Court, default, persistent: true);
        Assert.Equal((Persistent, Exterior.PersistentCell), (board.MajorRecordFlagsRaw, world.HomeOf(board)));
    }

    [Fact]
    public void A_piece_on_the_way_of_people_cuts_it_as_long_as_it_shows()
    {
        world.Place("statue", MiniWorld.Statue, MiniWorld.Court, scale: 2, turn: 1);
        Assert.Equal(1, world.Builder.CutWays().Outside);
        var cut = world.Main.EnumerateMajorRecords<IPlacedObjectGetter>().Single(p => p.CollisionLayer == (uint)BoxLayer.Path);
        Assert.Equal((world.Marker, 1f), (cut.EnableParent.Reference.FormKey, cut.Placement.Rotation.Z));
        // The piece with room for shoulders around it, and down into the slope.
        Assert.Equal(new P3Float(240 + 32, 160 + 32, 600 + 96), cut.Primitive.Bounds);
        Assert.Equal(MiniWorld.Court.Z + 600, cut.Placement.Position.Z + cut.Primitive.Bounds.Z / 2);
    }

    [Fact]
    public void What_stands_beside_the_way_hangs_over_it_or_is_stepped_over_cuts_nothing()
    {
        world.Place("beside", MiniWorld.Statue, MiniWorld.Court + new P3Float(0, 700, 0));
        world.Place("above", MiniWorld.Statue, MiniWorld.Court + new P3Float(0, 0, 200));
        world.Place("pebble", MiniWorld.Pebble, MiniWorld.Court);
        world.Place("light", MiniWorld.Flame, MiniWorld.Court);
        world.Place("on a table", MiniWorld.Pebble, MiniWorld.Court + new P3Float(0, 0, 60));
        Assert.Equal(0, world.Builder.CutWays().Outside);
    }

    [Fact]
    public void The_cells_enter_the_plugin_without_their_ground_and_leave_it_whole()
    {
        var before = Copy();
        world.Place("statue", MiniWorld.Statue, MiniWorld.Court);
        world.Place("roof", MiniWorld.Statue, MiniWorld.Roof);
        world.Builder.Borrow(MiniWorld.FormerBrazier, world.Marker);
        Assert.All(world.Main.EnumerateMajorRecords<ICellGetter>(), c => Assert.True(c.Landscape == null && c.NavigationMeshes.Count == 0));
        Assert.Empty(WorksComparison.Run(world.Masters, before, world.Main));
        WorksRemover.Remove(world.Main);
        Assert.Empty(world.Main.Worldspaces);

        SkyrimMod Copy()
        {
            var copy = new SkyrimMod(world.Main.ModKey, SkyrimRelease.SkyrimSE);
            copy.DeepCopyIn(world.Main);
            return copy;
        }
    }

    [Fact]
    public void Only_the_world_is_seen_from_afar() => Assert.Throws<InvalidOperationException>(() => Zones.Parse("""{"zones": [{"key": "Room", "cell": "C", "far": true}]}"""));
}
