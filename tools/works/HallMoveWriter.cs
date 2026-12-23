using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Closes the Display Hall of the castle. Everything in it is the castle's, most of it is not persistent, and the game only tells what a room holds
/// while the player is in it: so a save of an earlier version keeps the old door of the armory open for one visit, during which <c>BSC_HallMove</c> carries what
/// the player left there into a chest of the gallery. In a new game the hall is closed from the start.</summary>
sealed class HallMoveWriter(PluginBuilder plugin, FormKeyStore keys)
{
    /// <summary>The reference that carries the script, and the marker of the old door: scripts look both up by number.</summary>
    public const uint MoveId = 0x0F0080, PassageId = 0x0F0081;
    public const string Script = "BSC_HallMove", PassageName = "BSC_DisplayHallOpen";

    /// <summary>The Display Hall, and the door of the armory that leads to it.</summary>
    public static readonly FormKey DisplayHall = FormKey.Factory("0C5E25:SkystoneCastle.esp"), OldDoor = FormKey.Factory("B2FD35:SkystoneCastle.esp");

    static readonly ObjectBounds ChestBounds = PluginBuilder.Bounds(-42, -18, 0, 42, 18, 78);

    /// <returns>The chest that takes what the player left, out of sight as long as it is empty.</returns>
    public FormKey WriteChest(Cell gallery, P3Float origin, Layout.Piece chest)
    {
        var kind = new GoodsFactory(plugin).Chest("GalleryMoved", "From the Former Display Hall", chest.Base, ChestBounds);
        return plugin.Place(gallery, "gallery:" + chest.Key, kind, origin + chest.Position, chest.Rotation, chest.Scale, "BSC_GalleryMovedChest", persistent: true, disabled: true).FormKey;
    }

    /// <param name="door">Of the gallery, in the armory: it stands where the old one does, and one of the two shows.</param>
    /// <param name="gallery">Holds the marker, with those of the purchases.</param>
    public void Write(FormKey chest, PlacedObject door, Cell gallery)
    {
        var passage = plugin.PlaceHidden(gallery, Rooms.Collections.OriginIn(gallery), keys.Fixed("ref:DisplayHallOpen", PassageId), PassageName, disabled: true).FormKey;
        plugin.Borrow(OldDoor, passage);
        door.EnableParent = PluginBuilder.Follow(passage, opposite: true);

        // Where the old door puts the player: followers left in a corner of the hall come there.
        var arrival = plugin.Find<IPlacedObjectGetter>(OldDoor).TeleportDestination;
        var move = plugin.Place(plugin.CellOf(DisplayHall), keys.Fixed("ref:HallMove", MoveId), PluginBuilder.Heading, arrival.Position, arrival.Rotation, 1, "BSC_HallMoveRef", persistent: true);
        move.VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Chest", chest));
    }
}
