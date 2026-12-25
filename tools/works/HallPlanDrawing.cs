using System.Globalization;
using System.Text;

namespace CastleWorks;

/// <summary>Draws the plan of the hall from above, and the tall room cut in two, for a set of patches. Made for the player: the labels are in French.</summary>
sealed class HallPlanDrawing
{
    /// <summary>Units of the game in a metre, near enough: a person is 128 high.</summary>
    const float Metre = 70;

    const float Scale = 0.2f, SectionScale = 0.36f, Margin = 40, Title = 110, Side = 640;
    const string Wall = "#3d4654", Floor = "#f4e3c3", Way = "#dfe6ee", Shelf = "#b98b4e", Closed = "#c0392b", Text = "#1f2630", Faint = "#a9b2bd", New = "#1d6fa5";

    readonly StringBuilder svg = new();
    readonly HallPlan plan;
    readonly IReadOnlySet<string> patches, shown;
    readonly float left, top, width, height;

    HallPlanDrawing(HallPlan plan, IReadOnlySet<string> patches)
    {
        (this.plan, this.patches, shown) = (plan, patches, plan.Shown(patches));
        var corners = plan.Rooms.SelectMany(r => r.Outside.Corners).ToList();
        (left, top) = (corners.Min(c => c.X), corners.Max(c => c.Y));
        (width, height) = ((corners.Max(c => c.X) - left) * Scale, (top - corners.Min(c => c.Y)) * Scale);
    }

    /// <summary>The drawings that the player looks at: everything, the two single mods whose room is the furthest behind others, and none.</summary>
    public static IEnumerable<(string File, string Title, IReadOnlySet<string> Patches)> Scenes(HallPlan plan) =>
    [
        ("plan-tout", "Tous les mods de collection sont installés", plan.Patches.ToHashSet()),
        ("plan-un-seul-cranes", "Un seul mod : 100 Demon Skulls", new HashSet<string> { "DemonSkulls" }),
        ("plan-un-seul-canards", "Un seul mod : World of Ducky", new HashSet<string> { "WorldOfDucky" }),
        ("plan-aucun", "Aucun mod de collection", new HashSet<string>()),
    ];

    public static void Write(HallPlan plan, string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (file, title, patches) in Scenes(plan)) File.WriteAllText(Path.Combine(folder, file + ".svg"), Draw(plan, title, patches));
    }

    public static string Draw(HallPlan plan, string title, IReadOnlySet<string> patches) => new HallPlanDrawing(plan, patches).Draw(title);

    string Draw(string title)
    {
        float w = Margin * 3 + width + Side, h = Title + height + Margin;
        svg.Append(Invariant($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{w:0}\" height=\"{h:0}\" viewBox=\"0 0 {w:0} {h:0}\" font-family=\"Segoe UI, Arial, sans-serif\" fill=\"{Text}\">\n"));
        svg.Append("<defs><marker id=\"up\" viewBox=\"0 0 10 10\" refX=\"8\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto\"><path d=\"M0 0L10 5L0 10z\"/></marker></defs>\n");
        svg.Append(Invariant($"<rect width=\"{w:0}\" height=\"{h:0}\" fill=\"#ffffff\"/>\n"));
        Write(Margin, 48, "Hall des collections, vu de dessus", 30, bold: true);
        Write(Margin, 82, title, 22);
        foreach (var room in plan.Rooms.Where(r => !shown.Contains(r.Key))) Hidden(room);
        foreach (var room in plan.Rooms.Where(r => shown.Contains(r.Key))) Polygon(room.Outside, Wall);
        foreach (var room in plan.Rooms.Where(r => shown.Contains(r.Key))) Polygon(room.Inside, HasPieces(room) ? Floor : Way);
        foreach (var doorway in plan.Doorways) Doorway(doorway);
        foreach (var room in plan.Rooms.Where(r => shown.Contains(r.Key))) Furnish(room);
        foreach (var room in plan.Rooms) Name(room);
        foreach (var entrance in plan.Entrances) Entrance(entrance);
        float x = Margin * 2 + width;
        Legend(x, Title + 10);
        if (plan.Rooms.FirstOrDefault(r => r.Levels != null && shown.Contains(r.Key)) is { } tall) Section(tall, x, Title + 420);
        return svg.Append("</svg>\n").ToString();
    }

    bool HasPieces(HallPlan.Room room) => room.Patch != null && patches.Contains(room.Patch) || room.Key is "court" or "passage" && patches.Contains("UniqueTreasures");

    // ---- From above

    float X(float x) => Margin + (x - left) * Scale;
    float Y(float y) => Title + (top - y) * Scale;

    void Polygon(Outline outline, string fill, string more = "") =>
        svg.Append(Invariant($"<polygon points=\"{string.Join(" ", outline.Corners.Select(c => Invariant($"{X(c.X):0.0},{Y(c.Y):0.0}")))}\" fill=\"{fill}\"{more}/>\n"));

    /// <summary>A rectangle seen from above, its length along <paramref name="turn"/>.</summary>
    void Bar(float x, float y, float turn, float across, float along, string fill) =>
        svg.Append(Invariant($"<rect x=\"{-across * Scale / 2:0.0}\" y=\"{-along * Scale / 2:0.0}\" width=\"{across * Scale:0.0}\" height=\"{along * Scale:0.0}\" fill=\"{fill}\" transform=\"translate({X(x):0.0} {Y(y):0.0}) rotate({turn:0.0})\"/>\n"));

    void Hidden(HallPlan.Room room) => Polygon(room.Inside, "none", $" stroke=\"{Faint}\" stroke-width=\"1.5\" stroke-dasharray=\"6 6\"");

    void Doorway(HallPlan.Doorway doorway)
    {
        if (HallPlan.IsOpen(doorway, shown))
        {
            Bar(doorway.At[0], doorway.At[1], doorway.Turn, doorway.Width + 90, doorway.Depth, Wall);
            Bar(doorway.At[0], doorway.At[1], doorway.Turn, doorway.Width, doorway.Depth + 12, "#ffffff");
            return;
        }
        foreach (string room in plan.Faces(doorway).Where(shown.Contains))
        {
            var wall = plan.Closing(doorway, room);
            Bar(wall.At[0], wall.At[1], wall.Turn[2], doorway.Width + 40, HallPlan.PanelThickness * wall.Scale, Closed);
        }
    }

    /// <summary>The supports along the walls, two on a side, and what stands in the middle.</summary>
    void Furnish(HallPlan.Room room)
    {
        if (room.Supports is not { } supports) return;
        if (room.Levels == null)
            for (int row = 0; row < supports.Count; row++)
            {
                int left = supports[row].Count;
                foreach (int side in Enumerable.Range(0, room.Outline.Length).Where(s => !Entered(room, s)))
                    foreach (int half in row == 0 ? new[] { -1, 1 } : [0])
                        if (left-- > 0) Against(room, side, half * 108, 42 + row * 87);
            }
        if (room.Levels is { } levels)
        {
            foreach (int side in Enumerable.Range(0, room.Outline.Length).Where(s => !Entered(room, s))) Against(room, side, 0, 42);
            Polygon(new(levels.Well), "#ffffff", $" stroke=\"{Wall}\" stroke-width=\"2\"");
            foreach (var flight in room.Flights) Stairs(flight);
        }
        if (room.Centre > 0)
            svg.Append(Invariant($"<circle cx=\"{X(room.Outline.Average(c => c[0])):0.0}\" cy=\"{Y(room.Outline.Average(c => c[1])):0.0}\" r=\"{room.Centre * Scale:0.0}\" fill=\"{Shelf}\"/>\n"));
    }

    bool Entered(HallPlan.Room room, int side) => plan.Doorways.Any(d => d.Rooms.Contains(room.Key) && HallPlan.SideOf(d, room)?.Side == side);

    void Against(HallPlan.Room room, int side, float along, float from)
    {
        var ((a, b), (x, y)) = (room.Inside.Side(side), room.Inside.Outward(side));
        Bar((a.X + b.X) / 2 - x * from - y * along, (a.Y + b.Y) / 2 - y * from + x * along, MathF.Atan2(x, y) * 180 / MathF.PI, 200, 50, Shelf);
    }

    void Stairs(HallPlan.Flight flight)
    {
        float turn = MathF.Atan2(flight.Head[0] - flight.Foot[0], flight.Head[1] - flight.Foot[1]) * 180 / MathF.PI;
        float run = MathF.Sqrt(MathF.Pow(flight.Head[0] - flight.Foot[0], 2) + MathF.Pow(flight.Head[1] - flight.Foot[1], 2));
        Bar((flight.Head[0] + flight.Foot[0]) / 2, (flight.Head[1] + flight.Foot[1]) / 2, turn, flight.Width, run, "#c9d2dc");
        Arrow(X(flight.Foot[0]), Y(flight.Foot[1]), X(flight.Head[0]), Y(flight.Head[1]));
    }

    void Arrow(float x1, float y1, float x2, float y2) => svg.Append(Invariant($"<line x1=\"{x1:0.0}\" y1=\"{y1:0.0}\" x2=\"{x2:0.0}\" y2=\"{y2:0.0}\" stroke=\"{Text}\" stroke-width=\"1.5\" marker-end=\"url(#up)\"/>\n"));

    void Name(HallPlan.Room room)
    {
        float x = X(room.Outline.Average(c => c[0])), y = Y(room.Outline.Average(c => c[1])), size = 15;
        if (room.Levels != null) y = Y(room.Outside.Corners.Min(c => c.Y)) + 20; // its middle is full of stairs
        else if (room.Key == "passage") (x, size) = (X(room.Outside.Corners.Max(c => c.X)) + 44, 14);
        bool isShown = shown.Contains(room.Key);
        var lines = Wrapped(room.Label, room.Levels != null || room.Outline.Length == 4 ? 30 : 17);
        int named = lines.Count;
        if (!isShown) lines.Add("(ne se montre pas)");
        else if (room.Pieces > 0) lines.Add($"{room.Pieces} pièces");
        else if (room.Patch != null && !patches.Contains(room.Patch)) lines.Add("(vide, on y passe)");
        float first = room.Levels != null ? y : room.Centre > 0 && isShown ? y + room.Centre * Scale + size + 4 : y - (lines.Count - 1) * size * 0.6f;
        for (int i = 0; i < lines.Count; i++) Write(x, first + i * size * 1.2f, lines[i], size, i < named && isShown, "middle", !isShown ? "#7c8794" : room.New ? New : Text);
    }

    static List<string> Wrapped(string text, int most)
    {
        var lines = new List<string> { "" };
        foreach (string word in text.Split(' '))
            if (lines[^1].Length > 0 && lines[^1].Length + word.Length + 1 > most) lines.Add(word);
            else lines[^1] = (lines[^1] + " " + word).Trim();
        return lines;
    }

    void Entrance(HallPlan.Entrance entrance)
    {
        var room = plan[entrance.Room].Inside;
        float x = entrance.At[0], y = entrance.At[1];
        bool south = MathF.Abs(x) < 1;
        Arrow(X(x) + (south ? 0 : 60), Y(y) + (south ? 50 : 0), X(x) - (south ? 0 : 14), Y(y) - (south ? 14 : 0));
        Write(X(x) + (south ? 0 : 66), Y(y) + (south ? 68 : 5), entrance.Key == "stairs" ? "Entrée : escalier du château" : "Entrée : porte de l'armurerie", 14, true, south ? "middle" : "start");
    }

    // ---- Beside it

    void Legend(float x, float y)
    {
        Write(x, y + 10, "Lire le plan", 20, bold: true);
        (string Colour, string Meaning)[] lines =
        [
            (Floor, "Salle qui montre une collection"), (Way, "Salle sans collection : on la traverse"), ("#ffffff", "Passage ouvert"), (Closed, "Passage muré : en jeu, un mur comme les autres"), (Shelf, "Présentoirs des nouvelles salles"),
        ];
        for (int i = 0; i < lines.Length; i++)
        {
            svg.Append(Invariant($"<rect x=\"{x:0}\" y=\"{y + 30 + i * 30:0}\" width=\"34\" height=\"20\" fill=\"{lines[i].Colour}\" stroke=\"{Wall}\"/>\n"));
            Write(x + 46, y + 46 + i * 30, lines[i].Meaning, 16);
        }
        svg.Append(Invariant($"<rect x=\"{x:0}\" y=\"{y + 180:0}\" width=\"34\" height=\"20\" fill=\"none\" stroke=\"{Faint}\" stroke-width=\"1.5\" stroke-dasharray=\"6 6\"/>\n"));
        Write(x + 46, y + 196, "Salle absente du jeu : son mod n'est pas installé", 16);
        Write(x, y + 232, "Nom en bleu : salle nouvelle. Les autres ne bougent pas.", 16, colour: New);
        svg.Append(Invariant($"<line x1=\"{x:0}\" y1=\"{y + 268:0}\" x2=\"{x + 10 * Metre * Scale:0}\" y2=\"{y + 268:0}\" stroke=\"{Text}\" stroke-width=\"4\"/>\n"));
        Write(x + 10 * Metre * Scale + 12, y + 274, "10 mètres environ (plan)", 16);
        Write(x, y + 304, "Le nord est en haut.", 16);
    }

    /// <summary>The tall room cut from north to south, seen from the east.</summary>
    void Section(HallPlan.Room room, float x, float y)
    {
        Write(x, y, room.Label + ", coupée du nord au sud", 20, bold: true);
        var (inside, outside, levels) = (room.Inside, room.Outside, room.Levels);
        float north = outside.Corners.Max(c => c.Y), south = outside.Corners.Min(c => c.Y), wall = north - inside.Corners.Max(c => c.Y), foot = y + 30 + (room.Height + 60) * SectionScale;
        float Left(float at) => x + (north - at) * SectionScale;
        float Up(float z) => foot - z * SectionScale;
        void Box(float from, float to, float low, float high, string fill) =>
            svg.Append(Invariant($"<rect x=\"{Left(from):0.0}\" y=\"{Up(high):0.0}\" width=\"{(from - to) * SectionScale:0.0}\" height=\"{(high - low) * SectionScale:0.0}\" fill=\"{fill}\"/>\n"));
        void Flight(HallPlan.Flight flight, string fill)
        {
            float low = levels.Heights[flight.From], high = levels.Heights[flight.To], from = Left(flight.Foot[1]), to = Left(flight.Head[1]);
            svg.Append(Invariant($"<polygon points=\"{from:0.0},{Up(low):0.0} {to:0.0},{Up(high):0.0} {to:0.0},{Up(high - flight.Thickness):0.0} {from:0.0},{Up(MathF.Max(low - flight.Thickness, 0)):0.0}\" fill=\"{fill}\"/>\n"));
            Arrow(from + 6, Up(low) - 8, to - 6, Up(high) - 8);
        }

        Box(north, south, 0, room.Height, Floor);
        Box(north, south, -40, 0, Wall);
        Box(north, south, room.Height, room.Height + 60, Wall);
        Box(north, north - wall, 0, room.Height, Wall);
        Box(south + wall, south, 0, room.Height, Wall);
        var well = new Outline(levels.Well);
        float wellNorth = well.Corners.Max(c => c.Y), wellSouth = well.Corners.Min(c => c.Y);
        foreach (float level in levels.Heights.Skip(1))
        {
            Box(north - wall, wellNorth, level - levels.Slab, level, Wall);
            Box(wellSouth, south + wall, level - levels.Slab, level, Wall);
            // A railing, but where stairs leave or arrive.
            foreach (float edge in new[] { wellNorth, wellSouth }.Where(e => !room.Flights.Any(f => levels.Heights[f.From] == level && f.Foot[1] == e || levels.Heights[f.To] == level && f.Head[1] == e)))
                Box(edge + 3, edge - 3, level, level + 60, "#8894a3");
        }
        foreach (var flight in room.Flights)
            if (MathF.Abs(flight.Foot[1] - flight.Head[1]) > 1) Flight(flight, "#8894a3");
            else // seen from one end: it crosses the picture towards the eyes
            {
                float middle = (levels.Heights[flight.From] + levels.Heights[flight.To]) / 2;
                Box(flight.Foot[1] + flight.Width / 2, flight.Foot[1] - flight.Width / 2, middle - flight.Thickness, middle, "#8894a3");
            }
        for (int i = 0; i < levels.Heights.Length; i++)
        {
            foreach (float at in new[] { north - wall - 15, south + wall + 65 })
            {
                Box(at, at - 50, levels.Heights[i], levels.Heights[i] + room.Supports[0].Top, Shelf);
                svg.Append(Invariant($"<circle cx=\"{Left(at - 25):0.0}\" cy=\"{Up(levels.Heights[i] + room.Supports[0].Top + 12):0.0}\" r=\"5\" fill=\"#ffffff\" stroke=\"{Text}\"/>\n"));
            }
            Person(Left(north - wall - 150), Up(levels.Heights[i]));
            Write(x + (north - south) * SectionScale + 8, Up(levels.Heights[i]) - 6, i == 0 ? "Sol" : $"Étage {i}", 15);
        }
        float under = foot + 40;
        foreach (string line in new[] { $"{room.Pieces} crânes sur {levels.Heights.Length} niveaux, par {room.Supports[0].Holds} sur chaque présentoir, à portée de main.",
            "Un escalier droit mène à chaque étage en traversant le vide ;", "le deuxième croise les deux autres (on le voit ici par le bout).", "Les échelles contre les murs sont un décor : on ne peut pas y grimper." })
            Write(x, under += 22, line, 16);
    }

    void Person(float x, float foot) =>
        svg.Append(Invariant($"<g fill=\"{New}\"><circle cx=\"{x:0.0}\" cy=\"{foot - 116 * SectionScale:0.0}\" r=\"{12 * SectionScale:0.0}\"/><rect x=\"{x - 14 * SectionScale:0.0}\" y=\"{foot - 102 * SectionScale:0.0}\" width=\"{28 * SectionScale:0.0}\" height=\"{102 * SectionScale:0.0}\" rx=\"4\"/></g>\n"));

    void Write(float x, float y, string text, float size, bool bold = false, string anchor = "start", string colour = Text) =>
        svg.Append(Invariant($"<text x=\"{x:0.0}\" y=\"{y:0.0}\" font-size=\"{size:0}\" text-anchor=\"{anchor}\" fill=\"{colour}\"{(bold ? " font-weight=\"600\"" : "")}>{System.Security.SecurityElement.Escape(text)}</text>\n"));

    static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
