using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Decorations of the whole castle: each piece follows the marker of its kind, or of the style it is part of. Written last: what
/// the rooms already decided of a piece wins.</summary>
sealed class KindWriter
{
    const int Hidden = 0x20 | 0x800;

    /// A planter that stands on furniture tells what is stored in it.
    const float FloorTolerance = 10;

    /// Floor of a tower, that the castle shrinks into the soil of its pots.
    static readonly FormKey Soil = FormKey.Factory("1096C3:Skyrim.esm");
    const float LargestSoil = .15f, UnderPot = 2, OverPot = 8;

    readonly PluginBuilder plugin;
    readonly ILinkCache cache;
    readonly ISkyrimModGetter castle;
    readonly ShowroomWriter showroom;
    readonly Dictionary<Decorations.Kind, FormKey> common = new();
    readonly Dictionary<Decorations.Kind, List<FormKey>> styles = new();

    public KindWriter(PluginBuilder plugin, ILinkCache cache, ISkyrimModGetter castle, ShowroomWriter showroom)
    {
        this.plugin = plugin;
        this.cache = cache;
        this.castle = castle;
        this.showroom = showroom;
        foreach (var kind in Decorations.All) Controllers[kind.Key] = WriteController(kind);
    }

    /// <summary>In the order of the stands.</summary>
    public Dictionary<string, FormKey> Controllers { get; } = new();

    FormKey WriteController(Decorations.Kind kind)
    {
        string key = "Decor" + kind.Key;
        FormKey Marker(string part, bool shown) => showroom.PlaceHidden($"marker:Kind{kind.Key}{part}", $"BSC_{key}{part}Marker", !shown).FormKey;

        common[kind] = Marker("Common", kind.BuiltIn);
        styles[kind] = kind.Styles.Select(s => Marker(s.Key, false)).Prepend(Marker("Built", kind.BuiltIn)).ToList();
        var buttons = kind.Styles.Select(s => s.Button).Prepend("As built").Concat(kind.BuiltIn ? Array.Empty<string>() : new[] { "None" }).Append("Leave").ToArray();
        var control = showroom.PlaceHidden("ref:Kind" + kind.Key, $"BSC_{key}Ref");
        control.VirtualMachineAdapter = Scripts.Attach("BSC_DecorKind",
            plugin.Priced(key, kind.Title, kind.Price, kind.Text + "\n\nOnce yours, this ledger changes them in the whole castle at once.", "Buy", "Not now").Concat(new[]
            {
                Scripts.Of("BuiltIn", kind.BuiltIn),
                Scripts.Of("Shown", common[kind]),
                Scripts.Of("Styles", styles[kind]),
                Scripts.Of("Menu", plugin.Message($"BSC_Menu{key}", "What should the castle show?", kind.Title, buttons)),
            }).ToArray());
        return control.FormKey;
    }

    public void Write()
    {
        var counts = Decorations.All.ToDictionary(k => k, _ => 0);
        foreach (var cell in castle.EnumerateMajorRecords<ICellGetter>().Where(c => Decorations.Cells.Contains(c.EditorID)))
        {
            var target = plugin.CellOf(cell.FormKey);
            var pieces = cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().OrderBy(p => p.FormKey.ID).ToList();
            foreach (var piece in pieces)
                if (KindOf(piece) is { } kind && !plugin.IsTaken(piece.FormKey))
                {
                    var marker = WriteStyles(target, kind, piece, counts[kind]++);
                    plugin.Borrow(piece.FormKey, marker);
                    foreach (var plant in GrowingIn(piece, pieces)) plugin.Borrow(plant.FormKey, marker);
                }
        }

        foreach (var hall in Rooms.All)
        {
            var cell = plugin.OwnCell(hall.Cell);
            var origin = hall.OriginIn(cell);
            foreach (var piece in cell.Persistent.Concat(cell.Temporary).OfType<PlacedObject>().OrderBy(p => p.FormKey.ID).ToList())
                if (KindOf(piece) is { InOurRooms: true } kind && (kind.Key != "Plants" || piece.Placement.Position.Z - origin.Z < FloorTolerance))
                    piece.EnableParent = PluginBuilder.Follow(WriteStyles(cell, kind, piece, counts[kind]++));
        }
        Console.WriteLine($"decorations: {string.Join(", ", counts.Select(c => $"{c.Key.Key} {c.Value}"))}");
    }

    /// <summary>Kind of a piece that the castle shows as it is. Null for anything that has a use, or that something else already shows and hides.</summary>
    Decorations.Kind KindOf(IPlacedObjectGetter piece)
    {
        if (!IsFree(piece)) return null;
        string model = cache.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var record) ? record switch
        {
            IStaticGetter still => still.Model?.File.GivenPath,
            IMoveableStaticGetter moving => moving.Model?.File.GivenPath,
            _ => null,
        } : null;
        return model == null ? null : Decorations.Of(model);
    }

    /// <summary>Plants and soil of a pot: they would hang in the air without it.</summary>
    IEnumerable<IPlacedObjectGetter> GrowingIn(IPlacedObjectGetter pot, List<IPlacedObjectGetter> pieces)
    {
        if (!IsPot(pot) || Geometry.FootprintOf(pot, cache) is not { } inside) return [];
        return pieces.Where(p => Grows(p) && !plugin.IsTaken(p.FormKey) && p.Placement.Position is var at && at.X > inside.Min.X && at.X < inside.Max.X
            && at.Y > inside.Min.Y && at.Y < inside.Max.Y && at.Z > inside.Min.Z - UnderPot && at.Z < inside.Max.Z + OverPot).ToList();
    }

    bool IsPot(IPlacedObjectGetter piece) => cache.TryResolve<IStaticGetter>(piece.Base.FormKey, out var still) && still.Model?.File.GivenPath is { } model
        && Decorations.Pots.Any(part => model.Contains(part, StringComparison.OrdinalIgnoreCase));

    bool Grows(IPlacedObjectGetter piece) => IsFree(piece)
        && (cache.TryResolve<ITreeGetter>(piece.Base.FormKey, out _) || (piece.Base.FormKey == Soil && (piece.Scale ?? 1) <= LargestSoil));

    /// Shown as it is by the castle: nothing else shows or hides it.
    static bool IsFree(IPlacedObjectGetter piece) =>
        (piece.MajorRecordFlagsRaw & Hidden) == 0 && piece.EnableParent == null && piece.VirtualMachineAdapter == null && piece.Placement != null;

    /// <summary>Adds what takes the place of a piece in every style but the first one.</summary>
    /// <param name="turn">Number of the piece in its kind: the pieces of a style take turns.</param>
    /// <returns>What the piece itself has to follow.</returns>
    FormKey WriteStyles(Cell cell, Decorations.Kind kind, IPlacedObjectGetter piece, int turn)
    {
        string old = piece.Base.FormKey.ToString();
        int family = Array.FindIndex(kind.Families, f => f.Contains(old));
        if (family < 0) return common[kind];

        for (int i = 0; i < kind.Styles.Length; i++)
        {
            var choices = kind.Styles[i].Pieces[family];
            string now = choices.Length == 0 ? old : choices[turn % choices.Length];
            float scale = MathF.Round((piece.Scale ?? 1) * kind.Ratio(old, now), 3);
            plugin.Place(cell, $"kind:{kind.Key}:{kind.Styles[i].Key}:{piece.FormKey.ID:X6}", FormKey.Factory(now), piece.Placement.Position, piece.Placement.Rotation, scale)
                .EnableParent = PluginBuilder.Follow(styles[kind][i + 1]);
        }
        return styles[kind][0];
    }
}
