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

    public FormKey Write(Catalog.Section section)
    {
        string key = "Section" + section.Key;
        var control = plugin.PlaceHidden(office, officeOrigin, "ref:" + key, $"BSC_{key}Ref");
        var shown = plugin.PlaceHidden(office, officeOrigin, "marker:" + key, $"BSC_{key}Marker", true).FormKey;

        var properties = plugin.Priced(key, section.Title, section.Price, section.Text, "Build it", "Not now").Append(Scripts.Of("Shown", shown));
        var loading = section.Gates.Select(g => FormKey.Factory(g.Door)).Where(k => Door(k).TeleportDestination != null).ToList();
        if (loading.Count > 0) properties = properties.Append(Scripts.Of("Doors", loading));
        control.VirtualMachineAdapter = Scripts.Attach("BSC_Section", properties.ToArray());

        var boards = plugin.Activator("boards:" + section.Key, "BSC_Boards" + section.Key, section.Title, "Build",
            @"Dungeons\Mines\Clutter\MineWoodplanks04.nif", PluginBuilder.Bounds(-4, -125, -66, 4, 125, 79));
        foreach (var gate in section.Gates.Where(g => g.Side != null)) Block(gate, section.Key, shown);
        int count = 0;
        foreach (var gate in section.Gates)
            foreach (var (position, rotation, scale) in Boards(gate))
            {
                var door = FormKey.Factory(gate.Door);
                var cell = plugin.CellOf(homes[door]);
                bool outside = !cell.Flags.HasFlag(Cell.Flag.IsInteriorCell);
                var board = plugin.Place(cell, $"boards:{section.Key}:{++count}", boards, position, rotation, scale, persistent: outside);
                board.EnableParent = PluginBuilder.Follow(shown, opposite: true);
                board.VirtualMachineAdapter = Scripts.Attach("BSC_WorksOffer", Scripts.Of("Purchase", control.FormKey));
            }
        return control.FormKey;
    }

    /// An inner door loads no cell: nothing there would stop the people of the castle.
    void Block(Catalog.Gate gate, string section, FormKey shown)
    {
        const float margin = 40, depth = 64;
        var door = Door(FormKey.Factory(gate.Door));
        var leaf = DoorShapes.Of(cache.Resolve<IDoorGetter>(door.Base.FormKey).Model.File.GivenPath);
        float size = door.Scale ?? 1, width = leaf.Width * size + margin, height = leaf.Height * size + margin;
        plugin.Block(plugin.CellOf(homes[door.FormKey]), $"path:{section}:{gate.Door}", door.Placement.Position + new P3Float(0, 0, height / 2),
            leaf.Wide == DoorShapes.Axis.X ? new(width, depth, height) : new(depth, width, height), door.Placement.Rotation.Z).EnableParent = PluginBuilder.Follow(shown, opposite: true);
    }

    IPlacedObjectGetter Door(FormKey key) => cache.Resolve<IPlacedObjectGetter>(key);

    /// Rows of planks that cover four fifths of the door, on the side the player comes from.
    IEnumerable<(P3Float Position, P3Float Rotation, float Scale)> Boards(Catalog.Gate gate)
    {
        var door = Door(FormKey.Factory(gate.Door));
        var leaf = DoorShapes.Of(cache.Resolve<IDoorGetter>(door.Base.FormKey).Model.File.GivenPath);
        var at = door.Placement.Position;
        float turn = door.Placement.Rotation.Z, size = door.Scale ?? 1;

        if (leaf.Wide == DoorShapes.Axis.Flat)
        {
            yield return (new(at.X, at.Y, at.Z + leaf.Offset), new(90 * Geometry.Degree, 0, 90 * Geometry.Degree), .85f);
            yield break;
        }

        bool wideAlongX = leaf.Wide == DoorShapes.Axis.X;
        var across = Across(gate, door, at, wideAlongX, turn);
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

    /// Unit vector from the door towards the player: the way back through the door puts them on their side of it.
    P3Float Across(Catalog.Gate gate, IPlacedObjectGetter door, P3Float at, bool wideAlongX, float turn)
    {
        var side = gate.Side ?? Door(door.TeleportDestination.Door.FormKey).TeleportDestination.Position;
        var across = wideAlongX ? Geometry.Turned(0, 1, turn) : Geometry.Turned(1, 0, turn);
        bool behind = (side.X - at.X) * across.X + (side.Y - at.Y) * across.Y < 0;
        return behind ? new(-across.X, -across.Y, 0) : across;
    }
}
