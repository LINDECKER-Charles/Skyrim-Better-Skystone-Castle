using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Rules 13 and 14: the FormIDs. The main file gives out its block, each theme its own, and scripts look up a few chosen numbers above
/// them all. A save knows a record by its number: a record out of place, one the Creation Kit made, or one that belongs to nothing, is found here.</summary>
static class BlockChecks
{
    public static void Run(PluginSet plugins, ThemeRules rules, Report report)
    {
        var workshop = Replicas.Ids(Replicas.Read()).ToHashSet();
        var own = plugins.Records.Values.Where(r => r.FormKey.ModKey == plugins.Main.ModKey).ToList();
        // The statics and lights that the patches and the themes name have chosen numbers too, and so has the map of the arcanaeum. DetailChecks sees to those of the levels of detail, SortShowChecks to those that the callers of a show name.
        var chosen = plugins.Sources.AllLookedUp.Concat(OwnObjects.Ids(OwnObjects.Read())).Append(ArcanaeumChecks.MapId).Append(LibraryWriter.SectionId).Append(BathWriter.RacksId).Concat(Detail.Ids).Concat(HallRoomsWriter.Ids).Concat(SortShowWriter.Places.SelectMany(p => new[] { p.Id, SortShowWriter.ClosingId(p) })).ToHashSet();
        foreach (var record in own)
        {
            uint id = record.FormKey.ID;
            if (id is >= FormKeyStore.ThemesEnd and < FormKeyStore.LookedUp)
                report.Problem($"{record} lies outside every block of FormIDs: the main one ends at {FormKeyStore.MainLast:X6}, the themes' at {FormKeyStore.ThemesEnd - 1:X6}");
            else if (id >= FormKeyStore.LookedUp && !chosen.Contains(id) && !workshop.Contains(id))
                report.Problem($"{record} lies among the FormIDs that scripts look up, from {FormKeyStore.LookedUp:X6}, but no script looks it up");
        }

        var keys = plugins.Keys;
        uint next = plugins.Main.ModHeader.Stats.NextFormID;
        uint highest = own.Select(r => r.FormKey.ID).Concat(keys == null ? [] : keys.Names.Keys).Where(id => id < FormKeyStore.LookedUp).DefaultIfEmpty(0u).Max();
        if (next < FormKeyStore.ThemesEnd) report.Problem($"the plugin's next FormID is {next:X6}, below {FormKeyStore.ThemesEnd:X6}: the Creation Kit would make records in the blocks of the themes");
        else if (next >= FormKeyStore.LookedUp)
            report.Problem($"the plugin's next FormID is {next:X6}, among the FormIDs that scripts look up, from {FormKeyStore.LookedUp:X6}: the Creation Kit would make records there");
        else if (next <= highest) report.Problem($"the plugin's next FormID is {next:X6}, not past {highest:X6}, which is already given");

        if (keys == null) report.Note("FormID blocks: no FormID files given, so the keys are not checked");
        else CheckKeys(keys, report);

        ThemeStates states;
        try
        {
            states = ThemeStates.Read(plugins.Main);
        }
        catch (InvalidOperationException)
        {
            report.Note("FormID blocks: the themes cannot be read, so their blocks are not checked");
            return;
        }
        if (keys != null) CheckThemeKeys(plugins, keys, states, own, report);
        if (states.HasThemes) CheckOrphans(plugins, states, own, report);
    }

    static void CheckKeys(KeyFiles keys, Report report)
    {
        foreach (var (key, id) in keys.Main)
            if (key.StartsWith(KeyFiles.ThemePrefix, StringComparison.Ordinal)) report.Problem($"{key} is in the main file of FormIDs, not in the file of its theme");
            else if (id is >= FormKeyStore.ThemesFirst and < FormKeyStore.LookedUp) report.Problem($"{key}, a key of the main file, has {id:X6}: past the main block");
    }

    static void CheckThemeKeys(PluginSet plugins, KeyFiles keys, ThemeStates states, List<Mutagen.Bethesda.Plugins.Records.IMajorRecordGetter> own, Report report)
    {
        foreach (var (file, ids) in keys.Themes)
        {
            if (states.Themes.FirstOrDefault(t => t.Key == file) is not { } theme)
            {
                report.Problem($"{KeyFiles.Folder}/{file}.json holds the FormIDs of a theme that the plugin does not have");
                continue;
            }
            foreach (var (key, id) in ids)
                if (!key.StartsWith($"{KeyFiles.ThemePrefix}{file}:", StringComparison.Ordinal)) report.Problem($"{key} is in the file of theme {file} without its prefix");
                else if (FormKeyStore.ThemeOf(id) != theme.Number) report.Problem($"{key} has {id:X6}, outside the block of theme {file}");
        }
        foreach (var record in own.Where(r => FormKeyStore.ThemeOf(r.FormKey.ID) > 0))
        {
            var theme = states.Themes.FirstOrDefault(t => t.Number == FormKeyStore.ThemeOf(record.FormKey.ID));
            if (theme == null || !keys.Themes.TryGetValue(theme.Key, out var ids) || !ids.Values.Contains(record.FormKey.ID))
                report.Problem($"{record} lies in the block of theme {theme?.Key ?? FormKeyStore.ThemeOf(record.FormKey.ID).ToString()} without a key in its file of FormIDs: "
                    + "the works did not make it, so the next run would hand its number to another record");
        }
    }

    /// Rule 14.
    static void CheckOrphans(PluginSet plugins, ThemeStates states, List<Mutagen.Bethesda.Plugins.Records.IMajorRecordGetter> own, Report report)
    {
        var glass = StandChecks.GlassMarkers(plugins).SelectMany(m => m).ToHashSet();
        foreach (var reference in own.OfType<IPlacedObjectGetter>().Where(r => FormKeyStore.ThemeOf(r.FormKey.ID) > 0))
        {
            int number = FormKeyStore.ThemeOf(reference.FormKey.ID);
            var theme = states.Themes.FirstOrDefault(t => t.Number == number);
            if (theme == null)
            {
                report.Problem($"{reference} lies in the block of theme {number}, which the plugin does not have");
                continue;
            }
            var markers = theme.Elements.Select(e => e.Marker).Append(theme.Showroom).Concat(glass).ToHashSet();
            bool belongs = reference.FormKey == theme.Reference || markers.Contains(reference.FormKey) || theme.Elements.Any(e => e.Reference == reference.FormKey)
                || (plugins.ParentOf(reference) is { } parent && markers.Contains(parent));
            if (!belongs) report.Problem($"{reference} lies in the block of theme {theme.Key} but is neither its reference, an element, one of its markers, nor a piece that follows them");
        }
    }
}
