using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What the audit asks of the outside. The first test is right; each of the others breaks one rule.</summary>
public class ExteriorAuditTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Persistent = 0x400, FullLod = 0x10000;
    static readonly FormKey Pole = FormKey.Factory("000808:Skyrim.esm");
    static readonly P2Int East = new(-3, -7);

    readonly MiniCastle castle = new();
    readonly Worldspace world = new(Exterior.WorldKey, Release) { EditorID = Exterior.World, TopCell = new Cell(Exterior.PersistentCell, Release) };
    uint next = 0x030F00;

    public ExteriorAuditTests() => castle.Main.Worldspaces.Add(world);

    [Fact]
    public void Pieces_in_their_cell_and_silhouettes_in_the_persistent_one_are_right()
    {
        Temporary(East, MiniWorld.Court);
        Far(MiniWorld.Roof);
        Assert.Empty(Problems());
    }

    [Fact]
    public void Another_cell_of_the_world_may_not_enter_the_plugin()
    {
        CellAt(new(-3, -5), FormKey.Factory("009A4A:Skyrim.esm"));
        Breaks("is no cell of the castle");
    }

    [Fact]
    public void Another_world_may_not_enter_the_plugin()
    {
        castle.Main.Worldspaces.Add(new Worldspace(FormKey.Factory("000903:SkystoneCastle.esp"), Release));
        Breaks("only add to the world of Skyrim");
    }

    /// <summary>The arrivals of the observatory stand in the mini world of the patch from the start; a piece of the castle may not join them.</summary>
    [Fact]
    public void A_patch_only_adds_arrivals_to_another_world()
    {
        Assert.Empty(Problems());
        castle.Patch.Worldspaces.Single().TopCell.Persistent.Add(Placed(Own(), MiniWorld.Court));
        Breaks("a patch its arrivals to the others");
    }

    [Fact]
    public void The_ground_and_the_ways_stay_out_of_the_plugin()
    {
        var cell = CellAt(East, Exterior.CastleCells[East]);
        cell.Landscape = new Landscape(new FormKey(castle.Main.ModKey, next++), Release);
        cell.NavigationMeshes.Add(new NavigationMesh(new FormKey(castle.Main.ModKey, next++), Release));
        Breaks("carries the ground");
        Breaks("navigation mesh(es)");
    }

    [Fact]
    public void A_rock_of_the_game_may_not_change()
    {
        CellAt(East, Exterior.CastleCells[East]).Temporary.Add(Placed(FormKey.Factory("01A469:Skyrim.esm"), MiniWorld.Court));
        Breaks("only the castle's own references may change");
    }

    [Fact]
    public void A_piece_stands_in_the_cell_that_holds_it()
    {
        Temporary(new(-4, -7), MiniWorld.Court);
        Breaks("not in");
    }

    [Fact]
    public void A_theme_stays_out_of_the_wilds()
    {
        world.TopCell.Persistent.Add(Placed(Own(), new(-20000, -25000, -5000), Persistent));
        Breaks("which no theme decorates");
    }

    [Fact]
    public void A_box_of_a_theme_goes_with_it()
    {
        var box = Temporary(East, MiniWorld.Court);
        box.EnableParent = null;
        box.CollisionLayer = 49;
        Breaks("cuts the way even when");
    }

    [Fact]
    public void Only_a_persistent_piece_can_be_drawn_from_afar()
    {
        Temporary(new(-4, -6), MiniWorld.Roof).MajorRecordFlagsRaw = FullLod;
        Breaks("drawn from afar but not persistent");
    }

    [Fact]
    public void A_light_is_not_drawn_from_afar()
    {
        Far(MiniWorld.Roof).Base.SetTo(castle.Plugins.SelectMany(m => m.Lights).First());
        Breaks("is a light drawn from afar");
    }

    [Fact]
    public void Only_the_skyline_is_drawn_from_afar()
    {
        Far(MiniWorld.Court);
        Breaks("which nobody sees from there");
    }

    [Fact]
    public void A_piece_drawn_from_afar_is_judged_from_its_middle()
    {
        var dome = new Static(Own(), Release) { EditorID = "Dome", ObjectBounds = PluginBuilder.Bounds(-400, -400, 768, 400, 400, 1088) };
        castle.Main.Statics.Add(dome);
        var far = Far(new(-12118, -28402, -3764 - 768));
        far.Base.SetTo(dome);
        Assert.Empty(Problems());
        far.Placement.Position = new(-12118, -28402, -3764 - 1600);
        Breaks("which nobody sees from there");
    }

    [Fact]
    public void A_model_of_ours_has_bounds()
    {
        var lost = new Static(Own(), Release) { EditorID = "Lost" };
        castle.Main.Statics.Add(lost);
        Temporary(East, MiniWorld.Court).Base.SetTo(lost);
        Breaks("has no bounds");
    }

    void Breaks(string problem) => Assert.Contains(Problems(), p => p.Contains(problem));

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        ExteriorChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    FormKey Own() => new(castle.Main.ModKey, next++);

    PlacedObject Far(P3Float at)
    {
        var placed = Placed(Own(), at, Persistent | FullLod);
        world.TopCell.Persistent.Add(placed);
        return placed;
    }

    PlacedObject Temporary(P2Int grid, P3Float at)
    {
        var placed = Placed(Own(), at);
        CellAt(grid, Exterior.CastleCells[grid]).Temporary.Add(placed);
        return placed;
    }

    PlacedObject Placed(FormKey key, P3Float at, int flags = 0)
    {
        var placed = new PlacedObject(key, Release) { Placement = new Placement { Position = at }, EnableParent = PluginBuilder.Follow(castle.SectionMarker.FormKey), MajorRecordFlagsRaw = flags };
        placed.Base.SetTo(Pole);
        return placed;
    }

    Cell CellAt(P2Int grid, FormKey key)
    {
        var cell = new Cell(key, Release) { Grid = new CellGrid { Point = grid } };
        var sub = new WorldspaceSubBlock { GroupType = GroupTypeEnum.ExteriorCellSubBlock };
        sub.Items.Add(cell);
        var block = new WorldspaceBlock { GroupType = GroupTypeEnum.ExteriorCellBlock };
        block.Items.Add(sub);
        world.SubCells.Add(block);
        return cell;
    }
}
