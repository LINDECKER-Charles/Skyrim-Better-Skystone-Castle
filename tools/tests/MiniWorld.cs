using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The world around the castle, as small as it can be: the persistent cell, the four cells the castle stands on and one beside them,
/// with a floor that people walk on in the courtyard, and our plugin, still empty.</summary>
sealed class MiniWorld
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;

    public static readonly FormKey Statue = FormKey.Factory("000801:Skyrim.esm"), Pebble = FormKey.Factory("000802:Skyrim.esm"), Flame = FormKey.Factory("000803:Skyrim.esm"), Dome = FormKey.Factory("000804:Skyrim.esm"),
        Beside = FormKey.Factory("009A4A:Skyrim.esm"), FormerBrazier = FormKey.Factory("8733E9:SkystoneCastle.esp");

    /// On the ground of the courtyard, on the roof of a tower, at the bend of the road, and on the pines before the gate, outside the four cells.
    public static readonly P3Float Court = new(-12110, -25200, -5189), Roof = new(-14685, -24085, -4338), Bend = new(-9900, -20300, -5984);

    public readonly SkyrimMod Game = new(ModKey.FromFileName("Skyrim.esm"), Release);
    public readonly SkyrimMod Castle = new(ModKey.FromFileName("SkystoneCastle.esp"), Release);
    public readonly SkyrimMod Main = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    public readonly FormKeyStore Keys;
    public readonly PluginBuilder Builder;
    public readonly FormKey Marker;

    public MiniWorld()
    {
        Static(Statue, new(-60, -40, 0, 60, 40, 300));
        Static(Pebble, new(-8, -8, 0, 8, 8, 8));
        Static(Dome, new(-400, -400, 768, 400, 400, 1088));
        Static(FormKey.Factory("000021:Skyrim.esm"), new(-64, -64, -64, 64, 64, 64)).MajorRecordFlagsRaw = 0x800000;
        Static(PluginBuilder.Marker, new(-8, -8, -8, 8, 8, 8)).MajorRecordFlagsRaw = 0x800000;
        Game.Lights.Add(new Light(Flame, Release) { EditorID = "Flame", Radius = 512, ObjectBounds = PluginBuilder.Bounds(-200, -200, -200, 200, 200, 200) });
        AddWorld(Game, Exterior.CastleCells.Append(new(new P2Int(-3, -5), Beside)));
        AddWorld(Castle, Exterior.CastleCells);
        var court = CellOf(Castle, Exterior.CastleCells[Exterior.GridOf(Court)]);
        court.NavigationMeshes.Add(Floor(new(-13000, -25900, -5189), new(-11400, -25900, -5189), new(-12110, -24600, -5189)));
        court.Landscape = new Landscape(new FormKey(Castle.ModKey, 0x000A10), Release);
        var brazier = new PlacedObject(FormerBrazier, Release) { Placement = new Placement { Position = Court } };
        brazier.Base.SetTo(Flame);
        court.Temporary.Add(brazier);

        Keys = new FormKeyStore("no such file", Main.ModKey);
        Builder = new PluginBuilder(Main, Keys, Masters.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>(),
            solids: new(new Dictionary<string, float[]> { [@"bsc\giant.nif"] = [-60, -40, 0, 60, 40, 300], [@"bsc\prop.nif"] = [-8, -8, 0, 8, 8, 60] }),
            sizes: new(new Dictionary<string, short[]> { [@"bsc\giant.nif"] = [-70, -50, 0, 70, 50, 320], [@"bsc\prop.nif"] = [-8, -8, 0, 8, 8, 60] }));
        Marker = Builder.Place(Builder.OwnCell(Exterior.World), "marker:Element", PluginBuilder.Marker, Court, default, persistent: true, disabled: true).FormKey;
    }

    public IReadOnlyList<ISkyrimModGetter> Masters => [Game, Castle];

    public PlacedObject Place(string name, FormKey piece, P3Float at, float scale = 1, float turn = 0)
    {
        var placed = Builder.Place(Builder.OwnCell(Exterior.World), name, piece, at, new(0, 0, turn), scale);
        placed.EnableParent = PluginBuilder.Follow(Marker);
        return placed;
    }

    /// <summary>A piece named by the path of its model.</summary>
    public PlacedObject Place(string name, string model, P3Float at) => Place(name, Builder.BaseOf(new(name, model, [0, 0, 0])), at);

    /// <summary>The cell of our plugin that holds a reference.</summary>
    public FormKey HomeOf(PlacedObject placed) => Main.EnumerateMajorRecords<ICellGetter>().Single(c => c.Persistent.Concat(c.Temporary).Any(p => p.FormKey == placed.FormKey)).FormKey;

    static Cell CellOf(SkyrimMod mod, FormKey key) => mod.Worldspaces.Single().SubCells.SelectMany(b => b.Items).SelectMany(s => s.Items).Single(c => c.FormKey == key);

    Static Static(FormKey key, P3Int16Box bounds)
    {
        var item = new Static(key, Release) { EditorID = "Static" + key.IDString(), ObjectBounds = new() { First = bounds.Low, Second = bounds.High } };
        Game.Statics.Add(item);
        return item;
    }

    readonly record struct P3Int16Box(P3Int16 Low, P3Int16 High)
    {
        public P3Int16Box(short x1, short y1, short z1, short x2, short y2, short z2) : this(new(x1, y1, z1), new(x2, y2, z2)) { }
    }

    static void AddWorld(SkyrimMod mod, IEnumerable<KeyValuePair<P2Int, FormKey>> cells)
    {
        var sub = new WorldspaceSubBlock { GroupType = GroupTypeEnum.ExteriorCellSubBlock, BlockNumberX = -1, BlockNumberY = -1 };
        foreach (var (grid, key) in cells) sub.Items.Add(new Cell(key, Release) { Grid = new CellGrid { Point = grid } });
        var block = new WorldspaceBlock { GroupType = GroupTypeEnum.ExteriorCellBlock, BlockNumberX = -1, BlockNumberY = -1 };
        block.Items.Add(sub);
        var world = new Worldspace(Exterior.WorldKey, Release) { EditorID = Exterior.World, TopCell = new Cell(Exterior.PersistentCell, Release) };
        world.SubCells.Add(block);
        mod.Worldspaces.Add(world);
    }

    NavigationMesh Floor(params P3Float[] corners)
    {
        var data = new NavigationMeshData { Parent = new WorldspaceNavmeshParent() };
        data.Vertices.AddRange(corners);
        data.Triangles.Add(new NavmeshTriangle { Vertices = new(0, 1, 2) });
        return new NavigationMesh(new FormKey(Castle.ModKey, 0x000A11), Release) { Data = data };
    }
}
