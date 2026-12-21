using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Glass of the empty places: BSC_Glass copies it from two references, which must be loaded with the places. It makes plain,
/// then glass, every shape of a place, except that the shapes wearing BSC_CastClear are found by that diffuse and keep it.</summary>
static class GlassChecks
{
    const string Plain = "BSC_PlainTemplateRef", Glass = "BSC_GlassTemplateRef", Clear = "BSC_CastClear";
    const int Disabled = 0x800;

    public static void Run(PluginSet plugins, Report report)
    {
        string clear = plugins.Main.TextureSets.Single(t => t.EditorID == Clear).Diffuse?.GivenPath;
        if (string.IsNullOrEmpty(clear)) report.Problem($"{Clear} has no diffuse: the leaves and symbols of the places would turn to glass");
        else
            // What a template gives its shapes must not pass for the diffuse of the cleared ones: they would be kept see-through.
            foreach (string name in new[] { Plain, Glass })
                if (SkinOf(plugins, Find(plugins, name).Template)?.Diffuse?.GivenPath is { } worn && worn.Contains(clear, StringComparison.OrdinalIgnoreCase))
                    report.Problem($"{name} wears the diffuse of {Clear}: the places would vanish instead of turning to glass");

        if (SkinOf(plugins, Find(plugins, Glass).Template)?.Diffuse == null) report.Problem($"{Glass} wears no texture of ours");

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
