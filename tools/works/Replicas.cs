using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>The copies that the player can make of the unique items that a quest takes back, or that have a place or a use elsewhere, from <c>replicas.json</c>. Records: <see cref="ReplicaWriter"/>.</summary>
static class Replicas
{
    /// <summary>FormIDs kept for the workshop, up to 0F023F, then from 0F0600 to 0F07FF.</summary>
    public const uint KeywordId = 0x0F0200, BenchId = 0x0F0201, BenchRefId = 0x0F0202, FirstReplica = 0x0F0210, FirstRecipe = 0x0F0220;

    /// <summary>The first block was full after sixteen of them: from there on, both FormIDs come from these.</summary>
    public const int Early = (int)(FirstRecipe - FirstReplica);
    public const uint NextReplica = 0x0F0600, NextRecipe = 0x0F0680;

    /// <summary>What the player is asked when he carries both, up to 0F04FF with <see cref="Hints.LinkId"/>.</summary>
    public const uint WhichId = 0x0F04A1;

    /// <summary>How many replicas the FormIDs leave room for.</summary>
    public const int Most = (int)(NextRecipe - NextReplica);

    /// <summary><c>BSC_ReplicaCost</c>, which the configuration menu sets, in the first block. Each replica has a recipe for each <see cref="Cost"/>: the one of the materials
    /// has <see cref="Item.RecipeId"/>, the two others came with the setting, in a block of their own, <see cref="Most"/> each.</summary>
    public const uint CostId = 0x0F0203, FirstFreeRecipe = 0x0F0700, FirstGoldRecipe = FirstFreeRecipe + Most;

    /// <summary>What a replica costs: the value of <c>BSC_ReplicaCost</c> that shows its recipe. A save made before it reads 0.</summary>
    public enum Cost { Materials, Free, Gold }

    static uint IdOf(int number, uint early, uint next) => (number < Early ? early : next) + (uint)number;

    /// <param name="Dressing">What lies on the bench, for show.</param>
    public sealed record Set(Station Bench, Layout.Piece[] Dressing, Item[] Items);

    /// <param name="Like">The furniture of the game that gives its model and the way it is used.</param>
    /// <param name="At">In the axes of the room.</param>
    public sealed record Station(string Name, string Like, float[] At, float[] Turn = null);

    /// <param name="Of">Key of the item in <c>uniques.json</c>.</param>
    /// <param name="Number">Gives its two FormIDs: never changes once delivered.</param>
    /// <param name="Lost">The quests that take the original, any of them. With <paramref name="Elsewhere"/>: those that tell it was once in the hands of the player, if any does.</param>
    /// <param name="Materials">How many of each record of the game.</param>
    /// <param name="Armor">For what is worn only.</param>
    /// <param name="Elsewhere">Where the game wants the original, when nothing takes it from the player for good: a stand, a lock, a buyer. The replica may be made as soon as he has it.</param>
    /// <param name="Damage">For a weapon only.</param>
    public sealed record Item(string Of, int Number, string Name, uint Value, Loss[] Lost, Dictionary<string, int> Materials, float? Armor = null, string Elsewhere = null, ushort? Damage = null)
    {
        public uint Id => IdOf(Number, FirstReplica, NextReplica);
        public uint RecipeId => IdOf(Number, FirstRecipe, NextRecipe);
        public uint RecipeIdAt(Cost cost) => cost switch
        {
            Cost.Materials => RecipeId,
            Cost.Free => FirstFreeRecipe + (uint)Number,
            Cost.Gold => FirstGoldRecipe + (uint)Number,
            _ => throw new ArgumentOutOfRangeException(nameof(cost)),
        };
        public FormKey In(ModKey mod) => new(mod, Id);
        public Loss[] Told => Lost ?? [];
    }

    /// <param name="Stages">Stages that a quest only reaches once the item is gone, any of them.</param>
    public sealed record Loss(string Quest, int[] Stages);

    /// <summary>Every FormID that the workshop uses.</summary>
    public static IEnumerable<uint> Ids(Set set) => set.Items.SelectMany(i => Enum.GetValues<Cost>().Select(i.RecipeIdAt).Prepend(i.Id)).Concat([KeywordId, BenchId, BenchRefId, WhichId, CostId]);

    public static Set Read() => Layout.Read<Set>("replicas");

    /// <summary>The catalogue with the replica of each item that has one, as its last record: the original always goes first.</summary>
    /// <param name="mod">Plugin of the replicas.</param>
    public static Uniques.Catalogue Add(this Uniques.Catalogue catalogue, Set set, ModKey mod)
    {
        var originals = catalogue.Items.SelectMany(i => i.Records).ToHashSet();
        var wrong = new List<string>();
        foreach (var twice in set.Items.GroupBy(i => i.Of).Where(g => g.Count() > 1)) wrong.Add($"{twice.Key} has two replicas");
        foreach (var twice in set.Items.GroupBy(i => i.Number).Where(g => g.Count() > 1)) wrong.Add($"{string.Join(" and ", twice.Select(i => i.Of))} have the same number");
        foreach (var replica in set.Items)
        {
            var original = catalogue.Items.FirstOrDefault(i => i.Key == replica.Of);
            if (original == null) wrong.Add($"{replica.Of} is not a unique item");
            else if (original.Optional) wrong.Add($"{replica.Of} has a replica, and still does not count");
            if (replica.Number is < 0 or >= Most) wrong.Add($"{replica.Of}: no FormID is kept for number {replica.Number}");
            if (replica.Told.Any(l => l.Stages is not { Length: > 0 }) || (replica.Told.Length == 0 && string.IsNullOrWhiteSpace(replica.Elsewhere))) wrong.Add($"{replica.Of}: nothing tells when it is lost, nor where else it is wanted");
            if (replica.Materials is not { Count: > 0 } || replica.Materials.Values.Any(n => n < 1)) wrong.Add($"{replica.Of} is made of nothing");
            else foreach (string unique in replica.Materials.Keys.Where(originals.Contains)) wrong.Add($"{replica.Of} would use up {unique}, a unique item");
        }
        if (wrong.Count > 0) throw new InvalidOperationException("the replicas are refused:\n  " + string.Join("\n  ", wrong));

        var made = set.Items.ToDictionary(i => i.Of);
        return (catalogue with { Items = [.. catalogue.Items.Select(i => made.TryGetValue(i.Key, out var copy) ? With(i, copy) : i)] }).Checked();

        Uniques.Item With(Uniques.Item item, Item copy) => item with { Records = [.. item.Records, copy.In(mod).ToString()], Replica = copy.In(mod).ToString(), ReplicaName = copy.Name, Kept = copy.Elsewhere != null };
    }
}
