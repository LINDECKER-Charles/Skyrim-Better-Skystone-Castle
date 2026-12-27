using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Collections: entry N of one list goes with entry N of the other, and each piece has its spot, a cast shown
/// in the same place until the piece is there.</summary>
static class CollectionChecks
{
    const int HiddenAtStart = RecordChecks.PersistentFlag | 0x800;
    const int HeldInPlace = 0x20000000;

    /// Casts with the mesh of a sibling, in the same jar, globe or stand: the figure of their own piece has no vertex normals or an effect shader,
    /// and would stay opaque, or be missing once hidden. Ours, of <c>assets/meshes/BSC/Casts</c>, stand for gems, alone, in a box or in a globe, a skull and a crate of poisons whose points are painted. The ghostly arms of the draugr are an effect from end to end: the plain ones stand for them.
    /// The jars of the game are often replaced by the mods of a player, with shapes of other names: theirs is empty, and ours.
    static readonly IReadOnlyDictionary<string, string> Siblings = new Dictionary<string, string>
    {
        ["BSC_ISG_ISG_GemboxLargeSpot"] = @"BSC\Casts\GemBox.nif",
        ["BSC_ISG_ISG_RarePoisonCollectionSpot"] = @"BSC\Casts\Poisons.nif",
        ["BSC_ISG_ISG_RedDiamondSpot"] = @"BSC\Casts\Diamond.nif",
        ["BSC_MCC_RLGAmethystGlobeSpot"] = @"BSC\Casts\AmethystGlobe.nif",
        ["BSC_MCC_RLGArgJarQ01Spot"] = @"RLG\DraugrinJarClutter.nif",
        ["BSC_MCC_RLGCarouselClownSpot"] = @"RLG\CarossellClown02.nif",
        ["BSC_MCC_RLGCarouselFish01Spot"] = @"RLG\Carossellfish02.nif",
        ["BSC_MCC_RLGCarouselTangSpot"] = @"RLG\Carossellfish08.nif",
        ["BSC_MCC_RLGdragonflySnowGlobeSpot"] = @"RLG\globes\BeeSnowGlobeClutter.nif",
        ["BSC_MCC_RLGGemstoneGlobeSpot"] = @"BSC\Casts\GemstoneGlobe.nif",
        ["BSC_MCC_RLGTorchSnowGlobeSpot"] = @"RLG\globes\BeeSnowGlobeClutter.nif",
        ["BSC_SUT_aaaGemEmeraldFlawlessSpot"] = @"BSC\Casts\Emerald.nif",
        ["BSC_SUT_aaaGemGarnetFlawlessSpot"] = @"BSC\Casts\Garnet.nif",
        ["BSC_SUT_aaaGemSapphireFlawlessSpot"] = @"BSC\Casts\Sapphire.nif",
        ["BSC_SUT_aaaGemUniqueAmethystFlawlessSpot"] = @"BSC\Casts\Amethyst.nif",
        ["BSC_SUT_aaacoolskullSpot"] = @"BSC\Casts\Skull.nif",
        ["BSC_SUT_aaagemRubyFlawlessSpot"] = @"BSC\Casts\Ruby.nif",
        ["BSC_SUT_aaauniqueLoveBugInJarSpot"] = @"UniqueTreasures\jar\pinkgloflyinjar.nif",
        ["BSC_Unique_DrainbloodBattleaxeSpot"] = @"BSC\Uniques\Arms\Draugrbattleaxe.nif",
        ["BSC_Unique_DrainheartSwordSpot"] = @"BSC\Uniques\Arms\Draugrsword.nif",
        ["BSC_Unique_DrainspellBowSpot"] = @"weapons\draugr\draugrbowskinned.nif",
        ["BSC_Unique_GhostbladeSpot"] = @"BSC\Uniques\Arms\Draugrsword.nif",
        ["BSC_Unique_JarBeeSpot"] = @"BSC\Casts\Jar.nif",
        ["BSC_Unique_JarButterflySpot"] = @"BSC\Casts\Jar.nif",
        ["BSC_Unique_JarDragonflySpot"] = @"BSC\Casts\Jar.nif",
        ["BSC_Unique_JarMothSpot"] = @"BSC\Casts\Jar.nif",
        ["BSC_Unique_JarTorchbugSpot"] = @"BSC\Casts\Jar.nif",
    };

    /// BSC_Tally looks for the chest of a patch by this number.
    const uint PatchChest = 0x800;

    /// Start of the lists of the unique items.
    const string Armory = "BSC_Unique_";

    /// BSC_SkyshardMap reads its crystals into a Papyrus array, 128 entries at most.
    const int MostShards = 128;

    /// <summary>The script of an empty place: the one of the collections, or the one of the unique items, which extends it.</summary>
    public static readonly IReadOnlyList<string> SpotScripts = ["BSC_CollectionSpot", "BSC_UniqueSpot"];

    public static IScriptEntryGetter SpotScript(this IHaveVirtualMachineAdapterGetter record) => SpotScripts.Select(s => record.Script(s)).FirstOrDefault(s => s != null);

    public static void Run(PluginSet plugins, Report report)
    {
        foreach (var mod in plugins.Ours)
        {
            if (mod != plugins.Main)
                foreach (var chest in mod.EnumerateMajorRecords<IPlacedObjectGetter>().Where(r => r.Script("BSC_CollectionVault") != null && r.FormKey != new FormKey(mod.ModKey, PatchChest)))
                    report.Problem($"{chest} is the chest of a patch: the register of the hall and the menu look for it at {PatchChest:X6}");
            var lists = mod.FormLists.Where(l => l.EditorID != null).ToDictionary(l => l.EditorID);
            foreach (var (name, items) in lists.Where(l => l.Key.EndsWith("_Items")))
                if (Partner(name, "_Items", "_Pieces") is { } pieces) CheckPieces(plugins, mod, name, items, pieces, report);
            foreach (var (name, shards) in lists.Where(l => l.Key.EndsWith("_Shards")))
                if (Partner(name, "_Shards", "_Lights") is { } lights) CheckShards(plugins, name, shards, lights, report);

            IFormListGetter Partner(string name, string end, string other)
            {
                string partner = name[..^end.Length] + other;
                if (!lists.TryGetValue(partner, out var list)) report.Problem($"{name}: {partner} is missing");
                else if (list.Items.Count != lists[name].Items.Count) report.Problem($"{name} has {lists[name].Items.Count} entries, {partner} has {list.Items.Count}");
                else return list;
                return null;
            }
        }
    }

    static void CheckPieces(PluginSet plugins, ISkyrimModGetter mod, string name, IFormListGetter items, IFormListGetter pieces, Report report)
    {
        var spots = mod.EnumerateMajorRecords<IPlacedObjectGetter>().Where(r => r.EnableParent != null).ToLookup(r => r.EnableParent.Reference.FormKey);
        for (int i = 0; i < items.Items.Count; i++)
        {
            string where = $"{name}, entry {i}";
            var piece = plugins.Links.Resolve<IPlacedObjectGetter>(pieces.Items[i].FormKey);
            var shown = plugins.Links.Resolve<IActivatorGetter>(piece.Base.FormKey);
            if (shown.Script("BSC_CollectionPiece")?.One("Item") != items.Items[i].FormKey) report.Problem($"{where}: {piece} shows another item");
            if (!name.StartsWith(Armory, StringComparison.Ordinal) && !LooksLike(plugins, items.Items[i].FormKey, shown)) report.Problem($"{where}: {piece} does not look like its item: another model, or other textures on it");
            if ((piece.MajorRecordFlagsRaw & HiddenAtStart) != HiddenAtStart) report.Problem($"{where}: {piece} must be persistent and start hidden");

            var around = spots[piece.FormKey].ToList();
            if (around.Count != 1) report.Problem($"{where}: {around.Count} spots for {piece}");
            else CheckSpot(plugins, where, piece, shown, around[0], report);
        }
        report.Note($"  {name}: {items.Items.Count} pieces");
    }

    /// Some items are one model in other textures: without them, each would show as any other. The armory has models of its own.
    static bool LooksLike(PluginSet plugins, FormKey item, IActivatorGetter shown)
    {
        if (!plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(item, out var record) || record is not IModeledGetter { Model: { } own }) return true;
        return string.Equals(own.File.GivenPath, shown.Model?.File.GivenPath, StringComparison.OrdinalIgnoreCase) && Skins(own).SetEquals(Skins(shown.Model));

        static HashSet<(int, FormKey)> Skins(IModelGetter model) => model.AlternateTextures?.Select(t => (t.Index, t.NewTexture.FormKey)).ToHashSet() ?? [];
    }

    static void CheckSpot(PluginSet plugins, string where, IPlacedObjectGetter piece, IActivatorGetter shown, IPlacedObjectGetter spot, Report report)
    {
        var cast = plugins.Links.Resolve<IActivatorGetter>(spot.Base.FormKey);
        var given = cast.SpotScript();
        var wanted = shown.Script("BSC_CollectionPiece");
        if (given == null || given.One("Item") != wanted?.One("Item") || given.One("Vault") != wanted?.One("Vault")) report.Problem($"{where}: {spot} takes another item, or fills another chest");
        if (cast.Name?.String != shown.Name?.String) report.Problem($"{where}: {spot} has another name than its piece");
        if (!spot.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) report.Problem($"{where}: {spot} would stay behind its piece");
        if ((spot.MajorRecordFlagsRaw & HeldInPlace) == 0) report.Problem($"{where}: {spot} can be pushed around");

        var (at, from) = (spot.Placement, piece.Placement);
        if ((at.Position - from.Position).Magnitude > 0.01f || at.Rotation != from.Rotation || (spot.Scale ?? 1) != (piece.Scale ?? 1)) report.Problem($"{where}: {spot} is not where its piece is");
        // Both are frozen by their scripts, and a save keeps the place of either.
        if (WayBack.Of(plugins, piece)?.FormKey is { } marker && WayBack.Of(plugins, spot)?.FormKey != marker) report.Problem($"{where}: {spot} stays where a save has it, while its piece goes to {marker}");
        if (!IsCastOf(plugins, cast, shown)) report.Problem($"{where}: {spot} is not a cast of its piece");
    }

    /// Same mesh, or the one of the named sibling, and nothing but our textures on it.
    static bool IsCastOf(PluginSet plugins, IActivatorGetter cast, IActivatorGetter shown) =>
        string.Equals(cast.Model?.File.GivenPath, Siblings.GetValueOrDefault(cast.EditorID ?? "") ?? shown.Model?.File.GivenPath, StringComparison.OrdinalIgnoreCase)
        && cast.Model?.AlternateTextures is { Count: > 0 } textures
        && textures.All(t => plugins.Links.TryResolve<ITextureSetGetter>(t.NewTexture.FormKey, out var skin) && skin.EditorID?.StartsWith("BSC_Cast") == true);

    /// A light is named after its shard: BSC_SKY_LitWhiterun01 for ...Whiterun01.
    static void CheckShards(PluginSet plugins, string name, IFormListGetter shards, IFormListGetter lights, Report report)
    {
        const string Lit = "_Lit";
        if (shards.Items.Count > MostShards) report.Problem($"{name} has {shards.Items.Count} entries: BSC_SkyshardMap lights {MostShards} at most");
        for (int i = 0; i < shards.Items.Count; i++)
        {
            string shard = NameOf(shards.Items[i].FormKey), light = NameOf(lights.Items[i].FormKey);
            int cut = light?.IndexOf(Lit, StringComparison.Ordinal) ?? -1;
            if (cut < 0 || shard?.EndsWith(light[(cut + Lit.Length)..]) != true) report.Problem($"{name}, entry {i}: {shard} lights {light}");
        }
        report.Note($"  {name}: {shards.Items.Count} shards");

        string NameOf(FormKey key) => plugins.Links.Resolve<IPlacedObjectGetter>(key).EditorID;
    }
}
