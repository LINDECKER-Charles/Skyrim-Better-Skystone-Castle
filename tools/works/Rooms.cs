using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Rooms of this mod that the works complete. They are found by a reference that moves with them, so a cell can be moved as a whole.</summary>
static class Rooms
{
    /// <param name="Anchor">Reference of the main plugin.</param>
    /// <param name="AnchorAt">Its coordinates relative to the origin of the rooms.</param>
    public record Hall(string Cell, uint Anchor, P3Float AnchorAt)
    {
        public P3Float OriginIn(ICellGetter cell)
        {
            var anchor = cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().SingleOrDefault(p => p.FormKey.ID == Anchor && p.FormKey.ModKey == cell.FormKey.ModKey)
                ?? throw new InvalidOperationException($"{Cell}: reference {Anchor:X6}, which locates the rooms, is gone");
            return anchor.Placement.Position - AnchorAt;
        }
    }

    public static readonly Hall Collections = new("BSC_CollectionHall", 0x95F, new(0, 64, 2));

    public static readonly Hall Crafting = new("BSC_CraftingWing", 0x10001, new(0, -512, 0));

    public static readonly Hall[] All = { Collections, Crafting };
}
