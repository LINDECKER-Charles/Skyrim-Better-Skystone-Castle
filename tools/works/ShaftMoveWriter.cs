using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Brings a save made in the Deep Armory of 0.3.0 into the one that goes down around its shaft. Every holder of that room is still there, at its place or behind its marker: only what
/// lay about may be on a floor that is gone, and <c>BSC_ShaftMove</c> lays it by the entrance.</summary>
sealed class ShaftMoveWriter(PluginBuilder plugin, FormKeyStore keys, Cell cell)
{
    /// <summary>The reference that carries the script: the one that hears of a loaded game looks it up by number.</summary>
    public const uint MoveId = 0x0F03B1;
    public const string Script = "BSC_ShaftMove", RacksName = "BSC_ShaftRacks";

    /// <param name="racks">Everything placed for the racks of the room.</param>
    /// <param name="arrival">Where the player arrives: the script stands there.</param>
    /// <param name="laid">The south-west corner of the free floor where things are laid.</param>
    public void Write(IEnumerable<IPlaced> racks, P3Float origin, Layout.Piece arrival, Layout.Piece laid)
    {
        var place = plugin.Place(cell, "deep:" + laid.Key, PluginBuilder.Heading, origin + laid.Position, default, 1, "BSC_DeepArmoryLaid", persistent: true);
        var move = plugin.Place(cell, keys.Fixed("deep:shaftmove", MoveId), PluginBuilder.Heading, origin + arrival.Position, arrival.Rotation, 1, "BSC_DeepArmoryShaftMove", persistent: true);
        move.VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Chest", place.FormKey), Scripts.Of("Racks", plugin.FormList("ShaftRacks", RacksName, racks.Select(r => r.FormKey))));
    }
}
