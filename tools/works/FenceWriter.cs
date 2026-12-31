using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The fence of the sorting hall (<c>BSC_Fence</c>): for a fixed price, everything in the bins of the sorting cart and every stolen piece on the player
/// goes back to nobody. He keeps to the clerk's table of the hall; the pieces wait in a chest under the floor while he works. He is hired as the merchants are
/// (<see cref="Catalog.Merchants"/>): absent until the contract on his table is signed.</summary>
sealed class FenceWriter(PluginBuilder plugin, Cell cell)
{
    public const string Script = "BSC_Fence", Cart = "BSC_SortChestRef", PersonId = "BSC_FenceRef", HoldId = "BSC_FenceHoldRef";

    /// <summary>The ledger on his table, in <c>layouts/wing/rooms/sorting.json</c>: his contract lies beside it.</summary>
    public const string Register = "sorting:seLedger";

    /// <summary>The model of the stock chests of the merchants, under the floor as they are.</summary>
    public const string HoldModel = @"Clutter\Upperclass\UpperChest01.nif";

    /// <param name="Face">An NPC of Skyrim.esm whose face, voice and race he borrows.</param>
    /// <param name="Outfit">An outfit of Skyrim.esm.</param>
    /// <param name="Turn">Degrees, clockwise from the north.</param>
    /// <param name="Hold">Under the floor, where the scenery check leaves it alone.</param>
    public sealed record Post(string Name, string Face, string Outfit, int Fee, float[] Stand, float Turn, float[] Hold)
    {
        public static Post Read() => Layout.Read<Post>("wing/fence");
    }

    public PlacedNpc Write(Post post)
    {
        if (post.Hold is not [_, _, < 0f]) throw new InvalidOperationException("wing/fence.json: the hold must be under the floor, out of sight");
        var cart = cell.Persistent.SingleOrDefault(r => r.EditorID == Cart)
            ?? throw new InvalidOperationException($"no {Cart} in {cell.EditorID}: the fence would have no bins to clean");
        var chest = new GoodsFactory(plugin).Chest("FenceHold", "Hold", HoldModel, PluginBuilder.Bounds(-48, -23, 0, 48, 26, 49));
        var hold = plugin.Place(cell, $"{WingWriter.Prefix}:fence:hold", chest, At(post.Hold), default, 1, HoldId, persistent: true);
        var npc = new NpcFactory(plugin).Clerk("Fence", post.Name, GoodsFactory.Vanilla(post.Face), GoodsFactory.Vanilla(post.Outfit));
        var person = plugin.PlacePerson(cell, $"{WingWriter.Prefix}:fence:person", PersonId, npc.FormKey, At(post.Stand), post.Turn * Geometry.Degree);
        person.VirtualMachineAdapter = Scripts.Attach(Script,
            Scripts.Of("SortChest", cart.FormKey), Scripts.Of("Hold", hold.FormKey), Scripts.Of("Fee", post.Fee),
            Scripts.Of("Menu", plugin.Message("BSC_MenuFence",
                $"{post.Name} buys nothing and sells nothing. For a fixed price, everything in the bins of the sorting cart and every stolen piece in your packs comes back clean, "
                + "as if it had been paid for. What he will not touch, a quest item, stays as it is.\n\nPrice: %.0f gold.",
                post.Name, "Clean the stolen goods", "Leave")),
            Scripts.Of("WorkingMessage", plugin.Message("BSC_FenceWorking", $"{post.Name} goes through your packs, then the bins. It takes up to a minute when they are full: stay in the wing until he is done.")),
            Scripts.Of("NothingStolenMessage", plugin.Message("BSC_FenceNothingStolen", $"The bins are empty and nothing in your packs is stolen. {post.Name} takes nothing.")),
            Scripts.Of("TooPoorMessage", plugin.Message("BSC_FenceTooPoor", "That will be %.0f gold. Nothing was moved.")),
            Scripts.Of("CleanedMessage", plugin.Message("BSC_FenceCleaned", "Clean now: %.0f stolen pieces from your packs and the %.0f kinds of goods in the bins, for %.0f gold.")),
            Scripts.Of("KeptMessage", plugin.Message("BSC_FenceKept", $"{post.Name} would not touch %.0f pieces: they went back stolen.")),
            Scripts.Of("CartBusyMessage", plugin.Message("BSC_FenceCartBusy", "The cart is sorting. Come back when it is done.")));
        return person;
    }

    static P3Float At(float[] at) => new(at[0], at[1], at[2]);
}
