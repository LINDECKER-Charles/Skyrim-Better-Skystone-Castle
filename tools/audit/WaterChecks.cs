using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>What water pours from stays in sight as long as the water does. The goddess of the fountain was once sold as a statue: until the
/// player bought her, the water of her jug fell out of thin air.</summary>
static class WaterChecks
{
    const string Fall = @"effects\fxwaterfall";

    /// How far from its spout the water may begin.
    const float Reach = 20;

    public static void Run(PluginSet plugins, Report report)
    {
        var places = Places(plugins);
        int falls = 0;
        foreach (var (place, pieces) in places)
        {
            foreach (var fall in pieces.Where(p => IsFall(plugins, p) && StaysInSight(plugins, p)))
            {
                falls++;
                var spouts = pieces.Where(p => !IsFall(plugins, p) && Holds(plugins, p, fall.Placement.Position)).ToList();
                if (spouts.Count > 0 && !spouts.Any(s => StaysInSight(plugins, s)))
                    report.Problem($"{fall} in {place} pours from {string.Join(" or ", spouts)}, which may be hidden: the water would fall out of nothing");
            }
        }
        report.Note($"{falls} falls of water that always run");
    }

    /// <summary>Every object of the castle and of the main plugin as the game shows it, by cell; the cells of the world together.</summary>
    static Dictionary<string, List<IPlacedObjectGetter>> Places(PluginSet plugins)
    {
        var places = new Dictionary<string, Dictionary<FormKey, IPlacedObjectGetter>>();
        foreach (var cell in plugins.Castle.EnumerateMajorRecords<ICellGetter>().Concat(plugins.Main.EnumerateMajorRecords<ICellGetter>()))
        {
            string place = cell.Flags.HasFlag(Cell.Flag.IsInteriorCell) ? cell.FormKey.ToString() : Exterior.World;
            if (!places.TryGetValue(place, out var pieces)) places[place] = pieces = [];
            foreach (var piece in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().Where(p => p.Placement != null)) pieces[piece.FormKey] = piece;
        }
        return places.ToDictionary(p => p.Key, p => p.Value.Values.ToList());
    }

    static bool IsFall(PluginSet plugins, IPlacedObjectGetter piece) =>
        plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var item) && item is IModeledGetter { Model.File: { } model }
        && model.DataRelativePath.Path.Contains(Fall, StringComparison.OrdinalIgnoreCase);

    static bool Holds(PluginSet plugins, IPlacedObjectGetter piece, P3Float at) =>
        Geometry.BoxOf(piece.Base.FormKey, piece.Placement.Position, piece.Placement.Rotation, piece.Scale ?? 1, plugins.Links) is { } box
        && box.Overlaps(new(at - new P3Float(Reach, Reach, Reach), at + new P3Float(Reach, Reach, Reach)));

    /// <summary>Nothing hides it, or only the wall of a theme that takes its place.</summary>
    static bool StaysInSight(PluginSet plugins, IPlacedObjectGetter piece) =>
        !ThemeContext.IsHidden(piece)
        && (piece.EnableParent is not { } parent || plugins.Records.TryGetValue(parent.Reference.FormKey, out var marker) && ThemeStates.IsWall(marker.EditorID));
}
