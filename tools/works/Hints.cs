using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Where to find each piece of the collections, from <c>layouts/hints</c>: what an empty place answers when the player does not carry its piece (docs/HINTS.md). One file for the unique items
/// of the Deep Armory, one for each patch.</summary>
/// <remarks>No place holds its own text: a save keeps the message that a place first had. The chest of a collection leads to a list of messages, in the order of its items, by a
/// link that has a keyword of its own. Scripts: <c>BSC_Hints</c>, <c>BSC_HintList</c>.</remarks>
static class Hints
{
    /// <summary>Looked up by <c>BSC_Hints</c>: the keyword of the link, in the main plugin.</summary>
    public const uint LinkId = 0x0F04A0;

    /// <summary>In the patch of the Skyshards, which has no chest: the empty places, then their messages.</summary>
    public const uint ShardPlacesId = 0x900, ShardHintsId = ShardPlacesId + 1;

    /// <summary>File of the unique items. The others carry the name of their patch.</summary>
    public const string Uniques = "Uniques";

    /// <summary>Longest text: a few lines of a message box.</summary>
    public const int Longest = 220;

    /// <summary>What comes first in every message.</summary>
    public const string Lacking = "I do not carry it.";

    const string Script = "BSC_HintList";

    /// <param name="Patch">Name of the file, without its extension.</param>
    /// <param name="First">In a patch, the first of its FormIDs: the list, the marker that holds it, then the messages by their numbers. Never changes once delivered.</param>
    /// <param name="Items">By the key of a unique item, the FormID of an item in its mod, or the name of a Skyshard on the map.</param>
    public sealed record Book(string Patch, Dictionary<string, Hint> Items, string First = null)
    {
        public uint FirstId => Convert.ToUInt32(First ?? throw new InvalidOperationException($"{Patch}: the hints of a patch need their first FormID"), 16);

        public Hint Of(string item) => Items.GetValueOrDefault(item) ?? throw new InvalidOperationException($"{Patch}: nothing says where to find {item} (layouts/hints/{Patch}.json)");

        /// <summary>Everything wrong with the file at once.</summary>
        public Book Checked()
        {
            var wrong = new List<string>();
            foreach (var (item, hint) in Items)
            {
                if (string.IsNullOrWhiteSpace(hint.Text) || hint.Text.Length > Longest) wrong.Add($"{item}: {hint.Text?.Length ?? 0} characters, {Longest} at most");
                else if (hint.Text != hint.Text.Trim() || !(hint.Text[^1] is '.' or '!' or '?')) wrong.Add($"{item}: \"{hint.Text}\" is not a sentence");
                // The game reads a percent sign as the place of a number, and its font may lack what a keyboard lacks.
                if (hint.Text?.Any(c => c is '%' or < ' ' or > '~') == true) wrong.Add($"{item}: \"{hint.Text}\" has a character that a message cannot show");
                if (string.IsNullOrWhiteSpace(hint.From)) wrong.Add($"{item} does not say where that was read");
            }
            if (First != null)
            {
                foreach (var twice in Items.GroupBy(i => i.Value.Number).Where(g => g.Count() > 1)) wrong.Add($"{string.Join(" and ", twice.Select(i => i.Key))} have the number {twice.Key?.ToString() ?? "of nothing"}");
                if (Items.Values.Any(i => i.Number is < 0) || FirstId < FormKeyStore.PatchFirst || FirstId + 2 + Items.Values.Max(i => i.Number ?? 0) > FormKeyStore.PatchLast) wrong.Add($"the numbers do not fit after {First}");
            }
            return wrong.Count == 0 ? this : throw new InvalidOperationException($"the hints of {Patch} are refused:\n  " + string.Join("\n  ", wrong));
        }
    }

    /// <param name="Text">What the player reads, after <see cref="Lacking"/>: the place, the hold, the quest or who to see.</param>
    /// <param name="From">Where it was read: the record or the script. For who checks it.</param>
    /// <param name="Number">In a patch: gives the FormID of the message. Never changes once delivered.</param>
    /// <param name="Unknown">The plugins do not say where it is, and the text admits it.</param>
    public sealed record Hint(string Text, string From, int? Number = null, bool Unknown = false);

    public static IReadOnlyList<Book> ReadAll() => Layout.ReadAll("hints", file => Layout.Parse<Book>(file).Checked());

    public static Book Read(string name) => ReadAll().Single(b => b.Patch == name);

    // ---- The Deep Armory

    /// <summary>What an empty place of the armory says: where the item is, then what may happen to it.</summary>
    public static string TextOf(Uniques.Item item, Hint hint) => string.Join("\n\n", new[] { $"{Lacking} {hint.Text}", item.Warning, item.Copy == null ? null : item.Kept ? Placeable : Taken, item.Pair == null ? null : Choice }.Where(t => t != null));

    const string Taken = "Its quest takes it back. Once it is gone, the workbench of this armory can make a replica of it for this place.",
        Placeable = "It is wanted somewhere else as well. Once it has been mine, the workbench of this armory can make a replica of it for this place.",
        Choice = "Its quest gives this piece or another one: either of them completes the collection.";

    /// <summary>The keyword, once in the main plugin.</summary>
    public static FormKey WriteLink(PluginBuilder plugin)
    {
        var known = plugin.Records.OfType<IKeywordGetter>().FirstOrDefault(k => k.FormKey.ID == LinkId);
        return known?.FormKey ?? plugin.Add(new Keyword(plugin.Fixed("kywd:HintLink", LinkId), SkyrimRelease.SkyrimSE) { EditorID = "BSC_HintLink" }).FormKey;
    }

    /// <param name="spot">Marker of the chest (<see cref="Exhibits.ChestSpot"/>).</param>
    /// <param name="items">In the order of the items of the chest.</param>
    public static void Write(PluginBuilder plugin, Cell cell, Noggog.P3Float origin, FormKey link, PlacedObject spot, string stratum, string name, Book hints, IEnumerable<Uniques.Item> items)
    {
        var list = plugin.FormList("UniqueHints:" + stratum, name + "_Hints", items.Select(i =>
            Box(plugin.Message(plugin.Key("msg:hint:" + i.Key), $"{name}_Hint_{i.Key}", TextOf(i, hints.Of(i.Key)), i.Name), plugin)).ToList());
        var holder = plugin.PlaceHidden(cell, origin, "unique:hints:" + stratum, name + "_HintList");
        holder.VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Hints", list));
        Lead(spot, holder.FormKey, link);
    }

    /// A box waits for the player, where a line in the corner is gone before it is read. Without a button of its own, it shows that of the game.
    static FormKey Box(FormKey message, PluginBuilder plugin)
    {
        plugin.MessageOf(message).Flags |= Message.Flag.MessageBox;
        return message;
    }

    static void Lead(PlacedObject spot, FormKey holder, FormKey link)
    {
        spot.LinkedReferences.RemoveAll(l => l.KeywordOrReference.FormKey == link);
        var way = new LinkedReferences();
        way.KeywordOrReference.SetTo(link);
        way.Reference.SetTo(holder);
        spot.LinkedReferences.Add(way);
    }

    // ---- The patches

    /// <summary>Every FormID that the hints of a patch take, with a name for its keys.</summary>
    public static IEnumerable<(string Name, uint Id)> IdsOf(Book hints) =>
        hints.Items.OrderBy(i => i.Value.Number).Select(i => ($"msg:hint:{i.Key}", MessageId(hints, i.Value))).Prepend(("hints:marker", hints.FirstId + 1)).Prepend(("flst:Hints", hints.FirstId));

    static uint MessageId(Book hints, Hint hint) => hints.FirstId + 2 + (uint)hint.Number.Value;

    /// <summary>Keeps those numbers out of the reach of whatever else the works write into a patch.</summary>
    public static void Reserve(FormKeyStore keys, string patch)
    {
        if (ReadAll().SingleOrDefault(b => b.Patch == patch) is not { } hints) return;
        foreach (var (name, id) in IdsOf(hints))
        {
            keys.Pin(name, id);
            keys.Reserve(name);
        }
    }

    /// <summary>Writes the hints of a patch into it, whoever made its rooms. Writing them again changes nothing.</summary>
    /// <param name="main">Our main plugin, which has the keyword.</param>
    /// <returns>Whether the patch says something new.</returns>
    public static bool Write(ISkyrimMod patch, ModKey main, IReadOnlyList<Book> all = null)
    {
        string name = patch.ModKey.Name[(patch.ModKey.Name.IndexOf('-') + 1)..];
        if ((all ?? ReadAll()).SingleOrDefault(b => b.Patch == name) is not { } hints) return false;
        return name == ShardMapWriter.PatchKey ? WriteShards(patch, hints) : WriteCollection(patch, hints, new FormKey(main, LinkId));
    }

    /// <param name="link">The keyword (<see cref="WriteLink"/>).</param>
    public static bool WriteCollection(ISkyrimMod patch, Book hints, FormKey link)
    {
        var placed = patch.EnumerateMajorRecords<PlacedObject>().ToDictionary(p => p.FormKey);
        var chest = placed.Values.Single(p => p.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_CollectionVault") == true);
        var spot = placed[chest.LinkedReferences.Single(l => l.KeywordOrReference.IsNull).Reference.FormKey];
        var items = patch.FormLists[chest.VirtualMachineAdapter.Scripts.Single(s => s.Name == "BSC_CollectionVault").Properties.OfType<ScriptObjectProperty>().Single(p => p.Name == "Items").Object.FormKey];
        string prefix = items.EditorID[..^"Items".Length];

        var names = patch.Activators.Where(a => a.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_CollectionSpot") == true)
            .ToDictionary(a => a.VirtualMachineAdapter.Scripts.Single(s => s.Name == "BSC_CollectionSpot").Properties.OfType<ScriptObjectProperty>().Single(p => p.Name == "Item").Object.FormKey, a => a.Name?.String);
        var known = items.Items.Select(i => i.FormKey).ToList();
        if (hints.Items.Keys.Except(known.Select(k => k.IDString()), StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } strangers)
            throw new InvalidOperationException($"{hints.Patch} has hints for what it does not show: {string.Join(", ", strangers)}");

        var list = new FormList(Own(hints.FirstId), SkyrimRelease.SkyrimSE) { EditorID = prefix + "Hints" };
        bool changed = false;
        foreach (var item in known)
        {
            var hint = hints.Of(item.IDString());
            list.Items.Add(Put(patch.Messages, Say(Own(MessageId(hints, hint)), $"{prefix}Hint_{item.IDString()}", names[item], $"{Lacking} {hint.Text}"), ref changed));
        }
        Put(patch.FormLists, list, ref changed);

        var holder = new PlacedObject(Own(hints.FirstId + 1), SkyrimRelease.SkyrimSE)
        {
            EditorID = prefix + "HintList", Placement = spot.Placement.DeepCopy(), MajorRecordFlagsRaw = (int)PluginBuilder.PersistentFlag,
            VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Hints", list.FormKey)),
        };
        holder.Base.SetTo(PluginBuilder.Marker);
        bool led = spot.LinkedReferences.Any(l => l.KeywordOrReference.FormKey == link && l.Reference.FormKey == holder.FormKey);
        if (placed.TryGetValue(holder.FormKey, out var before) && before.Equals(holder) && led) return changed;
        var room = patch.EnumerateMajorRecords<Cell>().Single(c => c.Persistent.Contains(spot));
        room.Persistent.RemoveAll(p => p.FormKey == holder.FormKey);
        room.Persistent.Add(holder);
        Lead(spot, holder.FormKey, link);
        return true;

        FormKey Own(uint id) => new(patch.ModKey, id);
    }

    /// <summary>The map has no chest: BSC_Hints finds both lists by their numbers.</summary>
    public static bool WriteShards(ISkyrimMod patch, Book hints)
    {
        var places = patch.Activators.Where(a => a.EditorID.StartsWith(ShardMapWriter.Missing, StringComparison.Ordinal)).OrderBy(a => a.FormKey.ID).ToList();
        var texts = new FormList(new FormKey(patch.ModKey, ShardHintsId), SkyrimRelease.SkyrimSE) { EditorID = "BSC_SKY_Hints" };
        var bases = new FormList(new FormKey(patch.ModKey, ShardPlacesId), SkyrimRelease.SkyrimSE) { EditorID = "BSC_SKY_MissingPlaces" };
        bool changed = false;
        foreach (var place in places)
        {
            string shard = place.EditorID[ShardMapWriter.Missing.Length..];
            var hint = hints.Of(shard);
            bases.Items.Add(place.FormKey);
            texts.Items.Add(Put(patch.Messages, Say(new FormKey(patch.ModKey, MessageId(hints, hint)), "BSC_SKY_Hint" + shard, ShardMapWriter.Title, hint.Text), ref changed));
        }
        Put(patch.FormLists, bases, ref changed);
        Put(patch.FormLists, texts, ref changed);
        return changed;
    }

    static Message Say(FormKey key, string editorId, string title, string text) =>
        new(key, SkyrimRelease.SkyrimSE) { EditorID = editorId, Name = title, Description = text, INAM = new byte[4], Flags = Message.Flag.MessageBox };

    static FormKey Put<T>(IGroup<T> group, T record, ref bool changed) where T : class, IMajorRecordInternal
    {
        if (group.TryGetValue(record.FormKey, out var known) && known.Equals(record)) return record.FormKey;
        group.Set(record);
        changed = true;
        return record.FormKey;
    }
}
