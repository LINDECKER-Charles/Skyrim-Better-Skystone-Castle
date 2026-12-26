using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Brings a save made in the earlier Deep Armory into the one of today. Nothing that the player left there may be lost: its holders stay in the plugin,
/// out of sight, until <c>BSC_ArmoryMove</c> has emptied them into one chest by the door.</summary>
sealed class ArmoryMoveWriter(PluginBuilder plugin, FormKeyStore keys, Cell cell)
{
    /// <summary>The reference that carries the script: the one that hears of a loaded game looks it up by number.</summary>
    public const uint MoveId = 0x0F0028;
    public const string Script = "BSC_ArmoryMove";

    /// <summary>Its lists: the holders of the earlier room, then each piece that stays, followed by the marker of its place.</summary>
    public const string RetiredName = "BSC_ArmoryRetired", KeptName = "BSC_ArmoryKept";

    static readonly ObjectBounds ChestBounds = PluginBuilder.Bounds(-42, -18, 0, 42, 18, 78);

    /// <param name="retired">Everything placed for the holders of the earlier room.</param>
    /// <param name="kept">Everything placed for the holders of this one.</param>
    /// <param name="arrival">Where the player arrives: the script stands there.</param>
    public void Write(IReadOnlyList<IPlaced> retired, IReadOnlyList<IPlaced> kept, P3Float origin, Layout.Piece arrival, Layout.Piece chest)
    {
        foreach (var piece in retired) piece.MajorRecordFlagsRaw |= (int)PluginBuilder.DisabledFlag;
        var kind = new GoodsFactory(plugin).Chest("DeepMoved", "From the Former Armory", chest.Base, ChestBounds);
        var box = plugin.Place(cell, "deep:" + chest.Key, kind, origin + chest.Position, chest.Rotation, chest.Scale, "BSC_DeepArmoryMovedChest", persistent: true, disabled: true);
        // It has been at the head of the stair: a save that filled it keeps it there.
        plugin.Fix(cell, box, "deep:fixture:" + chest.Key);

        // Named after the piece, not after its rank: a save keeps a marker where it first met it, like any other reference.
        var places = kept.OfType<PlacedObject>().Where(p => IsPersistent(p) && p.Base.FormKey != PluginBuilder.Heading)
            .SelectMany(p => new[] { p.FormKey, plugin.Place(cell, $"deep:spot:{p.FormKey.ID:X6}", PluginBuilder.Heading, p.Placement.Position, p.Placement.Rotation, persistent: true).FormKey });
        // A mannequin has its own already.
        var bodies = kept.OfType<PlacedNpc>().SelectMany(b => new[] { b.FormKey, b.LinkedReferences.Single().Reference.FormKey });

        var move = plugin.Place(cell, keys.Fixed("deep:move", MoveId), PluginBuilder.Heading, origin + arrival.Position, arrival.Rotation, 1, "BSC_DeepArmoryMove", persistent: true);
        move.VirtualMachineAdapter = Scripts.Attach(Script,
            Scripts.Of("Retired", plugin.FormList("ArmoryRetired", RetiredName, retired.Where(IsPersistent).Select(p => p.FormKey))),
            Scripts.Of("Kept", plugin.FormList("ArmoryKept", KeptName, places.Concat(bodies).ToList())),
            Scripts.Of("Chest", box.FormKey));
    }

    static bool IsPersistent(IPlaced piece) => (piece.MajorRecordFlagsRaw & (int)PluginBuilder.PersistentFlag) != 0;
}
