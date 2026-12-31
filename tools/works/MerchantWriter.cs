using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Merchants for hire: a contract lies on their counter until it is signed.</summary>
sealed class MerchantWriter
{
    /// <summary><c>BSC_Additions.LaterMerchants</c> looks the list of the <see cref="Catalog.Merchant.Later"/> merchants up by this FormID.</summary>
    public const uint LaterId = 0x0F000C;

    public const string LaterName = "BSC_LaterMerchants";

    /// Height of the origin of a register over the one of a contract on the same counter.
    const float BookHeight = 2.8f;

    /// From the register to the contract, for whoever stands before the counter: to the right, and away from them. Every counter is laid out the same,
    /// from left to right: register, contract, quill, goods. The audit (CounterChecks) refuses a contract that touches the register or leaves the counter.
    const float Along = 47, Across = -2;

    /// The page lies on the cover, a little askew.
    const float PageHeight = 4.8f, PageTurn = 6 * Geometry.Degree;

    static readonly FormKey WrittenPage = FormKey.Factory("A4B144:SkystoneCastle.esp");

    readonly PluginBuilder plugin;
    readonly Cell wing;
    readonly P3Float origin;

    public MerchantWriter(PluginBuilder plugin, Cell wing, P3Float origin)
    {
        this.plugin = plugin;
        this.wing = wing;
        this.origin = origin;
    }

    public FormKey Write(Catalog.Merchant merchant)
    {
        string key = "Merchant" + merchant.Key;
        var control = plugin.PlaceHidden(wing, origin, "ref:" + key, $"BSC_{key}Ref");
        var shown = plugin.PlaceHidden(wing, origin, "marker:" + key, $"BSC_{key}Marker", true).FormKey;
        control.VirtualMachineAdapter = Scripts.Attach("BSC_Merchant",
            plugin.Priced(key, merchant.Title, merchant.Price, merchant.Text, "Hire", "Not now")
                .Append(Scripts.Of("Shown", shown)).Append(Scripts.Of("Keeper", Named(merchant.Keeper).FormKey)).ToArray());

        var register = RegisterOf(merchant);
        float turn = register.Placement.Rotation.Z;
        var at = register.Placement.Position + Geometry.Turned(Along, Across, turn) - new P3Float(0, 0, BookHeight);

        var activator = plugin.Activator("contract:" + merchant.Key, "BSC_Contract" + merchant.Key, merchant.Name, "Hire",
            @"Clutter\Books\Book01.nif", PluginBuilder.Bounds(-9, -14, 0, 9, 14, 4));
        var contract = plugin.Place(wing, "contract:" + merchant.Key, activator, at, new(0, 0, Geometry.Wrapped(turn)), 1.2f);
        Console.WriteLine($"  {merchant.Key}: contract at {at.X - origin.X:0}, {at.Y - origin.Y:0}");
        contract.EnableParent = PluginBuilder.Follow(shown, opposite: true);
        contract.VirtualMachineAdapter = Scripts.Attach("BSC_WorksOffer", Scripts.Of("Purchase", control.FormKey));

        plugin.Place(wing, "contractPage:" + merchant.Key, WrittenPage, at + new P3Float(0, 0, PageHeight),
            new(0, 0, Geometry.Wrapped(turn + PageTurn)), 1.2f).EnableParent = PluginBuilder.Follow(shown, opposite: true);
        return control.FormKey;
    }

    /// <summary>A piece that dresses a room of the wing has no EditorID: it is found by its key, which <see cref="WingWriter"/> gave it before.</summary>
    IPlacedObjectGetter RegisterOf(Catalog.Merchant merchant)
    {
        if (!merchant.Register.Contains(':')) return (IPlacedObjectGetter)Named(merchant.Register);
        var key = plugin.Known($"{WingWriter.Prefix}:{merchant.Register}");
        return wing.Temporary.Concat(wing.Persistent).OfType<IPlacedObjectGetter>().SingleOrDefault(r => key != null && r.FormKey == key)
            ?? throw new InvalidOperationException($"{merchant.Register} does not dress {wing.EditorID} yet: write the merchants that are hired there after the wing");
    }

    IPlacedGetter Named(string editorId) => wing.Persistent.SingleOrDefault(r => r.EditorID == editorId)
        ?? throw new InvalidOperationException($"{editorId} is not in {wing.EditorID}");
}
