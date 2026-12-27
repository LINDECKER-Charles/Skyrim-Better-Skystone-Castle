using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The register at the entrance of a room, that serves all its collections at once: an open book on a lectern. Its name and its lectern tell it from the
/// registers of the collections. Script: <c>BSC_CollectionMaster</c>, or one that extends it.</summary>
/// <param name="Lectern">Its base is the static that the activator looks like.</param>
/// <param name="Book">Without a base: it is the book of the other registers.</param>
/// <param name="Moved">How many times the book changed place since it was published (<see cref="DeepArmoryWriter.MarkerOf"/>). The lectern needs nothing: a save reads it from the plugin.</param>
sealed record MasterRegister(Layout.Piece Lectern, Layout.Piece Book, int Moved = 0)
{
    /// <summary>First button of the menu: what the script does with number 0.</summary>
    public const string PlaceAll = "Place everything I carry";

    const string Like = "BSC_CollectionRegister";

    /// <param name="room">Prefix of the keys of the room.</param>
    /// <param name="name">Start of the EditorIDs: <c>BSC_HallRegister</c>.</param>
    /// <param name="parts">What the room is made of, for the menu: "collection".</param>
    /// <param name="nothing">Said to who carries nothing for this room.</param>
    /// <returns>The book: it holds the script.</returns>
    public PlacedObject Write(PluginBuilder plugin, Cell cell, string room, P3Float origin, string name, string title, string parts, string nothing, string script, params ScriptProperty[] more)
    {
        var like = plugin.Records.OfType<IActivatorGetter>().Single(a => a.EditorID == Like);
        var book = plugin.Place(cell, room, Book, origin, plugin.Activator(name, name, title, "Consult", like.Model.File.GivenPath, like.ObjectBounds.DeepCopy()), persistent: true);
        book.EditorID = name + "Ref";
        var menu = plugin.Message(name + "Menu", "What I carry finds its place by itself, one of each piece.\n\nWhat I wear, my favorites and what a quest still needs stay with me.", title,
            PlaceAll, $"How far each {parts} is", "Show or hide the missing pieces", "Leave");
        book.VirtualMachineAdapter = Scripts.Attach(script, [Scripts.Of("Menu", menu), Scripts.Of("NothingMessage", plugin.Message(name + "Nothing", nothing)),
            Scripts.Of("BusyMessage", plugin.Message(name + "Busy", "One moment: the pieces are still finding their places.")), .. more]);

        if (Moved > 0) plugin.Fix(cell, book, DeepArmoryWriter.MarkerOf(room + ":fixture:register", Moved));

        var lectern = plugin.Place(cell, room, Lectern, origin, plugin.Activator(name + "Stand", name + "Stand", title, "Consult", Lectern.Object));
        lectern.EditorID = name + "StandRef";
        lectern.VirtualMachineAdapter = Scripts.Attach("BSC_RegisterStand", Scripts.Of("Register", book.FormKey));
        return book;
    }
}
