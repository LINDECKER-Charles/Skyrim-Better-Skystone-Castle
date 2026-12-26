using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>What a save may keep where a published version had it goes to the place of this one: it has a marker that no save knows elsewhere, and a script that brings it there. In 0.4.0 the glass
/// casts of the Deep Armory had none: they stayed in the walls, at the places of 0.3.0, while their pieces came.</summary>
static class PlaceChecks
{
    /// Units, and degrees: what the scripts let pass.
    const float Near = 1, Turned = 1;

    public static void Run(PluginSet plugins, Places published, Report report)
    {
        if (published.Versions.Count == 0) return;
        var now = Places.Of(plugins);
        var used = new Lazy<HashSet<FormKey>>(() => plugins.Ours.SelectMany(m => m.EnumerateMajorRecords()).SelectMany(r => r.EnumerateFormLinks().Where(l => l.FormKey != r.FormKey)).Select(l => l.FormKey).ToHashSet());
        var needed = new HashSet<Places.Accepted>();
        int moved = 0;
        foreach (var (key, place) in now)
        {
            var piece = plugins.Links.Resolve<IPlacedGetter>(FormKey.Factory(key));
            var elsewhere = Elsewhere(key, place).ToList();
            if (elsewhere.Count == 0)
            {
                // In every game, a new one included: its script would take it there, and turn it as the marker is.
                if (WayBack.Of(plugins, piece, turned: true) is { } goal && !(now.TryGetValue(goal.FormKey.ToString(), out var there) && IsAt(there, place)))
                    report.Problem($"{NameOf(piece)} {key} goes to its marker {goal.FormKey}, which does not stand where it does");
                continue;
            }
            // A place that nothing goes to any more.
            if (piece is IPlacedObjectGetter { VirtualMachineAdapter: null } spot && spot.Base.FormKey == Heading && !used.Value.Contains(piece.FormKey)) continue;
            moved++;
            var problems = elsewhere.Select(e => Problem(piece, place, e.Version, e.Place)).Where(p => p != null).ToList();
            if (problems.Count == 0) continue;
            if (published.Exceptions.FirstOrDefault(e => e.What.Contains(key)) is { } excuse) needed.Add(excuse);
            else report.Problem(problems[0]);
        }
        foreach (var excuse in published.Exceptions.Where(e => !needed.Contains(e))) report.Problem($"accepted place \"{excuse.Why}\": it excuses nothing");
        report.Note($"{now.Count} references that a save can keep in place, {moved} elsewhere than in a published version ({string.Join(", ", published.Versions.Keys)}), {needed.Count} exception(s)");

        IEnumerable<(string Version, Places.Place Place)> Elsewhere(string key, Places.Place place) =>
            from version in published.Versions
            where version.Value.TryGetValue(key, out var was) && !IsAt(was, place)
            select (version.Key, version.Value[key]);

        string Problem(IPlacedGetter piece, Places.Place place, string version, Places.Place was)
        {
            string name = $"since {version}: {NameOf(piece)} {piece.FormKey}";
            if (was.Cell != place.Cell) return $"{name} went from the cell {was.Cell} to {place.Cell}: a save keeps it in the first one";
            bool turned = was.Apart(place) <= Near;
            string change = turned ? $"turned from {Text(was.Turn)} to {Text(place.Turn)}" : $"moved from {Text(was.At)} to {Text(place.At)}";
            if (turned && was.Turned(place, 2) <= Turned) return $"{name} {change}, and the scripts only look at the vertical: give it a new reference";
            if (WayBack.Of(plugins, piece, turned) is not { } marker) return $"{name} {change}, and nothing brings the one of a save there";
            if (!now.TryGetValue(marker.FormKey.ToString(), out var spot) || !IsAt(spot, place)) return $"{name} {change}, but its marker {marker.FormKey} stands elsewhere";
            if (Elsewhere(marker.FormKey.ToString(), spot).Select(e => e.Version).FirstOrDefault() is { } older) return $"{name} {change}, but its marker {marker.FormKey} moved too since {older}, and a save keeps that one as well: it needs a new one";
            return null;
        }

        string NameOf(IPlacedGetter piece)
        {
            var kind = piece switch { IPlacedObjectGetter o => o.Base.FormKey, IPlacedNpcGetter n => n.Base.FormKey, _ => FormKey.Null };
            return piece.EditorID ?? (plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(kind, out var found) ? found.EditorID : null) ?? "a reference";
        }
    }

    static readonly FormKey Heading = FormKey.Factory("000034:Skyrim.esm");

    static bool IsAt(Places.Place one, Places.Place other) => one.Cell == other.Cell && one.Apart(other) <= Near && Enumerable.Range(0, 3).All(axis => one.Turned(other, axis) <= Turned);

    static string Text(float[] values) => $"({string.Join(", ", values.Select(v => $"{v:0}"))})";
}
