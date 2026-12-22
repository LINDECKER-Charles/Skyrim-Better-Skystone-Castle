using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The Skyshard Observatory: a walk-in box (BSC_SkyRoom) turns on a marker that every light and every glowing piece of the room
/// follows. The room must start dark, and the box must be one that the player walks into, not one that they point at. A patch may add to the
/// room: what it places there counts too, and its copy of the room keeps the lighting of the main plugin.</summary>
sealed class SkyRoomChecks
{
    const string Script = "BSC_SkyRoom";
    const int Disabled = 0x800;

    /// Layer of the boxes that a walking actor sets off. None given is the same.
    const uint WalkInLayer = 12;

    /// What a shape still shows of the lights around it: the game drops the others.
    const int MostLights = 4;

    /// Radius of the player's capsule, as BSC_SkyRoom counts it: a box whose bottom is higher above the feet never meets a player who walks in.
    const float Reach = 64;

    const Light.Flag Shadows = Light.Flag.ShadowSpotlight | Light.Flag.ShadowHemisphere | Light.Flag.ShadowOmnidirectional;

    readonly PluginSet plugins;
    readonly Report report;

    SkyRoomChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
    }

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new SkyRoomChecks(plugins, report);
        foreach (var cell in plugins.Main.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey.ModKey == plugins.Main.ModKey))
            foreach (var box in Placed(cell).Where(r => r.Script(Script) != null))
            {
                checks.CheckCopies(cell);
                checks.CheckRoom(Room(plugins, cell), box);
            }
    }

    static IEnumerable<IPlacedObjectGetter> Placed(ICellGetter cell) => cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>();

    /// <summary>What every plugin of ours places in the cell, the last one winning.</summary>
    static IReadOnlyList<IPlacedObjectGetter> Room(PluginSet plugins, ICellGetter cell) =>
        Copies(plugins, cell).SelectMany(Placed).GroupBy(r => r.FormKey).Select(g => g.Last()).ToList();

    static IEnumerable<ICellGetter> Copies(PluginSet plugins, ICellGetter cell) =>
        plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey == cell.FormKey));

    /// A patch that places things in the room carries a copy of the cell: the last one loaded decides how dark it is.
    void CheckCopies(ICellGetter cell)
    {
        foreach (var copy in Copies(plugins, cell).Where(c => !ReferenceEquals(c, cell)))
            if (!Equals(copy.Lighting, cell.Lighting) || copy.LightingTemplate.FormKey != cell.LightingTemplate.FormKey)
                report.Problem($"a patch lights {cell} otherwise than {plugins.Main.ModKey}: the room would not start dark");
    }

    void CheckRoom(IReadOnlyList<IPlacedObjectGetter> room, IPlacedObjectGetter box)
    {
        var script = box.Script(Script);
        CheckBox(room, box, script);
        if (!plugins.Records.TryGetValue(script.One("LitMarker"), out var found) || found is not IPlacedObjectGetter marker)
        {
            report.Problem($"{box} has no lit marker: the room would never light up");
            return;
        }
        if (!room.Contains(marker)) report.Problem($"{marker} is not in the room of {box}");
        if ((marker.MajorRecordFlagsRaw & (RecordChecks.PersistentFlag | Disabled)) != (RecordChecks.PersistentFlag | Disabled) || marker.EnableParent != null)
            report.Problem($"{marker} must be persistent and start disabled, with nothing to show it: the room would not start dark");
        if (plugins.Sources.LookedUp(Script) != marker.FormKey.ID) report.Problem($"{Script}.IsDark looks for another marker than {marker}: the Skyshard map would stay dark");

        var lit = room.Where(r => Follows(r, marker.FormKey)).ToList();
        var lights = room.Where(r => plugins.Links.TryResolve<ILightGetter>(r.Base.FormKey, out _)).ToList();
        foreach (var light in lights.Except(lit)) report.Problem($"{light} shines in the dark: it does not follow {marker}");
        foreach (var light in lights.Where(l => (plugins.Links.Resolve<ILightGetter>(l.Base.FormKey).Flags & Shadows) != 0))
            report.Problem($"{light} casts shadows: a room lit all at once cannot afford it");

        // The Skyshard map of a patch lights its own crystals and holds, and only once the room is lit: they start hidden, and the rest follows them.
        var lighted = ShardLights().Select(k => room.FirstOrDefault(r => r.FormKey == k)).Where(r => r != null && StartsHidden(r)).ToList();
        var shown = lit.Concat(lighted).Concat(room.Where(r => lighted.Any(l => Follows(r, l.FormKey)))).ToHashSet();
        foreach (var piece in room.Where(r => Glows(r) && Over(box, r.Placement.Position)).Except(shown))
            report.Problem($"{piece} shows in the dark: it does not follow {marker}");

        foreach (var piece in lit.Except(lights).Where(r => Placing.Bounds(plugins.Links, r) is not null))
        {
            var (low, high) = Placing.Bounds(plugins.Links, piece).Value;
            int reaching = lights.Count(l => Reaches(l, low, high));
            if (reaching > MostLights) report.Problem($"{piece} is reached by {reaching} lights, more than {MostLights}: the game drops the others");
        }
    }

    void CheckBox(IReadOnlyList<IPlacedObjectGetter> room, IPlacedObjectGetter box, IScriptEntryGetter script)
    {
        if (box.Primitive is not { Type: PlacedPrimitive.TypeEnum.Box } primitive)
        {
            report.Problem($"{box} has no box: nobody can walk into it");
            return;
        }
        if (box.CollisionLayer is { } layer && layer != WalkInLayer)
            report.Problem($"{box} is on collision layer {layer}, not {WalkInLayer}: walking in would never light the room{(layer == 15 ? " (15 is the layer of the boxes that the player points at)" : "")}");
        if (box.Placement.Rotation.Magnitude > 0.001f) report.Problem($"{box} is turned: {Script} only knows an upright box");
        var half = Half(primitive);
        if (Math.Abs(script.Number("HalfWidth") - half.X) > 0.5f || Math.Abs(script.Number("HalfLength") - half.Y) > 0.5f || Math.Abs(script.Number("HalfHeight") - half.Z) > 0.5f)
            report.Problem($"{box}: {Script} does not know the size of its box (half of its bounds, {half.X}, {half.Y}, {half.Z}), a save loaded inside would stay dark");
        CheckFloor(room, box, box.Placement.Position.Z - half.Z);
    }

    /// The player arrives through a door of the room, on its floor: the box must come down to their feet, or walking in never lights the room.
    void CheckFloor(IReadOnlyList<IPlacedObjectGetter> room, IPlacedObjectGetter box, float bottom)
    {
        foreach (var door in room.Where(r => r.TeleportDestination != null))
            if (plugins.Links.TryResolve<IPlacedObjectGetter>(door.TeleportDestination.Door.FormKey, out var other) && other.TeleportDestination is { } arrival
                && bottom > arrival.Position.Z + Reach)
                report.Problem($"{box}: its bottom is {bottom - arrival.Position.Z:0} above the floor where the player arrives through {door}: walking in would never light the room");
    }

    /// Mutagen gives the whole size of a primitive: the file keeps half of it, and the game reads that half on each side of the middle.
    static Vector3 Half(IPlacedPrimitiveGetter primitive) => new Vector3(primitive.Bounds.X, primitive.Bounds.Y, primitive.Bounds.Z) / 2;

    static bool Follows(IPlacedObjectGetter placed, FormKey parent) =>
        placed.EnableParent?.Reference.FormKey == parent && !placed.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);

    static bool StartsHidden(IPlacedObjectGetter placed) =>
        (placed.MajorRecordFlagsRaw & (RecordChecks.PersistentFlag | Disabled)) == (RecordChecks.PersistentFlag | Disabled) && placed.EnableParent == null;

    /// What a Skyshard map lights by script: the entries of the BSC_<TAG>_Lights lists, and both markers of those of the BSC_<TAG>_Zones lists.
    IEnumerable<FormKey> ShardLights()
    {
        IEnumerable<FormKey> Entries(string end) => plugins.Ours.SelectMany(m => m.FormLists).Where(l => l.EditorID?.EndsWith(end) == true).SelectMany(l => l.Items.Select(i => i.FormKey));
        var zones = Entries("_Zones").ToList();
        return Entries("_Lights").Concat(zones).Concat(zones.Select(z => plugins.Links.TryResolve<IPlacedObjectGetter>(z, out var zone) ? zone.Script("BSC_SkyZone")?.One("WholeMarker") : null).OfType<FormKey>());
    }

    /// Something of ours that the player would see shine: our own models, those of the patches, the landmarks and crystals that take the player
    /// away, and the effects.
    bool Glows(IPlacedObjectGetter placed) =>
        plugins.Ours.Any(m => m.ModKey == placed.Base.FormKey.ModKey) && plugins.Links.TryResolve<IStaticGetter>(placed.Base.FormKey, out _)
        || SkyTravelChecks.IsJourney(plugins, placed)
        || plugins.Links.TryResolve<IMoveableStaticGetter>(placed.Base.FormKey, out _);

    /// Above or below the box: the sky and the maps are over the room, not in it.
    static bool Over(IPlacedObjectGetter box, P3Float at) =>
        Math.Abs(at.X - box.Placement.Position.X) <= Half(box.Primitive).X && Math.Abs(at.Y - box.Placement.Position.Y) <= Half(box.Primitive).Y;

    bool Reaches(IPlacedObjectGetter light, Vector3 low, Vector3 high)
    {
        float radius = light.Radius ?? plugins.Links.Resolve<ILightGetter>(light.Base.FormKey).Radius;
        var at = Placing.ToVector(light.Placement.Position);
        return Vector3.Distance(at, Vector3.Clamp(at, low, high)) <= radius;
    }
}
