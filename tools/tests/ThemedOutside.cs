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
    readonly NavigationMeshData ways = new() { Parent = new WorldspaceNavmeshParent() };
    uint next = 0x020800;

    public ThemedOutside()
    {
        (persistent, ground) = World(castle);
        (oursPersistent, ours) = World(room.Mod);
        var steps = new Array2d<sbyte>(new P2Int(Outside.Points, Outside.Points), 0);
        for (int x = 1; x < Outside.Points; x++)
            for (int y = 0; y < Outside.Points; y++) steps[x, y] = (sbyte)(-12288 + 128 * x > Slope ? 8 : 0);
        ground.Landscape = new Landscape(new FormKey(castle.ModKey, 0x000A10), Release) { VertexHeightMap = new LandscapeVertexHeightMap { Offset = Ground / 8, HeightMap = steps } };
        ground.NavigationMeshes.Add(new NavigationMesh(new FormKey(castle.ModKey, 0x000A11), Release) { Data = ways });
        Walk(South, North);
        // What the judge looks for is all there, out of the way: the places to keep clear in a row, and a little floor under each end of the ways.
        foreach (var end in ExteriorCheck.Ends) Walk(end.At - new Vector3(0, 48, 0), end.At + new Vector3(0, 48, 0));
        foreach (var (place, i) in ExteriorCheck.Places.Select((p, i) => (p, i))) kept[place.Reference] = Castle(place.Reference, new(-20000, -32000 + 1000 * i, Ground));
        Door(0x000B01, South);
        Door(0x000B02, North);

        room.Controller();
        var (element, marker) = room.Element("Hunters", 1, "Court");
        room.Theme("Hunters", 1, element);
        Marker = marker;
    }

    readonly Dictionary<FormKey, PlacedObject> kept = new();

    /// <summary>A way 128 wide that people walk between two points, one north of the other.</summary>
    public void Walk(Vector3 south, Vector3 north)
    {
        short first = (short)ways.Vertices.Count;
        ways.Vertices.AddRange([Side(-64, south), Side(64, south), Side(64, north), Side(-64, north)]);
        ways.Triangles.AddRange([Face(1, 2), Face(2, 3)]);

        static P3Float Side(float x, Vector3 at) => new(at.X + x, at.Y, at.Z);
        NavmeshTriangle Face(short second, short third) => new() { Vertices = new(first, (short)(first + second), (short)(first + third)) };
    }

    /// <summary>Puts something that must stay clear somewhere (<see cref="ExteriorCheck.Places"/>).</summary>
    public void Move(FormKey place, Vector3 to) => kept[place].Placement.Position = new(to.X, to.Y, to.Z);

    public void Forget(FormKey place) => persistent.Persistent.Remove(kept[place]);

    /// <summary>Takes every way away.</summary>
    public void Close() => ways.Triangles.Clear();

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

    /// <summary>The lines about the pieces that rise over the walls and are only seen from near.</summary>
    public IReadOnlyList<string> OnlyNear()
    {
        var reader = Reader();
        var theme = new ThemeState.Theme(1);
        return new ExteriorCheck(reader, Seen).OnlyNear(theme, reader.Read(Outside.World, theme)).ToList();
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
