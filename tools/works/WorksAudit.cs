using System.Text.RegularExpressions;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog.StructuredStrings;

namespace CastleWorks;

/// <summary>Reads the written plugin back and checks it against the plugin it came from, the scripts and the castle.
/// Deliberately shares nothing with the writers but <see cref="FormKeyStore.First"/> and the list of rooms.</summary>
sealed class WorksAudit
{
    const int PersistentFlag = 0x400;
    const int DisabledFlag = 0x800;
    static readonly FormKey PlayerRef = FormKey.Factory("000014:Skyrim.esm");

    readonly IReadOnlyList<ISkyrimModGetter> masters;
    readonly SkyrimMod before;
    readonly SkyrimMod after;
    readonly ScriptSources sources;
    readonly ILinkCache cache;
    readonly Dictionary<FormKey, IMajorRecordGetter> records;
    readonly ILookup<FormKey, IPlacedObjectGetter> followers;
    int problems;

    WorksAudit(IReadOnlyList<ISkyrimModGetter> masters, SkyrimMod before, SkyrimMod after, ScriptSources sources)
    {
        this.masters = masters;
        this.before = before;
        this.after = after;
        this.sources = sources;
        cache = masters.Append(after).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        records = after.EnumerateMajorRecords().ToDictionary(r => r.FormKey, r => (IMajorRecordGetter)r);
        followers = records.Values.OfType<IPlacedObjectGetter>().Where(r => r.EnableParent != null).ToLookup(r => r.EnableParent.Reference.FormKey);
    }

    /// <returns>Exit code: 0 when nothing is wrong.</returns>
    public static int Run(IReadOnlyList<ISkyrimModGetter> masters, SkyrimMod before, SkyrimMod after, string scriptFolder)
    {
        WorksRemover.Remove(before);
        var audit = new WorksAudit(masters, before, after, new ScriptSources(scriptFolder));
        audit.CheckWhatExisted();
        audit.CheckLinks();
        audit.CheckScripts();
        var quest = audit.CheckQuest();
        audit.CheckPurchases(quest);
        audit.CheckRooms(quest);
        audit.CheckLocks(quest);
        Console.WriteLine($"audit: {audit.problems} problem(s)");
        return audit.problems == 0 ? 0 : 1;
    }

    void Problem(string text)
    {
        problems++;
        Console.WriteLine("PROBLEM " + text);
    }

    static string Text(object record)
    {
        var builder = new StructuredStringBuilder();
        ((IPrintable)record).Print(builder, "");
        return builder.ToString();
    }

    // ---- 1. The rest of the plugin is what it was: some pieces of furniture now follow a marker, and nothing else changed

    void CheckWhatExisted()
    {
        int following = 0;
        var known = new HashSet<FormKey>();
        foreach (var old in before.EnumerateMajorRecords())
        {
            known.Add(old.FormKey);
            if (!records.TryGetValue(old.FormKey, out var now)) Problem($"lost {old}");
            else if (old is not ICellGetter && Text(old) != Text(now))
            {
                if (now is PlacedObject { EnableParent: not null } placed && Text(old) == Text(WithoutParent(placed))) following++;
                else Problem($"changed {old}");
            }
        }

        var added = records.Values.Where(r => !known.Contains(r.FormKey)).ToList();
        foreach (var record in added.Where(r => r.FormKey.ModKey == after.ModKey && r.FormKey.ID < FormKeyStore.First)) Problem($"{record} has a FormID below {FormKeyStore.First:X6}");
        Console.WriteLine($"{added.Count} new records, {following} existing references now follow a marker");
        foreach (var record in added.Where(r => r.FormKey.ModKey != after.ModKey)) CheckCopy(record);
    }

    static PlacedObject WithoutParent(PlacedObject placed)
    {
        var copy = (PlacedObject)placed.DeepCopy();
        copy.EnableParent = null;
        return copy;
    }

    /// A cell of another plugin is only there to receive references: apart from them, it must be the one of its master.
    void CheckCopy(IMajorRecordGetter record)
    {
        var master = masters.Reverse().Select(m => m.EnumerateMajorRecords().FirstOrDefault(r => r.FormKey == record.FormKey)).First(r => r != null);
        var difference = Bare(record).Zip(Bare(master)).FirstOrDefault(p => p.First != p.Second);
        if (difference != default || Bare(record).Length != Bare(master).Length) Problem($"{record} is not a copy of its master: {difference.First?.Trim()} | {difference.Second?.Trim()}");
        else Console.WriteLine($"  unchanged copy: {record.EditorID ?? record.FormKey.ToString()}");
    }

    static string[] Bare(IMajorRecordGetter record)
    {
        IMajorRecordGetter bare = record is IWorldspaceGetter world
            ? world.DeepCopy(new Worldspace.TranslationMask(true) { TopCell = false, SubCells = false })
            : ((ICellGetter)record).DeepCopy(new Cell.TranslationMask(true) { Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false });
        return Text(bare).Split('\n').Where(l => !l.Contains("Timestamp") && !l.Contains("SubCellsUnknown") && !l.Contains("UnknownGroupData")).ToArray();
    }

    // ---- 2. Every link leads somewhere

    void CheckLinks()
    {
        int links = 0;
        foreach (var record in records.Values)
            foreach (var link in record.EnumerateFormLinks().Where(l => !l.IsNull && l.FormKey != PlayerRef))
            {
                links++;
                if (!cache.TryResolve(link.FormKey, typeof(ISkyrimMajorRecordGetter), out _)) Problem($"{record} -> {link.FormKey} does not exist");
            }
        Console.WriteLine($"{links} links");
    }

    // ---- 3. Scripts: the properties exist in the sources and are given something of the right type

    void CheckScripts()
    {
        var defaults = new SortedSet<string>();
        foreach (var placed in records.Values.OfType<IPlacedObjectGetter>())
            foreach (var script in placed.VirtualMachineAdapter?.Scripts ?? Enumerable.Empty<IScriptEntryGetter>())
                CheckScript(script, "ObjectReference", placed.ToString(), defaults);
        foreach (var quest in after.Quests)
        {
            foreach (var script in quest.VirtualMachineAdapter.Scripts) CheckScript(script, "Quest", quest.ToString(), defaults);
            foreach (var alias in quest.VirtualMachineAdapter.Aliases)
            {
                if (alias.Property.Object.FormKey != quest.FormKey || quest.Aliases.All(a => a.ID != alias.Property.Alias)) Problem($"{quest}: scripts of an alias it does not have");
                foreach (var script in alias.Scripts) CheckScript(script, "ReferenceAlias", quest + " alias", defaults);
            }
        }
        Console.WriteLine($"properties left to their default: {string.Join(", ", defaults)}");
    }

    void CheckScript(IScriptEntryGetter script, string native, string where, SortedSet<string> defaults)
    {
        if (!sources.Knows(script.Name))
        {
            if (!script.Name.StartsWith("SKI_")) Problem($"{where}: no source for {script.Name}");
            return;
        }
        if (!sources.Extends(script.Name, native) && !sources.Extends(script.Name, "SKI_ConfigBase")) Problem($"{where}: {script.Name} does not extend {native}");

        var expected = sources.PropertiesOf(script.Name);
        foreach (var property in script.Properties)
        {
            if (!expected.Remove(property.Name, out var type)) Problem($"{where}: {script.Name} has no property {property.Name}");
            else CheckProperty(property, type, $"{where}: {script.Name}.{property.Name}");
        }
        foreach (var name in expected.Keys) defaults.Add($"{script.Name}.{name}");
    }

    void CheckProperty(IScriptPropertyGetter property, string type, string where)
    {
        bool list = type.EndsWith("[]");
        string element = type.Replace("[]", "");
        string given = property switch
        {
            IScriptIntListPropertyGetter => "Int[]",
            IScriptStringListPropertyGetter => "String[]",
            IScriptIntPropertyGetter => "Int",
            IScriptStringPropertyGetter => "String",
            IScriptBoolPropertyGetter => "Bool",
            IScriptObjectListPropertyGetter => "object[]",
            IScriptObjectPropertyGetter => "object",
            _ => property.GetType().Name,
        };
        string wanted = element is "Int" or "String" or "Bool" ? type : list ? "object[]" : "object";
        if (given != wanted) Problem($"{where} is {type}, given {given}");

        var targets = property switch
        {
            IScriptObjectListPropertyGetter many => many.Objects.Select(o => o.Object.FormKey).ToList(),
            IScriptObjectPropertyGetter one => new List<FormKey> { one.Object.FormKey },
            _ => new List<FormKey>(),
        };
        if (given == "object[]" && targets.Count == 0) Problem($"{where} is empty");
        foreach (var key in targets.Where(k => !k.IsNull))
        {
            if (!cache.TryResolve<ISkyrimMajorRecordGetter>(key, out var target)) Problem($"{where}: {key} does not exist");
            else if (!Fits(target, element)) Problem($"{where} wants {element}, given {target}");
            else if (target is IPlacedGetter && (target.MajorRecordFlagsRaw & PersistentFlag) == 0) Problem($"{where} points to {target}, which is not persistent");
        }
    }

    bool Fits(ISkyrimMajorRecordGetter target, string type) => type.ToLowerInvariant() switch
    {
        "globalvariable" => target is IGlobalGetter,
        "message" => target is IMessageGetter,
        "miscobject" => target is IMiscItemGetter,
        "formlist" => target is IFormListGetter,
        "keyword" => target is IKeywordGetter,
        "actor" => target is IPlacedNpcGetter,
        "objectreference" => target is IPlacedGetter,
        "form" or "sound" or "sounddescriptor" => true,
        _ => target is IHaveVirtualMachineAdapterGetter scripted && scripted.VirtualMachineAdapter?.Scripts.Any(s => sources.Extends(s.Name, type)) == true,
    };

    // ---- 4. Purchases: each one is listed once, starts unpaid, can be bought and changes something

    IScriptEntryGetter CheckQuest()
    {
        var quest = after.Quests.Single(q => q.EditorID == "BSC_WorksQuest");
        if (quest.FormKey.ID != FormKeyStore.First) Problem("the quest is not where BSC_Works looks for it");
        return quest.VirtualMachineAdapter.Scripts.Single();
    }

    IScriptEntryGetter ScriptOf(FormKey key) => ((IPlacedObjectGetter)records[key]).VirtualMachineAdapter.Scripts.Single();

    static FormKey One(IScriptEntryGetter script, string property) =>
        script.Properties.OfType<IScriptObjectPropertyGetter>().FirstOrDefault(p => p.Name == property)?.Object.FormKey ?? FormKey.Null;

    static List<FormKey> Many(IScriptEntryGetter script, string property) =>
        script.Properties.OfType<IScriptObjectListPropertyGetter>().FirstOrDefault(p => p.Name == property)?.Objects.Select(o => o.Object.FormKey).ToList() ?? new();

    static string Title(IScriptEntryGetter script) => script.Properties.OfType<IScriptStringPropertyGetter>().Single(p => p.Name == "Title").Data;

    static int Price(IScriptEntryGetter script) => script.Properties.OfType<IScriptIntPropertyGetter>().FirstOrDefault(p => p.Name == "Price")?.Data ?? 0;

    bool StartsDisabled(FormKey key) => (records[key].MajorRecordFlagsRaw & DisabledFlag) != 0;

    void CheckPurchases(IScriptEntryGetter quest)
    {
        var listed = new[] { "Sections", "Merchants", "Decors" }.SelectMany(n => Many(quest, n)).ToList();
        var priced = records.Values.OfType<IPlacedObjectGetter>().Where(r => r.VirtualMachineAdapter?.Scripts.Any(s => Price(s) > 0) == true).Select(r => r.FormKey).ToHashSet();
        if (listed.Distinct().Count() != listed.Count) Problem("a purchase is listed twice");
        if (!priced.SetEquals(listed)) Problem("the quest does not list every purchase");
        if (listed.Select(k => One(ScriptOf(k), "Owned")).Distinct().Count() != listed.Count) Problem("two purchases share their global variable");

        foreach (var key in listed)
        {
            var script = ScriptOf(key);
            bool decor = script.Name == "BSC_Decor";
            var offer = (IMessageGetter)records[One(script, "Offer")];
            if (offer.MenuButtons.Count != (decor ? 3 : 2) || Regex.Matches(offer.Description.String, "%.0f").Count != 1) Problem($"{offer} does not fit {script.Name}");
            if (((IGlobalShortGetter)records[One(script, "Owned")]).Data != 0) Problem($"{Title(script)} starts paid for");
            if (!decor) CheckBarrier(key, script);
        }
    }

    /// Boards or contract: shown until the purchase, and all of them offer it.
    void CheckBarrier(FormKey purchase, IScriptEntryGetter script)
    {
        var marker = One(script, "Shown");
        if (!StartsDisabled(marker)) Problem($"{Title(script)} starts built");
        var pieces = followers[marker].ToList();
        if (pieces.All(p => p.VirtualMachineAdapter == null)) Problem($"{Title(script)} cannot be bought");
        foreach (var piece in pieces)
        {
            if (!piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) Problem($"{piece} would show once paid for");
            if (piece.VirtualMachineAdapter != null && One(piece.VirtualMachineAdapter.Scripts.Single(), "Purchase") != purchase) Problem($"{piece} offers something else");
        }
    }

    // ---- 5. Rooms: one ledger each, which leads to every style and starts on the furniture of the room

    void CheckRooms(IScriptEntryGetter quest)
    {
        var ledgers = records.Values.OfType<IPlacedObjectGetter>().Where(r => r.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_DecorRegister") == true).ToList();
        var expected = Rooms.All.SelectMany(h => h.Rooms).Select(r => $"BSC_{r.Key}DecorRegister").ToHashSet();
        if (!expected.SetEquals(ledgers.Select(l => l.EditorID))) Problem("some rooms have no ledger, or two of them");

        var slots = Many(quest, "Slots");
        var reachable = ledgers.SelectMany(l => Many(l.VirtualMachineAdapter.Scripts.Single(), "Slots")).ToList();
        if (reachable.Count != slots.Count || !reachable.ToHashSet().SetEquals(slots)) Problem("the ledgers do not lead to the slots of the quest");
        if (slots.Count > 128) Problem($"{slots.Count} slots: a script array holds 128");

        var paid = Many(quest, "Decors").ToHashSet();
        var used = new HashSet<FormKey>();
        foreach (var ledger in ledgers)
        {
            var script = ledger.VirtualMachineAdapter.Scripts.Single();
            CheckMenu(script, Many(script, "Slots").Count, ledger.EditorID);
            foreach (var slot in Many(script, "Slots")) CheckSlot(slot, paid, used);
        }
        if (!used.SetEquals(paid)) Problem("a style can be paid for but no room offers it");
        Console.WriteLine($"{ledgers.Count} ledgers, {slots.Count} slots, {slots.Sum(s => Many(ScriptOf(s), "Shown").Sum(m => followers[m].Count()))} pieces of decoration");
    }

    void CheckMenu(IScriptEntryGetter script, int choices, string where)
    {
        if (((IMessageGetter)records[One(script, "Menu")]).MenuButtons.Count != choices + 1) Problem($"{where}: the buttons do not match the choices");
    }

    void CheckSlot(FormKey slot, HashSet<FormKey> paid, HashSet<FormKey> used)
    {
        string where = records[slot].EditorID;
        var script = ScriptOf(slot);
        var styles = Many(script, "Styles");
        var markers = Many(script, "Shown");
        CheckMenu(script, styles.Count, where);
        if (markers.Count != styles.Count || markers.Distinct().Count() != markers.Count) Problem($"{where}: one marker per style is needed");
        if (paid.Contains(styles[0])) Problem($"{where}: the first style must be free");

        int pieces = followers[markers[0]].Count();
        if (pieces == 0) Problem($"{where}: nothing is shown at the start");
        for (int i = 0; i < markers.Count; i++)
        {
            if (StartsDisabled(markers[i]) != (i > 0)) Problem($"{where}: style {i} is in the wrong state at the start");
            if (followers[markers[i]].Any(p => p.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))) Problem($"{where}: style {i} is shown when it should not");
            int count = followers[markers[i]].Count();
            if (paid.Contains(styles[i]) ? count == 0 || count > pieces : i > 0 && count != 0) Problem($"{where}: style {i} has {count} pieces for {pieces}");
            if (paid.Contains(styles[i])) used.Add(styles[i]);
        }
    }

    // ---- 6. Locks: what can be reached from the main door with nothing built, and that everything is given back in the end

    void CheckLocks(IScriptEntryGetter quest)
    {
        var castle = new CastleMap(masters[^1], after);
        var sections = Many(quest, "Sections");
        var closing = sections.SelectMany(s => Many(ScriptOf(s), "Doors").Select(door => (door, s))).ToLookup(x => x.door, x => x.s);
        foreach (var door in closing.Where(d => d.Count() > 1)) Problem($"door {door.Key} belongs to two sections");

        HashSet<FormKey> Open(params FormKey[] built) => castle.Reachable(door => closing[door].All(built.Contains));
        var start = Open();
        Console.WriteLine($"open at the start: {castle.Names(start)}");
        foreach (var section in sections)
        {
            var gained = Open(section).Except(start).ToList();
            Console.WriteLine($"  {Title(ScriptOf(section))} ({Price(ScriptOf(section))} gold): {(gained.Count > 0 ? castle.Names(gained) : "rooms inside an open cell")}");
        }
        var missing = castle.Reachable(_ => true).Except(Open(sections.ToArray())).ToList();
        if (missing.Count > 0) Problem($"still closed once everything is built: {castle.Names(missing)}");
    }

    /// <summary>Cells of the castle and the doors between them.</summary>
    sealed class CastleMap
    {
        readonly Dictionary<FormKey, (FormKey Cell, FormKey Other)> doors = new();
        readonly Dictionary<FormKey, string> names = new();

        public CastleMap(params ISkyrimModGetter[] mods)
        {
            foreach (var cell in mods.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()))
            {
                // Null stands for the outside as a whole.
                var key = cell.Flags.HasFlag(Cell.Flag.IsInteriorCell) ? cell.FormKey : FormKey.Null;
                if (!key.IsNull) names[key] = cell.EditorID;
                foreach (var door in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().Where(r => r.TeleportDestination != null))
                    doors[door.FormKey] = (key, door.TeleportDestination.Door.FormKey);
            }
        }

        public HashSet<FormKey> Reachable(Func<FormKey, bool> isOpen)
        {
            var seen = new HashSet<FormKey> { FormKey.Null };
            var queue = new Queue<FormKey>(seen);
            while (queue.TryDequeue(out var cell))
                foreach (var (door, (_, other)) in doors.Where(d => d.Value.Cell == cell && isOpen(d.Key)))
                    if (doors.TryGetValue(other, out var arrival) && seen.Add(arrival.Cell)) queue.Enqueue(arrival.Cell);
            return seen;
        }

        public string Names(IEnumerable<FormKey> cells) => string.Join(", ", cells.Where(c => !c.IsNull).Select(c => names[c]).Order());
    }
}
