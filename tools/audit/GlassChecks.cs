using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Glass of the empty places: BSC_Glass copies it from two references, which must be loaded with the places. It makes plain,
/// then glass, every shape of a place, except that the shapes wearing BSC_CastClear are found by that diffuse and keep it. What cannot turn to
/// glass is hidden by name: the lists of these names are checked here, the names themselves by tools/scenery, which reads the meshes.</summary>
static class GlassChecks
{
    const string Plain = "BSC_PlainTemplateRef", Glass = "BSC_GlassTemplateRef", Clear = "BSC_CastClear";
    /// Each script of an empty place copies the two references of its own room.
    static readonly IReadOnlyList<(string Spot, string[] Templates)> Kinds = [("BSC_CollectionSpot", [Plain, Glass]), ("BSC_UniqueSpot", ["BSC_UniquePlainRef", "BSC_UniqueGlassRef"])];
    const int Disabled = 0x800;
    static readonly string[] Templates = ["Plain", "Glass"];
    const int MostEntries = 128;

    public static void Run(PluginSet plugins, Report report)
    {
        string clear = plugins.Main.TextureSets.Single(t => t.EditorID == Clear).Diffuse?.GivenPath;
        if (string.IsNullOrEmpty(clear)) report.Problem($"{Clear} has no diffuse: BSC_Glass would leave every place as it is");
        else
            // What a template gives its shapes must not pass for the diffuse of the cleared ones: they would be kept see-through.
            foreach (string name in new[] { Plain, Glass })
                if (SkinOf(plugins, Find(plugins, name).Template)?.Diffuse?.GivenPath is { } worn && worn.Contains(clear, StringComparison.OrdinalIgnoreCase))
                    report.Problem($"{name} wears the diffuse of {Clear}: the places would vanish instead of turning to glass");

        if (SkinOf(plugins, Find(plugins, Glass).Template)?.Diffuse == null) report.Problem($"{Glass} wears no texture of ours");

        foreach (var (script, templates) in Kinds)
        {
            var rooms = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).Where(c => HasSpots(plugins, c, script)).Select(c => c.FormKey).ToHashSet();
            if (rooms.Count == 0) continue;
            foreach (var (name, original) in templates.Zip(new[] { Plain, Glass }))
            {
                var (template, cell) = Find(plugins, name);
                if (template.Base.FormKey != Find(plugins, original).Template.Base.FormKey) report.Problem($"{name} is not the sample that {original} is");
                if (IsHideable(template)) report.Problem($"{name} can be hidden: nothing could be copied from it");
                if (rooms.Any(r => r != cell)) report.Problem($"{name} is not in the room of every empty place");
            }
        }
        CheckHiddenShapes(plugins, report);
        var cells = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>())
            .SelectMany(c => c.Persistent.Concat(c.Temporary).Select(r => (r.FormKey, Cell: c.FormKey))).DistinctBy(e => e.FormKey).ToDictionary(e => e.FormKey, e => e.Cell);
        CheckPieces(plugins, report, cells);
        CheckGivenSpots(plugins, report, cells);
    }

    /// An empty place finds its list through its chest: the marker of the chest is linked to it.
    static void CheckHiddenShapes(PluginSet plugins, Report report)
    {
        foreach (var (list, _) in Placed(plugins, "BSC_HiddenShapes"))
        {
            var script = list.Script("BSC_HiddenShapes");
            var (casts, shapes) = (script.Many("Casts"), script.Texts("Shapes"));
            if (casts.Count == 0 || casts.Count != shapes.Count) report.Problem($"{list} has {casts.Count} casts for {shapes.Count} shapes to hide");
            if (casts.Count > MostEntries) report.Problem($"{list} has {casts.Count} entries: a Papyrus array holds {MostEntries}");
            if (shapes.Any(string.IsNullOrWhiteSpace)) report.Problem($"{list} hides a shape without a name");
            foreach (var twice in casts.Zip(shapes).GroupBy(e => e).Where(g => g.Count() > 1)) report.Problem($"{list} hides {twice.Key.Second} of {twice.Key.First} twice");
            foreach (var cast in casts.Distinct())
            {
                var spot = plugins.Links.TryResolve<IActivatorGetter>(cast, out var shown) ? shown.SpotScript() : null;
                if (spot == null) report.Problem($"{list} hides shapes of {cast}, which is not an empty place");
                else if (Linked(plugins, Linked(plugins, spot.One("Vault"))) != list.FormKey) report.Problem($"{shown.EditorID} does not find {list}: the marker of its chest is not linked to it");
            }
        }
    }

    /// Pieces of other rooms, which are given their templates.
    static void CheckPieces(PluginSet plugins, Report report, IReadOnlyDictionary<FormKey, FormKey> cells)
    {
        foreach (var (piece, cell) in Placed(plugins, "BSC_GlassPiece"))
            foreach (string kind in Templates)
                CheckGiven(plugins, report, cells, piece, cell.FormKey, piece.Script("BSC_GlassPiece").One(kind), kind);
    }

    /// Empty places of a collection shown outside the Collection Hall: their cast is given the templates of their room, which a patch may only
    /// find in the main plugin.
    static void CheckGivenSpots(PluginSet plugins, Report report, IReadOnlyDictionary<FormKey, FormKey> cells)
    {
        foreach (var cell in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()))
            foreach (var spot in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>())
                if (GivenTemplates(plugins, spot) is { } script)
                    foreach (string kind in Templates)
                        CheckGiven(plugins, report, cells, spot, cell.FormKey, script.One(kind + "Template"), kind);
    }

    /// The script of the cast of a spot given templates of its own.
    static IScriptEntryGetter GivenTemplates(PluginSet plugins, IPlacedObjectGetter spot) =>
        plugins.Links.TryResolve<IActivatorGetter>(spot.Base.FormKey, out var shown) && shown.SpotScript() is { } script && Templates.Any(t => !script.One(t + "Template").IsNull) ? script : null;

    static void CheckGiven(PluginSet plugins, Report report, IReadOnlyDictionary<FormKey, FormKey> cells, IPlacedObjectGetter holder, FormKey cell, FormKey template, string kind)
    {
        if (template.IsNull || !plugins.Links.TryResolve<IPlacedObjectGetter>(template, out var placed)) report.Problem($"{holder} is given no template as {kind}");
        else if (placed.Base.FormKey != Find(plugins, kind == "Plain" ? Plain : Glass).Template.Base.FormKey) report.Problem($"{holder} copies {placed} as {kind}, which is not one of BSC_{kind}Template");
        else if (IsHideable(placed)) report.Problem($"{placed} can be hidden: {holder} could copy nothing from it");
        else if (cells.GetValueOrDefault(template) != cell) report.Problem($"{placed} is not in the room of {holder}");
    }

    static bool IsHideable(IPlacedObjectGetter template) => (template.MajorRecordFlagsRaw & Disabled) != 0 || template.EnableParent != null;

    /// References that carry a script, with their cell.
    static IEnumerable<(IPlacedObjectGetter Placed, ICellGetter Cell)> Placed(PluginSet plugins, string script) =>
        plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>())
            .SelectMany(c => c.Persistent.Concat(c.Temporary).OfType<IPlacedObjectGetter>().Where(r => r.Script(script) != null).Select(r => (r, c)));

    /// What GetLinkedRef answers: the link without a keyword.
    static FormKey Linked(PluginSet plugins, FormKey placed) =>
        plugins.Links.TryResolve<IPlacedObjectGetter>(placed, out var from) ? from.LinkedReferences.FirstOrDefault(l => l.KeywordOrReference.IsNull)?.Reference.FormKey ?? FormKey.Null : FormKey.Null;

    static (IPlacedObjectGetter Template, FormKey Cell) Find(PluginSet plugins, string name) =>
        plugins.Main.EnumerateMajorRecords<ICellGetter>()
            .SelectMany(c => c.Persistent.OfType<IPlacedObjectGetter>().Where(r => r.EditorID == name).Select(r => (r, c.FormKey))).Single();

    static ITextureSetGetter SkinOf(PluginSet plugins, IPlacedObjectGetter template) =>
        plugins.Links.Resolve<IStaticGetter>(template.Base.FormKey).Model?.AlternateTextures is [var only]
            && plugins.Links.TryResolve<ITextureSetGetter>(only.NewTexture.FormKey, out var skin) ? skin : null;

    /// Places that copy the templates of their kind, being given none of their own.
    static bool HasSpots(PluginSet plugins, ICellGetter cell, string script) =>
        cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>()
            .Any(r => plugins.Links.TryResolve<IActivatorGetter>(r.Base.FormKey, out var shown) && shown.Script(script) != null && GivenTemplates(plugins, r) == null);
}
