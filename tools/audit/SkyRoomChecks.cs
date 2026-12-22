using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The Skyshard Observatory: a walk-in box (BSC_SkyRoom) turns on a marker that every light and every glowing piece of the room
/// follows. The room must start dark, and the box must be one that the player walks into, not one that they point at.</summary>
sealed class SkyRoomChecks
{
    const string Script = "BSC_SkyRoom";
    const int Disabled = 0x800;

    /// Layer of the boxes that a walking actor sets off. None given is the same.
    const uint WalkInLayer = 12;

    /// What a shape still shows of the lights around it: the game drops the others.
    const int MostLights = 4;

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
                checks.CheckRoom(cell, box);
    }

    static IEnumerable<IPlacedObjectGetter> Placed(ICellGetter cell) => cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>();

    void CheckRoom(ICellGetter cell, IPlacedObjectGetter box)
    {
        var script = box.Script(Script);
        CheckBox(box, script);
        if (!plugins.Records.TryGetValue(script.One("LitMarker"), out var found) || found is not IPlacedObjectGetter marker)
        {
            report.Problem($"{box} has no lit marker: the room would never light up");
            return;
        }
        if (!Placed(cell).Contains(marker)) report.Problem($"{marker} is not in the room of {box}");
        if ((marker.MajorRecordFlagsRaw & (RecordChecks.PersistentFlag | Disabled)) != (RecordChecks.PersistentFlag | Disabled) || marker.EnableParent != null)
            report.Problem($"{marker} must be persistent and start disabled, with nothing to show it: the room would not start dark");
        if (plugins.Sources.LookedUp(Script) != marker.FormKey.ID) report.Problem($"{Script}.IsDark looks for another marker than {marker}: the Skyshard map would stay dark");

        var lit = Placed(cell).Where(r => r.EnableParent?.Reference.FormKey == marker.FormKey && !r.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)).ToList();
        var lights = Placed(cell).Where(r => plugins.Links.TryResolve<ILightGetter>(r.Base.FormKey, out _)).ToList();
        foreach (var light in lights.Except(lit)) report.Problem($"{light} shines in the dark: it does not follow {marker}");
        foreach (var light in lights.Where(l => (plugins.Links.Resolve<ILightGetter>(l.Base.FormKey).Flags & Shadows) != 0))
            report.Problem($"{light} casts shadows: a room lit all at once cannot afford it");
        foreach (var piece in Placed(cell).Where(r => Glows(r) && Over(box, r.Placement.Position)).Except(lit))
            report.Problem($"{piece} shows in the dark: it does not follow {marker}");

        foreach (var piece in lit.Except(lights).Where(r => Bounds(r) is not null))
        {
            var (low, high) = Bounds(piece).Value;
            int reaching = lights.Count(l => Reaches(l, low, high));
            if (reaching > MostLights) report.Problem($"{piece} is reached by {reaching} lights, more than {MostLights}: the game drops the others");
        }
    }

    void CheckBox(IPlacedObjectGetter box, IScriptEntryGetter script)
    {
        if (box.Primitive is not { Type: PlacedPrimitive.TypeEnum.Box } primitive)
        {
            report.Problem($"{box} has no box: nobody can walk into it");
            return;
        }
        if (box.CollisionLayer is { } layer && layer != WalkInLayer)
            report.Problem($"{box} is on collision layer {layer}, not {WalkInLayer}: walking in would never light the room{(layer == 15 ? " (15 is the layer of the boxes that the player points at)" : "")}");
        if (box.Placement.Rotation.Magnitude > 0.001f) report.Problem($"{box} is turned: {Script} only knows an upright box");
        var size = primitive.Bounds;
        if (Math.Abs(script.Number("HalfWidth") - size.X) > 0.5f || Math.Abs(script.Number("HalfLength") - size.Y) > 0.5f || Math.Abs(script.Number("HalfHeight") - size.Z) > 0.5f)
            report.Problem($"{box}: {Script} does not know the size of its box, a save loaded inside would stay dark");
    }

    /// Something of ours that the player would see shine: our own models and the effects.
    bool Glows(IPlacedObjectGetter placed) =>
        placed.Base.FormKey.ModKey == plugins.Main.ModKey && plugins.Links.TryResolve<IStaticGetter>(placed.Base.FormKey, out _)
        || plugins.Links.TryResolve<IMoveableStaticGetter>(placed.Base.FormKey, out _);

    /// Above or below the box: the sky and the maps are over the room, not in it.
    static bool Over(IPlacedObjectGetter box, P3Float at) =>
        Math.Abs(at.X - box.Placement.Position.X) <= box.Primitive.Bounds.X && Math.Abs(at.Y - box.Placement.Position.Y) <= box.Primitive.Bounds.Y;

    bool Reaches(IPlacedObjectGetter light, Vector3 low, Vector3 high)
    {
        float radius = light.Radius ?? plugins.Links.Resolve<ILightGetter>(light.Base.FormKey).Radius;
        var at = ToVector(light.Placement.Position);
        return Vector3.Distance(at, Vector3.Clamp(at, low, high)) <= radius;
    }

    /// Box around the model as placed: its bounds turned, scaled and moved.
    (Vector3 Low, Vector3 High)? Bounds(IPlacedObjectGetter placed)
    {
        if (!plugins.Links.TryResolve<IObjectBoundedGetter>(placed.Base.FormKey, out var shown) || shown.ObjectBounds is not { } bounds) return null;
        var corners = from x in new[] { bounds.First.X, bounds.Second.X }
                      from y in new[] { bounds.First.Y, bounds.Second.Y }
                      from z in new[] { bounds.First.Z, bounds.Second.Z }
                      select Turn(new Vector3(x, y, z) * (placed.Scale ?? 1), placed.Placement.Rotation) + ToVector(placed.Placement.Position);
        var all = corners.ToList();
        return (all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max));
    }

    /// The game turns around x, then y, then z, each one clockwise seen from the end of its axis.
    static Vector3 Turn(Vector3 point, P3Float rotation) =>
        Vector3.Transform(Vector3.Transform(Vector3.Transform(point, Matrix4x4.CreateRotationX(-rotation.X)), Matrix4x4.CreateRotationY(-rotation.Y)), Matrix4x4.CreateRotationZ(-rotation.Z));

    static Vector3 ToVector(P3Float point) => new(point.X, point.Y, point.Z);
}
