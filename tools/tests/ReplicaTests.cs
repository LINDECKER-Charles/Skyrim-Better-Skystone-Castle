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
    static readonly FormKey Player = FormKey.Factory("000014:Skyrim.esm");

    readonly MiniThemeAudit themed = new() { Losses = MiniReplicas.Losses };
    readonly SkyrimMod main;

    public ReplicaTests()
    {
        main = themed.Castle.Main;
        MiniReplicas.Write(themed.Castle);
    }

    IReadOnlyList<string> Problems() => themed.Problems();
    void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));
    ConstructibleObject Recipe => main.ConstructibleObjects.Single(r => r.EditorID == "BSC_ReplicaRecipe_Rock");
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
        var none = conditions.Skip(3).ToList();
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
        Assert.Equal([true, true, true, true, false, false, false], conditions.Select(c => c.Flags.HasFlag(Condition.Flag.OR)));
        var counts = conditions.Skip(1).Select(c => (c.Data.Reference.FormKey, ((GetItemCountConditionData)c.Data).ItemOrList.Link.FormKey, c.CompareOperator)).ToList();
        var copy = new FormKey(main.ModKey, 0x0F0610);
        Assert.Equal([(Player, MiniUniques.Sword, CompareOperator.GreaterThan), (Chest, MiniUniques.Sword, CompareOperator.GreaterThan), (Player, MiniUniques.MagicSword, CompareOperator.GreaterThan),
            (Chest, MiniUniques.MagicSword, CompareOperator.GreaterThan), (Player, copy, CompareOperator.EqualTo), (Chest, copy, CompareOperator.EqualTo)], counts);
        Assert.Equal(0x0F0690u, SwordRecipe.FormKey.ID);
    }

    ConstructibleObject SwordRecipe => main.ConstructibleObjects.Single(r => r.EditorID == "BSC_ReplicaRecipe_Sword");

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
        main.ConstructibleObjects.Remove(Recipe.FormKey);
        Finds("BSC_Replica_Rock has 0 recipes");
    }

    [Fact]
    public void Two_recipes_for_a_replica()
    {
        main.ConstructibleObjects.Add((ConstructibleObject)Recipe.Duplicate(new(main.ModKey, 0x0F023F)));
        Finds("BSC_Replica_Rock has 2 recipes");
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
