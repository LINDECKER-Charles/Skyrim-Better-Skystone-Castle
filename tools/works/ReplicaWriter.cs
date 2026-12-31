using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The Replica Workbench of the Deep Armory: the bench, the copies of the unique items that a quest takes back, and a recipe for each. No script: the game itself reads,
/// in the conditions of a recipe, that the quest took the item, and that the player has neither the original nor a copy, on him or on display. For an item that is wanted elsewhere too,
/// the original opens the recipe instead.</summary>
sealed class ReplicaWriter
{
    static readonly FormKey PlayerRef = FormKey.Factory("000014:Skyrim.esm");

    /// Gold001: what a replica costs when the player pays in gold.
    static readonly FormKey Gold = FormKey.Factory("00000F:Skyrim.esm");

    /// VendorItemClutter: any general store buys a replica.
    static readonly FormKey Clutter = FormKey.Factory("0914E9:Skyrim.esm");

    /// ArmorHelmet, ArmorHeavy, ArmorLight, VendorItemArmor, ClothingNecklace, ClothingRing, ClothingCirclet, VendorItemJewelry. None that says what a piece is made of: that is what the recipes that improve armour go by.
    static readonly HashSet<FormKey> PlainArmor = Keys("06C0EE:Skyrim.esm", "06BBD2:Skyrim.esm", "06BBD3:Skyrim.esm", "08F959:Skyrim.esm",
        "10CD0A:Skyrim.esm", "10CD09:Skyrim.esm", "10CD08:Skyrim.esm", "08F95A:Skyrim.esm");

    /// VendorItemWeapon. The ones that say how a weapon is held stay too.
    static readonly FormKey SoldAsWeapon = FormKey.Factory("08F958:Skyrim.esm");

    /// FurnitureForce3rdPerson, FurnitureSpecial, isBlacksmithWorkbench, RaceToScale: how the bench is used. The others say which recipes it opens.
    static readonly HashSet<FormKey> Handling = Keys("0A56D8:Skyrim.esm", "06E9C7:Skyrim.esm", "0D932E:Skyrim.esm", "0FD0E1:Skyrim.esm");

    readonly PluginBuilder plugin;
    readonly Cell cell;
    readonly P3Float origin;
    readonly Replicas.Set set;
    readonly Uniques.Catalogue catalogue;

    /// <param name="origin">Where the room stands in the cell.</param>
    /// <param name="catalogue">With the replicas (<see cref="Replicas.Add"/>).</param>
    public ReplicaWriter(PluginBuilder plugin, Cell cell, P3Float origin, Replicas.Set set, Uniques.Catalogue catalogue) =>
        (this.plugin, this.cell, this.origin, this.set, this.catalogue) = (plugin, cell, origin, set, catalogue);

    /// <param name="chests">Chest of each part of the collection.</param>
    public void Write(IReadOnlyDictionary<string, FormKey> chests)
    {
        var keyword = plugin.Add(new Keyword(plugin.Fixed("kywd:ReplicaWorkbench", Replicas.KeywordId), SkyrimRelease.SkyrimSE) { EditorID = "BSC_CraftingReplicas" }).FormKey;
        WriteBench(keyword);
        var which = plugin.Message(plugin.Fixed("msg:ReplicaChoice", Replicas.WhichId), "BSC_ReplicaChoice", "I carry the original and its replica. Which one goes here?", "Replica", "The original", "The replica", "Nothing for now");
        plugin.MessageOf(which).Flags |= Message.Flag.MessageBox;
        var cost = plugin.Global(plugin.Fixed("glob:ReplicaCost", Replicas.CostId), "BSC_ReplicaCost");
        foreach (var replica in set.Items)
        {
            var original = catalogue.Items.Single(i => i.Key == replica.Of);
            var copy = WriteCopy(replica, original);
            WriteRecipes(replica, original, copy, keyword, chests[original.Stratum], cost);
        }
        Console.WriteLine($"{set.Items.Length} replicas to make at the {set.Bench.Name}");
    }

    void WriteBench(FormKey keyword)
    {
        var bench = (Furniture)plugin.Find<IFurnitureGetter>(FormKey.Factory(set.Bench.Like)).Duplicate(plugin.Fixed("furn:ReplicaWorkbench", Replicas.BenchId));
        (bench.EditorID, bench.Name) = ("BSC_ReplicaWorkbench", set.Bench.Name);
        // The script of the original builds a house.
        bench.VirtualMachineAdapter = null;
        bench.Model.Data = null;
        bench.Keywords = [.. (bench.Keywords ?? []).Where(k => Handling.Contains(k.FormKey)), keyword.ToLink<IKeywordGetter>()];
        bench.WorkbenchData = new WorkbenchData { BenchType = WorkbenchData.Type.CreateObject };
        plugin.Add(bench);

        var place = new Layout.Piece("bench", null, set.Bench.At, set.Bench.Turn);
        plugin.Place(cell, plugin.Fixed("replica:bench", Replicas.BenchRefId), bench.FormKey, origin + place.Position, place.Rotation, editorId: "BSC_ReplicaWorkbenchRef");
        foreach (var piece in set.Dressing) plugin.Place(cell, "replica", piece, origin);
    }

    /// <summary>What looks like the original, and does nothing that it does.</summary>
    FormKey WriteCopy(Replicas.Item replica, Uniques.Item original)
    {
        var key = plugin.Fixed("replica:" + replica.Of, replica.Id);
        string id = "BSC_Replica_" + EditorIdOf(replica.Of);
        switch (plugin.OfMasters(original.Shown))
        {
            case IMiscItemGetter misc:
                return WriteThing((MiscItem)misc.Duplicate(key));
            // A book, a potion, a key... The copy is a plain thing that looks like it: nobody reads, drinks nor opens anything with it.
            case IModeledGetter { Model: { } seen } and (IBookGetter or IIngredientGetter or IIngestibleGetter or IKeyGetter or ISoulGemGetter or IAmmunitionGetter) and IObjectBoundedGetter bounded:
                return WriteThing(new MiscItem(key, SkyrimRelease.SkyrimSE) { Model = seen.DeepCopy(), ObjectBounds = bounded.ObjectBounds.DeepCopy(), Weight = 1 });
            case IWeaponGetter weapon:
                var blade = (Weapon)weapon.Duplicate(key);
                (blade.EditorID, blade.Name, blade.MajorRecordFlagsRaw, blade.VirtualMachineAdapter, blade.Description, blade.EnchantmentAmount) = (id, replica.Name, 0, null, null, null);
                blade.BasicStats ??= new();
                blade.ObjectEffect.Clear();
                blade.Template.Clear();
                blade.Critical = null;
                blade.Keywords = [.. (blade.Keywords ?? []).Where(k => k.FormKey == SoldAsWeapon || (plugin.OfMasters(k.FormKey) as IKeywordGetter)?.EditorID?.StartsWith("WeapType", StringComparison.Ordinal) == true)];
                (blade.BasicStats.Value, blade.BasicStats.Damage) = (replica.Value, replica.Damage ?? throw new InvalidOperationException($"{replica.Of} is a weapon: its replica needs a damage"));
                blade.Model.Data = null;
                return plugin.Add(blade).FormKey;
            case IArmorGetter armor:
                var worn = (Armor)armor.Duplicate(key);
                (worn.EditorID, worn.Name, worn.Value, worn.MajorRecordFlagsRaw) = (id, replica.Name, replica.Value, 0);
                (worn.VirtualMachineAdapter, worn.Description) = (null, null);
                worn.ObjectEffect.Clear();
                worn.EnchantmentAmount = null;
                worn.Keywords = [.. (worn.Keywords ?? []).Where(k => PlainArmor.Contains(k.FormKey))];
                worn.ArmorRating = replica.Armor ?? throw new InvalidOperationException($"{replica.Of} is worn: its replica needs an armor rating");
                if (worn.WorldModel?.Male?.Model is { } model) model.Data = null;
                return plugin.Add(worn).FormKey;
            case var other:
                throw new InvalidOperationException($"{replica.Of}: no replica is known of {other}");
        }

        FormKey WriteThing(MiscItem thing)
        {
            (thing.EditorID, thing.Name, thing.Value, thing.MajorRecordFlagsRaw) = (id, replica.Name, replica.Value, 0);
            (thing.VirtualMachineAdapter, thing.Keywords, thing.Model.Data) = (null, [Clutter.ToLink<IKeywordGetter>()], null);
            return plugin.Add(thing).FormKey;
        }
    }

    /// <summary>One recipe for each <see cref="Replicas.Cost"/>, shown by the same conditions, and by the value of <paramref name="cost"/>: whichever the player chose, one of them shows,
    /// and the setting needs nothing done when a save loads. Gold costs what the materials are worth, so that the replica, which sells for less, is still no way to make it.</summary>
    /// <param name="cost"><c>BSC_ReplicaCost</c>.</param>
    void WriteRecipes(Replicas.Item replica, Uniques.Item original, FormKey copy, FormKey keyword, FormKey chest, FormKey cost)
    {
        var materials = replica.Materials.Select(m => (Item: FormKey.Factory(m.Key), Count: m.Value)).ToList();
        uint worth = 0;
        foreach (var (material, count) in materials)
            worth += (uint)count * plugin.OfMasters(material) switch
            {
                IMiscItemGetter misc => misc.Value,
                IIngredientGetter ingredient => ingredient.Value,
                _ => throw new InvalidOperationException($"{replica.Of}: {material} is not a plain material of the game"),
            };
        if (replica.Value > worth) throw new InvalidOperationException($"{replica.Of}: the replica sells for {replica.Value}, more than the {worth} it costs");

        foreach (var how in Enum.GetValues<Replicas.Cost>())
        {
            var recipe = new ConstructibleObject(plugin.Fixed(RecipeKey(replica, how), replica.RecipeIdAt(how)), SkyrimRelease.SkyrimSE)
            {
                EditorID = RecipeEditorId(replica.Of, how), CreatedObjectCount = 1,
            };
            recipe.CreatedObject.SetTo(copy);
            recipe.WorkbenchKeyword.SetTo(keyword);
            (FormKey Item, int Count)[] asked = how switch
            {
                Replicas.Cost.Materials => [.. materials],
                Replicas.Cost.Gold => [(Gold, (int)Math.Max(1, worth))],
                _ => [],
            };
            // None for nothing: an empty list is not written the same way by every tool.
            if (asked.Length > 0) recipe.Items = [.. asked.Select(Entry)];
            recipe.Conditions.AddRange(Shown(original, copy, replica, chest));
            recipe.Conditions.Add(PackageCondition.GlobalIs(cost, (int)how));
            plugin.Add(recipe);
        }
    }

    /// <summary>The materials recipe keeps the key and EditorID that 1.0.1 delivered.</summary>
    static string RecipeKey(Replicas.Item replica, Replicas.Cost how) => how == Replicas.Cost.Materials ? "replica:recipe:" + replica.Of : $"replica:recipe:{how.ToString().ToLowerInvariant()}:{replica.Of}";

    public static string RecipeEditorId(string of, Replicas.Cost how) => "BSC_ReplicaRecipe" + (how == Replicas.Cost.Materials ? "" : how.ToString()) + "_" + EditorIdOf(of);

    static ContainerEntry Entry((FormKey Item, int Count) asked)
    {
        var entry = new ContainerEntry { Item = new ContainerItem { Count = asked.Count } };
        entry.Item.Item.SetTo(asked.Item);
        return entry;
    }

    /// <summary>When the recipe shows, whatever it costs. Conditions that follow one another with OR hold together as one, before the ones that all must hold.</summary>
    static List<Condition> Shown(Uniques.Item original, FormKey copy, Replicas.Item replica, FormKey chest)
    {
        var opening = replica.Told.SelectMany(l => l.Stages.Select(stage => StageDone(FormKey.Factory(l.Quest), stage))).ToList();
        FormKey[] holders = [PlayerRef, chest];
        if (original.Kept) opening.AddRange(original.Forms.Where(f => f != copy).SelectMany(f => holders.Select(h => Holds(h, f, CompareOperator.GreaterThan))));
        foreach (var condition in opening.SkipLast(1)) condition.Flags |= Condition.Flag.OR;
        List<Condition> shown = [.. opening];
        // The original keeps its replica from being made only when a quest takes it for good.
        foreach (var record in original.Kept ? [copy] : original.Forms) shown.AddRange(holders.Select(h => Holds(h, record, CompareOperator.EqualTo)));
        return shown;
    }

    static ConditionFloat StageDone(FormKey quest, int stage)
    {
        var data = new GetStageDoneConditionData { RunOnTypeIndex = -1, Stage = stage };
        data.Quest.Link.SetTo(quest);
        return new() { CompareOperator = CompareOperator.EqualTo, ComparisonValue = 1, Data = data };
    }

    /// Against none.
    static ConditionFloat Holds(FormKey holder, FormKey record, CompareOperator how)
    {
        var data = new GetItemCountConditionData { RunOnType = Condition.RunOnType.Reference, RunOnTypeIndex = -1 };
        data.Reference.SetTo(holder);
        data.ItemOrList.Link.SetTo(record);
        return new() { CompareOperator = how, ComparisonValue = 0, Data = data };
    }

    static HashSet<FormKey> Keys(params string[] keys) => keys.Select(k => FormKey.Factory(k)).ToHashSet();

    static string EditorIdOf(string key) => string.Concat(key.Split('-').Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
}
