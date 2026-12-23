using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Sections of the castle: boards across their doors until they are paid for.</summary>
sealed class SectionWriter
{
    const float BoardWidth = 250;
    const float RowStep = 138;

    readonly PluginBuilder plugin;
    readonly ILinkCache cache;
    readonly Dictionary<FormKey, FormKey> homes = new();
    readonly Cell office;
    readonly P3Float officeOrigin;

    /// <param name="castle">Plugin the doors belong to.</param>
    /// <param name="office">Cell that holds the controllers.</param>
    public SectionWriter(PluginBuilder plugin, ILinkCache cache, ISkyrimModGetter castle, Cell office, P3Float officeOrigin)
    {
        this.plugin = plugin;
        this.cache = cache;
        this.office = office;
        this.officeOrigin = officeOrigin;
        foreach (var cell in castle.EnumerateMajorRecords<ICellGetter>())
            foreach (var placed in cell.Persistent.Concat(cell.Temporary))
                homes[placed.FormKey] = cell.FormKey;
    }

    /// <param name="Name">Of the door, in the names of what is placed for it.</param>
    /// <param name="Side">Point on the side the player comes from.</param>
    record Opening(string Name, IPlacedObjectGetter Door, Cell Cell, P3Float Side);

    /// <summary>Section behind doors of the castle.</summary>
    public FormKey Write(Catalog.Section section)
    {
        var openings = section.Gates.Select(gate =>
        {
            var door = Door(FormKey.Factory(gate.Door));
            return new Opening(gate.Door, door, plugin.CellOf(homes[door.FormKey]), gate.Side ?? InFrontOf(door));
        }).ToList();
        return Write(section, "BSC_Section", openings);
    }

    /// <summary>Section behind a door of this mod.</summary>
    /// <param name="side">Point on the side the player comes from.</param>
    /// <param name="script">Extends BSC_Section: what the section does on top of being for sale.</param>
    public FormKey Write(Catalog.Section section, PlacedObject door, Cell cell, P3Float side, string script, params ScriptProperty[] properties) =>
        Write(section, script, [new Opening(door.FormKey.ToString(), door, cell, side)], properties);

    /// <summary>Section of a room that is already open: planks stand where its furniture will, and nothing closes the way.</summary>
    /// <param name="boards">The planks, relative to <paramref name="origin"/>.</param>
    /// <returns>The purchase, and the marker that shows once it is paid for.</returns>
    public (FormKey Control, FormKey Marker) Write(Catalog.Section section, Cell cell, P3Float origin, IReadOnlyList<Layout.Piece> boards, string script, params ScriptProperty[] properties)
    {
        var (control, shown) = Control(section, script, properties);
        PlaceBoards(section, control, shown, boards.Select(b => (cell, origin + b.Position, b.Rotation, b.Scale)));
        return (control, shown);
    }

    FormKey Write(Catalog.Section section, string script, IReadOnlyList<Opening> openings, params ScriptProperty[] more)
    {
        var loading = openings.Where(o => o.Door.TeleportDestination != null).Select(o => o.Door.FormKey).ToList();
        var (control, shown) = Control(section, script, loading.Count > 0 ? more.Append(Scripts.Of("Doors", loading)) : more);
        foreach (var inner in openings.Where(o => o.Door.TeleportDestination == null)) Block(inner, section.Key, shown);
        PlaceBoards(section, control, shown, openings.SelectMany(o => Boards(o).Select(b => (o.Cell, b.Position, b.Rotation, b.Scale))));
        return control;
    }

    (FormKey Control, FormKey Shown) Control(Catalog.Section section, string script, IEnumerable<ScriptProperty> more)
    {
        string key = "Section" + section.Key;
        var control = plugin.PlaceHidden(office, officeOrigin, "ref:" + key, $"BSC_{key}Ref");
        var shown = plugin.PlaceHidden(office, officeOrigin, "marker:" + key, $"BSC_{key}Marker", true).FormKey;
        control.VirtualMachineAdapter = Scripts.Attach(script,
            [.. plugin.Priced(key, section.Title, section.Price, section.Text, "Build it", "Not now"), Scripts.Of("Shown", shown), .. more]);
        return (control.FormKey, shown);
    }

    void PlaceBoards(Catalog.Section section, FormKey control, FormKey shown, IEnumerable<(Cell Cell, P3Float Position, P3Float Rotation, float Scale)> places)
    {
        var boards = plugin.Activator("boards:" + section.Key, "BSC_Boards" + section.Key, section.Title, "Build",
            @"Dungeons\Mines\Clutter\MineWoodplanks04.nif", PluginBuilder.Bounds(-4, -125, -66, 4, 125, 79));
        int count = 0;
        foreach (var (cell, position, rotation, scale) in places)
        {
            bool outside = !cell.Flags.HasFlag(Cell.Flag.IsInteriorCell);
            var board = plugin.Place(cell, $"boards:{section.Key}:{++count}", boards, position, rotation, scale, persistent: outside);
            board.EnableParent = PluginBuilder.Follow(shown, opposite: true);
            board.VirtualMachineAdapter = Scripts.Attach("BSC_WorksOffer", Scripts.Of("Purchase", control));
        }
    }

    /// An inner door loads no cell: nothing there would stop the people of the castle.
    void Block(Opening opening, string section, FormKey shown)
    {
        const float margin = 40, depth = 64;
        var door = opening.Door;
        var leaf = ShapeOf(door);
        float size = door.Scale ?? 1, width = leaf.Width * size + margin, height = leaf.Height * size + margin;
        plugin.Block(opening.Cell, $"path:{section}:{opening.Name}", door.Placement.Position + new P3Float(0, 0, height / 2),
            leaf.Wide == DoorShapes.Axis.X ? new(width, depth, height) : new(depth, width, height), door.Placement.Rotation.Z).EnableParent = PluginBuilder.Follow(shown, opposite: true);
    }

    IPlacedObjectGetter Door(FormKey key) => cache.Resolve<IPlacedObjectGetter>(key);

    /// The way back through a door puts the player on their side of it.
    P3Float InFrontOf(IPlacedObjectGetter door) => Door(door.TeleportDestination.Door.FormKey).TeleportDestination.Position;

    DoorShapes.Leaf ShapeOf(IPlacedObjectGetter door) => DoorShapes.Of(cache.Resolve<IDoorGetter>(door.Base.FormKey).Model.File.GivenPath);

    /// Rows of planks that cover four fifths of the door, on the side the player comes from.
    IEnumerable<(P3Float Position, P3Float Rotation, float Scale)> Boards(Opening opening)
    {
        var door = opening.Door;
        var leaf = ShapeOf(door);
        var at = door.Placement.Position;
        float turn = door.Placement.Rotation.Z, size = door.Scale ?? 1;

        if (leaf.Wide == DoorShapes.Axis.Flat)
        {
            yield return (new(at.X, at.Y, at.Z + leaf.Offset), new(90 * Geometry.Degree, 0, 90 * Geometry.Degree), .85f);
            yield break;
        }

        bool wideAlongX = leaf.Wide == DoorShapes.Axis.X;
        var across = Across(opening.Side, at, wideAlongX, turn);
        float facing = wideAlongX ? turn + 90 * Geometry.Degree : turn;
        float scale = MathF.Round((leaf.Width * size + 30) / BoardWidth, 2), step = RowStep * scale;
        int rows = Math.Max(2, (int)MathF.Round(leaf.Height * size * .8f / step));
        bool tiltAroundX = MathF.Abs(across.Y) <= .7f;

        for (int row = 0; row < rows; row++)
        {
            float tilt = (row % 2 == 0 ? 2.5f : -3) * Geometry.Degree, offset = leaf.Offset * size + row % 2 * 3;
            yield return (new(at.X + across.X * offset, at.Y + across.Y * offset, at.Z + 66 * scale + 4 + row * step),
                new(tiltAroundX ? tilt : 0, tiltAroundX ? 0 : tilt, (facing + row % 2 * 180 * Geometry.Degree) % (2 * MathF.PI)), scale);
        }
    }

    /// Unit vector from the door towards the player.
    static P3Float Across(P3Float side, P3Float at, bool wideAlongX, float turn)
    {
        var across = wideAlongX ? Geometry.Turned(0, 1, turn) : Geometry.Turned(1, 0, turn);
        bool behind = (side.X - at.X) * across.X + (side.Y - at.Y) * across.Y < 0;
        return behind ? new(-across.X, -across.Y, 0) : across;
    }
}
