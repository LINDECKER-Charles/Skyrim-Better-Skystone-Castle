using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>What the themes hide of the bare castle, one thing at a time: only scenery that nobody uses, walks on or looks for, and that some element
/// really hides.</summary>
static class ThemeHideChecks
{
    const string Hidden = nameof(CastleDecor.FixturePart.Hidden);

    public static void Run(ThemeContext themes)
    {
        var markers = themes.States.Fixtures.Where(f => f.Value.Part == Hidden).Select(f => f.Key).ToList();
        if (markers.Count == 0) return;
        var report = themes.Report;
        var replaced = themes.Members.SelectMany(m => m.Element.Replaces).ToHashSet();
        // A thing that a delivered theme hid keeps its marker, though no theme hides it any more.
        var delivered = themes.Rules.Delivered.Select(g => new FormKey(themes.Plugins.Main.ModKey, g.Id)).ToHashSet();
        foreach (var idle in markers.Where(m => !replaced.Contains(m) && !delivered.Contains(m))) report.Problem($"{themes.Name(idle)} is replaced by no element: what follows it would never go");
        foreach (var marker in markers.Where(m => themes.Plugins.Followers[m].Count() != 1)) report.Problem($"{themes.Name(marker)} has {themes.Plugins.Followers[marker].Count()} followers, not the one thing it hides");

        var things = markers.SelectMany(m => themes.Plugins.Followers[m]).ToDictionary(t => t.FormKey);
        var links = new[] { themes.Plugins.Castle, themes.Plugins.Main }.SelectMany(m => m.EnumerateMajorRecords()).SelectMany(r => r.EnumerateFormLinks()).Select(l => l.FormKey).Where(things.ContainsKey).ToHashSet();
        var walls = CastleDecorWriter.WallModels();
        foreach (var thing in things.Values)
        {
            if (!themes.Plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(thing.Base.FormKey, out var piece) || !Ground.IsScenery(piece))
                report.Problem($"{thing} goes with a theme, but its base is no static, light or sound: somebody uses it");
            if ((thing.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) != 0 || links.Contains(thing.FormKey)) report.Problem($"{thing} goes with a theme, but something looks for it");
            if (piece is not (IStaticGetter or IMoveableStaticGetter)) continue;
            var meshes = MeshesAround(themes, thing.FormKey).ToList();
            if (piece is IStaticGetter wall && CastleDecorWriter.IsWall(wall, walls) && Ground.IsWalked(thing, meshes, themes.Plugins.Links))
                report.Problem($"{thing} goes with a theme, but people walk on it, or along it");
            else if (Ground.IsStoodOn(thing, meshes, themes.Plugins.Links)) report.Problem($"{thing} goes with a theme, but people stand on it");
        }
    }

    static IEnumerable<INavigationMeshGetter> MeshesAround(ThemeContext themes, FormKey thing)
    {
        var cell = themes.Plugins.Main.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.Persistent.Concat(c.Temporary).Any(p => p.FormKey == thing));
        return cell == null ? [] : themes.Plugins.Castle.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey == cell.FormKey).Append(cell).SelectMany(c => c.NavigationMeshes);
    }
}
