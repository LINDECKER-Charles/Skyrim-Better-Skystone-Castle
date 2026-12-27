using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Replicas of the unique items that a quest takes back, or that the game wants elsewhere: each of these items has one, and no other. Its recipe only shows once the quest took the original, and while
/// the player has neither, or for the others as soon as he has the original and no replica; the place of the original takes it; and it is nothing but a copy.</summary>
sealed class ReplicaChecks
{
    /// <param name="Item">The original that the place shows.</param>
    /// <param name="Quest">Quest that takes it.</param>
    /// <param name="Stages">Stages that are only reached once it is gone. Where each one was read: docs/REPLICAS.md.</param>
    /// <param name="Kept">Nothing takes it for good, and it has a place, a lock or a buyer elsewhere. The stages, if any, tell that the player once had it.</param>
    public sealed record Loss(string Item, string Quest, bool Kept, params int[] Stages)
    {
        public Loss(string item, string quest, params int[] stages) : this(item, quest, false, stages) { }
    }

    /// <summary>What the quests of the game never let the player keep, then what they want elsewhere. Written a second time on purpose: the generator has its own list.</summary>
    public static readonly IReadOnlyList<Loss> Game =
    [
        // The Jagged Crown, for Tullius or for Ulfric, whichever side the player starts on and gives it to.
        new("0DA750:Skyrim.esm", "02D75C:Skyrim.esm", 190, 220), new("0DA750:Skyrim.esm", "02610B:Skyrim.esm", 190, 220),
        new("03A070:Skyrim.esm", "021555:Skyrim.esm", 45),
        new("09DFBB:Skyrim.esm", "09DD77:Skyrim.esm", 200), new("09DFF5:Skyrim.esm", "09DD77:Skyrim.esm", 200),
        new("09E01F:Skyrim.esm", "026C4D:Skyrim.esm", 170, 250),
        new("0247F9:Dragonborn.esm", "0247F8:Dragonborn.esm", 20),
        new("03A3DD:Skyrim.esm", "02D512:Skyrim.esm", 35, 40),
        new("00575B:Dawnguard.esm", "005817:Dawnguard.esm", 225),
        new("03292F:Skyrim.esm", "0242BA:Skyrim.esm", 240),
        new("0DF202:Skyrim.esm", "0D0800:Skyrim.esm", 190),
        new("04E4E6:Skyrim.esm", "04E4E1:Skyrim.esm", 200),
        new("0A34F8:Skyrim.esm", "01F257:Skyrim.esm", 20, 50),
        new("008426:Dawnguard.esm", "00594C:Dawnguard.esm", 200),

        // What the player may keep, and that a stand, a lock, a buyer or a giver of the game also wants.
        new("01994F:Skyrim.esm", "04C6C2:Skyrim.esm", true, 80, 85),
        new("1092B8:Skyrim.esm", null, true),
        new("019958:Skyrim.esm", "04C6C2:Skyrim.esm", true, 20, 25),
        new("019952:Skyrim.esm", "04C6C2:Skyrim.esm", true, 30, 35),
        new("060CC2:Skyrim.esm", "04C6C2:Skyrim.esm", true, 40, 45),
        new("06F266:Skyrim.esm", "04C6C2:Skyrim.esm", true, 50, 55),
        new("05598C:Skyrim.esm", "04C6C2:Skyrim.esm", true, 60, 65),
        new("019954:Skyrim.esm", "04C6C2:Skyrim.esm", true, 70, 75),
        new("061CB9:Skyrim.esm", null, true),
        new("061CAB:Skyrim.esm", null, true),
        new("061CA5:Skyrim.esm", null, true),
        new("061CC1:Skyrim.esm", null, true),
        new("061CC2:Skyrim.esm", null, true),
        new("061CC0:Skyrim.esm", null, true),
        new("061CC9:Skyrim.esm", null, true),
        new("061C8B:Skyrim.esm", null, true),
        new("061CD6:Skyrim.esm", null, true),
        new("061CCA:Skyrim.esm", null, true),
        new("012F97:Dawnguard.esm", null, true),
        new("012FC3:Dawnguard.esm", null, true),
        new("019ABC:Dawnguard.esm", null, true),
        new("019ABD:Dawnguard.esm", null, true),
        new("019ABB:Dawnguard.esm", null, true),
        new("0AADB6:Skyrim.esm", null, true),
        new("0AADB7:Skyrim.esm", null, true),
        new("01CAC0:Dragonborn.esm", null, true),
        new("01CAC1:Dragonborn.esm", null, true),
        new("0B634C:Skyrim.esm", null, true),
        new("05AF48:Skyrim.esm", null, true),
        new("0ED417:Skyrim.esm", null, true),
        new("07C260:Skyrim.esm", null, true),
        new("039647:Skyrim.esm", "039645:Skyrim.esm", true, 100, 110),
        new("08CDFA:Skyrim.esm", null, true),
        new("0AB7BB:Skyrim.esm", null, true),
        new("04B56C:Skyrim.esm", null, true),
        new("0663D7:Skyrim.esm", null, true),
        new("0AB703:Skyrim.esm", "0C1ACC:Skyrim.esm", true, 21, 30),
        new("0F5D2D:Skyrim.esm", null, true),
        new("0956B5:Skyrim.esm", "01CEF6:Skyrim.esm", true, 200),
        new("08FFDE:Skyrim.esm", "08ADFA:Skyrim.esm", true, 20, 30),
        new("08FFDF:Skyrim.esm", "08ADFA:Skyrim.esm", true, 20, 30),
        new("00A89E:Dawnguard.esm", "002853:Dawnguard.esm", true, 100),
        new("06A13C:Skyrim.esm", "06A119:Skyrim.esm", true, 40),
        new("01BCBC:Skyrim.esm", "01EA58:Skyrim.esm", true, 10),
        new("02996F:Skyrim.esm", "01CEF5:Skyrim.esm", true, 30),
        new("02D513:Skyrim.esm", "02D512:Skyrim.esm", true, 30),
        new("011A13:Dawnguard.esm", "005DA9:Dawnguard.esm", true, 200),
        new("0118F9:Dawnguard.esm", "005DA9:Dawnguard.esm", true, 30),
        new("000800:Dawnguard.esm", "002853:Dawnguard.esm", true, 200),
        new("01C4E6:Skyrim.esm", "01BFC4:Skyrim.esm", true, 150),
        new("0C891D:Skyrim.esm", null, true),
        new("03532C:Skyrim.esm", "02D512:Skyrim.esm", true, 20),
        new("053379:Skyrim.esm", "05331C:Skyrim.esm", true, 30, 200),
        new("021EA3:Skyrim.esm", null, true),
        new("02584C:Skyrim.esm", null, true),
        new("002B29:Dawnguard.esm", "0163CD:Dawnguard.esm", true, 150, 200),
        new("0940D8:Skyrim.esm", null, true),
    ];

    const string PieceScript = "BSC_ReplicaPiece";

    static readonly FormKey PlayerRef = FormKey.Factory("000014:Skyrim.esm");

    readonly PluginSet plugins;
    readonly Report report;
    readonly ILookup<FormKey, (FormKey Quest, int Stage)> lost;
    readonly HashSet<FormKey> wanted, kept;

    /// Of each replica: the chest that takes it, and everything that fills the same place.
    readonly Dictionary<FormKey, (IPlacedObjectGetter Chest, IReadOnlyList<FormKey> Records)> replicas = new();

    ReplicaChecks(PluginSet plugins, IReadOnlyList<Loss> losses, Report report) =>
        (this.plugins, this.report, wanted, kept, lost) = (plugins, report, losses.Select(l => FormKey.Factory(l.Item)).ToHashSet(), losses.Where(l => l.Kept).Select(l => FormKey.Factory(l.Item)).ToHashSet(), losses.SelectMany(l => l.Stages.Select(s => (Item: FormKey.Factory(l.Item), Quest: FormKey.Factory(l.Quest), Stage: s))).ToLookup(l => l.Item, l => (l.Quest, l.Stage)));

    public static void Run(PluginSet plugins, IReadOnlyList<Loss> losses, Report report)
    {
        var chests = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(r => r.Script(UniqueChecks.VaultScript) != null).ToList();
        // Without the collection, there is nothing to replace.
        if (chests.Count > 0) new ReplicaChecks(plugins, losses, report).Run(chests);
    }

    void Run(IReadOnlyList<IPlacedObjectGetter> chests)
    {
        foreach (var chest in chests) CheckPlaces(chest);
        foreach (var item in wanted.Where(i => !replicas.Values.Any(r => r.Records.Contains(i)))) report.Problem($"{Name(item)} is {(kept.Contains(item) ? "wanted elsewhere" : "taken back by a quest")}, and has no replica");

        if (replicas.Count == 0) return;

        var bench = CheckBench();
        var recipes = plugins.Ours.SelectMany(m => m.ConstructibleObjects).ToList();
        foreach (var (replica, (chest, records)) in replicas)
        {
            CheckCopy(replica, records[0]);
            var made = recipes.Where(r => r.CreatedObject.FormKey == replica).ToList();
            if (made.Count != 1) report.Problem($"{Name(replica)} has {made.Count} recipes");
            foreach (var recipe in made) CheckRecipe(recipe, bench, chest, records);
        }
        foreach (var stray in recipes.Where(r => bench.HasValue && r.WorkbenchKeyword.FormKey == bench.Value && !replicas.ContainsKey(r.CreatedObject.FormKey)))
            report.Problem($"{stray.EditorID} makes {Name(stray.CreatedObject.FormKey)}, which is the replica of nothing");
        report.Note($"  {replicas.Count} replicas");
    }

    // ---- The place

    void CheckPlaces(IPlacedObjectGetter chest)
    {
        var script = chest.Script(UniqueChecks.VaultScript);
        var (items, pieces, copies) = (ListOf(script.One("Items")), ListOf(script.One("Pieces")), ListOf(script.One("Replicas")));
        var uncounted = ListOf(script.One("Uncounted"));
        for (int i = 0; i < items.Count; i++)
        {
            var records = plugins.Links.TryResolve<IFormListGetter>(items[i], out _) ? ListOf(items[i]) : [items[i]];
            var ours = records.Where(r => PluginSet.IsOurs(r.ModKey)).ToList();
            bool taken = records.Any(wanted.Contains);
            foreach (var copy in ours) replicas.TryAdd(copy, (chest, records));
            if (ours.Count > 0 && !taken) report.Problem($"{Name(records[0])} has a replica, and no quest takes it back nor does anything want it elsewhere");
            if (ours.Count == 0) continue;
            if (ours.Count > 1 || records[^1] != ours[0]) report.Problem($"{Name(records[0])}: its place takes {ours.Count} replicas, and must take one, after the original");
            if (ours.Any(o => !copies.Contains(o))) report.Problem($"{chest.EditorID} does not know that {Name(ours[0])} is a replica: the original would not replace it");
            if (uncounted.Contains(items[i])) report.Problem($"{Name(records[0])} can be on display as a replica, and does not count");
            if (i < pieces.Count && plugins.Links.TryResolve<IPlacedObjectGetter>(pieces[i], out var placed) && plugins.Links.TryResolve<IActivatorGetter>(placed.Base.FormKey, out var shown)
                && !(shown.Script(PieceScript) is { } says && says.One("Item") == items[i] && says.One("Vault") == chest.FormKey))
                report.Problem($"{shown.EditorID} does not say whether it is a replica");
        }
        foreach (var stranger in copies.Where(c => !items.Any(i => i == c || ListOf(i).Contains(c)))) report.Problem($"{chest.EditorID}: the replica {Name(stranger)} has no place in it");
    }

    // ---- The copy

    void CheckCopy(FormKey replica, FormKey original)
    {
        if (!plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(replica, out var copy) || !plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(original, out var real))
        {
            report.Problem($"{replica} or {original} is missing");
            return;
        }
        string name = Name(replica);
        if (copy is IEnchantableGetter { ObjectEffect.IsNull: false }) report.Problem($"{name} is enchanted: a replica has no power");
        if (copy is IHaveVirtualMachineAdapterGetter { VirtualMachineAdapter.Scripts.Count: > 0 }) report.Problem($"{name} runs a script: a replica has no power");
        if (copy is IKeywordedGetter<IKeywordGetter> { Keywords: { } keywords })
            foreach (var key in keywords.Where(k => plugins.Links.TryResolve<IKeywordGetter>(k.FormKey, out var word) && word.EditorID.Contains("Daedric", StringComparison.Ordinal))) report.Problem($"{name} has the keyword {Name(key.FormKey)} of a real artifact");
        if ((copy as INamedGetter)?.Name?.StartsWith("Replica of ", StringComparison.Ordinal) != true) report.Problem($"{name} does not say that it is a replica");
        if (ModelOf(copy) is var model && (model == null || !string.Equals(model, ModelOf(real), StringComparison.OrdinalIgnoreCase))) report.Problem($"{name} does not look like {Name(original)}");
        foreach (var quest in plugins.Ours.SelectMany(m => m.Quests).Where(q => q.Aliases.Any(a => a.Flags?.HasFlag(QuestAlias.Flag.QuestObject) == true && a.CreateReferenceToObject?.Object.FormKey == replica)))
            report.Problem($"{name} is a quest item of {quest.EditorID}: the player could not let go of it");
    }

    static string ModelOf(IMajorRecordGetter record) => record is IArmorGetter armor ? armor.WorldModel?.Male?.Model?.File.GivenPath : (record as IModeledGetter)?.Model?.File.GivenPath;

    // ---- The bench and the recipes

    /// <returns>The keyword of its recipes.</returns>
    FormKey? CheckBench()
    {
        var benches = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>())
            .Where(r => plugins.Links.TryResolve<IFurnitureGetter>(r.Base.FormKey, out var f) && PluginSet.IsOurs(f.FormKey.ModKey) && f.WorkbenchData?.BenchType == WorkbenchData.Type.CreateObject).ToList();
        if (benches.Count != 1)
        {
            report.Problem($"{benches.Count} workbenches make replicas");
            return null;
        }
        var bench = plugins.Links.Resolve<IFurnitureGetter>(benches[0].Base.FormKey);
        var opened = (bench.Keywords ?? []).Select(k => k.FormKey).ToHashSet();
        foreach (var recipe in plugins.Masters.SelectMany(m => m.ConstructibleObjects).Where(c => opened.Contains(c.WorkbenchKeyword.FormKey)).Take(1)) report.Problem($"{bench.EditorID} opens recipes of the game, such as {recipe.EditorID}");
        var own = opened.Where(k => PluginSet.IsOurs(k.ModKey)).ToList();
        if (own.Count == 1) return own[0];
        report.Problem($"{bench.EditorID} has {own.Count} keywords of ours, that say which recipes it opens");
        return null;
    }

    void CheckRecipe(IConstructibleObjectGetter recipe, FormKey? bench, IPlacedObjectGetter chest, IReadOnlyList<FormKey> records)
    {
        if (bench.HasValue && recipe.WorkbenchKeyword.FormKey != bench) report.Problem($"{recipe.EditorID} is not a recipe of the replica bench");

        // The first ones hold together: any of them opens the recipe.
        var conditions = recipe.Conditions.OfType<IConditionFloatGetter>().ToList();
        var opening = new List<IConditionFloatGetter>();
        foreach (var condition in conditions)
        {
            opening.Add(condition);
            if (!condition.Flags.HasFlag(Condition.Flag.OR)) break;
        }
        var told = opening.Select(c => c.Data is IGetStageDoneConditionDataGetter stage && c is { CompareOperator: CompareOperator.EqualTo, ComparisonValue: 1 } ? (stage.Quest.Link.FormKey, stage.Stage) : default).ToHashSet();
        var ends = records.SelectMany(r => lost[r]).ToHashSet();
        bool stays = records.Any(kept.Contains);
        if (stays)
        {
            // It opens on the original too, wherever it is.
            var held = opening.Where(c => c is { CompareOperator: CompareOperator.GreaterThan, ComparisonValue: 0, Data: IGetItemCountConditionDataGetter { RunOnType: Condition.RunOnType.Reference } })
                .Select(c => (c.Data.Reference.FormKey, ((IGetItemCountConditionDataGetter)c.Data).ItemOrList.Link.FormKey)).ToHashSet();
            foreach (var original in records.Where(r => !PluginSet.IsOurs(r.ModKey)))
            {
                if (!held.Remove((PlayerRef, original))) report.Problem($"{recipe.EditorID} does not show to the player who carries {Name(original)}");
                if (!held.Remove((chest.FormKey, original))) report.Problem($"{recipe.EditorID} does not show while {Name(original)} is on display");
            }
            if (held.Count > 0) report.Problem($"{recipe.EditorID} opens on something else than the original");
            told.Remove(default);
        }
        if (!told.SetEquals(ends)) report.Problem($"{recipe.EditorID} opens after {Stages(told)}, and the original is {(stays ? "had" : "lost")} after {Stages(ends)}");
        foreach (var (quest, stage) in ends)
            if (plugins.Links.TryResolve<IQuestGetter>(quest, out var running) && !running.Stages.Any(s => s.Index == stage)) report.Problem($"{recipe.EditorID}: {running.EditorID} has no stage {stage}");

        var absent = conditions.Skip(opening.Count).Where(c => !c.Flags.HasFlag(Condition.Flag.OR) && c is { CompareOperator: CompareOperator.EqualTo, ComparisonValue: 0, Data: IGetItemCountConditionDataGetter { RunOnType: Condition.RunOnType.Reference } })
            .Select(c => (c.Data.Reference.FormKey, ((IGetItemCountConditionDataGetter)c.Data).ItemOrList.Link.FormKey)).ToHashSet();
        foreach (var record in stays ? records.Where(r => PluginSet.IsOurs(r.ModKey)) : records)
        {
            if (!absent.Contains((PlayerRef, record))) report.Problem($"{recipe.EditorID} shows while the player carries {Name(record)}");
            if (!absent.Contains((chest.FormKey, record))) report.Problem($"{recipe.EditorID} shows while {Name(record)} is on display");
        }

        if (recipe.Items is not { Count: > 0 }) report.Problem($"{recipe.EditorID} asks for nothing");
        foreach (var material in (recipe.Items ?? []).Select(i => i.Item.Item.FormKey))
            if (PluginSet.IsOurs(material.ModKey) || UniqueRecords.Contains(material)) report.Problem($"{recipe.EditorID} uses up {Name(material)}: only plain materials of the game may go into a replica");
    }

    /// Everything that has a place in the collection.
    HashSet<FormKey> UniqueRecords => unique ??= plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Select(r => r.Script(UniqueChecks.VaultScript)).Where(s => s != null)
        .SelectMany(s => ListOf(s.One("Items"))).SelectMany(i => ListOf(i).Append(i)).ToHashSet();
    HashSet<FormKey> unique;

    string Stages(IEnumerable<(FormKey Quest, int Stage)> stages) => string.Join(", ", stages.Select(s => s.Quest.IsNull ? "something else" : $"{Name(s.Quest)} {s.Stage}").DefaultIfEmpty("nothing"));

    string Name(FormKey key) => plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(key, out var record) && record.EditorID != null ? record.EditorID : key.ToString();

    IReadOnlyList<FormKey> ListOf(FormKey key) => plugins.Links.TryResolve<IFormListGetter>(key, out var list) ? list.Items.Select(i => i.FormKey).ToList() : [];
}
