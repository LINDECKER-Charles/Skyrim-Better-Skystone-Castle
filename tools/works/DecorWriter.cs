using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Decorations: a ledger per room, and every style of every decoration of that room, of which a single one is shown.</summary>
sealed class DecorWriter
{
    /// Length of a rectangular rug over the diameter of a round one, both at scale 1: what makes them cover the same floor.
    const float RoundRugRatio = .42f;

    const float LecternRadius = 34;
    const float LecternHeight = 125;
    const float LecternSlope = 26.5f;
    const float FloorTolerance = 10;

    static readonly FormKey Lectern = FormKey.Factory("0F4B4B:Skyrim.esm");

    readonly PluginBuilder plugin;
    readonly ILinkCache cache;
    readonly IReadOnlyList<ISkyrimModGetter> patches;
    readonly Dictionary<string, FormKey> styles = new();
    readonly Dictionary<string, FormKey> menus = new();
    readonly FormKey free;
    readonly FormKey ledger;

    /// <param name="patches">Plugins that furnish the same rooms: a lectern must not stand in their way.</param>
    public DecorWriter(PluginBuilder plugin, ILinkCache cache, IReadOnlyList<ISkyrimModGetter> patches, Cell office, P3Float officeOrigin, ObjectBounds bookBounds)
    {
        this.plugin = plugin;
        this.cache = cache;
        this.patches = patches;

        free = Control("Free", Scripts.Of("Title", "As built"));
        foreach (var style in Catalog.Decorations.SelectMany(d => d.Styles))
        {
            styles[style.Key] = Control(style.Key, plugin.Priced(style.Key, style.Title, style.Price, style.Text, "Buy", "Look around first", "Not now"));
            Paid.Add(styles[style.Key]);
        }
        ledger = plugin.Activator("decorRegister", "BSC_DecorRegister", "Decoration Ledger", "Consult", @"Clutter\Quest\TGRBusinessLedger.nif", bookBounds);

        FormKey Control(string key, params ScriptProperty[] properties)
        {
            var control = plugin.PlaceHidden(office, officeOrigin, "ref:Decor" + key, $"BSC_Decor{key}Ref");
            control.VirtualMachineAdapter = Scripts.Attach("BSC_Decor", properties);
            return control.FormKey;
        }
    }

    public List<FormKey> Paid { get; } = new();

    public List<FormKey> Slots { get; } = new();

    public void Write(Rooms.Hall hall)
    {
        var cell = plugin.OwnCell(hall.Cell);
        var origin = OriginOf(hall, cell);
        var pieces = cell.Persistent.Concat(cell.Temporary).OfType<PlacedObject>().OrderBy(p => p.FormKey.ID).ToList();
        var space = new FreeSpace(cell, patches, cache);

        foreach (var room in hall.Rooms)
        {
            var present = Catalog.Decorations
                .Select(d => (Decoration: d, Pieces: pieces.Where(p => IsPart(d, room, p, p.Placement.Position - origin)).ToList()))
                .Where(x => x.Pieces.Count > 0).ToList();
            if (present.Count == 0) throw new InvalidOperationException($"{hall.Cell}: nothing to decorate in {room.Key}. Was the room moved or emptied?");

            var slots = present.Select(x => WriteSlot(cell, origin, room, x.Decoration, x.Pieces)).ToList();
            Slots.AddRange(slots);
            var spot = FreeSpot(hall, room, origin, space);
            WriteLedger(cell, origin, room, spot, slots, present.Select(x => x.Decoration).ToList());
            Console.WriteLine($"  {room.Key}: ledger at {spot.X:0}, {spot.Y:0}; {string.Join(", ", present.Select(x => $"{x.Decoration.Key} ({x.Pieces.Count})"))}");
        }
    }

    /// A planter that stands on something belongs to the furniture it completes.
    static bool IsPart(Catalog.Decoration decoration, Rooms.Room room, PlacedObject piece, P3Float at) =>
        decoration.Pieces.Contains(BaseOf(piece)) && room.Holds(at) && (decoration != Catalog.Ornaments || at.Z < FloorTolerance);

    public static P3Float OriginOf(Rooms.Hall hall, Cell cell)
    {
        var anchor = cell.Persistent.Concat(cell.Temporary).OfType<PlacedObject>().SingleOrDefault(p => p.FormKey.ID == hall.Anchor && p.FormKey.ModKey == cell.FormKey.ModKey)
            ?? throw new InvalidOperationException($"{hall.Cell}: reference {hall.Anchor:X6}, which locates the rooms, is gone");
        return hall.Origin(anchor.Placement.Position);
    }

    FormKey WriteSlot(Cell cell, P3Float origin, Rooms.Room room, Catalog.Decoration decoration, List<PlacedObject> built)
    {
        string slotKey = room.Key + decoration.Key;
        var buttons = new List<string>();
        var owners = new List<FormKey>();
        var shown = new List<FormKey>();

        FormKey Add(string styleKey, string button, FormKey owner)
        {
            buttons.Add(button);
            owners.Add(owner);
            var marker = plugin.PlaceHidden(cell, origin, $"marker:{slotKey}:{styleKey}", $"BSC_{slotKey}{styleKey}Marker", shown.Count > 0);
            shown.Add(marker.FormKey);
            return marker.FormKey;
        }

        var start = Add("Built", "As built", free);
        foreach (var piece in built)
        {
            if (piece.EnableParent != null) throw new InvalidOperationException($"{piece} already follows another reference");
            piece.EnableParent = PluginBuilder.Follow(start);
        }
        foreach (var style in decoration.Styles)
        {
            var replacement = FormKey.Factory(style.Piece);
            if (style.IsIn(built.Select(BaseOf))) continue;
            var marker = Add(style.Key[decoration.Key.Length..], style.Button, styles[style.Key]);
            foreach (var place in Places(cell, origin, room, decoration, style, built))
                plugin.Place(cell, $"decor:{room.Key}:{style.Key}:{place.Name}", replacement, place.Position, place.Rotation, MathF.Round(place.Scale, 2)).EnableParent = PluginBuilder.Follow(marker);
        }
        if (decoration.CanBeEmpty) Add("None", "None", free);

        var slot = plugin.PlaceHidden(cell, origin, "slot:" + slotKey, $"BSC_{slotKey}SlotRef");
        slot.VirtualMachineAdapter = Scripts.Attach("BSC_DecorSlot", Scripts.Of("Styles", owners), Scripts.Of("Shown", shown),
            Scripts.Of("Menu", Menu(decoration.Key, decoration.Button,
                decoration.Question + "\n\nA style is paid for once: after that, every room of the castle can use it.", buttons)));
        return slot.FormKey;
    }

    readonly record struct Place(string Name, P3Float Position, P3Float Rotation, float Scale);

    static string BaseOf(PlacedObject piece) => piece.Base.FormKey.ToString();

    /// Where the pieces of a style go, worked out from the pieces they replace.
    IEnumerable<Place> Places(Cell cell, P3Float origin, Rooms.Room room, Catalog.Decoration decoration, Catalog.Style style, List<PlacedObject> built)
    {
        var runner = built.Where(p => Catalog.Runner.Contains(BaseOf(p))).ToList();
        if (runner.Count > 0)
            foreach (var place in RowOfRugs(runner)) yield return place;

        foreach (var piece in built.Except(runner))
        {
            var (position, rotation) = (piece.Placement.Position, piece.Placement.Rotation);
            float size = piece.Scale ?? 1, scale = MathF.Min(size * style.Size, style.MaxSize);
            if (BaseOf(piece) == Catalog.RoundRug)
            {
                position = new(position.X, position.Y, MathF.Max(origin.Z, position.Z) + .3f);
                rotation = Geometry.Upright(room.Heading);
                scale = size * RoundRugRatio;
            }
            else if (decoration == Catalog.Ornaments)
            {
                P2Float middle = new(origin.X + room.Middle.X, origin.Y + room.Middle.Y);
                rotation = Geometry.Upright(Geometry.QuarterTurn(position, middle));
                var area = Geometry.FootprintOf(FormKey.Factory(style.Piece), position, rotation, scale, cache)
                    ?? throw new InvalidOperationException($"{style.Key}: the size of {style.Piece} is unknown");
                position += Geometry.Turned(0, -MathF.Max(0, area.Reach(middle, room.Heading) - room.Depth), room.Heading * Geometry.Degree);
            }
            else if (decoration == Catalog.Chandeliers && BaseOf(piece) != Catalog.ElvenChandelier)
            {
                position = new(position.X, position.Y, cell.Temporary.OfType<PlacedObject>().First(p => BaseOf(p) == Catalog.ElvenChandelier).Placement.Position.Z);
            }
            yield return new(piece.FormKey.ID.ToString("X6"), position, rotation, scale);
        }
    }

    /// Rectangular rugs end to end over the floor that the long carpet covers.
    static IEnumerable<Place> RowOfRugs(List<PlacedObject> runner)
    {
        var points = runner.Select(p => p.Placement.Position).ToList();
        P3Float low = new(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.Z)), high = new(points.Max(p => p.X), points.Max(p => p.Y), low.Z);
        bool alongX = high.X - low.X > high.Y - low.Y;
        float length = MathF.Max(high.X - low.X, high.Y - low.Y);
        int count = Math.Max(1, (int)MathF.Round(length / Catalog.RugLength));
        float step = length / count, scale = MathF.Min(1, step / Catalog.RugLength);
        for (int i = 0; i < count; i++)
        {
            float along = step * (i + .5f);
            yield return new($"row{i + 1}", new(alongX ? low.X + along : low.X, alongX ? low.Y : low.Y + along, low.Z + .3f), Geometry.Upright(alongX ? 90 : 0), scale);
        }
    }

    void WriteLedger(Cell cell, P3Float origin, Rooms.Room room, Rooms.Spot spot, List<FormKey> slots, List<Catalog.Decoration> decorations)
    {
        float turn = spot.Turn * Geometry.Degree;
        var at = origin + new P3Float(spot.X, spot.Y, 0);
        plugin.Place(cell, "lectern:" + room.Key, Lectern, at, new(0, 0, turn));

        var book = plugin.Place(cell, "ledger:" + room.Key, ledger, at + Geometry.Turned(0, -4, turn) + new P3Float(0, 0, 101.5f),
            Geometry.Leaning(LecternSlope * Geometry.Degree, turn), .9f, $"BSC_{room.Key}DecorRegister");
        book.VirtualMachineAdapter = Scripts.Attach("BSC_DecorRegister", Scripts.Of("Slots", slots),
            Scripts.Of("Menu", Menu("Room", "Decoration Ledger", "What should be changed in this room?", decorations.Select(d => d.Button).ToList())));
    }

    /// Rooms with the same choices share their menu.
    FormKey Menu(string key, string title, string text, List<string> buttons)
    {
        string id = "BSC_Menu" + key + string.Concat(buttons.Select(b => string.Concat(b.Split(' ').Select(w => char.ToUpperInvariant(w[0]) + w[1..]))));
        if (!menus.TryGetValue(id, out var menu)) menus[id] = menu = plugin.Message(id, text, title, buttons.Append("Leave").ToArray());
        return menu;
    }

    static Rooms.Spot FreeSpot(Rooms.Hall hall, Rooms.Room room, P3Float origin, FreeSpace space)
    {
        var refused = new List<string>();
        foreach (var spot in room.Spots)
        {
            var hits = space.Hits(Geometry.Footprint.Around(origin + new P3Float(spot.X, spot.Y, 2), LecternRadius, LecternHeight));
            if (hits.Count == 0) return spot;
            refused.Add($"({spot.X}, {spot.Y}): {string.Join(", ", hits)}");
        }
        throw new InvalidOperationException($"{hall.Cell}: no free spot for the lectern of {room.Key}, add one in {nameof(Rooms)}. {string.Join("; ", refused)}");
    }
}
