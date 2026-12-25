using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The lectern of the library beside the Dining Hall, whose register fills the shelves of the castle with the spare books of the Great Library. The shelves are read in the castle, and
/// not changed: a list reaches them. Scripts: <c>BSC_StudyRegister</c> on the book, <c>BSC_StudyShelves</c> on a marker that leads the work, <c>BSC_ShelfHand</c> on those that do it.</summary>
static class StudyShelvesWriter
{
    /// <summary>The scripts look these up by number. 0F0374 to 0F037F are free for the same place.</summary>
    public const uint LeaderId = 0x0F0370, ShelvesId = 0x0F0371, HandsId = 0x0F0372, BooksId = 0x0F0373;

    public const string Leader = "BSC_StudyShelves", Hand = "BSC_ShelfHand", Register = "BSC_StudyRegister";

    /// <summary>In the order of the numbers of the script.</summary>
    public static readonly string[] MenuButtons = ["Fill the shelves", "Send them all back", "Leave"];

    /// <summary>Shelves seen to at the same time. The game answers each script once per frame: more of them ask more of a frame, for a job that is short already.</summary>
    public const int Hands = 8;

    /// <summary>PlayerBookShelfContainer: the shelf of the game that a player fills himself.</summary>
    public static readonly FormKey Shelf = FormKey.Factory("0DC9E7:Skyrim.esm");

    /// <summary>What the shelf calls the place of a book: BookShelfBook01 to 18.</summary>
    public static readonly IReadOnlySet<string> PlaceNames = Enumerable.Range(1, 18).Select(i => $"BookShelfBook{i:00}").ToHashSet();

    const string Room = "DiningHall", Title = "Bookshelf Register";

    /// Height of the eyes, above the floor of the room.
    const float Eyes = 110;

    /// <param name="castle">Holds the shelves.</param>
    public static void Write(PluginBuilder plugin, RoomWriter rooms, ISkyrimModGetter castle, Books.Catalogue books)
    {
        var desk = rooms.Use(Room, "shelves");
        if (!books.Enabled) return; // there is no spare book without the Great Library
        var cell = rooms.CellOf(Room);
        Write(plugin, cell, desk, castle.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey == cell.FormKey), books.Items.SelectMany(b => b.Forms));
    }

    /// <param name="castle">The versions of the cell that hold its shelves.</param>
    /// <param name="books">Every record that the Great Library shows: its papers are not among them.</param>
    public static void Write(PluginBuilder plugin, Cell cell, Layout.Piece desk, IEnumerable<ICellGetter> castle, IEnumerable<FormKey> books)
    {
        var shelves = Sorted(castle.SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>().Where(p => p.Base.FormKey == Shelf), desk.Position).ToList();
        if (shelves.Count == 0) throw new InvalidOperationException($"{cell.EditorID} has no shelf to fill");
        var hands = Enumerable.Range(1, Hands).Select(i =>
        {
            var hand = plugin.Place(cell, $"ref:study:hand:{i}", PluginBuilder.Marker, desk.Position, default, editorId: $"BSC_StudyHand{i}", persistent: true);
            hand.VirtualMachineAdapter = Scripts.Attach(Hand);
            return hand.FormKey;
        }).ToList();
        var leader = plugin.Place(cell, plugin.Fixed("ref:study:shelves", LeaderId), PluginBuilder.Marker, desk.Position, default, editorId: "BSC_StudyShelvesRef", persistent: true);
        leader.VirtualMachineAdapter = Scripts.Attach(Leader, [Scripts.Of("Places", shelves.Sum(s => PlacesOf(plugin, s))), .. Says(plugin)]);
        plugin.FormList(plugin.Fixed("flst:study:shelves", ShelvesId), "BSC_StudyShelfList", shelves.Select(s => s.FormKey));
        plugin.FormList(plugin.Fixed("flst:study:hands", HandsId), "BSC_StudyHands", hands);
        plugin.FormList(plugin.Fixed("flst:study:books", BooksId), "BSC_StudyBooks", books.Distinct());
        WriteDesk(plugin, cell, desk);
    }

    /// <summary>The nearest bookcase first, and in each one the shelf that the eyes meet: whoever stands at the lectern sees the work begin.</summary>
    static IEnumerable<IPlacedObjectGetter> Sorted(IEnumerable<IPlacedObjectGetter> shelves, P3Float from) => shelves
        .OrderBy(s => MathF.Round(Flat(s.Placement.Position - from))).ThenBy(s => MathF.Abs(s.Placement.Position.Z - from.Z - Eyes)).ThenBy(s => s.FormKey.ID);

    static float Flat(P3Float way) => MathF.Sqrt(way.X * way.X + way.Y * way.Y);

    /// <summary>Books that a shelf holds: it is linked to the place of each one.</summary>
    static int PlacesOf(PluginBuilder plugin, IPlacedObjectGetter shelf) =>
        shelf.LinkedReferences.Count(l => (plugin.OfMasters(l.KeywordOrReference.FormKey) as IKeywordGetter)?.EditorID is { } name && PlaceNames.Contains(name));

    static IEnumerable<ScriptProperty> Says(PluginBuilder plugin)
    {
        ScriptProperty Say(string name, string text) => Scripts.Of(name + "Message", plugin.Message("BSC_Study" + name, text));
        return
        [
            Say("Full", "The shelves are full: %.0f books went up."),
            Say("NoMore", "%.0f books went up. There are no more spare ones."),
            Say("Left", "%.0f books went up. The rest waits for your return."),
            Say("None", "The Great Library has no spare book. Its book return keeps your second copies."),
            Say("AlreadyFull", "These shelves are full already."),
            Say("Back", "%.0f books went back to the Great Library."),
            Say("NothingBack", "There is no book to send back."),
            Say("BackLeft", "%.0f books went back. The rest waits for your return."),
        ];
    }

    static void WriteDesk(PluginBuilder plugin, Cell cell, Layout.Piece desk)
    {
        var like = plugin.Records.OfType<IActivatorGetter>().Single(a => a.EditorID == "BSC_CollectionRegister");
        var (position, rotation, scale) = Lectern.Book(desk.Position, desk.Rotation.Z, desk.Scale);
        var book = plugin.Place(cell, "ref:study:register", plugin.Activator("BSC_StudyRegister", "BSC_StudyRegister", Title, "Consult", like.Model.File.GivenPath, like.ObjectBounds.DeepCopy()),
            position, rotation, scale, "BSC_StudyRegisterRef", persistent: true);
        book.VirtualMachineAdapter = Scripts.Attach(Register,
            Scripts.Of("Menu", plugin.Message("BSC_StudyMenu", "Spare books in the Great Library: %.0f\nFree places on these shelves: %.0f\n\n"
                + "Fill the shelves: the spare books go up, one of each title first. Yours stay where they are.\n\n"
                + "Send them all back: every book of these shelves joins the spare ones, those that you put there yourself too.", Title, MenuButtons)),
            Scripts.Of("NotBuiltMessage", plugin.Message("BSC_StudyNotBuilt", "The spare books come from the Great Library. Have it built first.")),
            Scripts.Of("BusyMessage", plugin.Message("BSC_StudyBusy", "One moment: the books are still on their way.")));

        var stand = plugin.Place(cell, "ref:study:stand", plugin.Activator("BSC_StudyRegisterStand", "BSC_StudyRegisterStand", Title, "Consult", Lectern.Model), desk.Position,
            new(0, 0, desk.Rotation.Z), desk.Scale, "BSC_StudyRegisterStandRef");
        stand.VirtualMachineAdapter = Scripts.Attach("BSC_RegisterStand", Scripts.Of("Register", book.FormKey));
    }
}
