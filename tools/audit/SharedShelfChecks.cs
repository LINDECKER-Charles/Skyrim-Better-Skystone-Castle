using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Furniture around a container that opens it too: the bookcases of the library of the Crafting Wing are one storage, wherever the player points. Each must look and read like the
/// container it opens, or he would take it for another one; and one that opens nothing is a container he cannot open.</summary>
static class SharedShelfChecks
{
    const string Script = "BSC_RegisterStand", Verb = "Open";

    /// Models that only our containers have: a chest of the game also stands where nobody opens it.
    const string Folder = @"BSC\Containers\";

    public static void Run(PluginSet plugins, Report report)
    {
        var models = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IContainerGetter>()).Select(ModelOf).Where(m => m?.StartsWith(Folder, StringComparison.OrdinalIgnoreCase) == true).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var placed = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).SelectMany(c => c.Persistent.Concat(c.Temporary).OfType<IPlacedObjectGetter>().Select(p => (Cell: c.FormKey, Piece: p))).ToList();
        var homes = placed.ToLookup(p => p.Piece.FormKey, p => p.Cell);
        int shelves = 0;
        foreach (var (cell, piece) in placed)
        {
            if (!plugins.Links.TryResolve<IActivatorGetter>(piece.Base.FormKey, out var shelf)) continue;
            var opened = piece.Script(Script)?.One("Register") is { } target && plugins.Records.TryGetValue(target, out var record) && record is IPlacedObjectGetter other
                && plugins.Links.TryResolve<IContainerGetter>(other.Base.FormKey, out var container) ? (Placed: other, Base: container) : default;
            if (opened.Base == null)
            {
                if (ModelOf(shelf) is { } model && models.Contains(model)) report.Problem($"{piece} looks like a container and opens none");
                continue;
            }
            shelves++;
            if (!homes[opened.Placed.FormKey].Contains(cell)) report.Problem($"{piece} opens {opened.Placed}, which is in another room");
            if (shelf.Name?.String != opened.Base.Name?.String) report.Problem($"{piece} is named \"{shelf.Name?.String}\" and opens \"{opened.Base.Name?.String}\": one storage has one name");
            if (shelf.ActivateTextOverride?.String != Verb) report.Problem($"{piece} says \"{shelf.ActivateTextOverride?.String}\", a container says \"{Verb}\"");
            if (!string.Equals(ModelOf(shelf), ModelOf(opened.Base), StringComparison.OrdinalIgnoreCase)) report.Problem($"{piece} does not look like {opened.Placed}, that it opens");
        }
        report.Note($"{shelves} pieces of furniture open a container beside them");
    }

    static string ModelOf(IModeledGetter record) => record.Model?.File.GivenPath;
}
