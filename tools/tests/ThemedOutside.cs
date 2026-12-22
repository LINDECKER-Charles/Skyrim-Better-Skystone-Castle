using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>One cell of the world, with its ground, a corridor that people walk between two doors, and a theme whose element places pieces
/// there. The ground is flat, then rises by 64 units every 128 towards the east, past <see cref="Slope"/>.</summary>
sealed class ThemedOutside
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    public const float Ground = -5120, Slope = -9216;
    public static readonly FormKey Perch = FormKey.Factory("AC9E77:SkystoneCastle.esp");
    /// The corridor runs from south to north, 128 wide, a door at each end.
    public static readonly Vector3 South = new(-11008, -28000, Ground), North = new(-11008, -26500, Ground), Free = new(-10000, -26500, Ground);

    readonly ThemedRoom room = new();
    readonly SkyrimMod castle = new(ModKey.FromFileName("SkystoneCastle.esp"), Release);
    readonly Cell ground, persistent, ours, oursPersistent;
    uint next = 0x020800;

    public ThemedOutside()
    {
        (persistent, ground) = World(castle);
        (oursPersistent, ours) = World(room.Mod);
        var steps = new Array2d<sbyte>(new P2Int(Outside.Points, Outside.Points), 0);
        for (int x = 1; x < Outside.Points; x++)
            for (int y = 0; y < Outside.Points; y++) steps[x, y] = (sbyte)(-12288 + 128 * x > Slope ? 8 : 0);
        ground.Landscape = new Landscape(new FormKey(castle.ModKey, 0x000A10), Release) { VertexHeightMap = new LandscapeVertexHeightMap { Offset = Ground / 8, HeightMap = steps } };
        var data = new NavigationMeshData { Parent = new WorldspaceNavmeshParent() };
        data.Vertices.AddRange([Way(-64, South), Way(64, South), Way(64, North), Way(-64, North)]);
        data.Triangles.AddRange([new NavmeshTriangle { Vertices = new(0, 1, 2) }, new NavmeshTriangle { Vertices = new(0, 2, 3) }]);
        ground.NavigationMeshes.Add(new NavigationMesh(new FormKey(castle.ModKey, 0x000A11), Release) { Data = data });
        Door(0x000B01, South);
        Door(0x000B02, North);

        room.Controller();
        var (element, marker) = room.Element("Hunters", 1, "Court");
        room.Theme("Hunters", 1, element);
        Marker = marker;

        static P3Float Way(float x, Vector3 at) => new(at.X + x, at.Y, at.Z);
    }

    public FormKey Marker { get; }

    public static Reviews Seen => new(new Dictionary<string, Review>
    {
        [ThemedRoom.Path("shell")] = new(Mount.Room), [ThemedRoom.Path("block")] = new(Mount.Stands), [ThemedRoom.Path("wall")] = new(Mount.Stands), [ThemedRoom.Path("fine")] = new(Mount.Stands),
    });

    public FormKey Block(string name, Vector3 half, float height) => room.Block(name, half with { X = -half.X, Y = -half.Y, Z = 0 }, half with { Z = height });

    public ThemedRoom Room => room;

    /// <summary>A piece of the element.</summary>
    /// <param name="far">Persistent and drawn from afar.</param>
    public PlacedObject Place(FormKey piece, Vector3 at, bool far = false)
    {
        var placed = Placed(new FormKey(room.Mod.ModKey, next++), piece, at);
        placed.EnableParent = new EnableParent { Reference = Marker.ToLink<IPlacedGetter>() };
        if (far) placed.MajorRecordFlagsRaw = 0x400 | ExteriorCheck.FullLod;
        (far ? oursPersistent.Persistent : ours.Temporary).Add(placed);
        return placed;
    }

    /// <summary>A box that people walk around, with the element.</summary>
    public void Cut(Vector3 at, Vector3 size)
    {
        var box = Place(FormKey.Factory("000021:Skyrim.esm"), at);
        box.Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = new(size.X, size.Y, size.Z) };
        box.CollisionLayer = 49;
    }

    /// <summary>Something of the castle, whatever it is.</summary>
    public PlacedObject Castle(FormKey key, Vector3 at)
    {
        var placed = Placed(key, FormKey.Factory("00003B:Skyrim.esm"), at);
        persistent.Persistent.Add(placed);
        return placed;
    }

    public SceneReader Reader() => room.Reader(castle);

    public IReadOnlyList<string> Problems() => new CellJudge(Reader(), Outside.World, Seen, CollisionLayers.Everything).Problems();

    static PlacedObject Placed(FormKey key, FormKey piece, Vector3 at)
    {
        var placed = new PlacedObject(key, Release) { Placement = new Placement { Position = new(at.X, at.Y, at.Z) } };
        placed.Base.SetTo(piece);
        return placed;
    }

    /// A door of the castle here, and the one inside that drops the player in front of it.
    void Door(uint id, Vector3 at)
    {
        var door = Castle(new FormKey(castle.ModKey, id), at);
        var inside = Castle(new FormKey(castle.ModKey, id + 0x10), at);
        inside.TeleportDestination = new TeleportDestination { Position = new(at.X, at.Y, at.Z) };
        inside.TeleportDestination.Door.SetTo(door);
    }

    static (Cell Persistent, Cell Ground) World(SkyrimMod mod)
    {
        var cell = new Cell(FormKey.Factory("009A8C:Skyrim.esm"), Release) { Grid = new CellGrid { Point = new(-3, -7) } };
        var sub = new WorldspaceSubBlock { GroupType = GroupTypeEnum.ExteriorCellSubBlock };
        sub.Items.Add(cell);
        var block = new WorldspaceBlock { GroupType = GroupTypeEnum.ExteriorCellBlock };
        block.Items.Add(sub);
        var top = new Cell(FormKey.Factory("000D74:Skyrim.esm"), Release);
        var world = new Worldspace(Outside.WorldKey, Release) { EditorID = Outside.World, TopCell = top };
        world.SubCells.Add(block);
        mod.Worldspaces.Add(world);
        return (top, cell);
    }
}
