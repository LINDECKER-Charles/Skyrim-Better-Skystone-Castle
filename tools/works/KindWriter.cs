using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Decorations of the whole castle: each piece follows the marker of its kind, or of the style it is part of. Written last: what
/// the rooms already decided of a piece wins.</summary>
sealed class KindWriter
{
    const int Hidden = 0x20 | 0x800;

    /// A planter that stands on furniture tells what is stored in it.
    const float FloorTolerance = 10;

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
            foreach (var piece in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().OrderBy(p => p.FormKey.ID))
                if (KindOf(piece) is { } kind && !plugin.IsTaken(piece.FormKey))
                {
                    plugin.Borrow(piece.FormKey, WriteStyles(target, kind, piece, counts[kind]++));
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
        if ((piece.MajorRecordFlagsRaw & Hidden) != 0 || piece.EnableParent != null || piece.VirtualMachineAdapter != null || piece.Placement == null) return null;
        string model = cache.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var record) ? record switch
        {
            IStaticGetter still => still.Model?.File.GivenPath,
            IMoveableStaticGetter moving => moving.Model?.File.GivenPath,
            _ => null,
        } : null;
        return model == null ? null : Decorations.Of(model);
    }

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
