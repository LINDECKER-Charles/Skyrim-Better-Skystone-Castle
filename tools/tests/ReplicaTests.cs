using System.Numerics;
using CastleAudit;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>The replicas that the works write pass the audit, and a defect in any of them is found.</summary>
public class ReplicaTests
{
    static readonly FormKey Player = FormKey.Factory("000014:Skyrim.esm"), Gold = FormKey.Factory("00000F:Skyrim.esm");

    readonly MiniThemeAudit themed = new() { Losses = MiniReplicas.Losses };
    readonly SkyrimMod main;

    public ReplicaTests()
    {
        main = themed.Castle.Main;
        MiniReplicas.Write(themed.Castle);
    }

    IReadOnlyList<string> Problems() => themed.Problems();
    void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));
    ConstructibleObject Recipe => RecipeAt(Replicas.Cost.Materials);
    ConstructibleObject RecipeAt(Replicas.Cost cost, string of = "rock") => main.ConstructibleObjects.Single(r => r.EditorID == ReplicaWriter.RecipeEditorId(of, cost));
    GlobalShort Cost => (GlobalShort)main.Globals.Single(g => g.EditorID == "BSC_ReplicaCost");
    MiscItem Copy => main.MiscItems.Single(i => i.EditorID == "BSC_Replica_Rock");
    Furniture Bench => main.Furniture.Single(f => f.EditorID == "BSC_ReplicaWorkbench");
    FormList List(string name) => main.FormLists.Single(l => l.EditorID == name);
    FormKey Chest => main.EnumerateMajorRecords<IPlacedObjectGetter>().Single(r => r.EditorID == "BSC_Unique_men_Chest").FormKey;

    [Fact]
    public void What_the_works_write_has_no_problem() => Assert.True(Problems().Count == 0, string.Join("\n", Problems()));

    // ---- What the works write

    /// <summary>The quests first, any of them, then nobody has it: neither the original nor a replica, neither the player nor the chest.</summary>
    [Fact]
    public void A_recipe_waits_for_the_quest_and_for_an_empty_place()
    {
        var conditions = Recipe.Conditions.Cast<ConditionFloat>().ToList();
        var stages = conditions.TakeWhile(c => c.Data is GetStageDoneConditionData).ToList();
        Assert.Equal([(MiniCastle.RockQuest, 20), (MiniCastle.OtherQuest, 10), (MiniCastle.OtherQuest, 20)], stages.Select(c => (GetStageDoneConditionData)c.Data).Select(d => (d.Quest.Link.FormKey, d.Stage)));
        Assert.Equal([true, true, false], stages.Select(c => c.Flags.HasFlag(Condition.Flag.OR)));
        var none = conditions.Skip(3).SkipLast(1).ToList();
        Assert.All(none, c => Assert.Equal((CompareOperator.EqualTo, 0f, false), (c.CompareOperator, c.ComparisonValue, c.Flags.HasFlag(Condition.Flag.OR))));
        Assert.Equal([(Player, MiniUniques.Rock), (Chest, MiniUniques.Rock), (Player, Copy.FormKey), (Chest, Copy.FormKey)],
            none.Select(c => (c.Data.Reference.FormKey, ((GetItemCountConditionData)c.Data).ItemOrList.Link.FormKey)));
    }

    /// <summary>The original itself opens the recipe, on the player or on display, and so does what tells that he once had it. Only a replica closes it.</summary>
    [Fact]
    public void A_recipe_of_what_is_wanted_elsewhere_opens_with_the_original()
    {
        var conditions = SwordRecipe.Conditions.Cast<ConditionFloat>().ToList();
        Assert.Equal((MiniCastle.OtherQuest, 10), conditions[0].Data is GetStageDoneConditionData told ? (told.Quest.Link.FormKey, told.Stage) : default);
        Assert.Equal([true, true, true, true, false, false, false, false], conditions.Select(c => c.Flags.HasFlag(Condition.Flag.OR)));
        var counts = conditions.Skip(1).SkipLast(1).Select(c => (c.Data.Reference.FormKey, ((GetItemCountConditionData)c.Data).ItemOrList.Link.FormKey, c.CompareOperator)).ToList();
        var copy = new FormKey(main.ModKey, 0x0F0610);
        Assert.Equal([(Player, MiniUniques.Sword, CompareOperator.GreaterThan), (Chest, MiniUniques.Sword, CompareOperator.GreaterThan), (Player, MiniUniques.MagicSword, CompareOperator.GreaterThan),
            (Chest, MiniUniques.MagicSword, CompareOperator.GreaterThan), (Player, copy, CompareOperator.EqualTo), (Chest, copy, CompareOperator.EqualTo)], counts);
        Assert.Equal(0x0F0690u, SwordRecipe.FormKey.ID);
    }

    ConstructibleObject SwordRecipe => RecipeAt(Replicas.Cost.Materials, "sword");

    // ---- What a replica costs

    /// <summary>One recipe for each cost, and the global shows one at a time: its value is the last condition, which holds with all the others.</summary>
    [Theory]
    [InlineData("rock", 0x0F0220, 0x0F0700, 0x0F0780)]
    [InlineData("crown", 0x0F0221, 0x0F0701, 0x0F0781)]
    [InlineData("sword", 0x0F0690, 0x0F0710, 0x0F0790)]
    public void A_replica_has_a_recipe_for_each_cost(string of, uint materials, uint free, uint gold)
    {
        var recipes = Enum.GetValues<Replicas.Cost>().Select(c => RecipeAt(c, of)).ToList();
        Assert.Equal([materials, free, gold], recipes.Select(r => r.FormKey.ID));
        foreach (var (recipe, cost) in recipes.Zip(Enum.GetValues<Replicas.Cost>()))
        {
            var last = (ConditionFloat)recipe.Conditions[^1];
            Assert.Equal((Cost.FormKey, CompareOperator.EqualTo, (float)(int)cost, false),
                (((GetGlobalValueConditionData)last.Data).Global.Link.FormKey, last.CompareOperator, last.ComparisonValue, last.Flags.HasFlag(Condition.Flag.OR)));
        }
        var shown = recipes.Select(r => r.Conditions.SkipLast(1).Cast<ConditionFloat>().Select(c => (c.Data.GetType(), c.CompareOperator, c.ComparisonValue, c.Flags, c.Data.Reference.FormKey,
            (c.Data as GetItemCountConditionData)?.ItemOrList.Link.FormKey, (c.Data as GetStageDoneConditionData)?.Stage)).ToList()).ToList();
        Assert.All(shown, s => Assert.Equal(shown[0], s));
        Assert.Equal(recipes[0].CreatedObject.FormKey, Assert.Single(recipes.Select(r => r.CreatedObject.FormKey).Distinct()));
    }

    /// <summary>Gold is worth 1: the recipe asks for what the materials are worth, so the replica, which sells for less, is still no way to make gold.</summary>
    [Theory]
    [InlineData("rock", 5)]
    [InlineData("crown", 20)]
    public void A_replica_costs_its_materials_nothing_or_their_worth(string of, int worth)
    {
        Assert.NotEmpty(RecipeAt(Replicas.Cost.Materials, of).Items);
        Assert.True(RecipeAt(Replicas.Cost.Free, of).Items is null or { Count: 0 });
        var paid = Assert.Single(RecipeAt(Replicas.Cost.Gold, of).Items);
        Assert.Equal((Gold, worth), (paid.Item.Item.FormKey, paid.Item.Count));
    }

    /// <summary>A save made before the setting reads 0: the materials, as before.</summary>
    [Fact]
    public void Replicas_cost_their_materials_until_the_player_says_otherwise() => Assert.Equal((Replicas.CostId, (short)0), (Cost.FormKey.ID, Cost.Data));

    /// <summary>The recipes that 1.0.1 delivered keep their numbers; the two others of each replica have blocks of their own, which nothing else uses.</summary>
    [Fact]
    public void The_recipes_of_the_materials_keep_their_formids()
    {
        var keys = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(Path.Combine(Repository.Tools, "works", "formkeys.json")));
        var replicas = Replicas.Read().Items;
        Assert.All(replicas, r => Assert.Equal(r.RecipeId, keys["replica:recipe:" + r.Of]));
        var added = replicas.SelectMany(r => new[] { r.RecipeIdAt(Replicas.Cost.Free), r.RecipeIdAt(Replicas.Cost.Gold) }).Append(Replicas.CostId).ToList();
        Assert.Equal(added.Count, added.Distinct().Count());
        var others = keys.Where(k => !k.Key.StartsWith("replica:recipe:free:", StringComparison.Ordinal) && !k.Key.StartsWith("replica:recipe:gold:", StringComparison.Ordinal) && k.Key != "glob:ReplicaCost").Select(k => k.Value).ToHashSet();
        Assert.DoesNotContain(added, others.Contains);
    }

    [Fact]
    public void A_recipe_that_shows_whatever_the_cost()
    {
        RecipeAt(Replicas.Cost.Free).Conditions.RemoveAt(RecipeAt(Replicas.Cost.Free).Conditions.Count - 1);
        Finds("BSC_ReplicaRecipeFree_Rock does not end with BSC_ReplicaCost == 0, 1 or 2");
        Finds("BSC_Replica_Rock has 0 recipes for the cost Free");
    }

    /// <summary>With OR, the recipe would show at that cost whatever the player has.</summary>
    [Fact]
    public void A_cost_that_is_enough_by_itself()
    {
        RecipeAt(Replicas.Cost.Gold).Conditions[^2].Flags |= Condition.Flag.OR;
        Finds("BSC_ReplicaRecipeGold_Rock does not show when BSC_ReplicaRecipe_Rock does");
    }

    [Fact]
    public void Two_recipes_for_the_same_cost()
    {
        ((ConditionFloat)RecipeAt(Replicas.Cost.Gold).Conditions[^1]).ComparisonValue = 1;
        Finds("BSC_Replica_Rock has 2 recipes for the cost Free");
        Finds("BSC_Replica_Rock has 0 recipes for the cost Gold");
    }

    [Fact]
    public void A_cost_on_another_global()
    {
        var other = themed.Castle.Builder.Global("other", "BSC_Other");
        ((GetGlobalValueConditionData)RecipeAt(Replicas.Cost.Gold).Conditions[^1].Data).Global.Link.SetTo(other);
        Finds("BSC_ReplicaRecipeGold_Rock does not end with BSC_ReplicaCost");
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 0)]
    [InlineData(2, 6)]
    public void A_recipe_of_another_cost_that_shows_otherwise(int cost, int condition)
    {
        RecipeAt((Replicas.Cost)cost).Conditions.RemoveAt(condition);
        Finds($"{ReplicaWriter.RecipeEditorId("rock", (Replicas.Cost)cost)} does not show when BSC_ReplicaRecipe_Rock does");
    }

    [Fact]
    public void A_recipe_for_nothing_that_asks_for_something()
    {
        RecipeAt(Replicas.Cost.Free).Items = [.. Recipe.Items.Select(i => i.DeepCopy())];
        Finds("BSC_ReplicaRecipeFree_Rock is the recipe that costs nothing, and asks for Gravel");
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(1, false)]
    [InlineData(5, true)]
    public void Gold_that_is_not_what_the_materials_are_worth(int count, bool withMaterial)
    {
        var gold = RecipeAt(Replicas.Cost.Gold);
        gold.Items[0].Item.Count = count;
        if (withMaterial) gold.Items.Add(Recipe.Items[0].DeepCopy());
        Finds("BSC_ReplicaRecipeGold_Rock must ask for 5 gold, what the materials of BSC_ReplicaRecipe_Rock are worth, and nothing else");
    }

    [Fact]
    public void Gold_follows_the_materials()
    {
        Recipe.Items[0].Item.Count = 2;
        Finds("BSC_ReplicaRecipeGold_Rock must ask for 10 gold");
    }

    [Fact]
    public void A_cost_that_does_not_start_with_the_materials()
    {
        Cost.Data = 2;
        Finds("does not start at 0: a replica would not cost its materials in a new game");
    }

    [Fact]
    public void A_cost_that_is_missing()
    {
        main.Globals.Remove(Cost.FormKey);
        Finds("the global BSC_ReplicaCost is missing");
    }

    [Fact]
    public void A_cost_that_the_menu_would_not_find()
    {
        main.Globals.Remove(Cost.FormKey);
        var elsewhere = themed.Castle.Builder.Global("elsewhere", "BSC_ReplicaCost");
        foreach (var recipe in main.ConstructibleObjects) if (recipe.Conditions[^1].Data is GetGlobalValueConditionData data) data.Global.Link.SetTo(elsewhere);
        Finds("is not where BSC_ReplicaCost looks for it");
        Assert.DoesNotContain(Problems(), p => p.Contains("recipes for the cost"));
    }

    [Fact]
    public void A_replica_of_a_weapon_has_no_power()
    {
        var sword = main.Weapons.Single();
        Assert.Equal(("Replica of the Sword", 5u, (ushort)4, true), (sword.Name.String, sword.BasicStats.Value, sword.BasicStats.Damage, sword.ObjectEffect.IsNull));
    }

    [Theory]
    [InlineData(1, "BSC_ReplicaRecipe_Sword does not show to the player who carries Sword")]
    [InlineData(4, "BSC_ReplicaRecipe_Sword does not show while MagicSword is on display")]
    [InlineData(0, "BSC_ReplicaRecipe_Sword opens after nothing, and the original is had after OtherSearch 10")]
    [InlineData(5, "BSC_ReplicaRecipe_Sword shows while the player carries BSC_Replica_Sword")]
    public void A_recipe_that_forgets_who_has_the_original(int condition, string problem)
    {
        SwordRecipe.Conditions.RemoveAt(condition);
        Finds(problem);
    }

    [Fact]
    public void An_item_that_is_wanted_elsewhere_without_a_replica()
    {
        themed.Losses = [.. MiniReplicas.Losses, new("000813:Skyrim.esm", null, true)];
        Finds("Duck is wanted elsewhere, and has no replica");
    }

    [Fact]
    public void The_original_comes_before_its_replica() => Assert.Equal([MiniUniques.Rock, Copy.FormKey], List("BSC_UniqueRecords_Rock").Items.Select(i => i.FormKey));

    [Fact]
    public void A_replica_of_what_is_worn_has_no_power()
    {
        var crown = main.Armors.Single();
        Assert.Equal(("Replica of the Crown", 20u, 5f, true), (crown.Name.String, crown.Value, crown.ArmorRating, crown.ObjectEffect.IsNull));
        Assert.Equal("crown.nif", crown.WorldModel.Male.Model.File.GivenPath);
    }

    /// <summary>Without the extender, a replica would stay with the player as long as the quest of its original runs.</summary>
    [Fact]
    public void No_quest_holds_a_replica() => Assert.DoesNotContain(Copy.FormKey, List("BSC_UniqueQuestItems").Items.Select(i => i.FormKey));

    [Fact]
    public void The_bench_of_the_castle_has_its_own_lamp()
    {
        // The radius that this lamp has by itself: the reference adds its own.
        const float LampRadius = 256;
        var set = Replicas.Read();
        var bench = new Layout.Piece("bench", null, set.Bench.At).Position;
        var lamp = Assert.Single(set.Dressing, p => p.Base == "02EE05:Skyrim.esm");
        Assert.True((lamp.Position - bench).Magnitude < LampRadius + (lamp.Radius ?? 0));
    }

    [Fact]
    public void The_bench_opens_its_own_recipes_only()
    {
        Assert.Equal([new FormKey(main.ModKey, Replicas.KeywordId)], Bench.Keywords.Select(k => k.FormKey));
        Assert.Null(Bench.VirtualMachineAdapter);
    }

    [Fact]
    public void Off_there_is_no_workshop()
    {
        var off = new MiniThemeAudit { Losses = MiniReplicas.Losses };
        MiniReplicas.Write(off.Castle, enabled: false);
        Assert.Empty(off.Problems());
        Assert.Empty(off.Castle.Main.ConstructibleObjects);
        Assert.Empty(off.Castle.Main.Furniture);
    }

    // ---- What the file may say

    [Theory]
    [InlineData("goose", 0, "000801:Skyrim.esm", "goose is not a unique item")]
    [InlineData("rock", 128, "00080E:Skyrim.esm", "no FormID is kept for number 128")]
    [InlineData("rock", 0, "000813:Skyrim.esm", "rock would use up 000813:Skyrim.esm, a unique item")]
    [InlineData("duck", 0, "00080E:Skyrim.esm", "duck has a replica, and still does not count")]
    public void A_replica_that_cannot_be(string of, int number, string material, string refusal)
    {
        var set = MiniReplicas.Set with { Items = [new(of, number, "Replica of it", 5, [new("00080B:Skyrim.esm", [20])], new() { [material] = 1 })] };
        Assert.Contains(refusal, Assert.Throws<InvalidOperationException>(() => MiniReplicas.Catalogue(true).Add(set, main.ModKey)).Message);
    }

    [Fact]
    public void A_replica_is_no_way_to_make_gold()
    {
        var dear = MiniReplicas.Set with { Items = [.. MiniReplicas.Set.Items.Select(i => i with { Value = 1000 })] };
        Assert.Contains("sells for 1000", Assert.Throws<InvalidOperationException>(() => MiniReplicas.Write(new MiniThemeAudit().Castle, set: dear)).Message);
    }

    /// <summary>The file and the audit each have a list: they must say the same of the real items.</summary>
    [Fact]
    public void Every_item_that_a_quest_takes_has_its_replica()
    {
        var catalogue = Uniques.Read();
        var replicas = Replicas.Read().Items;
        string Shown(Replicas.Item replica) => catalogue.Items.Single(i => i.Key == replica.Of).Shows;
        Assert.Equal(ReplicaChecks.Game.SelectMany(l => l.Stages.Select(s => (l.Item, l.Quest, s))).ToHashSet(), replicas.SelectMany(r => r.Told.SelectMany(l => l.Stages.Select(s => (Shown(r), l.Quest, s)))).ToHashSet());
        Assert.Equal(ReplicaChecks.Game.Select(l => (l.Item, l.Kept)).ToHashSet(), replicas.Select(r => (Shown(r), r.Elsewhere != null)).ToHashSet());
        Assert.DoesNotContain(catalogue.Items, i => i.Optional);
    }

    // ---- Defects

    [Fact]
    public void An_item_that_a_quest_takes_without_a_replica()
    {
        themed.Losses = [.. MiniReplicas.Losses, new("000813:Skyrim.esm", "00080B:Skyrim.esm", 20)];
        Finds("Duck is taken back by a quest, and has no replica");
    }

    [Fact]
    public void A_replica_of_what_the_player_keeps()
    {
        themed.Losses = [.. MiniReplicas.Losses.Where(l => l.Item != "000804:Skyrim.esm")];
        Finds("Rock has a replica, and no quest takes it back nor does anything want it elsewhere");
    }

    [Fact]
    public void A_replica_without_a_recipe()
    {
        foreach (var cost in Enum.GetValues<Replicas.Cost>()) main.ConstructibleObjects.Remove(RecipeAt(cost).FormKey);
        Finds("BSC_Replica_Rock has no recipe");
    }

    [Fact]
    public void Two_recipes_for_a_replica()
    {
        main.ConstructibleObjects.Add((ConstructibleObject)Recipe.Duplicate(new(main.ModKey, 0x0F023F)));
        Finds("BSC_Replica_Rock has 2 recipes for the cost Materials");
    }

    [Fact]
    public void A_recipe_that_waits_for_another_quest()
    {
        ((GetStageDoneConditionData)Recipe.Conditions[0].Data).Stage = 10;
        Finds("BSC_ReplicaRecipe_Rock opens after Search 10, OtherSearch 10, OtherSearch 20");
    }

    /// <summary>One side of the war is forgotten: the player of the other never gets his replica.</summary>
    [Fact]
    public void A_recipe_that_forgets_an_ending()
    {
        Recipe.Conditions.RemoveAt(0);
        Finds("BSC_ReplicaRecipe_Rock opens after OtherSearch 10, OtherSearch 20");
    }

    /// <summary>Without OR, every ending would be needed at once.</summary>
    [Fact]
    public void A_recipe_that_wants_every_ending()
    {
        Recipe.Conditions[0].Flags = 0;
        Finds("BSC_ReplicaRecipe_Rock opens after Search 20, and");
    }

    [Fact]
    public void A_stage_that_the_quest_does_not_have()
    {
        themed.Game.Quests[MiniCastle.RockQuest].Stages.RemoveAt(1);
        Finds("Search has no stage 20");
    }

    [Theory]
    [InlineData(3, "BSC_ReplicaRecipe_Rock shows while the player carries Rock")]
    [InlineData(4, "BSC_ReplicaRecipe_Rock shows while Rock is on display")]
    [InlineData(5, "BSC_ReplicaRecipe_Rock shows while the player carries BSC_Replica_Rock")]
    [InlineData(6, "BSC_ReplicaRecipe_Rock shows while BSC_Replica_Rock is on display")]
    public void A_recipe_for_what_the_player_has(int condition, string problem)
    {
        Recipe.Conditions.RemoveAt(condition);
        Finds(problem);
    }

    [Theory]
    [InlineData("000804:Skyrim.esm")]
    [InlineData("000813:Skyrim.esm")]
    public void A_recipe_that_uses_up_a_unique_item(string material)
    {
        Recipe.Items[0].Item.Item.SetTo(FormKey.Factory(material));
        Finds("only plain materials of the game may go into a replica");
    }

    [Fact]
    public void A_place_that_refuses_the_replica()
    {
        List("BSC_UniqueRecords_Rock").Items.RemoveAt(1);
        Finds("Rock is taken back by a quest, and has no replica");
    }

    [Fact]
    public void A_replica_that_goes_before_the_original()
    {
        var list = List("BSC_UniqueRecords_Rock");
        list.Items.Reverse();
        Finds("and must take one, after the original");
    }

    [Fact]
    public void A_replica_that_the_original_would_not_replace()
    {
        List("BSC_Unique_men_Replicas").Items.Clear();
        Finds("the original would not replace it");
    }

    [Fact]
    public void A_replica_that_does_not_count()
    {
        List("BSC_Unique_men_Uncounted").Items.Add(List("BSC_UniqueRecords_Rock").ToLink<ISkyrimMajorRecordGetter>());
        Finds("can be on display as a replica, and does not count");
    }

    [Fact]
    public void A_piece_that_does_not_say_what_it_is()
    {
        var piece = main.Activators.Single(a => a.EditorID == "BSC_Unique_Rock");
        piece.VirtualMachineAdapter.Scripts.RemoveAt(1);
        Finds("BSC_Unique_Rock does not say whether it is a replica");
    }

    [Fact]
    public void A_replica_with_an_enchantment()
    {
        main.Armors.Single().ObjectEffect.SetTo(themed.Game.ObjectEffects.First());
        Finds("BSC_Replica_Crown is enchanted");
    }

    [Fact]
    public void A_replica_with_a_script()
    {
        Copy.VirtualMachineAdapter = Scripts.Attach("BSC_UniqueSpot");
        Finds("BSC_Replica_Rock runs a script");
    }

    [Fact]
    public void A_replica_that_a_quest_holds()
    {
        var alias = new QuestAlias { Flags = QuestAlias.Flag.QuestObject, CreateReferenceToObject = new() };
        alias.CreateReferenceToObject.Object.SetTo(Copy.FormKey);
        main.Quests.First().Aliases.Add(alias);
        Finds("BSC_Replica_Rock is a quest item of");
    }

    [Fact]
    public void A_replica_that_passes_for_the_original()
    {
        Copy.Name = "Rock";
        Finds("BSC_Replica_Rock does not say that it is a replica");
    }

    [Fact]
    public void A_replica_that_looks_like_something_else()
    {
        Copy.Model.File = "duck.nif";
        Finds("BSC_Replica_Rock does not look like Rock");
    }

    [Fact]
    public void A_bench_that_builds_houses()
    {
        Bench.Keywords.Add(themed.Game.Keywords.Single(k => k.EditorID == "BuildsHouses").ToLink<IKeywordGetter>());
        Finds("BSC_ReplicaWorkbench opens recipes of the game, such as HouseRecipe");
    }

    [Fact]
    public void A_room_without_the_bench()
    {
        foreach (var cell in main.EnumerateMajorRecords<ICell>().ToList())
            if (cell.Temporary.FirstOrDefault(r => r.EditorID == "BSC_ReplicaWorkbenchRef") is { } bench) cell.Temporary.Remove(bench);
        Finds("0 workbenches make replicas");
    }
}

/// <summary>Four unique items in the <see cref="MiniCastle"/>: a rock and a crown that quests take back, a sword that a stone waits for, and a duck that the player keeps.</summary>
static class MiniReplicas
{
    static readonly StandModels Models = MiniModels.Of(("rock.nif", [.. Solid.Box(new(-6, -6, 0), new(6, 6, 9))], null), ("duck.nif", [.. Solid.Box(new(-8, -4, 0), new(8, 4, 12))], null),
        ("sword.nif", [.. Solid.Box(new(-5, -8, 0), new(5, 8, 20))], null), ("crown.nif", [.. Solid.Box(new(-7, -7, 0), new(7, 7, 11))], null));

    /// <summary>The rock may go in two ways, in two quests.</summary>
    public static readonly IReadOnlyList<ReplicaChecks.Loss> Losses =
        [new("000804:Skyrim.esm", "00080B:Skyrim.esm", 20), new("000804:Skyrim.esm", "00080D:Skyrim.esm", 10, 20), new("000810:Skyrim.esm", "00080D:Skyrim.esm", 20),
        new("000802:Skyrim.esm", "00080D:Skyrim.esm", true, 10)];

    public static readonly Replicas.Set Set = new(new("Replica Workbench", "00080F:Skyrim.esm", [0, 200, 0]), [],
    [
        new("rock", 0, "Replica of the Rock", 5, [new("00080B:Skyrim.esm", [20]), new("00080D:Skyrim.esm", [10, 20])], new() { ["00080E:Skyrim.esm"] = 1 }),
        new("crown", 1, "Replica of the Crown", 20, [new("00080D:Skyrim.esm", [20])], new() { ["00080E:Skyrim.esm"] = 4 }, Armor: 5),
        new("sword", 16, "Replica of the Sword", 5, [new("00080D:Skyrim.esm", [10])], new() { ["00080E:Skyrim.esm"] = 1 }, Elsewhere: "a stone", Damage: 4),
    ]);

    public static Uniques.Catalogue Catalogue(bool enabled) => new Uniques.Catalogue(enabled, [new("men", "Men")], new() { ["other"] = new(null, new("+Y", "+Z"), ["case"]) }, new(),
    [
        new("rock", "Rock", ["000804:Skyrim.esm"], "000804:Skyrim.esm", "other", "men", "men", 3, QuestItem: true, Theme: "war"),
        new("crown", "Crown", ["000810:Skyrim.esm"], "000810:Skyrim.esm", "other", "men", "men", 2, Theme: "war"),
        new("sword", "Sword", ["000801:Skyrim.esm", "000802:Skyrim.esm"], "000802:Skyrim.esm", "other", "men", "men", 2, Theme: "war"),
        new("duck", "Duck", ["000813:Skyrim.esm"], "000813:Skyrim.esm", "other", "men", "men", 3, Optional: true, Theme: "war"),
    ], Themes: [new("war", "The War")]).Checked();

    public static void Write(MiniCastle castle, bool enabled = true, Replicas.Set set = null)
    {
        MiniUniques.AddMessages(castle);
        set ??= Set;
        var catalogue = Catalogue(enabled).Add(set, castle.Main.ModKey);
        var room = new DeepArmoryWriter.Shaft(null, [], [], [], [], [], [], [], [], Glass: [0, 0, -300], Bays: [new("t", "case", "war", [0, 900, 80], [300, 40, 40])], Desks: [new("war", [400, 400, 0])], Coffers: [new("men", [500, 400, 0])], Register: MiniUniques.Register);
        var chests = new UniqueWriter(castle.Builder, castle.Hall, MiniCastle.Here, catalogue, Models, item => item == MiniUniques.Rock ? [MiniCastle.RockQuest] : null, MiniUniques.HintsOf(catalogue)).Write(room);
        if (enabled) new ReplicaWriter(castle.Builder, castle.Hall, MiniCastle.Here, set, catalogue).Write(chests);
    }
}
