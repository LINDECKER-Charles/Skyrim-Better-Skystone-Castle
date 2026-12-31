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

/// <summary>The collection of the Deep Armory: for each unique item, a glass cast of it and the piece itself, which show in turn, in the section of its theme; for each people that
/// the items come from, their chest; and what the scripts look up. Scripts: <c>BSC_Unique*</c>, <c>BSC_QuestItems</c>. The registers of the sections are written by
/// <see cref="SectionRegisterWriter"/>.</summary>
/// <remarks>What a chest holds never changes: a save knows the chests, and the sections of the room do not matter to it.</remarks>
sealed class UniqueWriter
{
    /// <summary>Scripts look all of these up by number.</summary>
    public const uint QuestId = 0x0F0050, VaultsId = 0x0F0051, PreviewId = 0x0F0052, GuardsId = 0x0F0053, PlainId = 0x0F0054, GlassId = 0x0F0055;

    /// <summary>Start of the EditorIDs of the register that serves the six parts, and the list of all the records that they have a place for.</summary>
    public const string RegisterName = "BSC_ArmoryRegister", EveryRecord = "BSC_UniqueEveryRecord";

    FormKey? stand;

    /// How many times what stands in each bay changed place.
    IReadOnlyDictionary<string, int> moved;

    /// What each empty place says, and what leads a chest to it.
    readonly Hints.Book hints;
    FormKey hintLink;

    /// What stands for each item in its chest.
    readonly Dictionary<string, FormKey> entries = new();

    /// <summary>Records of the glass and of the registers of the Collection Hall, made by hand.</summary>
    const string Plain = Exhibits.PlainTemplate, Glass = Exhibits.GlassTemplate, Register = Exhibits.Register;

    readonly PluginBuilder plugin;
    readonly Cell cell;
    readonly P3Float origin;
    readonly Uniques.Catalogue catalogue;
    readonly StandModels models;
    readonly Func<FormKey, IReadOnlyList<FormKey>> marks;
    readonly Dictionary<string, FormKey> messages = new();

    /// <param name="origin">Where the room of the layout stands in the cell.</param>
    /// <param name="marks">The quests that mark an item (<see cref="QuestMarks.Of"/>).</param>
    /// <param name="hints">Where to find each item. Null to look at the poses alone.</param>
    public UniqueWriter(PluginBuilder plugin, Cell cell, P3Float origin, Uniques.Catalogue catalogue, StandModels models, Func<FormKey, IReadOnlyList<FormKey>> marks, Hints.Book hints = null) =>
        (this.plugin, this.cell, this.origin, this.catalogue, this.models, this.marks, this.hints) = (plugin, cell, origin, catalogue, models, marks, hints);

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
        var (bays, glass) = (shaft.Bays, new P3Float(shaft.Glass[0], shaft.Glass[1], shaft.Glass[2]));
        var items = catalogue.Enabled ? catalogue.Items : [];
        var shown = Plan(bays, items);
        moved = bays.ToDictionary(b => b.Key, b => b.Moved);
        if (shown.Left.Count > 0) throw new InvalidOperationException(Missing(shown.Left));

        Template(Plain, "BSC_UniquePlainRef", PlainId, origin + glass);
        Template(Glass, "BSC_UniqueGlassRef", GlassId, origin + glass + new P3Float(160, 0, 0));
        var vaults = new Dictionary<string, FormKey>();
        hintLink = Hints.WriteLink(plugin);
        foreach (var stratum in catalogue.Strata.Where(s => items.Any(i => i.Stratum == s.Key)))
            vaults.Add(stratum.Key, Write(stratum, shaft.Coffers.SingleOrDefault(c => c.Stratum == stratum.Key) ?? throw new InvalidOperationException($"the room has no place for the chest of {stratum.Key}"),
                FormerRegister + new P3Float(Apart * vaults.Count, 0, 0), shown.Placed.Where(p => p.Item.Stratum == stratum.Key).ToList()));
        var sections = catalogue.Themes.Select(t => (Theme: t, Items: (IReadOnlyList<Uniques.Item>)items.Where(i => i.Theme == t.Key).ToList())).Where(s => s.Items.Count > 0)
            .Select(s => (s.Theme, shaft.Desks.SingleOrDefault(d => d.Section == s.Theme.Key) ?? throw new InvalidOperationException($"the section {s.Theme.Key} has no register"), s.Items)).ToList();
        new SectionRegisterWriter(plugin, cell, origin).Write(RegisterBook, sections, vaults, entries, Named("BSC_CollectionReturned"));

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
        Console.WriteLine($"{items.Length} unique items in {sections.Count} sections and {vaults.Count} chests, {Uniques.Suits(items).Count()} suits, {shown.Placed.Select(p => p.Bay).Distinct().Count()} of {bays.Length} places used");
        return vaults;
    }

    // ---- What takes a place

    /// <summary>Which place each item takes, without writing anything.</summary>
    public UniquePacker.Result Plan(IReadOnlyList<DeepArmoryWriter.Bay> bays, IReadOnlyList<Uniques.Item> items) => UniquePacker.Fill(bays, LotsOf(items));

    IReadOnlyList<UniquePacker.Lot> LotsOf(IReadOnlyList<Uniques.Item> items)
    {
        var suits = Uniques.Suits(items).Select(s => new UniquePacker.Lot("suit:" + s.Key, s.First().Theme, s.Min(i => i.Tier), ["stand"], null, s.Select(i => ShownAs(i, Hold.Lies)).ToList()));
        return suits.Concat(items.Where(i => !i.Worn).Select(i => new UniquePacker.Lot(i.Key, i.Theme, i.Tier, catalogue.Families[i.Family].Prefers, Alone(i, Hold.Hangs), Alone(i, Hold.Lies)))).ToList();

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

    public static string Missing(IReadOnlyList<UniquePacker.Lot> left) => "the Deep Armory has no place left for:\n  " + string.Join("\n  ", left.GroupBy(l => l.Section).Select(g =>
        $"{g.Key}: {string.Join(", ", g.Select(l => { var size = l.Pieces.Select(p => p.High).Aggregate(Vector3.Max) - l.Pieces.Select(p => p.Low).Aggregate(Vector3.Min); return $"{l.Key} ({string.Join(" or ", l.Prefers)}, {size.X:0} x {size.Y:0} x {size.Z:0})"; }))}"));

    // ---- One chest of the collection

    /// The six registers of the versions before 0.4.0 served one chest each. A save knows them: they stay in the plugin, out of the room and out of sight, beside the holders that are retired.
    static readonly P3Float FormerRegister = new(-3600, 1200, -2400);
    const float Apart = 160;

    /// Of the marker that takes them there.
    const int Retired = 2;

    static readonly ObjectBounds CofferBounds = PluginBuilder.Bounds(-44, -28, 0, 44, 36, 98);

    /// <summary>Each people has its chest, under its arms and its helmets. Only the look comes from here: a save knows the chest and what it holds, not its model.</summary>
    public static string CofferModel(string stratum) => $@"BSC\Containers\Coffer{char.ToUpperInvariant(stratum[0])}{stratum[1..]}.nif";

    /// <param name="former">Where its former register is put away.</param>
    FormKey Write(Uniques.Stratum stratum, DeepArmoryWriter.Coffer coffer, P3Float former, IReadOnlyList<UniquePacker.Placed> shown)
    {
        string name = $"BSC_Unique_{stratum.Key}";
        var goods = new GoodsFactory(plugin);
        var chest = goods.Chest("Unique_" + stratum.Key + "_ChestBase", $"Collection Chest: {stratum.Title}", CofferModel(stratum.Key), CofferBounds);
        var vault = plugin.Place(cell, "unique", new Layout.Piece("chest:" + stratum.Key, null, coffer.At, coffer.Turn), origin, chest, persistent: true);
        vault.EditorID = name + "_Chest";

        // The order of the catalogue: that of the places in the room may change with it.
        var pieces = shown.OrderBy(p => Array.IndexOf(catalogue.Items, p.Item)).ToList();
        foreach (var piece in pieces) entries.Add(piece.Item.Key, EntryOf(piece.Item));
        var hidden = new List<(FormKey Cast, string Shape)>();
        var made = pieces.Select(p => Write(p, entries[p.Item.Key], vault.FormKey, hidden)).ToList();

        var choices = pieces.Where(p => p.Item.Pair != null).GroupBy(p => p.Item.Pair)
            .Select(pair => plugin.FormList("UniqueChoice:" + pair.Key, $"BSC_UniqueChoice_{Clean(pair.Key)}", pair.GroupBy(p => p.Item.SideOf)
                .Select(side => plugin.FormList($"UniqueSide:{pair.Key}:{side.Key}", $"BSC_UniqueSide_{Clean(pair.Key)}_{Clean(side.Key)}", side.Select(p => entries[p.Item.Key]))))).ToList();
        vault.VirtualMachineAdapter = Scripts.Attach("BSC_UniqueVault",
            Scripts.Of("Items", plugin.FormList("UniqueItems:" + stratum.Key, name + "_Items", pieces.Select(p => entries[p.Item.Key]))),
            Scripts.Of("Pieces", plugin.FormList("UniquePieces:" + stratum.Key, name + "_Pieces", made)),
            Scripts.Of("Variants", plugin.FormList("UniqueVariants:" + stratum.Key, name + "_Variants", pieces.Where(p => p.Item.Records.Length > 1).SelectMany(p => p.Item.Forms.Prepend(entries[p.Item.Key])))),
            Scripts.Of("Uncounted", plugin.FormList("UniqueUncounted:" + stratum.Key, name + "_Uncounted", pieces.Where(p => p.Item.Optional).Select(p => entries[p.Item.Key]))),
            Scripts.Of("Replicas", plugin.FormList("UniqueReplicas:" + stratum.Key, name + "_Replicas", pieces.Where(p => p.Item.Copy != null).Select(p => p.Item.Copy.Value))),
            Scripts.Of("Choices", plugin.FormList("UniqueChoices:" + stratum.Key, name + "_Choices", choices)));
        // As in the Collection Hall: a save keeps the chest where it first met it, and the marker says where it stands now.
        var spot = Exhibits.ChestSpot(plugin, cell, DeepArmoryWriter.MarkerOf("unique:chestspot:" + stratum.Key, coffer.Moved), name + "_ChestSpot", vault);
        if (hidden.Count > 0) Exhibits.Hide(plugin.PlaceHidden(cell, origin, Exhibits.HidingKey("unique:hidden:" + stratum.Key, hidden), name + "_HiddenShapes"), spot, hidden);

        Hints.Write(plugin, cell, origin, hintLink, spot, stratum.Key, name, hints, pieces.Select(p => p.Item));

        var lectern = plugin.Place(cell, "unique:lectern:" + stratum.Key, StandBase(), origin + former, default, Lectern.SmallScale, name + "_RegisterStand", disabled: true);
        var (position, rotation, scale) = Lectern.Book(lectern.Placement.Position, lectern.Placement.Rotation.Z, Lectern.SmallScale);
        var register = plugin.Place(cell, "unique:register:" + stratum.Key, Named(Register), position, rotation, scale, name + "_Register", persistent: true, disabled: true);
        register.VirtualMachineAdapter = Scripts.Attach("BSC_UniqueLedger", Scripts.Of("Vault", vault.FormKey), Scripts.Of("LeftMessage", Say("Left", "%.0f pieces stay with me: a quest still needs them.")),
            Scripts.Of("Menu", plugin.Message(name + "_Menu", "%.0f of %.0f pieces are on display here.\n\nWhatever is in the chest beside this register is on display.", stratum.Title,
                "Place every piece I carry", "Take everything back", "Show or hide the missing pieces", "Leave")),
            Scripts.Of("StoredMessage", Named("BSC_CollectionStored")), Scripts.Of("NothingToStoreMessage", Named("BSC_CollectionNothing")), Scripts.Of("ReturnedMessage", Named("BSC_CollectionReturned")));
        // An earlier version showed it: a save keeps it there until the marker takes it away.
        plugin.Fix(cell, register, DeepArmoryWriter.MarkerOf("unique:registerspot:" + stratum.Key, Retired));
        lectern.VirtualMachineAdapter = Scripts.Attach("BSC_RegisterStand", Scripts.Of("Register", register.FormKey));

        foreach (var suit in pieces.Where(p => p.Item.Worn).GroupBy(p => p.Item.Set).Where(s => s.Count() > 1)) WriteSuit(suit.Key, suit.ToList(), vault.FormKey);
        return vault.FormKey;
    }

    IActivatorGetter RegisterBook => plugin.Records.OfType<IActivatorGetter>().Single(a => a.EditorID == Register);

    /// <summary>What the lecterns of the former registers look like and are called: as the book that lies on them.</summary>
    FormKey StandBase() => stand ??= plugin.Activator("UniqueRegisterStand", "BSC_UniqueRegisterStand", RegisterBook.Name?.String, RegisterBook.ActivateTextOverride?.String, Lectern.Model);

    /// <summary>The record of an item, or the list of all its versions.</summary>
    FormKey EntryOf(Uniques.Item item) => item.Records.Length == 1 ? item.Forms.Single() : plugin.FormList("Unique:" + item.Key, "BSC_UniqueRecords_" + Clean(item.Key), item.Forms);

    /// <returns>The piece itself, hidden until the chest holds it.</returns>
    FormKey Write(UniquePacker.Placed placed, FormKey entry, FormKey vault, List<(FormKey, string)> hidden)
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
        var real = Exhibits.ShowPiece(plugin, cell, "unique:ref:" + item.Key, piece.FormKey, at, turn, placed.Scale);
        Follow(real, "unique:fixture:" + item.Key, placed.Bay);
        Exhibits.ShowCast(plugin, cell, "unique:spot:" + item.Key, cast.FormKey, real);
        return real.FormKey;
    }

    /// <summary>A save brings along what an earlier version had elsewhere.</summary>
    void Follow(PlacedObject shown, string marker, string bay)
    {
        if (moved[bay] > 0) plugin.Fix(cell, shown, DeepArmoryWriter.MarkerOf(marker, moved[bay]));
    }

    void WriteSuit(string set, IReadOnlyList<UniquePacker.Placed> pieces, FormKey vault)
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
        Follow(placed, "unique:suitspot:" + set, feet.Bay);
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
                model.AlternateTextures.Add(Exhibits.Skin(shapes[i], i, skin.NewTexture.FormKey));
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
        hidden = hidden.Union(item.Drops ?? [], StringComparer.OrdinalIgnoreCase).ToList();
        var left = GlassShapes.After(nodes, hidden);
        if (left.Unknown.Count > 0) throw new InvalidOperationException($"{item.Key}: {path} has nothing named {string.Join(", ", left.Unknown)}");
        if (left.Opaque.Count > 0) throw new InvalidOperationException($"{item.Key}: {path} cannot be glass, {string.Join(", ", left.Opaque.Select(s => $"'{s.Name}' ({s.Opaque})"))} would show");
        if (item.Unseen?.Except(shapes, StringComparer.OrdinalIgnoreCase).FirstOrDefault() is { } unknown) throw new InvalidOperationException($"{item.Key}: {path} has no shape {unknown}");
        // What only wears the clear texture stays unseen through the glazing: BSC_Glass keeps it.
        var gone = hidden.Concat(item.Unseen ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Exhibits.Cast(path[@"meshes\".Length..], shapes.Select(s => (s, (FormKey?)Named(gone.Contains(s) ? Exhibits.Clear : Exhibits.Stone))).ToList());
    }

    ObjectBounds BoundsOf(string path)
    {
        var (low, high) = Solid.Bounds(models.Meshes[path].Body);
        return Exhibits.Around(low, high);
    }

    // ---- What everything shares

    void Template(string name, string editorId, uint id, P3Float at) =>
        plugin.Place(cell, plugin.Fixed("ref:" + editorId, id), Named(name), at, default, 1, editorId, persistent: true).MajorRecordFlagsRaw |= Exhibits.HeldInPlace;

    FormKey NotCarried(Uniques.Item item) =>
        item.Warning != null ? Say(Clean(item.Key), "I do not carry it. " + item.Warning)
        : item.Copy != null && !item.Kept ? Say("Replica", "I do not carry it. Its quest takes it back: once it is gone, I can make a replica at the workbench of this armory.")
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
}
