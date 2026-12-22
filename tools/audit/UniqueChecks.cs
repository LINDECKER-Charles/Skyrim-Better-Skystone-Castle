using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Unique items of the Deep Armory: what the chests count, which record fills which place, and which item a quest may still need. That each piece has its cast is checked with
/// the other collections (<see cref="CollectionChecks"/>).</summary>
sealed class UniqueChecks
{
    public const string VaultScript = "BSC_UniqueVault";

    const string Vaults = "BSC_UniqueVaults", Guards = "BSC_UniqueQuestItems";

    /// What the scripts look up by number, and the name of the record that must be there.
    static readonly IReadOnlyList<(string Script, string[] Records)> LookedUp =
        [("BSC_Uniques", ["BSC_UniquesQuest", Vaults, "BSC_UniquePreview"]), ("BSC_QuestItems", [Guards]), ("BSC_UniqueSpot", ["BSC_UniquePlainRef", "BSC_UniqueGlassRef"])];

    readonly PluginSet plugins;
    readonly Report report;
    readonly Dictionary<FormKey, FormKey> owners = new();
    int places, records, suits;

    UniqueChecks(PluginSet plugins, Report report) => (this.plugins, this.report) = (plugins, report);

    public static void Run(PluginSet plugins, Report report)
    {
        // A plugin without the collection.
        if (!plugins.Main.Quests.Any(q => q.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_Uniques") == true)) return;
        new UniqueChecks(plugins, report).Run();
    }

    void Run()
    {
        foreach (var (script, names) in LookedUp)
        {
            var there = plugins.Sources.LookedUpBy(script).Select(id => plugins.Records.GetValueOrDefault(new FormKey(plugins.Main.ModKey, id))?.EditorID).ToHashSet();
            foreach (string name in names.Where(n => !there.Contains(n))) report.Problem($"{name} is not where {script} looks for it");
        }

        var placed = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).ToList();
        var chests = placed.Where(r => r.Script(VaultScript) != null).ToList();
        var listed = ListOf(plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == Vaults)?.FormKey ?? FormKey.Null);
        if (listed.Count != chests.Count || !listed.ToHashSet().SetEquals(chests.Select(c => c.FormKey))) report.Problem($"{Vaults} lists {listed.Count} chests, not exactly the {chests.Count} that hold unique items");
        foreach (var chest in chests) CheckChest(chest, placed);
        CheckGuards();
        report.Note($"  {places} unique items of {records} records in {chests.Count} chests, {suits} suits");
    }

    void CheckChest(IPlacedObjectGetter chest, IReadOnlyList<IPlacedObjectGetter> placed)
    {
        var script = chest.Script(VaultScript);
        var items = ListOf(script.One("Items"));
        places += items.Count;
        foreach (var twice in items.GroupBy(i => i).Where(g => g.Count() > 1)) report.Problem($"{chest.EditorID}: {twice.Key} has two places");

        // The versions of an item come right after the list that holds them, and nowhere else.
        var expected = new List<FormKey>();
        foreach (var entry in items)
        {
            var versions = plugins.Links.TryResolve<IFormListGetter>(entry, out var list) ? list.Items.Select(i => i.FormKey).ToList() : [entry];
            if (list != null)
            {
                if (versions.Count < 2) report.Problem($"{chest.EditorID}: {list.EditorID} holds {versions.Count} record, a place takes the item itself then");
                expected.AddRange(versions.Prepend(entry));
            }
            foreach (var version in versions)
            {
                records++;
                if (!plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(version, out var record) || record is not IItemGetter) report.Problem($"{chest.EditorID}: {version} is not something that the player carries");
                if (!owners.TryAdd(version, entry)) report.Problem($"{version} fills two places, {owners[version]} and {entry}");
            }
        }
        if (!ListOf(script.One("Variants")).SequenceEqual(expected)) report.Problem($"{chest.EditorID}: its Variants are not each list of Items followed by its records: some would find no place");

        var uncounted = ListOf(script.One("Uncounted"));
        var choices = ListOf(script.One("Choices")).Select(c => (Choice: c, Sides: ListOf(c).Select(ListOf).ToList())).Select(c => (c.Choice, c.Sides, Items: c.Sides.SelectMany(s => s).ToList())).ToList();
        foreach (var stranger in uncounted.Concat(choices.SelectMany(c => c.Items)).Where(i => !items.Contains(i))) report.Problem($"{chest.EditorID}: {stranger} counts apart, but has no place in it");
        foreach (var (choice, sides, _) in choices.Where(c => c.Sides.Count < 2 || c.Sides.Any(s => s.Count == 0))) report.Problem($"{chest.EditorID}: {choice} is a choice between {sides.Count(s => s.Count > 0)} sides");
        foreach (var twice in uncounted.Concat(choices.SelectMany(c => c.Items)).GroupBy(i => i).Where(g => g.Count() > 1)) report.Problem($"{chest.EditorID}: {twice.Key} is counted in two ways");

        int registers = placed.Count(r => r.Script("BSC_UniqueLedger")?.One("Vault") == chest.FormKey);
        if (registers != 1) report.Problem($"{chest.EditorID} has {registers} registers");
        foreach (var suit in placed.Select(r => r.Script("BSC_UniqueSuit")).Where(s => s?.One("Vault") == chest.FormKey))
        {
            suits++;
            var pieces = ListOf(suit.One("Suit"));
            if (pieces.Count < 2 || pieces.Any(p => !items.Contains(p))) report.Problem($"{chest.EditorID}: the suit {suit.One("Suit")} holds {pieces.Count} pieces, {pieces.Count(p => !items.Contains(p))} of them without a place there");
        }
        foreach (var piece in ListOf(script.One("Pieces")))
            if (plugins.Links.TryResolve<IPlacedObjectGetter>(piece, out var reference) && plugins.Links.TryResolve<IActivatorGetter>(reference.Base.FormKey, out var shown)
                && shown.Script("BSC_CollectionPiece") is { } given && given.Properties.OfType<IScriptBoolPropertyGetter>().Any(p => p.Name == "Readable" && p.Data)
                && !(plugins.Links.TryResolve<IBookGetter>(given.One("Item"), out var book) && book.VirtualMachineAdapter == null))
                report.Problem($"{shown.EditorID} opens a copy of {given.One("Item")}, which is not a plain book: its script would run, or nothing would open");
    }

    /// <summary>Without Papyrus Extender, the list is all that keeps the item of a quest on the player.</summary>
    void CheckGuards()
    {
        var all = ListOf(plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == Guards)?.FormKey ?? FormKey.Null);
        foreach (var twice in all.GroupBy(i => i).Where(g => g.Count() > 1)) report.Problem($"{Guards} lists {twice.Key} twice: only its first group would be found");
        var guarded = new Dictionary<FormKey, IReadOnlyList<FormKey>>();
        IReadOnlyList<FormKey> quests = null;
        foreach (var entry in all)
            if (plugins.Links.TryResolve<IFormListGetter>(entry, out _))
            {
                quests = ListOf(entry);
                foreach (var other in quests.Where(q => !plugins.Links.TryResolve<IQuestGetter>(q, out _))) report.Problem($"{Guards}: {entry} holds {other}, which is not a quest");
            }
            else if (quests == null) report.Problem($"{Guards} starts with {entry}: no quest comes before it");
            else guarded[entry] = quests;

        foreach (var quest in plugins.Masters.SelectMany(m => m.Quests))
            foreach (var alias in quest.Aliases.Where(a => a.Flags?.HasFlag(QuestAlias.Flag.QuestObject) == true))
                if (alias.CreateReferenceToObject?.Object.FormKey is { } item && owners.ContainsKey(item) && guarded.GetValueOrDefault(item)?.Contains(quest.FormKey) != true)
                    report.Problem($"{item} belongs to {quest.EditorID} while it runs, and {Guards} does not say so: the register would take it");
    }

    IReadOnlyList<FormKey> ListOf(FormKey key) => plugins.Links.TryResolve<IFormListGetter>(key, out var list) ? list.Items.Select(i => i.FormKey).ToList() : [];
}
