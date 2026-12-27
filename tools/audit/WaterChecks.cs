using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>What water pours from stays in sight as long as the water does. The goddess of the courtyard and the horn of the garden lounge were once
/// sold as decoration: until the player bought them, the water of their fountains fell out of thin air.</summary>
static class WaterChecks
{
    const string Fall = @"effects\fxwaterfall";
    static readonly string[] NotSolid = [@"effects\", @"water\", "marker"];

    /// How far from its spout the water may begin: 24 in the bath of the Company Hall, as Lazz placed it.
    const float Reach = 25;

    /// The walls and the stairs around hold the same spot in their bounds: the spout is the smallest piece there, and its copies.
    const float SameSize = 1.02f;

    public static void Run(PluginSet plugins, Report report)
    {
        var places = Places(plugins);
        int falls = 0;
        foreach (var (place, pieces) in places)
        {
            foreach (var fall in pieces.Where(p => IsFall(plugins, p) && StaysInSight(plugins, p)))
            {
                falls++;
                var around = pieces.Select(p => (Piece: p, Size: SizeAt(plugins, p, fall.Placement.Position))).Where(p => p.Size != null).ToList();
                var smallest = around.Min(p => p.Size);
                var spouts = around.Where(p => p.Size <= smallest * SameSize).Select(p => p.Piece).ToList();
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

    static bool IsFall(PluginSet plugins, IPlacedObjectGetter piece) => ModelOf(plugins, piece).Contains(Fall, StringComparison.OrdinalIgnoreCase);

    static string ModelOf(PluginSet plugins, IPlacedObjectGetter piece) =>
        plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var item) && item is IModeledGetter { Model.File: { } model } ? model.DataRelativePath.Path : "";

    /// <summary>Volume of the box of a solid piece that holds a spot; null when it does not hold it, or when the piece is only air, light or water.</summary>
    static float? SizeAt(PluginSet plugins, IPlacedObjectGetter piece, P3Float spot)
    {
        var reach = new P3Float(Reach, Reach, Reach);
        if (Geometry.BoxOf(piece.Base.FormKey, piece.Placement.Position, piece.Placement.Rotation, piece.Scale ?? 1, plugins.Links) is not { } box || !box.Overlaps(new(spot - reach, spot + reach))) return null;
        string model = ModelOf(plugins, piece);
        if (model.Length == 0 || NotSolid.Any(n => model.Contains(n, StringComparison.OrdinalIgnoreCase))) return null;
        var size = box.Max - box.Min;
        return size.X * size.Y * size.Z;
    }

    /// <summary>Nothing hides it, or only the wall of a theme that takes its place.</summary>
    static bool StaysInSight(PluginSet plugins, IPlacedObjectGetter piece) =>
        !ThemeContext.IsHidden(piece)
        && (piece.EnableParent is not { } parent || plugins.Records.TryGetValue(parent.Reference.FormKey, out var marker) && ThemeStates.IsWall(marker.EditorID));
}
