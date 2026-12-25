using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The register that fills the shelves of the library beside the Dining Hall. Its scripts reach everything by number, so that nothing tells them when a list is wrong: a shelf that is left
/// out would never fill, a paper among the books would stand on a shelf, and a hand that is missing or listed twice would keep a job from ending.</summary>
static class StudyShelfChecks
{
    public static void Run(PluginSet plugins, Report report)
    {
        var placed = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).SelectMany(c => c.Persistent.Concat(c.Temporary).OfType<IPlacedObjectGetter>().Select(p => (Cell: c.FormKey, Piece: p))).ToList();
        var registers = placed.Where(p => p.Piece.Script(StudyShelvesWriter.Register) != null).ToList();
        if (registers.Count == 0) return;
        if (registers.Count > 1) report.Problem($"{registers.Count} registers carry {StudyShelvesWriter.Register}, not one");
        var (cell, register) = registers[0];

        var stands = placed.Where(p => p.Piece.Script("BSC_RegisterStand")?.One("Register") == register.FormKey).Select(p => p.Piece).ToList();
        if (stands.Count != 1) report.Problem($"{register.EditorID} has {stands.Count} lecterns that open it");
        else
        {
            var away = register.Placement.Position - stands[0].Placement.Position;
            float scale = stands[0].Scale ?? 1;
            if (MathF.Abs(away.X) > 10 || MathF.Abs(away.Y) > 10 || away.Z < 95 * scale || away.Z > 103 * scale) report.Problem($"{register.EditorID} does not lie on its lectern: it is {away} from its foot");
        }
        if (!plugins.Links.TryResolve<IMessageGetter>(register.Script(StudyShelvesWriter.Register).One("Menu"), out var menu)
            || !menu.MenuButtons.Select(b => b.Text?.String).SequenceEqual(StudyShelvesWriter.MenuButtons))
            report.Problem($"the menu of {register.EditorID} does not have the buttons that {StudyShelvesWriter.Register} knows");

        var own = register.FormKey.ModKey;
        FormKey At(uint id) => new(own, id);
        var leader = placed.Select(p => p.Piece).FirstOrDefault(p => p.FormKey == At(StudyShelvesWriter.LeaderId))?.Script(StudyShelvesWriter.Leader);
        if (leader == null) report.Problem($"{StudyShelvesWriter.LeaderId:X6} does not carry {StudyShelvesWriter.Leader}: the register would say that the library is not built");

        // Every version of the cell: the shelves are those of the castle.
        var shelves = plugins.Masters.Concat(plugins.Ours).SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).Where(c => c.FormKey == cell).SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>()
            .Where(p => p.Base.FormKey == StudyShelvesWriter.Shelf).GroupBy(p => p.FormKey).ToDictionary(g => g.Key, g => g.Last());
        var listed = ListAt(plugins, At(StudyShelvesWriter.ShelvesId));
        foreach (var lost in shelves.Keys.Except(listed)) report.Problem($"the shelf {lost} would never fill: BSC_StudyShelfList does not have it");
        foreach (var stranger in listed.Except(shelves.Keys)) report.Problem($"BSC_StudyShelfList has {stranger}, which is no shelf of that room");
        foreach (var twice in listed.GroupBy(s => s).Where(g => g.Count() > 1)) report.Problem($"BSC_StudyShelfList has {twice.Key} twice: two hands would fill it at once");
        int places = shelves.Values.Sum(s => s.LinkedReferences.Count(l => plugins.Links.TryResolve<IKeywordGetter>(l.KeywordOrReference.FormKey, out var name) && StudyShelvesWriter.PlaceNames.Contains(name.EditorID ?? "")));
        if (leader != null && leader.Number("Places") != places) report.Problem($"{StudyShelvesWriter.Leader} counts {leader.Number("Places")} places on shelves that have {places}");

        var hands = ListAt(plugins, At(StudyShelvesWriter.HandsId));
        if (hands.Count == 0) report.Problem("nobody fills the shelves: BSC_StudyHands is empty");
        foreach (var twice in hands.GroupBy(h => h).Where(g => g.Count() > 1)) report.Problem($"BSC_StudyHands has {twice.Key} twice");
        foreach (var idle in hands.Where(h => placed.FirstOrDefault(p => p.Piece.FormKey == h).Piece?.Script(StudyShelvesWriter.Hand) == null)) report.Problem($"{idle} of BSC_StudyHands does not carry {StudyShelvesWriter.Hand}: a job would stop on it");

        var books = ListAt(plugins, At(StudyShelvesWriter.BooksId));
        if (books.Count == 0) report.Problem("BSC_StudyBooks is empty: the register would count no spare book");
        foreach (var other in books.Where(b => !plugins.Links.TryResolve<IBookGetter>(b, out _))) report.Problem($"BSC_StudyBooks has {other}, which is no book");
        foreach (var paper in Papers(plugins).Intersect(books)) report.Problem($"BSC_StudyBooks has {paper}, which the Great Library files as a paper: it would stand on a shelf");
    }

    /// <summary>What the cabinets of the Great Library hold: the routes name each container, then what goes there. A vault has a script, a cabinet has none.</summary>
    static IEnumerable<FormKey> Papers(PluginSet plugins)
    {
        var routes = plugins.Ours.SelectMany(m => m.FormLists).FirstOrDefault(l => l.EditorID == "BSC_LibraryRoutes");
        bool filing = false;
        foreach (var item in routes?.Items.Select(i => i.FormKey) ?? [])
            if (plugins.Links.TryResolve<IPlacedObjectGetter>(item, out var container)) filing = container.Script("BSC_LibraryVault") == null;
            else if (filing) yield return item;
    }

    static IReadOnlyList<FormKey> ListAt(PluginSet plugins, FormKey key) => plugins.Links.TryResolve<IFormListGetter>(key, out var list) ? list.Items.Select(i => i.FormKey).ToList() : [];
}
