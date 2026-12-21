using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The showroom: a new room behind the alcove at the end of the entrance corridor, with a stand for each kind of decoration.</summary>
sealed class ShowroomWriter
{
    /// Away from the origin of the cell, like the other rooms of this mod.
    static readonly P3Float Origin = new(8192, 8192, 0);

    static readonly FormKey Corridor = FormKey.Factory("229A09:SkystoneCastle.esp"), Door = FormKey.Factory("107F04:Skyrim.esm"), Entrance = FormKey.Factory("011C61:Dawnguard.esm");

    /// The wall at the back of the alcove, with its window, and the small fountain in front of it.
    static readonly string[] Alcove = { "229A1E", "271BF6", "271BF5", "271BF3", "262637", "262634", "262636" };

    static readonly P3Float AlcoveAt = new(556, 2266, 0);

    readonly PluginBuilder plugin;

    /// <param name="like">Room of this mod that gives its light and its sounds.</param>
    public ShowroomWriter(PluginBuilder plugin, Cell like)
    {
        this.plugin = plugin;
        Cell = plugin.AddCell("Showroom", "BSC_Showroom", "Skystone Showroom", like);
    }

    public Cell Cell { get; }

    /// <summary>Marker or controller of the works, out of sight.</summary>
    public PlacedObject PlaceHidden(string name, string editorId, bool disabled = false) => plugin.PlaceHidden(Cell, Origin, name, editorId, disabled);

    /// <param name="kinds">Controller of each kind, by its key.</param>
    public void Write(IReadOnlyDictionary<string, FormKey> kinds)
    {
        var changed = plugin.Message("BSC_DecorChanged", "The castle has been rearranged.");
        PlacedObject door = null;
        foreach (var piece in Layout.Read<Layout.Piece[]>("showroom"))
        {
            var (stand, part) = piece.Key.Split(':') is [var a, var b, ..] ? (a, b) : throw new InvalidOperationException($"{piece.Key}: a stand and a part are needed");
            if (piece.Key == "door:inside") door = plugin.Place(Cell, "showroom", piece, Origin, persistent: true);
            else if (part != "ledger") plugin.Place(Cell, "showroom", piece, Origin);
            else
            {
                var kind = Decorations.All.Single(k => k.Key == stand);
                var ledger = plugin.Place(Cell, "showroom", piece, Origin, plugin.Activator("decorLedger:" + stand, "BSC_DecorLedger" + stand, kind.Title, "Consult",
                    @"Clutter\Quest\TGRBusinessLedger.nif", PluginBuilder.Bounds(-20, -14, 0, 20, 14, 6)));
                ledger.EditorID = $"BSC_Decor{stand}Stand";
                ledger.VirtualMachineAdapter = Scripts.Attach("BSC_DecorStand", Scripts.Of("Kind", kinds[stand]), Scripts.Of("ChangedMessage", changed));
            }
        }
        OpenAlcove(door);
    }

    void OpenAlcove(PlacedObject inside)
    {
        // Never shown: what follows it is gone for good.
        var gone = PlaceHidden("marker:Alcove", "BSC_ClosedAlcoveMarker", true).FormKey;
        foreach (var id in Alcove) plugin.Borrow(new FormKey(Corridor.ModKey, Convert.ToUInt32(id, 16)), gone);

        var corridor = plugin.CellOf(Corridor);
        plugin.Place(corridor, "alcove:entrance", Entrance, AlcoveAt, default);
        var outside = plugin.Place(corridor, "alcove:door", Door, AlcoveAt + new P3Float(0, 259, 0), default, 1, "BSC_ShowroomDoorOutside", true);
        inside.EditorID = "BSC_ShowroomDoorInside";
        PluginBuilder.Connect(outside, (AlcoveAt + new P3Float(0, -62, 2), MathF.PI), inside, (Origin + new P3Float(0, -450, 2), 0));
    }
}
