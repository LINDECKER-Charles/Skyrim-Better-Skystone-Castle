using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Merchants for hire: a contract lies on their counter until it is signed.</summary>
sealed class MerchantWriter
{
    /// Height of the origin of a register over the counter it lies on.
    const float BookHeight = 3.1f;

    const float ContractRadius = 15;

    /// Offsets of the contract from the register, along the counter and across it, best first.
    static readonly (float Along, float Across)[] Spots =
        { (47, -12.5f), (47, 8), (-47, -12.5f), (-47, 8), (75, -12.5f), (-75, -12.5f), (34, -12.5f), (-34, -12.5f), (62, 0), (-62, 0), (90, 0), (-90, 0) };

    static readonly FormKey WrittenPage = FormKey.Factory("A4B144:SkystoneCastle.esp");

    readonly PluginBuilder plugin;
    readonly Cell wing;
    readonly P3Float origin;
    readonly FreeSpace space;

    public MerchantWriter(PluginBuilder plugin, Cell wing, P3Float origin, FreeSpace space)
    {
        this.space = space;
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

        var register = (PlacedObject)Named(merchant.Register);
        float turn = register.Placement.Rotation.Z;
        var at = FreeSpot(register, merchant.Register);

        var activator = plugin.Activator("contract:" + merchant.Key, "BSC_Contract" + merchant.Key, merchant.Name, "Hire",
            @"Clutter\Books\Book01.nif", PluginBuilder.Bounds(-9, -14, 0, 9, 14, 4));
        var contract = plugin.Place(wing, "contract:" + merchant.Key, activator, at, new(0, 0, Geometry.Wrapped(turn + 90 * Geometry.Degree)), 1.2f);
        Console.WriteLine($"  {merchant.Key}: contract at {at.X - origin.X:0}, {at.Y - origin.Y:0}");
        contract.EnableParent = PluginBuilder.Follow(shown, opposite: true);
        contract.VirtualMachineAdapter = Scripts.Attach("BSC_WorksOffer", Scripts.Of("Purchase", control.FormKey));

        plugin.Place(wing, "contractPage:" + merchant.Key, WrittenPage, at + new P3Float(0, 0, 4.8f),
            new(0, 0, Geometry.Wrapped(turn + 96 * Geometry.Degree)), 1.2f).EnableParent = PluginBuilder.Follow(shown, opposite: true);
        return control.FormKey;
    }

    P3Float FreeSpot(PlacedObject register, string name)
    {
        var refused = new List<string>();
        foreach (var (along, across) in Spots)
        {
            var at = register.Placement.Position + Geometry.Turned(along, across, register.Placement.Rotation.Z) - new P3Float(0, 0, BookHeight);
            var hits = space.HitsOnTop(Geometry.Footprint.Around(at + new P3Float(0, 0, 1), ContractRadius, 6));
            if (hits.Count == 0) return at;
            refused.Add($"({along}, {across}): {string.Join(", ", hits)}");
        }
        throw new InvalidOperationException($"no room for a contract next to {name}, add a spot in {nameof(MerchantWriter)}. {string.Join("; ", refused)}");
    }

    IPlacedGetter Named(string editorId) => wing.Persistent.SingleOrDefault(r => r.EditorID == editorId)
        ?? throw new InvalidOperationException($"{editorId} is not in {wing.EditorID}");
}
