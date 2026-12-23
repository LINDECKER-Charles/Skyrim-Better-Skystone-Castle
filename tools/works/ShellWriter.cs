using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Writes what brings the castle's own walls back in a save where a theme had hidden them (<see cref="Delivered"/>). Their markers keep their
/// numbers and start on, and <c>BSC_ThemeShells</c> turns them on. Until it has, in the very first moment of the load, the player stands on spare walls:
/// one more reference of the same static on the same spot, which follows a marker that no save knows. They need no script, and the script takes
/// them away room by room once both stand.</summary>
sealed class ShellWriter(PluginBuilder plugin, CastleDecorWriter decor)
{
    /// <summary>The reference that <c>BSC_ThemeShells.Get()</c> looks up by number.</summary>
    public const uint ReferenceId = 0x0F0013;

    /// <summary>The lists that the script looks up by number: a save that knows the reference without them would leave new properties empty.</summary>
    public const uint SparesId = 0x0F0020, SpareWitnessesId = 0x0F0021, WaysOutId = 0x0F0022;

    public const string Script = "BSC_ThemeShells", SparePrefix = "BSC_Spare_";

    /// <summary>The rooms of ours that were rebuilt since 2026-12-22. Whoever saved in one goes on the first load where its door leads.</summary>
    public static readonly string[] Rebuilt = ["BSC_DeepArmory", "BSC_Showroom", "BSC_CollectionHall"];

    /// <summary>EditorID of the door of a room of ours, seen from inside.</summary>
    public static string DoorOf(string room) => room + "DoorInside";

    /// <summary>Walls of each zone whose presence tells that the whole of it is there: the script looks for their models.</summary>
    public const int Witnesses = 3;

    /// <summary>Outside, the walls that are drawn from afar are persistent and all of them tell. The others come and go with their cell: this many
    /// in each cell tell for them.</summary>
    public const int CellWitnesses = 2;

    /// <summary>Walls that a delivered theme hid and that are still there, for the summary.</summary>
    public int Count { get; private set; }

    public int Zones { get; private set; }

    /// <summary>To call once every theme is written.</summary>
    /// <param name="cell">Where the reference of the script stands.</param>
    public void Write(Cell cell, P3Float origin, IReadOnlyList<Delivered.Group> delivered)
    {
        // Those with spare walls first: the script reads the lists side by side. The room that was built again needs none, as nobody stays in it
        // (BSC_ThemeShells.LeaveRebuiltRooms).
        var zones = decor.Keep(delivered).OrderBy(z => !NeedsSpares(z)).ToList();
        var spares = zones.Where(NeedsSpares).Select(z => Spare(cell, origin, z)).ToList();
        (Count, Zones) = (zones.Sum(z => z.Walls.Count), zones.Count);

        var reference = plugin.PlaceHidden(cell, origin, decor.Fixed("ref:ThemeShells", ReferenceId), "BSC_ThemeShellsRef");
        reference.VirtualMachineAdapter = Scripts.Attach(Script,
            Scripts.Of("Markers", plugin.FormList("ShellMarkers", "BSC_ShellMarkers", zones.Select(z => z.Marker))),
            Scripts.Of("Witnesses", plugin.FormList("ShellWitnesses", "BSC_ShellWitnesses", spares.Select(s => s.Own))));
        plugin.FormList(decor.Fixed("flst:Spares", SparesId), "BSC_Spares", spares.Select(s => s.Marker));
        plugin.FormList(decor.Fixed("flst:SpareWitnesses", SpareWitnessesId), "BSC_SpareWitnesses", spares.Select(s => s.Told));
        WriteWaysOut();
    }

    static bool NeedsSpares(CastleDecorWriter.Walled zone) => zone.Zone != Catalog.DeepArmory && zone.Walls.Count > 0;

    /// <returns>The marker of the spare walls of a zone, their witnesses, and those of the castle's own.</returns>
    (FormKey Marker, FormKey Told, FormKey Own) Spare(Cell cell, P3Float origin, CastleDecorWriter.Walled zone)
    {
        var marker = plugin.PlaceHidden(cell, origin, "marker:Spare:" + zone.Zone, SparePrefix + zone.Zone).FormKey;
        var witnesses = WitnessesOf(zone.Walls);
        // Most originals are not persistent, and making them so would lose them in a save: one more of a few of them, on the very same spot, answers for all.
        int twins = 0;
        var own = witnesses.Select(w => w.IsOutside && w.IsPersistent ? w.Reference.FormKey : Copy(CastleDecorWriter.WitnessKey(zone.Zone, ++twins), w, zone.Marker, persistent: true)).ToList();
        var spares = zone.Walls.ToDictionary(w => w, w => Copy("spare:" + w.Reference.FormKey, w, marker, witnesses.Contains(w)));
        return (marker, plugin.FormList("SpareWitnesses" + zone.Zone, "BSC_SpareWitnesses_" + zone.Zone, witnesses.Select(w => spares[w])),
            plugin.FormList("ShellWitnesses" + zone.Zone, "BSC_ShellWitnesses_" + zone.Zone, own));
    }

    /// <summary>The same static at the same place. What the original has besides, that decides how it looks, goes with it.</summary>
    FormKey Copy(string name, CastleDecorWriter.Wall wall, FormKey marker, bool persistent)
    {
        var original = wall.Reference;
        var copy = wall.IsOutside ? plugin.PlaceTwin(name, original.Base.FormKey, original, persistent)
            : plugin.Place(decor.CellOf(wall.Cell), name, original.Base.FormKey, original.Placement.Position, original.Placement.Rotation, original.Scale ?? 1, persistent: persistent);
        copy.Emittance.SetTo(original.Emittance.FormKeyNullable);
        copy.MultiBoundReference.SetTo(original.MultiBoundReference.FormKeyNullable);
        copy.EnableParent = PluginBuilder.Follow(marker);
        return copy.FormKey;
    }

    /// <summary>For each room that was rebuilt, its door and a marker where that door leads.</summary>
    void WriteWaysOut()
    {
        var ways = new List<FormKey>();
        foreach (string room in Rebuilt)
            if (plugin.Records.OfType<PlacedObject>().FirstOrDefault(p => p.EditorID == DoorOf(room)) is { TeleportDestination: { } leads } door)
            {
                var home = plugin.Written.EnumerateMajorRecords<Cell>().Single(c => c.Persistent.Any(p => p.FormKey == leads.Door.FormKey));
                ways.AddRange([door.FormKey, plugin.Place(home, "marker:WayOut:" + room, PluginBuilder.Marker, leads.Position, leads.Rotation, editorId: "BSC_WayOutOf" + room["BSC_".Length..], persistent: true).FormKey]);
            }
        plugin.FormList(decor.Fixed("flst:WaysOut", WaysOutId), "BSC_WaysOut", ways);
    }

    static IReadOnlyList<CastleDecorWriter.Wall> WitnessesOf(IReadOnlyList<CastleDecorWriter.Wall> walls)
    {
        if (!walls[0].IsOutside) return Spread(walls, Witnesses);
        return walls.Where(w => w.IsPersistent).Concat(walls.Where(w => !w.IsPersistent).GroupBy(w => Exterior.GridOf(w.Reference.Placement.Position)).OrderBy(g => g.Key.X).ThenBy(g => g.Key.Y)
            .SelectMany(g => Spread(g.ToList(), CellWitnesses))).ToList();
    }

    /// <summary>A few walls as far as possible from one another, the most central first: when they stand, so do those between them.</summary>
    static IReadOnlyList<CastleDecorWriter.Wall> Spread(IReadOnlyList<CastleDecorWriter.Wall> walls, int count)
    {
        var middle = walls.Aggregate(default(P3Float), (sum, w) => sum + w.Reference.Placement.Position) / walls.Count;
        var chosen = new List<CastleDecorWriter.Wall> { walls.MinBy(w => ((w.Reference.Placement.Position - middle).Magnitude, w.Reference.FormKey.ID)) };
        while (chosen.Count < Math.Min(count, walls.Count))
            chosen.Add(walls.Except(chosen).MaxBy(w => (chosen.Min(c => (w.Reference.Placement.Position - c.Reference.Placement.Position).Magnitude), w.Reference.FormKey.ID)));
        return chosen;
    }
}
