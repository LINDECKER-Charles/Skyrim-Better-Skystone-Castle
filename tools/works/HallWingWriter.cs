using System.Drawing;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The wing of the new collections, behind the west wall of the exhibition: a gallery, two rooms for BadGremlins, one for the stolen goods, the tower of the skulls. It also tells the
/// game which of the two, the wing or the rest of the hall, the player can see (<see cref="Zone"/>). See docs/mods/hall-rooms.md.</summary>
sealed class HallWingWriter
{
    /// <summary>Start of the names among the FormIDs. The room or the doorway that a piece belongs to comes next, by its key in <c>hallrooms.json</c>, then the piece.</summary>
    public const string Prefix = "wing";

    /// <summary>RoomMarker and PortalMarker: what stands in no zone that the player sees into is not drawn.</summary>
    public static readonly FormKey RoomMarker = GoodsFactory.Vanilla("00001F"), PortalMarker = GoodsFactory.Vanilla("000020");

    /// The colours and the unknown field of the markers of the game.
    static readonly Color RoomColor = Color.FromArgb(0, 0, 128, 255), PortalColor = Color.FromArgb(0, 0, 0, 0);
    const float RoomUnknown = .2f, PortalUnknown = .25f;

    /// <summary>Depth of a portal: that of 3,055 of the 3,092 of the game.</summary>
    public const float PortalDepth = 2;

    /// <summary>What one sees from anywhere inside: boxes linked to one another, which count as one room.</summary>
    /// <param name="Boxes">The first one leads the others, as in the game.</param>
    public sealed record Zone(string Key, Layout.Box[] Boxes);

    /// <summary>The only place from which a zone is seen from another.</summary>
    /// <param name="Key">Doorway, by its key in <c>hallrooms.json</c>.</param>
    /// <param name="At">Middle of the opening, on the face that the two boxes share.</param>
    /// <param name="Size">Width and height.</param>
    /// <param name="From">A box of a zone: <c>zone:box</c>.</param>
    public sealed record Portal(string Key, float[] At, float[] Size, float Turn, string From, string To)
    {
        public P3Float Middle => new(At[0], At[1], At[2]);
    }

    /// <param name="Pieces">Keys start with the room or the doorway that they show with.</param>
    /// <param name="Walls">Invisible: they keep people and the player from a drop, or out of a place that is too low.</param>
    public sealed record Plan(Zone[] Zones, Portal[] Portals, Layout.Piece[] Pieces, Layout.Box[] Walls)
    {
        public static Plan Read() => Layout.Read<Plan>("hallwing");
    }

    readonly PluginBuilder plugin;
    readonly Cell cell;
    readonly P3Float origin;

    /// <param name="origin">Of the plan, in the cell: that of the gallery.</param>
    public HallWingWriter(PluginBuilder plugin, Cell cell, P3Float origin) => (this.plugin, this.cell, this.origin) = (plugin, cell, origin);

    public void Write(Plan plan)
    {
        var boxes = plan.Zones.SelectMany(PlaceZone).ToDictionary(b => b.Name, b => b.Placed);
        foreach (var portal in plan.Portals) PlacePortal(portal, boxes);
        foreach (var piece in plan.Pieces) plugin.Place(cell, Prefix, piece, origin);
        foreach (var wall in plan.Walls) plugin.Wall(cell, $"{Prefix}:{wall.Key}", origin + wall.Middle, wall.Extent);
        Console.WriteLine($"{plan.Pieces.Length} pieces and {plan.Walls.Length} invisible walls in the wing, {boxes.Count} room markers and {plan.Portals.Length} portal in the hall");
    }

    /// Each box names those that it touches, both ways, and one of them carries the mark: that is how the game writes 796 of its 806 groups.
    IEnumerable<(string Name, PlacedObject Placed)> PlaceZone(Zone zone)
    {
        var placed = zone.Boxes.Select(box =>
        {
            var room = plugin.Place(cell, $"zone:{zone.Key}:{box.Key}", RoomMarker, origin + box.Middle, default, persistent: true);
            room.Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = box.Extent, Color = RoomColor, Unknown = RoomUnknown };
            room.BoundHalfExtents = box.Extent / 2;
            return room;
        }).ToList();
        for (int i = 0; i < placed.Count; i++)
        {
            if (placed.Count > 1) placed[i].Unknown = (short)(i == 0 ? 1 : 0);
            for (int j = 0; j < placed.Count; j++)
                if (i != j && Touch(zone.Boxes[i], zone.Boxes[j])) placed[i].LinkedRooms.Add(new FormLink<IPlacedObjectGetter>(placed[j].FormKey));
        }
        return zone.Boxes.Select((box, i) => ($"{zone.Key}:{box.Key}", placed[i]));
    }

    void PlacePortal(Portal portal, IReadOnlyDictionary<string, PlacedObject> boxes)
    {
        var placed = plugin.Place(cell, $"zone:portal:{portal.Key}", PortalMarker, origin + portal.Middle, new(0, 0, portal.Turn * Geometry.Degree));
        placed.Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.PortalBox, Bounds = new(portal.Size[0], PortalDepth, portal.Size[1]), Color = PortalColor, Unknown = PortalUnknown };
        var sides = new Mutagen.Bethesda.Skyrim.Portal();
        sides.Origin.SetTo(boxes[portal.From].FormKey);
        sides.Destination.SetTo(boxes[portal.To].FormKey);
        placed.Portals = [sides];
    }

    /// <summary>True when two boxes share a face, or more.</summary>
    public static bool Touch(Layout.Box one, Layout.Box other) =>
        Enumerable.Range(0, 3).All(a => Math.Abs(one.At[a] - other.At[a]) <= (one.Size[a] + other.Size[a]) / 2 + .1f);
}
