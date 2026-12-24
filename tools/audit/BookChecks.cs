using System.Numerics;
using System.Text.RegularExpressions;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Books of the Great Library: each one goes to one place and only one, its shelf shows it or its glass, never both, two books never stand in each other, and what the register
/// says is what the chests count.</summary>
sealed class BookChecks
{
    const string VaultScript = "BSC_LibraryVault", BookScript = "BSC_LibraryBook", PlaceScript = "BSC_LibraryPlace", ChestScript = "BSC_LibraryChest", RegisterScript = "BSC_LibraryRegister";
    const string Vaults = "BSC_LibraryVaults", Routes = "BSC_LibraryRoutes", Guards = "BSC_LibraryQuestItems", Counted = "BSC_LibraryCountedQuestItems";

    /// What BSC_Library looks up by number, and the name of the record that must be there.
    static readonly string[] LookedUp = ["BSC_LibraryQuest", Vaults, "BSC_LibraryPreview", Routes, "BSC_Library_SpareChest", Guards, "BSC_Library_DropChest", Counted];

    /// <summary>The models of the shelves, and of their glass, that shows as it is: only those can take a place.</summary>
    const string Solid = @"BSC\Books\", Glass = @"BSC\Books\Glass";

    readonly PluginSet plugins;
    readonly Report report;
    readonly Dictionary<FormKey, string> owners = new();
    readonly Dictionary<FormKey, IReadOnlyList<FormKey>> kept = new();
    readonly List<int> sections = new();
    int titles, uncountedTitles, papers;

    BookChecks(PluginSet plugins, Report report) => (this.plugins, this.report) = (plugins, report);

    /// <param name="delivered">As <see cref="CastleWorks.Books.Delivered"/>.</param>
    public static void Run(PluginSet plugins, Report report, IReadOnlyDictionary<string, FormKey[]> delivered)
    {
        // A plugin without the books.
        if (!plugins.Main.Quests.Any(q => q.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_Library") == true)) return;
        new BookChecks(plugins, report).Run(delivered);
    }

    void Run(IReadOnlyDictionary<string, FormKey[]> delivered)
    {
        var there = plugins.Sources.LookedUpBy("BSC_Library").Select(id => plugins.Records.GetValueOrDefault(new FormKey(plugins.Main.ModKey, id))?.EditorID).ToHashSet();
        foreach (string name in LookedUp.Where(n => !there.Contains(n))) report.Problem($"{name} is not where BSC_Library looks for it");

        var placed = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).ToList();
        var chests = placed.Where(r => r.Script(VaultScript) != null).ToDictionary(r => r.FormKey);
        var listed = ListOf(Vaults);
        if (listed.Count != chests.Count || !listed.ToHashSet().SetEquals(chests.Keys)) report.Problem($"{Vaults} lists {listed.Count} chests, not exactly the {chests.Count} that hold books");
        var glass = placed.Select(r => (Reference: r, Script: BaseOf(r)?.Script(PlaceScript))).Where(p => p.Script != null).ToLookup(p => p.Script.One("Shelved"));
        var shelved = new List<IPlacedObjectGetter>();
        foreach (var key in listed.Where(chests.ContainsKey)) CheckVault(chests[key], glass, shelved);
        foreach (var stray in glass.Where(g => shelved.All(s => s.FormKey != g.Key))) report.Problem($"{stray.First().Reference.FormKey} is the glass of {stray.Key}, which stands on no shelf");
        // What holds the books upright stands on the same boards.
        CheckOverlaps([.. shelved, .. placed.Where(r => KeepsakeOf(r) != null)]);
        CheckRoutes(placed);
        CheckRegister(placed);
        GuardChecks.Run(plugins, Guards, owners.Keys, report);
        CheckCounted();
        CheckDelivered(delivered);
        report.Note($"  {titles} titles in {sections.Count} sections, {uncountedTitles} of them out of the count, and {papers} papers");
    }

    // ---- The shelves

    void CheckVault(IPlacedObjectGetter chest, ILookup<FormKey, (IPlacedObjectGetter Reference, IScriptEntryGetter Script)> glass, List<IPlacedObjectGetter> shelved)
    {
        var script = chest.Script(VaultScript);
        var (firsts, uncounted) = (ListOf(script.One("Firsts")), ListOf(script.One("Uncounted")));
        var mine = new List<FormKey>();
        kept[chest.FormKey] = mine;
        IPlacedObjectGetter book = null;
        int held = 0;
        bool teaches = false;
        foreach (var entry in ListOf(script.One("Titles")))
            if (plugins.Links.TryResolve<IPlacedObjectGetter>(entry, out var next))
            {
                CloseTitle();
                (book, held, teaches) = (next, 0, false);
                CheckBook(book, chest, glass[book.FormKey].Select(g => g.Reference).ToList());
                shelved.Add(book);
                titles++;
                if (firsts.Contains(entry)) sections.Add(0);
                else if (mine.Count == 0) report.Problem($"{chest.EditorID}: its first book opens no section");
                if (uncounted.Contains(entry)) uncountedTitles++;
                else if (sections.Count > 0) sections[^1]++;
            }
            else if (book == null) report.Problem($"{chest.EditorID} starts with {entry}, and no book of the shelves comes before it");
            else
            {
                held++;
                mine.Add(entry);
                Own(entry, chest.EditorID);
                teaches |= plugins.Links.TryResolve<IBookGetter>(entry, out var record) && record.Teaches is IBookSpellGetter { Spell.IsNull: false };
            }
        CloseTitle();
        foreach (var stranger in firsts.Concat(uncounted).Where(f => shelved.All(s => s.FormKey != f))) report.Problem($"{chest.EditorID}: {stranger} is no book of its shelves");

        void CloseTitle()
        {
            if (book == null) return;
            if (held == 0) report.Problem($"{chest.EditorID}: nothing fills the place of {BaseOf(book)?.EditorID}");
            if (teaches != IsTome(book)) report.Problem($"{BaseOf(book)?.EditorID} {(teaches ? "teaches a spell, and opening it from its shelf uses it up" : "teaches no spell, and never opens")}");
        }
    }

    bool IsTome(IPlacedObjectGetter book) => BaseOf(book)?.Script(BookScript)?.Properties.OfType<IScriptBoolPropertyGetter>().Any(p => p.Name == "IsTome" && p.Data) == true;

    void Own(FormKey record, string where)
    {
        if (!plugins.Links.TryResolve<IBookGetter>(record, out _)) report.Problem($"{where}: {record} is no book");
        if (!owners.TryAdd(record, where)) report.Problem($"{record} has two places, {owners[record]} and {where}");
    }

    void CheckBook(IPlacedObjectGetter book, IPlacedObjectGetter chest, IReadOnlyList<IPlacedObjectGetter> glass)
    {
        var shown = BaseOf(book);
        string name = shown?.EditorID ?? book.FormKey.ToString();
        if (shown?.Script(BookScript)?.One("Vault") != chest.FormKey) report.Problem($"{name} does not answer to {chest.EditorID}, which shows it");
        if ((book.MajorRecordFlagsRaw & HiddenAtStart) != HiddenAtStart) report.Problem($"{name} must be persistent and hidden: its chest shows it");
        if (!IsModel(shown, Solid) || IsModel(shown, Glass)) report.Problem($"{name} is not one of the books of assets/meshes/BSC/Books: it would fall, or open by itself");
        if (glass.Count != 1)
        {
            report.Problem($"{name} has {glass.Count} pieces of glass in its place");
            return;
        }
        var twin = glass[0];
        if (BaseOf(twin).Script(PlaceScript).One("Vault") != chest.FormKey) report.Problem($"the glass of {name} does not answer to {chest.EditorID}");
        if (twin.EnableParent?.Reference.FormKey != book.FormKey || !twin.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) report.Problem($"the glass of {name} does not go when the book comes");
        if (twin.Placement.Position != book.Placement.Position || twin.Placement.Rotation != book.Placement.Rotation || twin.Scale != book.Scale) report.Problem($"the glass of {name} stands elsewhere than the book");
        if (!IsModel(BaseOf(twin), Glass)) report.Problem($"the glass of {name} is not one of assets/meshes/BSC/Books: nothing would make it see-through");
    }

    const int HiddenAtStart = RecordChecks.PersistentFlag | 0x800;

    static bool IsModel(IActivatorGetter shown, string folder) => shown?.Model?.File.GivenPath.StartsWith(folder, StringComparison.OrdinalIgnoreCase) == true;

    IStaticGetter KeepsakeOf(IPlacedObjectGetter reference) =>
        plugins.Links.TryResolve<IStaticGetter>(reference.Base.FormKey, out var shown) && shown.Model?.File.GivenPath.StartsWith(Solid, StringComparison.OrdinalIgnoreCase) == true ? shown : null;

    string NameOf(IPlacedObjectGetter reference) => BaseOf(reference)?.EditorID ?? KeepsakeOf(reference)?.EditorID;

    IActivatorGetter BaseOf(IPlacedObjectGetter reference) => plugins.Links.TryResolve<IActivatorGetter>(reference.Base.FormKey, out var shown) ? shown : null;

    /// <summary>Two books that share a place: the crosshair would find one of them at random. A keepsake would hide one.</summary>
    void CheckOverlaps(IReadOnlyList<IPlacedObjectGetter> things)
    {
        const float Cell = 64;
        var boxes = things.Select(b => (Book: b, Box: BoxOf(b))).Where(b => b.Box != null).ToList();
        var near = boxes.ToLookup(b => Key(b.Box.Centre));
        foreach (var (book, box) in boxes)
        {
            var (x, y, z) = Key(box.Centre);
            foreach (var other in from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } from dz in new[] { -1, 0, 1 } from n in near[(x + dx, y + dy, z + dz)] select n)
                if (other.Book.FormKey.ID > book.FormKey.ID && box.Meets(other.Box)) report.Problem($"{NameOf(book)} and {NameOf(other.Book)} stand in each other");
        }

        static (int, int, int) Key(Vector3 at) => ((int)MathF.Floor(at.X / Cell), (int)MathF.Floor(at.Y / Cell), (int)MathF.Floor(at.Z / Cell));
    }

    /// <summary>The bounds of a record are whole numbers, rounded outwards: the box is one unit smaller on each side, and touching is not meeting.</summary>
    Box BoxOf(IPlacedObjectGetter reference)
    {
        if ((BaseOf(reference)?.ObjectBounds ?? KeepsakeOf(reference)?.ObjectBounds) is not { } bounds || reference.Placement is not { } placement) return null;
        float scale = reference.Scale ?? 1;
        Vector3 low = new(bounds.First.X + 1, bounds.First.Y + 1, bounds.First.Z + 1), high = new(bounds.Second.X - 1, bounds.Second.Y - 1, bounds.Second.Z - 1);
        if (low.X >= high.X || low.Y >= high.Y) return null;
        // A journal is thinner than what the rounding takes away.
        if (low.Z >= high.Z) low.Z = high.Z = (low.Z + high.Z) / 2;
        var turn = Matrix4x4.CreateRotationZ(-placement.Rotation.Z) * Matrix4x4.CreateRotationY(-placement.Rotation.Y) * Matrix4x4.CreateRotationX(-placement.Rotation.X);
        var at = new Vector3(placement.Position.X, placement.Position.Y, placement.Position.Z);
        return new(at + Vector3.TransformNormal((low + high) / 2 * scale, turn), (high - low) / 2 * scale, [Vector3.TransformNormal(Vector3.UnitX, turn), Vector3.TransformNormal(Vector3.UnitY, turn), Vector3.TransformNormal(Vector3.UnitZ, turn)]);
    }

    sealed record Box(Vector3 Centre, Vector3 Half, Vector3[] Axes)
    {
        /// <summary>No plane keeps them apart.</summary>
        public bool Meets(Box other)
        {
            var between = other.Centre - Centre;
            var planes = Axes.Concat(other.Axes).Concat(from a in Axes from b in other.Axes select Vector3.Cross(a, b)).Where(p => p.LengthSquared() > 1e-6f);
            return planes.All(p => MathF.Abs(Vector3.Dot(between, p)) < Reach(p) + other.Reach(p));
        }

        float Reach(Vector3 plane) => Half.X * MathF.Abs(Vector3.Dot(Axes[0], plane)) + Half.Y * MathF.Abs(Vector3.Dot(Axes[1], plane)) + Half.Z * MathF.Abs(Vector3.Dot(Axes[2], plane));
    }

    // ---- Where the book return sends what it holds

    void CheckRoutes(IReadOnlyList<IPlacedObjectGetter> placed)
    {
        var containers = placed.Where(p => p.Script(ChestScript) != null || p.Script(VaultScript) != null).ToDictionary(p => p.FormKey);
        var museum = placed.Select(p => p.Script(UniqueChecks.VaultScript)).Where(s => s != null).SelectMany(s => ListOf(s.One("Items")).Concat(ListOf(s.One("Variants"))))
            .Where(k => plugins.Links.TryResolve<IBookGetter>(k, out _)).ToHashSet();
        var all = ListOf(Routes);
        foreach (var twice in all.GroupBy(r => r).Where(g => g.Count() > 1)) report.Problem($"{Routes} lists {twice.Key} twice");
        var back = all.TakeWhile(k => !containers.ContainsKey(k)).ToHashSet();
        foreach (var missing in museum.Except(back)) report.Problem($"{missing} is shown in the Deep Armory, and {Routes} does not give it back to the player");
        foreach (var stranger in back.Except(museum)) report.Problem($"{Routes}: {stranger} is given back to the player, and is not shown in the Deep Armory");

        var sent = new Dictionary<FormKey, List<FormKey>>();
        List<FormKey> into = null;
        foreach (var entry in all.Skip(back.Count))
            if (containers.ContainsKey(entry)) sent[entry] = into = new();
            else into.Add(entry);
        foreach (var (chest, records) in kept.Where(k => !sent.TryGetValue(k.Key, out var there) || !there.SequenceEqual(k.Value))) report.Problem($"{Routes} does not send to {containers[chest].EditorID} what its shelves show");
        foreach (var (cabinet, records) in sent.Where(s => !kept.ContainsKey(s.Key)))
        {
            if (records.Count == 0) report.Problem($"{Routes} sends nothing to {containers[cabinet].EditorID}");
            foreach (var record in records) Own(record, containers[cabinet].EditorID);
            papers += records.Count;
        }
        foreach (var record in owners.Keys.Where(museum.Contains)) report.Problem($"{record} has a place in the Deep Armory, and another one in {owners[record]}");
    }

    /// <summary>Papyrus Extender does not tell of these either: nothing marks them.</summary>
    void CheckCounted()
    {
        var guards = new Dictionary<FormKey, IReadOnlyList<FormKey>>();
        IReadOnlyList<FormKey> quests = [];
        foreach (var entry in ListOf(Counted))
            if (plugins.Links.TryResolve<IFormListGetter>(entry, out _)) quests = ListOf(entry);
            else guards[entry] = quests;
        foreach (var asked in CastleWorks.QuestMarks.Counted(plugins.Masters, owners.Keys.ToHashSet()))
            foreach (var quest in asked.Where(q => guards.GetValueOrDefault(asked.Key)?.Contains(q) != true))
                report.Problem($"{asked.Key} is looked for on the player by {quest} while it runs, and {Counted} does not say so: the register would take it");
    }

    /// <summary>A save keeps what its chests hold: a record that has another chest now would lie in the old one, and nothing would find it.</summary>
    void CheckDelivered(IReadOnlyDictionary<string, FormKey[]> delivered)
    {
        foreach (var (chest, records) in delivered)
        {
            string name = $"BSC_Library_{string.Concat(chest.Split(':', '-').Select(w => char.ToUpperInvariant(w[0]) + w[1..]))}Chest";
            foreach (var record in records.Where(r => owners.GetValueOrDefault(r) != name))
                report.Problem($"{record} was delivered in {name}, and goes to {owners.GetValueOrDefault(record) ?? "no place"} now: a save that holds it there would lose sight of it");
        }
        var known = delivered.Values.SelectMany(r => r).ToHashSet();
        foreach (var added in owners.Where(o => !known.Contains(o.Key))) report.Problem($"{added.Key} goes to {added.Value}, and deliveredbooks.json does not say so: once delivered, it stays there");
    }

    // ---- What the register says

    void CheckRegister(IReadOnlyList<IPlacedObjectGetter> placed)
    {
        var registers = placed.Select(p => p.Script(RegisterScript)).Where(s => s != null).ToList();
        if (registers.Count != 1)
        {
            report.Problem($"the library has {registers.Count} registers");
            return;
        }
        CheckWorkshop(registers[0], placed);
        CheckButtons(registers[0].One("Menu"), "Menu", CastleWorks.BookWriter.MenuButtons);
        CheckButtons(new FormKey(plugins.Main.ModKey, CastleWorks.BookWriter.MoreId), "MoreMenu", CastleWorks.BookWriter.MoreButtons);
        if (!plugins.Sources.LookedUpBy(RegisterScript).Contains(CastleWorks.BookWriter.MoreId)) report.Problem($"{RegisterScript} does not look for its second menu at {CastleWorks.BookWriter.MoreId:X6}");
        // The numbers of BSC_LibraryRegister.ShowPages: eight sections, then the others with the papers.
        var told = new[] { "BooksPage", "TomesPage" }.SelectMany(page => plugins.Links.TryResolve<IMessageGetter>(registers[0].One(page), out var message)
            ? Regex.Matches(message.Description?.String ?? "", @"%\.0f of (\d+)").Select(m => int.Parse(m.Groups[1].Value)) : []).ToList();
        var counted = sections;
        if (plugins.Links.TryResolve<IMessageGetter>(registers[0].One("TomesPage"), out var last) && Regex.Matches(last.Description?.String ?? "", @"%\.0f").Count != sections.Count - BooksPageSections + 1)
            report.Problem("the last page of the register tells its sections, then the papers of the cabinets");
        if (!told.SequenceEqual(counted)) report.Problem($"the register speaks of {string.Join(", ", told)} titles by section, and the chests count {string.Join(", ", counted)}");
    }

    /// <summary>The script only knows the number of a button: another order would take every book back from whoever wanted to place his.</summary>
    void CheckButtons(FormKey key, string name, string[] expected)
    {
        var buttons = plugins.Links.TryResolve<IMessageGetter>(key, out var menu) ? menu.MenuButtons.Select(b => b.Text?.String).ToList() : [];
        if (!buttons.SequenceEqual(expected)) report.Problem($"{RegisterScript}.{name} shows {string.Join(" | ", buttons.DefaultIfEmpty("no button"))}, and the script answers to {string.Join(" | ", expected)}");
    }

    const int BooksPageSections = CastleWorks.BookWriter.FirstPage;

    /// <summary>Each container of the crafting wing that holds books, papers or tomes, in one of the two lists, and nothing that the game may unload.</summary>
    void CheckWorkshop(IScriptEntryGetter register, IReadOnlyList<IPlacedObjectGetter> placed)
    {
        var (emptied, tomes) = (ListOf(register.One("Workshop")), ListOf(register.One("WorkshopTomes")));
        if (emptied.Count == 0) report.Problem("the register brings nothing from the crafting wing: its Workshop is empty");
        foreach (var bin in emptied.Concat(tomes))
            if (!plugins.Links.TryResolve<IPlacedObjectGetter>(bin, out var there) || !plugins.Links.TryResolve<IContainerGetter>(there.Base.FormKey, out _) || (there.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0)
                report.Problem($"the register looks for books in {bin}, which is no container that stays loaded");
        foreach (var bin in placed.Where(p => !tomes.Contains(p.FormKey)))
            if (plugins.Links.TryResolve<IContainerGetter>(bin.Base.FormKey, out var kind) && kind.EditorID?.StartsWith("BSC_BinTomes") == true) report.Problem($"the register does not look at {kind.EditorID}, a bookcase of spell tomes");
        foreach (var bin in emptied.Intersect(tomes)) report.Problem($"the register both empties {bin} and leaves its tomes there");
    }

    IReadOnlyList<FormKey> ListOf(string name) => ListOf(plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == name)?.FormKey ?? FormKey.Null);

    IReadOnlyList<FormKey> ListOf(FormKey key) => plugins.Links.TryResolve<IFormListGetter>(key, out var list) ? list.Items.Select(i => i.FormKey).ToList() : [];
}
