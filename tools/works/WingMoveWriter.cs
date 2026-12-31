using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Brings a save made in the crafting wing of 1.0 into the one rebuilt with new walls. Every holder of the wing is still there, at its place or behind a new marker:
/// only what lay about may be under a wall of today or over the void, and <c>BSC_WingMove</c> lays it by the entrance of the sorting hall.</summary>
sealed class WingMoveWriter(PluginBuilder plugin, Cell cell)
{
    /// <summary>The reference that carries the script: the one that hears of a loaded game looks it up by number.</summary>
    public const uint MoveId = 0x0F03C0;
    public const string Script = "BSC_WingMove";

    /// <summary>Side of the square of free floor, from its south-west corner, where things are laid: the script spares what lies there.</summary>
    public const float Box = 300;

    /// <summary>Who keeps a stall of the wing: the script sends each to his post (<see cref="PostWriter"/>), never to the entrance. It looks them up by number, as a save
    /// that already holds the script keeps the properties it had: the audit compares those numbers with these references. The fence is the last of the merchants.</summary>
    public static readonly IReadOnlyList<string> Keepers = [.. Catalog.Merchants.Select(m => m.Keeper)];

    public void Write(WingWriter.Move places)
    {
        var place = plugin.Place(cell, $"{WingWriter.Prefix}:move:laid", PluginBuilder.Heading, At(places.Laid), default, 1, "BSC_CraftingWingLaid", persistent: true);
        var move = plugin.Place(cell, plugin.Fixed($"{WingWriter.Prefix}:move", MoveId), PluginBuilder.Heading, At(places.Arrival), default, 1, "BSC_CraftingWingMove", persistent: true);
        move.VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Chest", place.FormKey));
    }

    static P3Float At(float[] at) => new(at[0], at[1], at[2]);
}
