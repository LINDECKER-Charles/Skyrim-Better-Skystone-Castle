using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Glass of the empty places: BSC_Glass copies it from two references, which must be loaded with the places. It first makes
/// plain every shape that wears the stone, then turns to glass every shape that still wears it.</summary>
static class GlassChecks
{
    const string Plain = "BSC_PlainTemplateRef", Glass = "BSC_GlassTemplateRef", Stone = "BSC_CastStone";
    const int Disabled = 0x800;

    public static void Run(PluginSet plugins, Report report)
    {
        var stone = plugins.Main.TextureSets.Single(t => t.EditorID == Stone);
        if (SkinOf(plugins, Find(plugins, Plain).Template)?.FormKey != stone.FormKey) report.Problem($"{Plain} does not wear {Stone}: the places would never turn to glass");

        var glass = SkinOf(plugins, Find(plugins, Glass).Template);
        if (glass?.Diffuse == null) report.Problem($"{Glass} wears no texture of ours");
        else if (glass.Diffuse.GivenPath.Contains(stone.Diffuse.GivenPath, StringComparison.OrdinalIgnoreCase)) report.Problem($"{Glass} wears the texture of {Stone}: the glass would be made plain again");

        var rooms = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).Where(c => HasSpots(plugins, c)).Select(c => c.FormKey).ToHashSet();
        foreach (string name in new[] { Plain, Glass })
        {
            var (template, cell) = Find(plugins, name);
            if ((template.MajorRecordFlagsRaw & Disabled) != 0 || template.EnableParent != null) report.Problem($"{name} can be hidden: nothing could be copied from it");
            if (rooms.Any(r => r != cell)) report.Problem($"{name} is not in the room of every empty place");
        }
    }

    static (IPlacedObjectGetter Template, FormKey Cell) Find(PluginSet plugins, string name) =>
        plugins.Main.EnumerateMajorRecords<ICellGetter>()
            .SelectMany(c => c.Persistent.OfType<IPlacedObjectGetter>().Where(r => r.EditorID == name).Select(r => (r, c.FormKey))).Single();

    static ITextureSetGetter SkinOf(PluginSet plugins, IPlacedObjectGetter template) =>
        plugins.Links.Resolve<IStaticGetter>(template.Base.FormKey).Model?.AlternateTextures is [var only]
            && plugins.Links.TryResolve<ITextureSetGetter>(only.NewTexture.FormKey, out var skin) ? skin : null;

    static bool HasSpots(PluginSet plugins, ICellGetter cell) =>
        cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>()
            .Any(r => plugins.Links.TryResolve<IActivatorGetter>(r.Base.FormKey, out var shown) && shown.Script("BSC_CollectionSpot") != null);
}
