using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>How a stand shows what it sells: beside a small desk, on a large table, or on a low platform.</summary>
enum Display { Desk, Table, Dais }

/// <summary>A stand of the showroom: the furniture that bears its ledger, the spot of that ledger, and the box its display stands in. Each theme
/// shows element <c>i</c> on stand <c>i</c>. Relative to the origin of the room, like everything in <c>showroom.json</c>.</summary>
/// <param name="Base">What bears the ledger.</param>
/// <param name="At">Origin of the stand, on the floor. The visitor stands on its negative y side.</param>
/// <param name="Ledger"><c>[x, y, z, turn]</c>, the turn about z in degrees.</param>
/// <param name="Box"><c>[x0, y0, z0, x1, y1, z1]</c>: what the display of the stand fills. It is low in the middle of the room, for one sees the whole
/// room from its door.</param>
/// <param name="Desk"><c>[x, y, z, turn]</c> of <paramref name="Base"/> from the origin of the stand. At the origin when left out.</param>
/// <param name="Back">How far behind the origin what hangs may lean: the wall, or the middle of an island.</param>
/// <param name="IsOnWall">A wall of the room stands at <paramref name="Back"/>, and bears what hangs.</param>
/// <param name="Rack">Height of the arms of the rack that bears the lamps over this stand; 0 without one.</param>
sealed record Stand(string Key, string Base, float[] At, float[] Turn, float Scale, float[] Ledger, float[] Box, Display Display = Display.Desk, float[] Desk = null, float Back = 69, bool IsOnWall = false, float Rack = 0)
{
    /// <summary>The ledgers of the kinds that were for sale had the size of those of the desks. The small table of a platform is 40 units wide: a ledger as large would reach
    /// over both its edges.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public float LedgerScale => Display == Display.Dais ? .66f : .8f;

    /// <summary>What stands on the floor begins here at the nearest, from the origin of a stand: people walk over the rug beyond.</summary>
    public const float Front = -140;

    public P3Float Position => new(At[0], At[1], At[2]);

    public P3Float Rotation => Turn == null ? default : new Layout.Piece(Key, Base, At, Turn).Rotation;

    public Layout.Piece Furniture
    {
        get
        {
            var place = Position + Geometry.Rotated(Desk == null ? default : new P3Float(Desk[0], Desk[1], Desk[2]), Rotation);
            return new(Key, Base, [place.X, place.Y, place.Z], [0, 0, (Turn?[2] ?? 0) + (Desk?[3] ?? 0)], Scale == 0 ? 1 : Scale);
        }
    }

    /// <summary>Where a sample of this stand goes: its position from the stand's origin, turned with the stand, its rotation added to the
    /// stand's.</summary>
    public (P3Float Position, P3Float Rotation) Place(Themes.Piece sample, P3Float origin)
    {
        var local = sample.ToLayout();
        return (origin + Position + Geometry.Rotated(local.Position, Rotation), Rotation + local.Rotation);
    }

    public (P3Float Position, P3Float Rotation) LedgerAt(P3Float origin) => (origin + new P3Float(Ledger[0], Ledger[1], Ledger[2]), new(0, 0, Ledger[3] * Geometry.Degree));

    public Geometry.Footprint BoxIn(P3Float origin) => new(origin + new P3Float(Box[0], Box[1], Box[2]), origin + new P3Float(Box[3], Box[4], Box[5]));

    /// <summary>The box without the strip in front of it, where only rugs lie.</summary>
    public Geometry.Footprint BuiltIn(P3Float origin)
    {
        const float Rugs = 82;
        var (box, ahead) = (BoxIn(origin), Geometry.Rotated(new P3Float(0, Display == Display.Dais ? 0 : Rugs, 0), Rotation));
        return new(box.Min + new P3Float(MathF.Max(0, ahead.X), MathF.Max(0, ahead.Y), 0), box.Max + new P3Float(MathF.Min(0, ahead.X), MathF.Min(0, ahead.Y), 0));
    }

    public bool Holds(Geometry.Footprint piece, P3Float origin) => Showroom.Inside(piece, BoxIn(origin));

    public bool Overlaps(Geometry.Footprint piece, P3Float origin) => BoxIn(origin).Overlaps(piece) || Showroom.Inside(piece, BoxIn(origin));
}

/// <summary>A lectern that tells which stands are where.</summary>
/// <param name="Title">What the player reads by pointing at it.</param>
/// <param name="Text">What it says once read.</param>
/// <param name="First">Number of the first stand it speaks of.</param>
sealed record ShowroomSign(string Key, string Title, string Text, float[] At, float[] Turn = null, int First = 1)
{
    public Layout.Piece Placed => new(Key, null, At, Turn);
}

/// <summary>The showroom of <c>layouts/showroom.json</c>: the room, its stands, the lectern that chooses the theme, and the boxes that a theme
/// may dress.</summary>
/// <param name="Pieces">The room and what does not change with the theme: walls, lights, the door.</param>
/// <param name="Selector">The lectern: what the player uses to choose the theme. Its base is a static the activator looks like.</param>
/// <param name="Book">What lies open on it.</param>
/// <param name="Dressing">Boxes <c>[x0, y0, z0, x1, y1, z1]</c> that a theme may dress: on the walls above the stands, under the ceiling, and
/// beside the way in. Never a stand box nor an aisle.</param>
/// <param name="Signs">Lecterns like the selector, one per part of the room.</param>
/// <param name="Touches">By theme: what dresses the room while the castle follows it, instead of the dressing of the theme file.</param>
sealed record Showroom(Layout.Piece[] Pieces, Stand[] Stands, Layout.Piece Selector, Layout.Piece Book = null, float[][] Dressing = null, ShowroomSign[] Signs = null, Dictionary<string, Layout.Piece[]> Touches = null)
{
    /// <summary>By theme, then by element: what its theme file names as samples.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<string, Dictionary<string, Themes.Piece[]>> Samples { get; private init; } = new Dictionary<string, Dictionary<string, Themes.Piece[]>>();

    public IReadOnlyList<Themes.Piece> SamplesOf(string theme, string element) => Samples.GetValueOrDefault(theme)?.GetValueOrDefault(element) ?? [];

    /// <summary>Takes over what the theme files say of the showroom. Their samples tell <see cref="PileWriter"/> what stands best for each element:
    /// it finds them a place among the rest of the pile. Their dressing, written for a room of another shape, gives way to
    /// <see cref="Touches"/>.</summary>
    /// <returns>The themes without their samples, and the room with them.</returns>
    public (IReadOnlyList<Themes.Theme> Themes, Showroom Room) TakeOver(IReadOnlyList<Themes.Theme> themes)
    {
        var samples = themes.ToDictionary(t => t.Key, t => t.Elements.ToDictionary(e => e.Key, e => (e.Sample ?? []).ToArray()));
        var bare = themes.Select(t => t with { Elements = t.Elements.Select(e => e with { Sample = [] }).ToArray(), Dressing = (Touches?.GetValueOrDefault(t.Key) ?? []).Select(InCell).ToArray() });
        return (bare.ToList(), this with { Samples = samples });
    }

    Themes.Piece InCell(Layout.Piece touch) => new(touch.Key, touch.Base, [touch.At[0] + Origin.X, touch.At[1] + Origin.Y, touch.At[2] + Origin.Z], touch.Turn, touch.Scale, touch.Radius);

    /// <summary>Away from the origin of the cell, like the other rooms of this mod. The theme files give samples relative to their stand and
    /// dressing in cell coordinates.</summary>
    public static readonly P3Float Room = new(8192, 8192, 0);

    /// <summary>A little play, for the rounding of the bounds.</summary>
    const float Play = 1;

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public P3Float Origin { get; init; } = Room;

    /// <summary>The models of the game: the stands are filled from what each element brings, seen as the visitor would.</summary>
    public StandModels Models { get; init; }

    public static Showroom Read()
    {
        using var file = typeof(Layout).Assembly.GetManifestResourceStream("showroom.json") ?? throw new InvalidOperationException("no layout named showroom");
        return Checked(JsonSerializer.Deserialize<Showroom>(file, Options));
    }

    /// <summary>The room with the stands of the first elements only: a stand that no theme fills is not built, nor its platform and its light
    /// (pieces keyed <c>...:stand:NN</c>), nor the sign that leads to it.</summary>
    public Showroom For(int elements)
    {
        var empty = Stands.Skip(elements).Select(s => ":" + s.Key).ToList();
        return this with
        {
            Pieces = Pieces.Where(p => !empty.Any(p.Key.EndsWith)).ToArray(), Stands = Stands.Take(elements).ToArray(), Signs = Signs.Where(s => s.First <= elements).ToArray(),
        };
    }

    public static Showroom Parse(string json) => Checked(JsonSerializer.Deserialize<Showroom>(json, Options));

    static Showroom Checked(Showroom room)
    {
        if (room?.Pieces == null || room.Stands == null || room.Selector == null) throw new InvalidOperationException("showroom: pieces, stands and a selector are needed");
        foreach (var stand in room.Stands)
            if (stand.At is not { Length: 3 } || stand.Desk is not (null or { Length: 4 }) || stand.Ledger is not { Length: 4 } || stand.Box is not { Length: 6 } || stand.Box[0] >= stand.Box[3] || stand.Box[1] >= stand.Box[4]
                || stand.Box[2] >= stand.Box[5])
                throw new InvalidOperationException($"showroom: {stand.Key} needs \"at\" [x, y, z], \"desk\" [x, y, z, turn] if any, \"ledger\" [x, y, z, turn] and \"box\" [x0, y0, z0, x1, y1, z1]");
        if ((room.Dressing ?? []).Any(b => b is not { Length: 6 } || b[0] >= b[3] || b[1] >= b[4] || b[2] >= b[5])) throw new InvalidOperationException("showroom: a dressing box is [x0, y0, z0, x1, y1, z1]");
        var signs = room.Signs ?? [];
        if (signs.FirstOrDefault(s => s.At is not { Length: 3 } || string.IsNullOrEmpty(s.Title) || string.IsNullOrEmpty(s.Text)) is { } mute)
            throw new InvalidOperationException($"showroom: {mute.Key} needs \"at\" [x, y, z], a title and a text");
        var keys = room.Pieces.Select(p => p.Key).Concat(room.Stands.Select(s => s.Key)).Concat(signs.Select(s => s.Key)).Append(room.Selector.Key)
            .Concat(room.Book == null ? [] : [room.Book.Key]).ToList();
        if (keys.GroupBy(k => k).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidOperationException($"showroom: two pieces are keyed {twice.Key}");
        return room with { Dressing = room.Dressing ?? [], Signs = signs };
    }

    /// <summary>True when a piece of dressing, in cell coordinates, lies in one of the dressing boxes.</summary>
    public bool Dresses(Geometry.Footprint piece) => Dressing.Any(b => Inside(piece, new(Origin + new P3Float(b[0], b[1], b[2]), Origin + new P3Float(b[3], b[4], b[5]))));

    public static bool Inside(Geometry.Footprint piece, Geometry.Footprint box) =>
        piece.Min.X >= box.Min.X - Play && piece.Min.Y >= box.Min.Y - Play && piece.Min.Z >= box.Min.Z - Play
        && piece.Max.X <= box.Max.X + Play && piece.Max.Y <= box.Max.Y + Play && piece.Max.Z <= box.Max.Z + Play;
}

/// <summary>The showroom: a room behind the alcove at the end of the entrance corridor. A stand for each element of the theme the castle
/// follows, a lectern to choose the theme, and room for the theme to dress the walls.</summary>
sealed class ShowroomWriter
{
    static readonly FormKey Corridor = FormKey.Factory("229A09:SkystoneCastle.esp"), Door = FormKey.Factory("107F04:Skyrim.esm"), Entrance = FormKey.Factory("011C61:Dawnguard.esm");

    /// <summary>The wall at the back of the alcove, with its window, and the small fountain in front of it.</summary>
    static readonly string[] Alcove = { "229A1E", "271BF6", "271BF5", "271BF3", "262637", "262634", "262636" };

    static readonly P3Float AlcoveAt = new(556, 2266, 0);

    /// <summary>Where the player arrives through the door, from the origin of the room.</summary>
    public static readonly P3Float Arrival = new(0, -450, 2);

    const string Room = "showroom";

    readonly PluginBuilder plugin;
    PlacedObject door;

    /// <param name="like">Room of this mod that gives its light and its sounds.</param>
    public ShowroomWriter(PluginBuilder plugin, Cell like, Showroom layout)
    {
        this.plugin = plugin;
        Layout = layout;
        Cell = plugin.AddCell("Showroom", "BSC_Showroom", "Skystone Showroom", like);
    }

    public Cell Cell { get; }

    public Showroom Layout { get; }

    public P3Float Origin => Layout.Origin;

    /// <summary>"The castle has been rearranged.": a ledger changes the castle far from the stand.</summary>
    public FormKey Changed { get; private set; }

    /// <summary>Marker or controller of the works, out of sight.</summary>
    public PlacedObject PlaceHidden(string name, string editorId, bool disabled = false) => plugin.PlaceHidden(Cell, Origin, name, editorId, disabled);

    /// <summary>The room, its stands, its signs and the door. What the stands show comes with the themes.</summary>
    public void Write()
    {
        Changed = plugin.Message("BSC_DecorChanged", "The castle has been rearranged.");
        foreach (var piece in Layout.Pieces)
        {
            var placed = plugin.Place(Cell, Room, piece, Origin, persistent: piece.Key == "door:inside");
            if (piece.Key == "door:inside") door = placed;
        }
        foreach (var stand in Layout.Stands) plugin.Place(Cell, Room, stand.Furniture, Origin);
        if (Layout.Book != null) plugin.Place(Cell, Room, Layout.Book, Origin);
        foreach (var sign in Layout.Signs) Write(sign);
    }

    void Write(ShowroomSign sign)
    {
        string name = string.Concat(sign.Key.Split(':').Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
        var text = plugin.Message($"BSC_Showroom{name}", sign.Text, sign.Title);
        var lectern = plugin.Activator(sign.Key, $"BSC_Showroom{name}Lectern", sign.Title, "Read", Layout.Selector.Object);
        var placed = plugin.Place(Cell, Room, sign.Placed, Origin, lectern);
        placed.VirtualMachineAdapter = Scripts.Attach("BSC_ShowroomSign", Scripts.Of("Text", text));
    }

    /// <summary>The lectern that chooses the theme the castle follows. Free, at any time. It comes last, once the themes are written: the piles of
    /// the stands are made from them (<see cref="PileWriter"/>).</summary>
    /// <param name="titles">Of the themes, in the order of their numbers.</param>
    /// <param name="elements">Elements of each theme.</param>
    public PlacedObject WriteSelector(IReadOnlyList<string> titles, int elements)
    {
        string text = "Which theme should the castle follow?\n\n" + string.Join("\n", titles.Select((t, i) => $"{t}: %.0f of {elements}" + (i == 0 ? " elements" : "")));
        var menu = plugin.Message("BSC_ThemeSelectorMenu", text, "Decoration themes", titles.Append("Leave").ToArray());
        var lectern = plugin.Activator("themeSelector", "BSC_ThemeLectern", "Themes of the castle", "Choose", Layout.Selector.Object);
        var selector = plugin.Place(Cell, "ref:ThemeSelector", lectern, Origin + Layout.Selector.Position, Layout.Selector.Rotation, Layout.Selector.Scale, "BSC_ThemeSelectorRef");
        selector.VirtualMachineAdapter = Scripts.Attach("BSC_ThemeSelector", Scripts.Of("Menu", menu));
        new PileWriter(plugin, this).Write();
        return selector;
    }

    /// <summary>Takes the wall out of the alcove at the end of the entrance corridor, and puts the door of the showroom there.</summary>
    public void OpenAlcove()
    {
        if (door == null) throw new InvalidOperationException("the showroom has no door:inside");
        // Never shown: what follows it is gone for good.
        var gone = PlaceHidden("marker:Alcove", "BSC_ClosedAlcoveMarker", true).FormKey;
        foreach (var id in Alcove) plugin.Borrow(new FormKey(Corridor.ModKey, Convert.ToUInt32(id, 16)), gone);

        var corridor = plugin.CellOf(Corridor);
        plugin.Place(corridor, "alcove:entrance", Entrance, AlcoveAt, default);
        var outside = plugin.Place(corridor, "alcove:door", Door, AlcoveAt + new P3Float(0, 259, 0), default, 1, "BSC_ShowroomDoorOutside", true);
        door.EditorID = "BSC_ShowroomDoorInside";
        PluginBuilder.Connect(outside, (AlcoveAt + new P3Float(0, -62, 2), MathF.PI), door, (Origin + Arrival, 0));
    }
}
