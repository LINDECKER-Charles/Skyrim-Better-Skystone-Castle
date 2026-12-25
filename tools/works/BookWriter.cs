using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The books of the Great Library: for each title the book on its shelf and the same one in glass, which show in turn; the chests that hold them, out of sight; the book return, the
/// spare books, the cabinets and the register; and what the scripts look up. Scripts: <c>BSC_Library*</c>. See <c>docs/BOOKS.md</c>.</summary>
sealed class BookWriter
{
    /// <summary>Scripts look all of these up by number.</summary>
    public const uint QuestId = 0x0F0070, VaultsId = 0x0F0071, PreviewId = 0x0F0072, RoutesId = 0x0F0073, SpareId = 0x0F0074, GuardsId = 0x0F0075, DropId = 0x0F0076, CountedId = 0x0F0077, MoreId = 0x0F0310;

    /// <summary>The two rows of the register, in the order of the numbers of <c>BSC_LibraryRegister</c>: what is done each day first. The last button always leaves.</summary>
    public static readonly string[] MenuButtons = ["Place all my books", "Only the missing ones", "Fetch from the wing", "More...", "Leave"],
        MoreButtons = ["Count the titles", "Show or hide the missing", "Take all back", "Back", "Leave"];

    /// <summary>The register tells so many sections on each of its two pages.</summary>
    public const int FirstPage = 8, SecondPage = 5;

    /// <summary>What <c>BSC_Library</c> keeps room for.</summary>
    const int MostPlaces = 32;

    /// <summary>Containers of the crafting wing, made by hand: what the library empties, and those of which it only takes what it misses.</summary>
    static readonly string[] Workshop = ["BSC_BinBooks", "BSC_BinRecipes"], WorkshopTomes = [.. new[] { "Alteration", "Conjuration", "Destruction", "Illusion", "Restoration", "Other" }.Select(s => "BSC_BinTomes" + s)];

    const string Register = "BSC_CollectionRegister";

    /// <param name="Key">Unique in the room: it gives the FormID.</param>
    /// <param name="Kind">drop, spare, archive, register or vault.</param>
    /// <param name="At">Middle of its back edge, turned like a <see cref="BookPacker.Shelf"/>.</param>
    public sealed record Place(string Key, string Kind, float[] At, float[] Turn);

    readonly PluginBuilder plugin;
    readonly Cell cell;
    readonly P3Float origin;
    readonly StandModels models;
    readonly Books.Catalogue books;
    readonly Dictionary<string, FormKey> keepsakes = new();

    BookWriter(PluginBuilder plugin, Cell cell, P3Float origin, Books.Catalogue books, StandModels models) =>
        (this.plugin, this.cell, this.origin, this.books, this.models) = (plugin, cell, origin, books, models);

    /// <param name="origin">Where the room of the layout stands in the cell.</param>
    /// <param name="shelves">The boards of the room, bookcase by bookcase in the order in which one walks along them.</param>
    /// <param name="places">Where the containers and the register stand.</param>
    /// <param name="museum">Records that have a place in the Deep Armory: the book return gives them back.</param>
    public static void Write(PluginBuilder plugin, Cell cell, P3Float origin, IReadOnlyList<BookPacker.Shelf> shelves, IReadOnlyList<Place> places, Books.Catalogue books,
        IEnumerable<FormKey> museum, StandModels models, IReadOnlyList<ISkyrimModGetter> masters)
    {
        if (books.Enabled) new BookWriter(plugin, cell, origin, books, models).Write(shelves, places, museum.Where(f => plugin.OfMasters(f) is IBookGetter).ToList(), masters);
    }

    void Write(IReadOnlyList<BookPacker.Shelf> shelves, IReadOnlyList<Place> places, IReadOnlyList<FormKey> museum, IReadOnlyList<ISkyrimModGetter> masters)
    {
        if (books.Sections.Length != FirstPage + SecondPage || books.Vaults.Length + books.Archives.Length > MostPlaces)
            throw new InvalidOperationException($"the register and its script tell {FirstPage + SecondPage} sections and {MostPlaces} containers: change them with the catalogue");
        var filled = BookPacker.Fill(shelves, books.Items.Select(VolumeOf).ToList(), (books.Keepsakes ?? []).Select(k => KeepsakeOf(k.Key, k.Value)).ToList(), (books.Free ?? []).ToHashSet());
        var placed = filled.Books.ToDictionary(p => p.Volume.Book.Key);
        var goods = new GoodsFactory(plugin);
        var vaults = WriteVaults(goods, Of(places, "vault", 1));
        foreach (var vault in books.Vaults) Fill(vault, vaults[vault.Key], placed);

        foreach (var kept in filled.Keepsakes) Write(kept);
        var archives = Of(places, "archive", books.Archives.Length);
        var cabinets = books.Archives.Select((archive, i) => (archive.Key, At: Chest("archive:" + archive.Key, archives[i], Box(goods, archive.Key, archive.Title), "BSC_LibraryChest"))).ToDictionary(a => a.Key, a => a.At);
        Chest("spare", Of(places, "spare", 1)[0], Box(goods, "spare", "Spare Books"), "BSC_LibraryChest", SpareId);
        // In a corner of the screen, for two seconds: short.
        var sorted = Say("Sorted", "Shelves: %.0f, cabinets: %.0f, spare books: %.0f, handed back: %.0f.");
        Chest("drop", Of(places, "drop", 1)[0], Box(goods, "return", "Book Return"), "BSC_LibraryDrop", DropId, Scripts.Of("SortedMessage", sorted));
        WriteRegister(Of(places, "register", 1)[0]);

        plugin.FormList(plugin.Fixed("flst:LibraryVaults", VaultsId), "BSC_LibraryVaults", books.Vaults.Select(v => vaults[v.Key].FormKey));
        plugin.Global(plugin.Fixed("glob:LibraryPreview", PreviewId), "BSC_LibraryPreview");
        plugin.FormList(plugin.Fixed("flst:LibraryRoutes", RoutesId), "BSC_LibraryRoutes", museum
            .Concat(books.Vaults.SelectMany(v => books.Items.Where(b => books.VaultOf(b) == v.Key).SelectMany(b => b.Forms).Prepend(vaults[v.Key].FormKey)))
            .Concat(books.Archives.SelectMany(a => books.Notes.Where(n => n.Archive == a.Key).Select(n => n.Form).Prepend(cabinets[a.Key].FormKey))));
        WriteGuards(masters);
        var quest = new Quest(plugin.Fixed("library", QuestId), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_LibraryQuest", Name = "Books of the Great Library", Flags = HouseholdWriter.Running, QuestFormVersion = 0, NextAliasID = 0,
            VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        };
        quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Library"));
        plugin.Add(quest);
        Console.WriteLine($"{books.Items.Length} books in {books.Sections.Length} sections, {placed.Values.Count(p => p.Way == BookPacker.Way.Cover)} with their cover out, {placed.Values.Count(p => p.Way == BookPacker.Way.Spine)} "
            + $"with their spine out, {placed.Values.Count(p => p.Way == BookPacker.Way.Pile)} in piles; {filled.Keepsakes.Count} keepsakes; {books.Notes.Length} papers in {books.Archives.Length} cabinets");
    }

    static IReadOnlyList<Place> Of(IReadOnlyList<Place> places, string kind, int least)
    {
        var found = places.Where(p => p.Kind == kind).ToList();
        return found.Count >= least ? found : throw new InvalidOperationException($"the library has {found.Count} places for a {kind}, and needs {least}");
    }

    // ---- The books

    BookPacker.Volume VolumeOf(Books.Book book)
    {
        var (low, high) = Solid.Bounds(models.Meshes[GameFiles.ModelPath(ModelOf(book))].Body);
        return new(book, low, high);
    }

    static string KeepsakeFile(string model) => $@"BSC\Books\{model}.nif";

    BookPacker.Keepsake KeepsakeOf(string model, float facing)
    {
        var (low, high) = Solid.Bounds(models.Meshes[GameFiles.ModelPath(KeepsakeFile(model))].Body);
        return new(model, low, high, facing);
    }

    void Write(BookPacker.Kept kept)
    {
        var (shown, at, turn) = (kept.Keepsake, origin + new P3Float(kept.At.X, kept.At.Y, kept.At.Z), Poses.Angles(kept.Turn));
        if (!keepsakes.TryGetValue(shown.Model, out var form)) keepsakes[shown.Model] = form = plugin.Add(new Static(plugin.Key("stat:keepsake:" + shown.Model), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_Library_" + shown.Model, Model = new Model { File = KeepsakeFile(shown.Model) }, ObjectBounds = BoundsOf(shown.Low, shown.High),
        }).FormKey;
        plugin.Place(cell, "keepsake:" + kept.Key, form, at, new P3Float(turn.X, turn.Y, turn.Z));
    }

    string ModelOf(Books.Book book) => (plugin.OfMasters(book.Shown) as IBookGetter ?? throw new InvalidOperationException($"{book.Key}: {book.Shown} is no book of the game")).Model is { AlternateTextures: not { Count: > 0 } } model
        ? Relative(model.File.GivenPath) : throw new InvalidOperationException($"{book.Key} has no model, or dresses it in other textures: the copies of assets/meshes/BSC/Books would not look like it");

    static string Relative(string path) => path.StartsWith(@"meshes\", StringComparison.OrdinalIgnoreCase) ? path[@"meshes\".Length..] : path;

    /// <summary>One part of the library: its books, and the lists that its chest reads.</summary>
    void Fill(Books.Drawer part, PlacedObject vault, IReadOnlyDictionary<string, BookPacker.Placed> placed)
    {
        var mine = books.Items.Where(b => books.VaultOf(b) == part.Key).ToList();
        var shelved = mine.ToDictionary(b => b.Key, b => Write(b, placed[b.Key], vault.FormKey));
        string name = "BSC_Library_" + Clean(part.Key);
        vault.VirtualMachineAdapter = Scripts.Attach("BSC_LibraryVault",
            Scripts.Of("Titles", plugin.FormList("LibraryTitles:" + part.Key, name + "_Titles", mine.SelectMany(b => b.Forms.Prepend(shelved[b.Key])))),
            Scripts.Of("Firsts", plugin.FormList("LibraryFirsts:" + part.Key, name + "_Firsts", mine.GroupBy(b => b.Section).Select(s => shelved[s.First().Key]))),
            Scripts.Of("Uncounted", plugin.FormList("LibraryUncounted:" + part.Key, name + "_Uncounted", mine.Where(b => b.Uncounted).Select(b => shelved[b.Key]))));
    }

    /// <returns>The book on the shelf, hidden until its chest holds it.</returns>
    FormKey Write(Books.Book book, BookPacker.Placed placed, FormKey vault)
    {
        string model = ModelOf(book), id = "BSC_Library_" + Clean(book.Key);
        var twin = books.Models.TryGetValue(model, out var known) ? known : throw new InvalidOperationException($"{book.Key}: books.json has no copy of {model}");
        // Whoever opens it learns its spell and uses it up: the spell tomes, and the last state of Power of the Elements.
        bool closed = book.Forms.Any(f => plugin.OfMasters(f) is IBookGetter { Teaches: IBookSpellGetter { Spell.IsNull: false } });
        var bounds = BoundsOf(placed.Volume.At(1).Low, placed.Volume.At(1).High);
        var solid = Activator("book:" + book.Key, id, book.Title, closed ? "Take" : "Read", twin.SolidFile, bounds);
        solid.VirtualMachineAdapter = Scripts.Attach("BSC_LibraryBook", Scripts.Of("Vault", vault), Scripts.Of("IsTome", closed),
            Scripts.Of("TomeMenu", Say("Tome", "Whoever opens a spell tome learns its spell, and the tome is gone: it stays closed on its shelf.", "Spell Tome", "Take it", "Leave it")),
            Scripts.Of("NotOwnedMessage", Say("NotOwned", "The library does not hold this book yet.")));
        var glass = Activator("book:glass:" + book.Key, id + "Place", book.Title, "Place", twin.GlassFile, bounds.DeepCopy());

        float scale = placed.Volume.Scale;
        var at = origin + new P3Float(placed.At.X, placed.At.Y, placed.At.Z);
        var turn = Poses.Angles(placed.Turn) is var a ? new P3Float(a.X, a.Y, a.Z) : default;
        var real = plugin.Place(cell, "book:ref:" + book.Key, solid.FormKey, at, turn, scale, persistent: true, disabled: true);
        glass.VirtualMachineAdapter = Scripts.Attach("BSC_LibraryPlace", Scripts.Of("Vault", vault), Scripts.Of("Shelved", real.FormKey), Scripts.Of("NotCarriedMessage", NotCarried(book)),
            Scripts.Of("NeededMessage", Say("Needed", "A quest still needs this book: it stays with me.")));
        plugin.Place(cell, "book:glassref:" + book.Key, glass.FormKey, at, turn, scale).EnableParent = PluginBuilder.Follow(real.FormKey, opposite: true);
        return real.FormKey;
    }

    static ObjectBounds BoundsOf(Vector3 low, Vector3 high) => PluginBuilder.Bounds((short)MathF.Floor(low.X), (short)MathF.Floor(low.Y), (short)MathF.Floor(low.Z),
        (short)MathF.Ceiling(high.X), (short)MathF.Ceiling(high.Y), (short)MathF.Ceiling(high.Z));

    FormKey NotCarried(Books.Book book) =>
        book.Single ? Say("Single", "I do not carry it. There is only one in the game, and whoever learned its spell has used it up: it does not count in the total.")
        : book.Doubt != null ? Say("Doubt", "I do not carry it. Nobody is known to have found this one: it does not count in the total.")
        : book.Uncounted ? Say("Uncounted", "I do not carry it. A quest takes this one back: it does not count in the total.")
        : Say("NotCarried", "I do not carry this book.");

    // ---- The containers

    IReadOnlyDictionary<string, PlacedObject> WriteVaults(GoodsFactory goods, IReadOnlyList<Place> places)
    {
        // Never seen, under the floor: a single book will do, as long as the game loads something.
        var chest = goods.Chest("Library_VaultBase", "Books of the Great Library", @"BSC\Containers\LibraryVault.nif", new ObjectBounds { First = new(-10, -12, 0), Second = new(10, 12, 4) });
        return books.Vaults.Select((vault, i) => (vault.Key, Chest: Chest("vault:" + vault.Key, places[i % places.Count], chest, null))).ToDictionary(v => v.Key, v => v.Chest);
    }

    /// <summary>A container that shows what it holds, built by tools/containers.</summary>
    FormKey Box(GoodsFactory goods, string key, string title)
    {
        string model = $@"BSC\Containers\Library{Clean(key)}.nif";
        return goods.Chest("Library_" + Clean(key), title, model, new ObjectBounds { First = new(-45, -30, 0), Second = new(45, 30, 100) });
    }

    /// <summary>A save keeps a container where it first met it: a marker says where this version wants it.</summary>
    /// <param name="script">Null when its writer attaches it later.</param>
    /// <param name="id">Its FormID, when a script looks it up.</param>
    PlacedObject Chest(string key, Place place, FormKey chest, string script, uint? id = null, params ScriptProperty[] properties)
    {
        string name = $"BSC_Library_{Clean(key)}Chest";
        var layout = new Layout.Piece(key, null, place.At, place.Turn);
        var (at, turn) = (origin + layout.Position, layout.Rotation);
        // What stands against a wall is given by its back.
        if (script != null) at += Geometry.Rotated(new P3Float(0, -BackOf(chest), 0), turn);
        var placed = id is { } number ? plugin.Place(cell, plugin.Fixed("ref:library:" + key, number), chest, at, turn, 1, name, persistent: true)
            : plugin.Place(cell, "library:" + key, chest, at, turn, editorId: name, persistent: true);
        if (script != null) placed.VirtualMachineAdapter = Scripts.Attach(script, properties);
        var link = new LinkedReferences();
        link.Reference.SetTo(plugin.Place(cell, "library:spot:" + key, PluginBuilder.Heading, at, turn, editorId: name + "_Spot", persistent: true));
        placed.LinkedReferences.Add(link);
        return placed;
    }

    float BackOf(FormKey chest)
    {
        string path = GameFiles.ModelPath(((IContainerGetter)plugin.Records.First(r => r.FormKey == chest)).Model.File.GivenPath);
        return models.Meshes[path].Body is { Count: > 0 } body ? Solid.Bounds(body).High.Y : throw new InvalidOperationException($"{path} is not built: tools/build.ps1 makes it");
    }

    // ---- The register

    void WriteRegister(Place place)
    {
        var register = plugin.Place(cell, "library", new Layout.Piece("register", null, place.At, place.Turn), origin, Named<IActivatorGetter>(Register), persistent: true);
        register.EditorID = "BSC_LibraryRegister";
        var (first, second) = (books.Sections.Take(FirstPage), books.Sections.Skip(FirstPage));
        register.VirtualMachineAdapter = Scripts.Attach("BSC_LibraryRegister", Scripts.Of("Workshop", Bins("Workshop", Workshop)), Scripts.Of("WorkshopTomes", Bins("WorkshopTomes", WorkshopTomes)),
            Scripts.Of("Menu", Say("Menu", "%.0f of %.0f titles stand on their shelves.\n\nAll my books: the missing ones go to their places, the others to the spare books, to take away and sell. Favorites and what a quest needs stay with me.\n\n" +
                "Only the missing ones: I keep my duplicates.\n\nFetch from the wing: the crafting wing sends its books, its recipes and the spell tomes that are missing here.", "Great Library", MenuButtons)),
            Scripts.Of("BooksPage", Say("BooksPage", Lines(first), "Great Library", "Next")),
            Scripts.Of("TomesPage", Say("TomesPage", Lines(second) + "\n\nPapers in the cabinets: %.0f", "Great Library", "Close")),
            Scripts.Of("StoredMessage", Say("Stored", "Shelves: %.0f, cabinets: %.0f, kept for a quest: %.0f.")),
            Scripts.Of("BroughtMessage", Say("Brought", "From the crafting wing: %.0f on the shelves, %.0f in the cabinets, %.0f among the spare books.\n\nThe spell tomes that the library has already stay in their bookcases, over there.", "Great Library", "Close")),
            Scripts.Of("NothingMessage", Say("Nothing", "Nothing there that the library still misses.")), Scripts.Of("BusyMessage", Say("Busy", "The library is still putting books away.")),
            Scripts.Of("ReturnedMessage", Say("Returned", "I have every book of the shelves with me.")));
        // 0.3.0 had it over the edge of the desk, with its back to the chair.
        plugin.Fix(cell, register, "library:spot:register");
        plugin.Message(plugin.Fixed("msg:LibraryMore", MoreId), "BSC_LibraryMore", "Show or hide the missing: the books I do not have yet appear in their places, to see the shelves full. It gives me nothing.\n\nTake all back: every book of the shelves comes with me. The cabinets and the spare books open like any chest.",
            "Great Library", MoreButtons);
    }

    string Lines(IEnumerable<Books.Section> sections) => string.Join("\n", sections.Select(s => $"{s.Title}: %.0f of {books.Items.Count(b => b.Section == s.Key && !b.Uncounted)}"));

    /// <summary>Containers of the crafting wing, where they stand.</summary>
    FormKey Bins(string name, IEnumerable<string> bins) => plugin.FormList("Library" + name, "BSC_Library" + name, bins.Select(Bin));

    FormKey Bin(string name)
    {
        var bin = Named<IContainerGetter>(name);
        return plugin.Records.OfType<IPlacedObjectGetter>().FirstOrDefault(p => p.Base.FormKey == bin && (p.MajorRecordFlagsRaw & PluginBuilder.PersistentFlag) != 0)?.FormKey ?? throw new InvalidOperationException($"{name} stands nowhere");
    }

    // ---- What everything shares

    void WriteGuards(IReadOnlyList<ISkyrimModGetter> masters)
    {
        var uncounted = books.Items.Where(b => b.Uncounted && b.Doubt == null).SelectMany(b => b.Forms).ToHashSet();
        var forms = books.Items.SelectMany(b => b.Forms).Concat(books.Notes.Select(n => n.Form)).ToList();
        var marks = new QuestMarks(masters, forms.ToHashSet());
        // A book that no quest names stays free, even if the catalogue leaves it out of the count.
        QuestMarks.WriteGuards(plugin, plugin.Fixed("flst:LibraryGuards", GuardsId), "Library", forms, form => marks.Of(form, uncounted.Contains(form)) is { Count: > 0 } quests ? quests : null);
        var counted = QuestMarks.Counted(masters, forms.ToHashSet());
        QuestMarks.WriteGuards(plugin, plugin.Fixed("flst:LibraryCounted", CountedId), "LibraryCounted", forms, form => counted.Contains(form) ? counted[form].ToList() : null);
    }

    readonly Dictionary<string, FormKey> messages = new();

    FormKey Say(string name, string text, string title = null, params string[] buttons) =>
        messages.TryGetValue(name, out var known) ? known : messages[name] = plugin.Message("BSC_Library" + name, text, title, buttons);

    FormKey Named<T>(string editorId) where T : IMajorRecordGetter =>
        (plugin.Records.FirstOrDefault(r => r is T && r.EditorID == editorId) ?? throw new InvalidOperationException($"the library needs {editorId} of the plugin")).FormKey;

    Mutagen.Bethesda.Skyrim.Activator Activator(string key, string editorId, string name, string verb, string model, ObjectBounds bounds) =>
        plugin.Add(new Mutagen.Bethesda.Skyrim.Activator(plugin.Key("acti:" + key), SkyrimRelease.SkyrimSE) { EditorID = editorId, Name = name, ActivateTextOverride = verb, Model = new Model { File = model }, ObjectBounds = bounds });

    static string Clean(string key) => string.Concat(key.Split('-', ':').Select(w => w.Length == 0 ? "" : char.ToUpperInvariant(w[0]) + w[1..]));
}
