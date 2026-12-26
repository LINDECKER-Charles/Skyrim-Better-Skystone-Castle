namespace CastleWorks;

/// <summary>The rooms of the Collection Hall and what joins them, from <c>hallrooms.json</c>, and the rule that says which ones a game shows: see docs/mods/hall-rooms.md.</summary>
/// <param name="Entrances">Where one comes into the hall from the castle.</param>
/// <param name="Rooms">Each one after its parent.</param>
sealed record HallPlan(IReadOnlyList<HallPlan.Entrance> Entrances, IReadOnlyList<HallPlan.Room> Rooms, IReadOnlyList<HallPlan.Doorway> Doorways)
{
    /// A copy with other rooms works its own states out.
    HallPlan(HallPlan other) => (Entrances, Rooms, Doorways) = (other.Entrances, other.Rooms, other.Doorways);

    /// <summary>Side of the wall panel <c>SERuinsRmWallFree01</c>, its thickness, and where its foot and its top are from the origin.</summary>
    public const float PanelWidth = 576, PanelThickness = 136, PanelFoot = 384, PanelTop = 432;

    /// <summary>The same for the arch <c>SERuinsArchwayFree01</c>, whose opening is <see cref="ArchOpening"/> wide at the foot.</summary>
    public const float ArchWidth = 690, ArchDepth = 232, ArchOpening = 256;

    /// <summary>Half of the column that stands in each corner of a room. It hides a piece of wall as narrow.</summary>
    public const float Column = 125;

    public const string Panel = "005E64:Dawnguard.esm", WindowPanel = "005E75:Dawnguard.esm", Arch = "01607B:Dawnguard.esm";

    public sealed record Entrance(string Key, string Room, float[] At);

    /// <param name="Label">Its name on the drawing, in French.</param>
    /// <param name="Patch">What follows <c>BetterSkystoneCastle-</c> in the name of the plugin. None for a room that only leads to others.</param>
    /// <param name="Parent">The room that one comes through. None for the root.</param>
    /// <param name="SecondWay">Another room that leads to it: when that one shows, the room does not need its parent.</param>
    /// <param name="New">Not built yet. Such a room hangs on one that belongs to no patch.</param>
    /// <param name="Outline">Its inner faces, a convex polygon, clockwise.</param>
    /// <param name="Bays">The width of the wall panels along each side, in the order of the outline. An empty list, or none at all: a single one. Panels wider than their side go into the walls beside it.</param>
    /// <param name="Wall">Scale of its panels when it is not the one of their width.</param>
    /// <param name="Pieces">How many pieces of the collection it shows.</param>
    /// <param name="Shelf">How far the supports along the walls come into the room.</param>
    /// <param name="Centre">Radius of what stands in the middle, with <paramref name="CentrePieces"/> of its own.</param>
    /// <param name="Stops">Start of the names of the places where a guest stops there (<c>gallery.json</c>), when it is not its key.</param>
    public sealed record Room(string Key, string Label, float[][] Outline, float Height, float Floor = 0, string Patch = null, string Parent = null, string SecondWay = null, bool New = false, float[][] Bays = null, float? Wall = null,
        int Pieces = 0, IReadOnlyList<Support> Supports = null, float Shelf = 0, float Centre = 0, int CentrePieces = 0, Levels Levels = null, IReadOnlyList<Flight> Flights = null, string Stops = null)
    {
        public Outline Inside => new(Outline);

        /// <summary>Whether a guest who stops there is in this room.</summary>
        /// <param name="stop">Its name: the room, a colon, then what one looks at.</param>
        public bool Holds(string stop) => stop.StartsWith((Stops ?? Key) + ":", StringComparison.Ordinal);

        /// <summary>The panels of a side: middle of each on the inner face, and its scale.</summary>
        public IEnumerable<(float X, float Y, float Width, float Scale)> Panels(int side)
        {
            var (a, b) = Inside.Side(side);
            float length = Inside.Length(side);
            float[] widths = Bays is { } bays && bays[side].Length > 0 ? bays[side] : [length];
            float done = (length - widths.Sum()) / 2;
            foreach (float width in widths)
            {
                float t = (done + width / 2) / length;
                yield return (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, width, Wall ?? width / PanelWidth);
                done += width;
            }
        }

        /// <summary>With its walls.</summary>
        public Outline Outside => Inside.Grown(side => PanelThickness * Panels(side).Max(p => p.Scale));

        /// <summary>From under its floor to above its ceiling.</summary>
        public (float From, float To) Span => (Floor - 64, Floor + Height + 64);
    }

    /// <summary>What carries the pieces along the walls.</summary>
    /// <param name="Length">Along the wall, at the scale it is placed.</param>
    /// <param name="Holds">Pieces on each.</param>
    /// <param name="Top">Height of its top over the floor. A lower one stands in front of a higher one.</param>
    /// <param name="Widest">The long side of the largest piece, seen from above, as its mod made it: it lies along the support, enlarged <paramref name="Enlarge"/> times.</param>
    /// <param name="Deepest">The largest short side of a piece.</param>
    public sealed record Support(string Base, float Length, float Depth, int Count, int Holds, float Top, float Widest, float Deepest, float Enlarge = 1);

    /// <param name="Heights">Of each floor over the one of the room. All but the first are rings around the well.</param>
    public sealed record Levels(float[] Heights, float Slab, float[][] Well);

    /// <summary>A straight flight of stairs across the well.</summary>
    public sealed record Flight(int From, int To, float[] Foot, float[] Head, float Width, float Thickness);

    /// <param name="Rooms">The two rooms, the parent first when one is the parent of the other.</param>
    /// <param name="At">Halfway between their inner faces.</param>
    /// <param name="Turn">From the first room to the second: degrees, clockwise from north.</param>
    /// <param name="Depth">Between the inner faces.</param>
    /// <param name="Pieces">The arches that make it, in <c>gallery.json</c> or <c>hallwing.json</c>. None: not built.</param>
    /// <param name="Wall">The panel of <c>gallery.json</c> that a doorway of a later version goes through. It becomes the one that closes it, with what hangs on it, and keeps its FormID.</param>
    /// <param name="Walls">What the wall that closes it looks like, by the room that one sees it from.</param>
    public sealed record Doorway(string Key, string[] Rooms, float[] At, float Turn, float Scale, float Width, float Depth, IReadOnlyList<string> Pieces = null, string Wall = null,
        IReadOnlyDictionary<string, Look> Walls = null)
    {
        /// <summary>Whether a point is in its passage.</summary>
        public bool Holds(float x, float y)
        {
            var (sin, cos) = MathF.SinCos(Turn * MathF.PI / 180);
            float east = x - At[0], north = y - At[1];
            return MathF.Abs(east * cos - north * sin) <= Width / 2 && MathF.Abs(east * sin + north * cos) <= Depth / 2;
        }

        /// <summary>Whether a piece shows and hides with it: one of its arches, or what completes it and is named after it, as <c>nevault:lid</c>.</summary>
        public bool Has(string piece) => Pieces != null && Pieces.Any(p => piece == p || piece.StartsWith(p + ":", StringComparison.Ordinal));
    }

    /// <summary>How the wall that closes a doorway looks from a room: as another one of that room.</summary>
    /// <param name="Like">A panel of the walls of the room, in <c>gallery.json</c> or <c>hallwing.json</c>.</param>
    /// <param name="With">What hangs on that panel and is hung on this one too. The key of a piece also stands for those that start with it and a colon.</param>
    public sealed record Look(string Like, string[] With = null);

    public static HallPlan Read() => Layout.Read<HallPlan>("hallrooms");

    public Room this[string key] => Rooms.FirstOrDefault(r => r.Key == key) ?? throw new KeyNotFoundException($"the hall has no room {key}");

    /// <summary>The patches that have a room.</summary>
    public IReadOnlyList<string> Patches => Rooms.Select(r => r.Patch).Where(p => p != null).Distinct().ToList();

    /// <summary>The rooms that may close, in the order that the script counts them in: their place gives their FormID, and one that is not built yet has its number.</summary>
    public IReadOnlyList<Room> Closable => Rooms.Where(r => !AlwaysShown.Contains(r.Key)).ToList();

    /// <summary>The doorways that may close, in their order for the script. Those of the rooms that are built come first (<see cref="HallPlanChecks"/>).</summary>
    public IReadOnlyList<Doorway> ClosingDoorways => Doorways.Where(d => !d.Rooms.All(AlwaysShown.Contains)).ToList();

    /// <summary>Not built yet: one of its rooms is not.</summary>
    public bool IsNew(Doorway doorway) => doorway.Rooms.Any(r => this[r].New);

    /// <summary>What never closes: the rooms that one comes into, and those on the way to the court.</summary>
    public static readonly IReadOnlySet<string> AlwaysShown = new HashSet<string> { "exhibition", "passage", "court" };

    /// <summary>A room shows when its patch is installed, or when a room behind it shows and has no second way that does.</summary>
    public IReadOnlySet<string> Shown(IReadOnlySet<string> patches)
    {
        var shown = new HashSet<string>(AlwaysShown);
        foreach (var room in Rooms.Reverse())
        {
            if (room.Patch != null && patches.Contains(room.Patch)) shown.Add(room.Key);
            if (room.Parent != null && room.SecondWay == null && shown.Contains(room.Key)) shown.Add(room.Parent);
        }
        // Once the others are known: whether the second way shows may hang on a room that comes later.
        foreach (var room in Rooms.Where(r => r.SecondWay != null && shown.Contains(r.Key) && !shown.Contains(r.SecondWay)).ToList())
            for (string before = room.Parent; before != null; before = this[before].Parent) shown.Add(before);
        return shown;
    }

    IReadOnlyList<IReadOnlySet<string>> states;

    /// <summary>What each set of patches shows.</summary>
    IReadOnlyList<IReadOnlySet<string>> States => states ??= Enumerable.Range(0, 1 << Patches.Count)
        .Select(set => Shown(Patches.Where((_, i) => (set >> i & 1) == 1).ToHashSet())).ToList();

    /// <summary>A doorway is a wall unless both of its rooms show.</summary>
    public static bool IsOpen(Doorway doorway, IReadOnlySet<string> shown) => doorway.Rooms.All(shown.Contains);

    /// <summary>The rooms that one can walk to from a door.</summary>
    public IReadOnlySet<string> Reached(string entrance, IReadOnlySet<string> shown)
    {
        var reached = new HashSet<string> { Entrances.First(e => e.Key == entrance).Room };
        for (int before = 0; before != reached.Count;)
        {
            before = reached.Count;
            foreach (var doorway in Doorways.Where(d => IsOpen(d, shown) && d.Rooms.Any(reached.Contains))) reached.UnionWith(doorway.Rooms);
        }
        return reached;
    }

    /// <summary>The rooms whose side of a doorway can be seen while it is a wall: those that may show without the room on the other side.</summary>
    public IEnumerable<string> Faces(Doorway doorway) => doorway.Rooms.Where(room => Other(doorway, room) is var other && !NeverWithout(room, other));

    /// <summary>Whatever is installed, a room that shows has the other one shown with it.</summary>
    bool NeverWithout(string room, string other) => States.All(shown => !shown.Contains(room) || shown.Contains(other));

    static string Other(Doorway doorway, string room) => doorway.Rooms[doorway.Rooms[0] == room ? 1 : 0];

    /// <summary>The wall that stands in a doorway, on the side of a room: the panel that this side would have had without it.</summary>
    public Layout.Piece Closing(Doorway doorway, string room)
    {
        var (side, panel) = SideOf(doorway, this[room]) ?? throw new InvalidOperationException($"{doorway.Key}: no side of {room} faces it");
        var (x, y) = this[room].Inside.Outward(side);
        float half = PanelThickness / 2 * panel.Scale;
        return new(doorway.Wall != null && doorway.Rooms[0] == room ? doorway.Wall : $"hall:wall:{doorway.Key}:{room}", Panel, [panel.X + x * half, panel.Y + y * half, this[room].Floor + PanelFoot * panel.Scale], [0, 0, TurnOf(x, y)], panel.Scale);
    }

    /// <summary>The room that a tile of the floor or of the ceiling shows with: of those that it reaches into, the one that shows whenever another does. None when no room does, or for a tile that always shows.
    /// Reaching under the walls counts: their foot is a little behind their face, and the floor shows there.</summary>
    /// <param name="half">Half of its side.</param>
    public string RoomOfTile(float x, float y, float half)
    {
        var tile = new Outline([[x - half, y + half], [x + half, y + half], [x + half, y - half], [x - half, y - half]]);
        var rooms = Rooms.Where(r => tile.Overlap(r.Outside) > 1).Select(r => r.Key).ToList();
        if (rooms.Count == 0 || rooms.Any(AlwaysShown.Contains)) return null;
        return rooms.FirstOrDefault(first => rooms.All(r => NeverWithout(r, first)));
    }

    /// A piece further than this from every room belongs to none: the walls are 150 thick at most.
    const float Farthest = 200;

    /// <summary>The room that what stands at a point belongs to: the nearest that is built. None past its walls and what is behind them.</summary>
    public string RoomAt(float x, float y)
    {
        var nearest = Rooms.Where(r => !r.New).MaxBy(r => r.Inside.Depth(x, y));
        return nearest.Inside.Depth(x, y) < -Farthest ? null : nearest.Key;
    }

    /// <summary>The panel of a room where a doorway goes through; none when they do not meet.</summary>
    public static (int Side, (float X, float Y, float Width, float Scale) Panel)? SideOf(Doorway doorway, Room room)
    {
        float sign = doorway.Rooms[0] == room.Key ? -1 : 1, angle = doorway.Turn * MathF.PI / 180, reach = sign * doorway.Depth / 2;
        float x = doorway.At[0] + MathF.Sin(angle) * reach, y = doorway.At[1] + MathF.Cos(angle) * reach;
        for (int side = 0; side < room.Outline.Length; side++)
        {
            var (outX, outY) = room.Inside.Outward(side);
            if (outX * MathF.Sin(angle) * -sign + outY * MathF.Cos(angle) * -sign < 0.999f) continue;
            foreach (var panel in room.Panels(side))
                if (MathF.Abs(panel.X - x) < 1 && MathF.Abs(panel.Y - y) < 1) return (side, panel);
        }
        return null;
    }

    static float TurnOf(float x, float y) => (MathF.Round(MathF.Atan2(x, y) * 180 / MathF.PI, 1) + 360) % 360;
}
