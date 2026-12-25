using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Hold = CastleWorks.Uniques.Hold;

namespace CastleWorks;

/// <summary>The collection of the Deep Armory: for each unique item, a glass cast of it and the piece itself, which show in turn; for each part of the collection, its chest and
/// its register; and what the scripts look up. Scripts: <c>BSC_Unique*</c>, <c>BSC_QuestItems</c>.</summary>
sealed class UniqueWriter
{
    /// <summary>Scripts look all of these up by number.</summary>
    public const uint QuestId = 0x0F0050, VaultsId = 0x0F0051, PreviewId = 0x0F0052, GuardsId = 0x0F0053, PlainId = 0x0F0054, GlassId = 0x0F0055;

    /// <summary>Start of the EditorIDs of the register that serves the six parts, and the list of all the records that they have a place for.</summary>
    public const string RegisterName = "BSC_ArmoryRegister", EveryRecord = "BSC_UniqueEveryRecord";

    /// <summary>Don't Havok Settle: a piece stays where it hangs, whatever its model weighs.</summary>
    const int HeldInPlace = 0x20000000;

    /// <summary>Records of the glass and of the registers of the Collection Hall, made by hand.</summary>
    /// The lectern of the whole room is the larger one.
    const float StandScale = .85f;

    FormKey? stand;

    /// Bays that changed place since an earlier version.
    IReadOnlySet<string> moved;

    const string Plain = "BSC_PlainTemplate", Glass = "BSC_GlassTemplate", Stone = "BSC_CastStone", Clear = "BSC_CastClear", Register = "BSC_CollectionRegister";

    static readonly FormKey Heading = FormKey.Factory("000034:Skyrim.esm");

    readonly PluginBuilder plugin;
    readonly Cell cell;
    readonly P3Float origin;
    readonly Uniques.Catalogue catalogue;
    readonly StandModels models;
    readonly Func<FormKey, IReadOnlyList<FormKey>> marks;
    readonly Dictionary<string, FormKey> messages = new();

    /// <param name="origin">Where the room of the layout stands in the cell.</param>
    /// <param name="marks">The quests that mark an item (<see cref="QuestMarks.Of"/>).</param>
    public UniqueWriter(PluginBuilder plugin, Cell cell, P3Float origin, Uniques.Catalogue catalogue, StandModels models, Func<FormKey, IReadOnlyList<FormKey>> marks) =>
        (this.plugin, this.cell, this.origin, this.catalogue, this.models, this.marks) = (plugin, cell, origin, catalogue, models, marks);

    /// <summary>To look at the poses alone: it writes nothing.</summary>
    public static UniqueWriter ToLook(IReadOnlyList<ISkyrimModGetter> masters, Uniques.Catalogue catalogue, StandModels models)
    {
        var mod = new SkyrimMod(ModKey.FromFileName("Look.esp"), SkyrimRelease.SkyrimSE);
        var cache = masters.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        return new(new PluginBuilder(mod, new FormKeyStore("look.json", mod.ModKey), cache), null, default, catalogue, models, null);
    }

    /// <param name="shaft">The room: its bays, its registers, and where the samples of the glass stand, out of sight.</param>
    /// <returns>The chest of each part of the collection.</returns>
    public IReadOnlyDictionary<string, FormKey> Write(DeepArmoryWriter.Shaft shaft)
    {
        var (bays, desks, glass) = (shaft.Bays, shaft.Desks, new P3Float(shaft.Glass[0], shaft.Glass[1], shaft.Glass[2]));
        var items = catalogue.Enabled ? catalogue.Items : [];
        var shown = Plan(bays, items);
        moved = bays.Where(b => b.Moved).Select(b => b.Key).ToHashSet();
        if (shown.Left.Count > 0) throw new InvalidOperationException(Missing(shown.Left));

        Template(Plain, "BSC_UniquePlainRef", PlainId, origin + glass);
        Template(Glass, "BSC_UniqueGlassRef", GlassId, origin + glass + new P3Float(160, 0, 0));
        var vaults = new Dictionary<string, FormKey>();
        foreach (var stratum in catalogue.Strata.Where(s => items.Any(i => i.Stratum == s.Key)))
            vaults.Add(stratum.Key, Write(stratum, desks.SingleOrDefault(d => d.Stratum == stratum.Key) ?? throw new InvalidOperationException($"the room has no register for {stratum.Key}"),
                shown.Placed.Where(p => p.Item.Stratum == stratum.Key).ToList()));

        plugin.FormList(plugin.Fixed("flst:Uniques", VaultsId), "BSC_UniqueVaults", vaults.Values);
        shaft.Register?.Write(plugin, cell, "unique", origin, RegisterName, "Register of the Whole Armory", "part", "I carry nothing that has a place in this armory.", "BSC_UniqueMaster",
            Scripts.Of("Records", plugin.FormList("UniqueEveryRecord", EveryRecord, items.SelectMany(i => i.Forms).Distinct())));
        plugin.Global(plugin.Fixed("glob:UniquePreview", PreviewId), "BSC_UniquePreview");
        QuestMarks.WriteGuards(plugin, plugin.Fixed("flst:UniqueGuards", GuardsId), "Unique", items.SelectMany(i => i.Forms), marks);
        var quest = new Quest(plugin.Fixed("uniques", QuestId), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_UniquesQuest", Name = "Unique items of the Deep Armory", Flags = HouseholdWriter.Running, QuestFormVersion = 0, NextAliasID = 0,
            VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        };
        quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Uniques"));
        plugin.Add(quest);
        Console.WriteLine($"{items.Length} unique items in {vaults.Count} parts, {Uniques.Suits(items).Count()} suits, {shown.Placed.Select(p => p.Bay).Distinct().Count()} of {bays.Length} places used");
        return vaults;
    }

    // ---- What takes a place

    /// <summary>Which place each item takes, without writing anything.</summary>
    public UniquePacker.Result Plan(IReadOnlyList<DeepArmoryWriter.Bay> bays, IReadOnlyList<Uniques.Item> items) => UniquePacker.Fill(bays, LotsOf(items));

    IReadOnlyList<UniquePacker.Lot> LotsOf(IReadOnlyList<Uniques.Item> items)
    {
        var suits = Uniques.Suits(items).Select(s => new UniquePacker.Lot("suit:" + s.Key, s.First().Stratum, s.Min(i => i.Tier), ["stand"], null, s.Select(i => ShownAs(i, Hold.Lies)).ToList()));
        return suits.Concat(items.Where(i => !i.Worn).Select(i => new UniquePacker.Lot(i.Key, i.Stratum, i.Tier, catalogue.Families[i.Family].Prefers, Alone(i, Hold.Hangs), Alone(i, Hold.Lies)))).ToList();

        IReadOnlyList<UniquePacker.Shown> Alone(Uniques.Item item, Hold hold) => ShownAs(item, hold) is { } shown ? [shown] : null;
    }

    /// <summary>An item as it is shown when it hangs, or when it lies. Null when it never does.</summary>
    public UniquePacker.Shown ShownAs(Uniques.Item item, Hold hold)
    {
        string path = GameFiles.ModelPath(FileOf(item));
        if (catalogue.LookOf(item, path, hold) is not { } look) return null;
        var body = models.Meshes[path].Body;
        if (body.Count == 0) throw new InvalidOperationException($"{item.Key}: {path} is missing, or shows nothing");
        var (low, high) = Solid.Bounds(body.Select(p => Vector3.Transform(p, look.Turn) * look.Size));
        return new(item, path, look.Turn, look.Size, low, high);
    }

    string FileOf(Uniques.Item item) => item.Mesh ?? OwnModel(item).File.GivenPath;

    IModelGetter OwnModel(Uniques.Item item) => plugin.OfMasters(item.Shown) switch
    {
        IArmorGetter armor => armor.WorldModel?.Male?.Model,
        IModeledGetter modeled => modeled.Model,
        null => throw new InvalidOperationException($"{item.Key}: {item.Shows} is not in the game"),
        _ => null,
    } ?? throw new InvalidOperationException($"{item.Key}: {item.Shows} has no model");

    public static string Missing(IReadOnlyList<UniquePacker.Lot> left) => "the Deep Armory has no place left for:\n  " + string.Join("\n  ", left.GroupBy(l => l.Stratum).Select(g =>
        $"{g.Key}: {string.Join(", ", g.Select(l => { var size = l.Pieces.Select(p => p.High).Aggregate(Vector3.Max) - l.Pieces.Select(p => p.Low).Aggregate(Vector3.Min); return $"{l.Key} ({string.Join(" or ", l.Prefers)}, {size.X:0} x {size.Y:0} x {size.Z:0})"; }))}"));

    // ---- One part of the collection

    FormKey Write(Uniques.Stratum stratum, DeepArmoryWriter.Desk desk, IReadOnlyList<UniquePacker.Placed> shown)
    {
        string name = $"BSC_Unique_{stratum.Key}";
        var goods = new GoodsFactory(plugin);
        var like = plugin.Find<IContainerGetter>("PlayerHouseChest");
        var chest = goods.Chest("Unique_" + stratum.Key + "_ChestBase", $"Collection Chest: {stratum.Title}", like.Model.File.GivenPath, like.ObjectBounds.DeepCopy());
        var vault = plugin.Place(cell, "unique", new Layout.Piece("chest:" + stratum.Key, null, desk.Chest.At, desk.Chest.Turn), origin, chest, persistent: true);
        vault.EditorID = name + "_Chest";

        // The order of the catalogue: that of the places in the room may change with it.
        var pieces = shown.OrderBy(p => Array.IndexOf(catalogue.Items, p.Item)).ToList();
        var entries = pieces.ToDictionary(p => p.Item.Key, p => EntryOf(p.Item));
        var hidden = new List<(FormKey Cast, string Shape)>();
        var made = pieces.Select(p => Write(p, entries[p.Item.Key], vault.FormKey, hidden, moved.Contains(p.Bay))).ToList();

        var choices = pieces.Where(p => p.Item.Pair != null).GroupBy(p => p.Item.Pair)
            .Select(pair => plugin.FormList("UniqueChoice:" + pair.Key, $"BSC_UniqueChoice_{Clean(pair.Key)}", pair.GroupBy(p => p.Item.SideOf)
                .Select(side => plugin.FormList($"UniqueSide:{pair.Key}:{side.Key}", $"BSC_UniqueSide_{Clean(pair.Key)}_{Clean(side.Key)}", side.Select(p => entries[p.Item.Key]))))).ToList();
        vault.VirtualMachineAdapter = Scripts.Attach("BSC_UniqueVault",
            Scripts.Of("Items", plugin.FormList("UniqueItems:" + stratum.Key, name + "_Items", entries.Values)),
            Scripts.Of("Pieces", plugin.FormList("UniquePieces:" + stratum.Key, name + "_Pieces", made)),
            Scripts.Of("Variants", plugin.FormList("UniqueVariants:" + stratum.Key, name + "_Variants", pieces.Where(p => p.Item.Records.Length > 1).SelectMany(p => p.Item.Forms.Prepend(entries[p.Item.Key])))),
            Scripts.Of("Uncounted", plugin.FormList("UniqueUncounted:" + stratum.Key, name + "_Uncounted", pieces.Where(p => p.Item.Optional).Select(p => entries[p.Item.Key]))),
            Scripts.Of("Replicas", plugin.FormList("UniqueReplicas:" + stratum.Key, name + "_Replicas", pieces.Where(p => p.Item.Copy != null).Select(p => p.Item.Copy.Value))),
            Scripts.Of("Choices", plugin.FormList("UniqueChoices:" + stratum.Key, name + "_Choices", choices)));
        // As in the Collection Hall: a save keeps the chest where it first met it, and the marker says where it stands now.
        var spot = plugin.Place(cell, "unique:chestspot:" + stratum.Key, Heading, vault.Placement.Position, vault.Placement.Rotation, editorId: name + "_ChestSpot", persistent: true);
        Link(vault, spot);
        if (hidden.Count > 0) Link(spot, HiddenShapes(stratum, hidden));

        var lectern = plugin.Place(cell, "unique", new Layout.Piece("lectern:" + stratum.Key, null, desk.Register.At, desk.Register.Turn, StandScale), origin, StandBase());
        var (position, rotation, scale) = Lectern.Book(lectern.Placement.Position, lectern.Placement.Rotation.Z, StandScale);
        var register = plugin.Place(cell, "unique:register:" + stratum.Key, Named(Register), position, rotation, scale, name + "_Register", persistent: true);
        register.VirtualMachineAdapter = Scripts.Attach("BSC_UniqueLedger", Scripts.Of("Vault", vault.FormKey), Scripts.Of("LeftMessage", Say("Left", "%.0f pieces stay with me: a quest still needs them.")),
            Scripts.Of("Menu", plugin.Message(name + "_Menu", "%.0f of %.0f pieces are on display here.\n\nWhatever is in the chest beside this register is on display.", stratum.Title,
                "Place every piece I carry", "Take everything back", "Show or hide the missing pieces", "Leave")),
            Scripts.Of("StoredMessage", Named("BSC_CollectionStored")), Scripts.Of("NothingToStoreMessage", Named("BSC_CollectionNothing")), Scripts.Of("ReturnedMessage", Named("BSC_CollectionReturned")));
        // 0.2.0 had it on the floor.
        plugin.Fix(cell, register, "unique:registerspot:" + stratum.Key);
        lectern.EditorID = name + "_RegisterStand";
        lectern.VirtualMachineAdapter = Scripts.Attach("BSC_RegisterStand", Scripts.Of("Register", register.FormKey));

        foreach (var suit in pieces.Where(p => p.Item.Worn).GroupBy(p => p.Item.Set).Where(s => s.Count() > 1)) WriteSuit(suit.Key, suit.ToList(), entries, vault.FormKey);
        return vault.FormKey;
    }

    /// <summary>What the six lecterns look like and are called: as the book that lies on them.</summary>
    FormKey StandBase()
    {
        var book = plugin.Records.OfType<IActivatorGetter>().Single(a => a.EditorID == Register);
        return stand ??= plugin.Activator("UniqueRegisterStand", "BSC_UniqueRegisterStand", book.Name?.String, book.ActivateTextOverride?.String, Lectern.Model);
    }

    /// <summary>The record of an item, or the list of all its versions.</summary>
    FormKey EntryOf(Uniques.Item item) => item.Records.Length == 1 ? item.Forms.Single() : plugin.FormList("Unique:" + item.Key, "BSC_UniqueRecords_" + Clean(item.Key), item.Forms);

    /// <returns>The piece itself, hidden until the chest holds it.</returns>
    /// <param name="moved">An earlier version had it elsewhere.</param>
    FormKey Write(UniquePacker.Placed placed, FormKey entry, FormKey vault, List<(FormKey, string)> hidden, bool moved)
    {
        var item = placed.Item;
        string id = "BSC_Unique_" + Clean(item.Key);
        var record = plugin.OfMasters(item.Shown);
        // A book with a script would run it, and one of several versions could open the wrong one.
        bool readable = record is IBookGetter { VirtualMachineAdapter: null } && item.Records.Length == 1;
        var bounds = BoundsOf(placed.Model);
        var piece = Activator("unique:piece:" + item.Key, id, item.Name, readable ? "Read" : "Take", PieceModel(item, placed.Model), bounds);
        piece.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionPiece", Scripts.Of("Item", entry), Scripts.Of("Vault", vault), Scripts.Of("NotOwnedMessage", Named("BSC_CollectionNotOwned")),
            Scripts.Of("Readable", readable));
        if (item.Copy != null)
            piece.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_ReplicaPiece", Scripts.Of("Item", entry), Scripts.Of("Vault", vault), Scripts.Of("OriginalName", item.Name),
                Scripts.Of("ReplicaName", item.ReplicaName)));
        var cast = Activator("unique:cast:" + item.Key, id + "Spot", item.Name, "Place", CastModel(item, catalogue.CastOf(placed.Model), out var opaque), bounds.DeepCopy());
        cast.VirtualMachineAdapter = Scripts.Attach("BSC_UniqueSpot", Scripts.Of("Item", entry), Scripts.Of("Vault", vault), Scripts.Of("NotCarriedMessage", NotCarried(item)),
            Scripts.Of("NeededMessage", Say("Needed", "A quest still needs this: it stays with me.")));
        hidden.AddRange(opaque.Select(shape => (cast.FormKey, shape)));

        var at = origin + new P3Float(placed.At.X, placed.At.Y, placed.At.Z);
        var turn = Poses.Angles(placed.Turn) is var a ? new P3Float(a.X, a.Y, a.Z) : default;
        var real = plugin.Place(cell, "unique:ref:" + item.Key, piece.FormKey, at, turn, placed.Scale, persistent: true, disabled: true);
        real.MajorRecordFlagsRaw |= HeldInPlace;
        if (moved) plugin.Fix(cell, real, "unique:fixture:" + item.Key);
        var empty = plugin.Place(cell, "unique:spot:" + item.Key, cast.FormKey, at, turn, placed.Scale);
        empty.MajorRecordFlagsRaw |= HeldInPlace;
        empty.EnableParent = PluginBuilder.Follow(real.FormKey, opposite: true);
        return real.FormKey;
    }

    void WriteSuit(string set, IReadOnlyList<UniquePacker.Placed> pieces, IReadOnlyDictionary<string, FormKey> entries, FormKey vault)
    {
        // At the feet of the suit, on the side of the visitor: a click target that shows nothing.
        var feet = pieces[0];
        var front = Vector3.TransformNormal(Vector3.UnitY, feet.Turn);
        var at = feet.At + front * SuitReach;
        var foot = plugin.Activator("unique:suit:" + set, "BSC_UniqueSuit_" + Clean(set), SuitName(pieces), "Arrange", PluginBuilder.ClickTrigger);
        var placed = plugin.Place(cell, "unique:suitref:" + set, foot, origin + new P3Float(at.X, at.Y, at.Z - SuitDepth), new(0, 0, MathF.Atan2(front.X, front.Y)), persistent: true);
        placed.VirtualMachineAdapter = Scripts.Attach("BSC_UniqueSuit", Scripts.Of("Vault", vault), Scripts.Of("Suit", plugin.FormList("UniqueSuit:" + set, "BSC_UniqueSuit_" + Clean(set) + "_List", pieces.Select(p => entries[p.Item.Key]))),
            Scripts.Of("Menu", Say("Suit", "This suit can be placed piece by piece, or as a whole.", "Place what I carry", "Take the suit back", "Leave")),
            Scripts.Of("NothingMessage", Named("BSC_CollectionNothing")), Scripts.Of("NeededMessage", Say("SuitNeeded", "A quest still needs a piece of this suit: it stays with me.")));
    }

    /// Before the feet of a suit, and under them: the front of the plinth that it stands on.
    const float SuitReach = 24, SuitDepth = 12;

    static string SuitName(IReadOnlyList<UniquePacker.Placed> pieces) => (pieces.FirstOrDefault(p => p.Item.Family is "cuirass" or "robe") ?? pieces[0]).Item.Name;

    // ---- Models

    /// <summary>The model of the item, dressed as the item is.</summary>
    Model PieceModel(Uniques.Item item, string path)
    {
        var own = item.Worn ? WornModel(item) : OwnModel(item);
        var model = new Model { File = path[@"meshes\".Length..] };
        if (own?.AlternateTextures is not { Count: > 0 } skins) return model;
        if (item.Mesh == null)
        {
            model.AlternateTextures = new(skins.Select(s => s.DeepCopy()));
            return model;
        }
        // Our model names each shape after the one that it comes from, then gives it a number.
        var shapes = models.Shapes(path) ?? throw new InvalidOperationException($"{item.Key}: {path} is not built, tools/build.ps1 makes it");
        model.AlternateTextures = new();
        for (int i = 0; i < shapes.Count; i++)
            if (skins.FirstOrDefault(s => shapes[i][..Math.Max(0, shapes[i].LastIndexOf(' '))] == s.Name) is { } skin)
            {
                var dressed = new AlternateTexture { Name = shapes[i], Index = i };
                dressed.NewTexture.SetTo(skin.NewTexture.FormKey);
                model.AlternateTextures.Add(dressed);
            }
        if (model.AlternateTextures.Count == 0) throw new InvalidOperationException($"{item.Key}: {path} has none of the shapes {string.Join(", ", skins.Select(s => s.Name))} that the item dresses");
        return model;
    }

    /// <summary>What a man of the north wears: a helmet has a model for each kind of head.</summary>
    public IModelGetter WornModel(Uniques.Item item) => (plugin.OfMasters(item.Shown) as IArmorGetter)?.Armature.Select(a => plugin.OfMasters(a.FormKey)).OfType<IArmorAddonGetter>()
        .Where(a => a.WorldModel?.Male != null).OrderByDescending(a => a.AdditionalRaces.Select(r => r.FormKey).Append(a.Race.FormKey).Count(Northern.Contains)).FirstOrDefault()?.WorldModel.Male;

    /// DefaultRace, that stands for all the people of a common shape, and NordRace.
    static readonly FormKey[] Northern = [FormKey.Factory("000019:Skyrim.esm"), FormKey.Factory("013746:Skyrim.esm")];

    /// <summary>The same model in the pale stone of the casts, as in the Collection Hall: what the player sees without the extender that makes glass of it.</summary>
    /// <param name="hidden">Names of what stays opaque.</param>
    Model CastModel(Uniques.Item item, string path, out IReadOnlyList<string> hidden)
    {
        var shapes = models.Shapes(path);
        var nodes = models.Nodes(path) ?? throw new InvalidOperationException($"{item.Key}: {path} is missing");
        hidden = GlassShapes.After(nodes, []).Opaque.Select(s => s.Name).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var left = GlassShapes.After(nodes, hidden);
        if (left.Opaque.Count > 0) throw new InvalidOperationException($"{item.Key}: {path} cannot be glass, {string.Join(", ", left.Opaque.Select(s => $"'{s.Name}' ({s.Opaque})"))} would show");
        var model = new Model { File = path[@"meshes\".Length..], AlternateTextures = new() };
        for (int i = 0; i < shapes.Count; i++)
        {
            var texture = new AlternateTexture { Name = shapes[i], Index = i };
            texture.NewTexture.SetTo(Named(hidden.Contains(shapes[i], StringComparer.OrdinalIgnoreCase) ? Clear : Stone));
            model.AlternateTextures.Add(texture);
        }
        return model;
    }

    ObjectBounds BoundsOf(string path)
    {
        var (low, high) = Solid.Bounds(models.Meshes[path].Body);
        return PluginBuilder.Bounds((short)MathF.Floor(low.X), (short)MathF.Floor(low.Y), (short)MathF.Floor(low.Z), (short)MathF.Ceiling(high.X), (short)MathF.Ceiling(high.Y), (short)MathF.Ceiling(high.Z));
    }

    // ---- What everything shares

    /// <summary>A save keeps the lists of the marker that it first met: new lists come on a new marker.</summary>
    PlacedObject HiddenShapes(Uniques.Stratum stratum, IReadOnlyList<(FormKey Cast, string Shape)> hidden)
    {
        uint hash = hidden.SelectMany(h => $"{h.Cast}{h.Shape}").Aggregate(2166136261u, (sum, letter) => (sum ^ letter) * 16777619);
        var marker = plugin.PlaceHidden(cell, origin, $"unique:hidden:{stratum.Key}:{hash:x8}", $"BSC_Unique_{stratum.Key}_HiddenShapes");
        marker.VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes", Scripts.Of("Casts", hidden.Select(h => h.Cast)), Scripts.Of("Shapes", hidden.Select(h => h.Shape)));
        return marker;
    }

    void Template(string name, string editorId, uint id, P3Float at) =>
        plugin.Place(cell, plugin.Fixed("ref:" + editorId, id), Named(name), at, default, 1, editorId, persistent: true).MajorRecordFlagsRaw |= HeldInPlace;

    FormKey NotCarried(Uniques.Item item) =>
        item.Warning != null ? Say(Clean(item.Key), "I do not carry it. " + item.Warning)
        : item.Copy != null ? Say("Replica", "I do not carry it. Its quest takes it back: once it is gone, I can make a replica at the workbench of this armory.")
        : item.Optional ? Say("Optional", "I do not carry it. It does not count in the total: the only way to keep it is to leave its quest unfinished.")
        : item.Pair != null ? Say("Choice", "I do not carry it. Its quest gives this piece or another one: either of them completes the collection.")
        : Named("BSC_CollectionNotCarried");

    FormKey Say(string name, string text, params string[] buttons) =>
        messages.TryGetValue(name, out var known) ? known : messages[name] = plugin.Message("BSC_Unique" + name, text, buttons.Length > 0 ? "Suit" : null, buttons);

    /// <summary>A record of our plugin, by its name.</summary>
    FormKey Named(string editorId) => named.TryGetValue(editorId, out var known) ? known
        : named[editorId] = (plugin.Records.FirstOrDefault(r => r.EditorID == editorId) ?? throw new InvalidOperationException($"the collection needs {editorId} of the plugin")).FormKey;

    readonly Dictionary<string, FormKey> named = new();

    Mutagen.Bethesda.Skyrim.Activator Activator(string key, string editorId, string name, string verb, Model model, ObjectBounds bounds) =>
        plugin.Add(new Mutagen.Bethesda.Skyrim.Activator(plugin.Key("acti:" + key), SkyrimRelease.SkyrimSE) { EditorID = editorId, Name = name, ActivateTextOverride = verb, Model = model, ObjectBounds = bounds });

    static string Clean(string key) => string.Concat(key.Split('-').Select(w => w.Length == 0 ? "" : char.ToUpperInvariant(w[0]) + w[1..]));

    static void Link(PlacedObject from, PlacedObject to)
    {
        var link = new LinkedReferences();
        link.Reference.SetTo(to);
        from.LinkedReferences.Add(link);
    }
}
