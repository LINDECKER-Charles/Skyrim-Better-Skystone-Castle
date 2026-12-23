using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Closes the Display Hall of the castle. Everything in it is the castle's, most of it is not persistent, and the game only tells what a room holds
/// while the player is in it: so the old door of the armory stays open for one visit, during which <c>BSC_HallMove</c> carries what the player left there to a
/// chest of the gallery. The hall starts open: only the script closes it, at once in a new game. The old door of the stairs is only there during a visit, for
/// whoever leaves that way: the gallery keeps its own on the same spot, for the guests.</summary>
sealed class HallMoveWriter(PluginBuilder plugin, FormKeyStore keys)
{
    /// <summary>The reference that carries the script, and the markers of the two old doors: scripts look them up by number.</summary>
    public const uint MoveId = 0x0F0080, PassageId = 0x0F0081, VisitId = 0x0F0083;
    public const string Script = "BSC_HallMove", PassageName = "BSC_DisplayHallOpen", VisitName = "BSC_DisplayHallVisit";

    /// <summary>The Display Hall, and the door of the armory that leads to it.</summary>
    public static readonly FormKey DisplayHall = FormKey.Factory("0C5E25:SkystoneCastle.esp"), OldDoor = FormKey.Factory("B2FD35:SkystoneCastle.esp");

    /// <summary>The door of the stairs of the castle that leads to it too.</summary>
    public static readonly FormKey OldStairsDoor = FormKey.Factory("B2ABB0:SkystoneCastle.esp");

    static readonly ObjectBounds ChestBounds = PluginBuilder.Bounds(-42, -18, 0, 42, 18, 78);

    /// <returns>The chest that takes what the player left, out of sight as long as it is empty.</returns>
    public FormKey WriteChest(Cell gallery, P3Float origin, Layout.Piece chest)
    {
        var kind = new GoodsFactory(plugin).Chest("GalleryMoved", "From the Former Display Hall", chest.Base, ChestBounds);
        return plugin.Place(gallery, "gallery:" + chest.Key, kind, origin + chest.Position, chest.Rotation, chest.Scale, "BSC_GalleryMovedChest", persistent: true, disabled: true).FormKey;
    }

    /// <param name="door">Of the gallery, in the armory: it stands where the old one does, and one of the two shows.</param>
    /// <param name="gallery">Holds the markers, with those of the purchases.</param>
    public void Write(FormKey chest, PlacedObject door, Cell gallery)
    {
        var passage = plugin.PlaceHidden(gallery, Rooms.Collections.OriginIn(gallery), keys.Fixed("ref:DisplayHallOpen", PassageId), PassageName).FormKey;
        plugin.Borrow(OldDoor, passage);
        plugin.Borrow(OldStairsDoor, plugin.PlaceHidden(gallery, Rooms.Collections.OriginIn(gallery), keys.Fixed("ref:DisplayHallVisit", VisitId), VisitName, disabled: true).FormKey);
        door.EnableParent = PluginBuilder.Follow(passage, opposite: true);

        // Where the old door puts the player: followers left in a corner of the hall come there.
        var arrival = plugin.Find<IPlacedObjectGetter>(OldDoor).TeleportDestination;
        var move = plugin.Place(plugin.CellOf(DisplayHall), keys.Fixed("ref:HallMove", MoveId), PluginBuilder.Heading, arrival.Position, arrival.Rotation, 1, "BSC_HallMoveRef", persistent: true);
        move.VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Chest", chest));
    }
}
