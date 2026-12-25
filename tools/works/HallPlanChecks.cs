namespace CastleWorks;

/// <summary>What would be wrong in a plan of the hall: a room that one cannot reach, a doorway without a wall, two rooms in one place, a size that the kit does not have,
/// no room to walk.</summary>
static class HallPlanChecks
{
    /// <summary>The scales that the gallery already gives to the panels and to the arches of the kit.</summary>
    public static readonly (float From, float To) PanelScales = (0.77f, 1.105f), ArchScales = (0.65f, 0.922f);

    /// <summary>A player and a follower side by side: the navigation mesh counts 36 for one.</summary>
    public const float TwoAbreast = 150;

    /// <summary>What a person needs over the head, and the steepest floor that people walk on, in degrees: those of <c>tools/navmesh</c>.</summary>
    public const float Headroom = 140, Steepest = 45;

    /// <summary>How far from the entrance marker the script of the gallery looks for the player: <c>BSC_GalleryEntrance.Reach</c>.</summary>
    public const float Reach = 8000;

    /// <summary>Between two pieces on one support.</summary>
    const float Apart = 8;

    /// <summary>What two outlines may share before it counts: the figures of the plan are rounded.</summary>
    const float Rounding = 1;

    public static IReadOnlyList<string> Defects(HallPlan plan, float[] arrival) =>
        [.. Tree(plan), .. Doorways(plan), .. Places(plan, arrival), .. Kit(plan), .. plan.Rooms.Where(IsMeasured).SelectMany(r => Pieces(r).Concat(Walk(r)))];

    /// <summary>The plan says what stands in it: the rooms of 0.4.0 and those to come. The older ones only have their walls there.</summary>
    static bool IsMeasured(HallPlan.Room room) => room.New || room.Shelf > 0;

    static IEnumerable<string> Tree(HallPlan plan)
    {
        var known = new HashSet<string>();
        foreach (var room in plan.Rooms)
        {
            if (room.Parent == null ? known.Count > 0 : !known.Contains(room.Parent)) yield return $"{room.Key}: its parent {room.Parent ?? "is missing"} does not come before it";
            else if (room.Parent is { } parent && !plan.Doorways.Any(d => d.Rooms.SequenceEqual([parent, room.Key]))) yield return $"{room.Key}: no doorway from {parent}";
            if (IsMeasured(room) && room.Parent is { } behind && plan.Rooms.FirstOrDefault(r => r.Key == behind)?.Patch != null) yield return $"{room.Key}: stands behind {behind}, a room of a collection";
            if (!known.Add(room.Key)) yield return $"{room.Key}: twice";
            if (room.SecondWay is not { } way) continue;
            if (room.Parent == null || !plan.Doorways.Any(d => d.Rooms.Contains(way) && d.Rooms.Contains(room.Key))) yield return $"{room.Key}: no doorway from its second way {way}";
            // Two rooms that each count on the other would show with no way to either.
            if (WayTo(plan, way).Any(r => r.SecondWay != null)) yield return $"{room.Key}: its second way {way} hangs on a room that has one";
        }
        // The lists of the script stop where what is built does.
        if (plan.Closable.SkipWhile(r => !r.New).Any(r => !r.New)) yield return "a room that is built comes after one that is not";
        if (plan.ClosingDoorways.SkipWhile(d => !plan.IsNew(d)).Any(d => !plan.IsNew(d))) yield return "a doorway that is built comes after one that is not";
        foreach (var entrance in plan.Entrances.Where(e => !HallPlan.AlwaysShown.Contains(e.Room))) yield return $"{entrance.Key}: leads to {entrance.Room}, that may not show";
    }

    /// <summary>A room and those that one comes through, from its parent on.</summary>
    static IEnumerable<HallPlan.Room> WayTo(HallPlan plan, string key)
    {
        for (var room = plan.Rooms.FirstOrDefault(r => r.Key == key); room != null; room = plan.Rooms.FirstOrDefault(r => r.Key == room.Parent)) yield return room;
    }

    static IEnumerable<string> Doorways(HallPlan plan)
    {
        foreach (var doorway in plan.Doorways)
        {
            var rooms = doorway.Rooms.Select(k => plan.Rooms.FirstOrDefault(r => r.Key == k)).ToList();
            if (rooms.Count != 2 || rooms.Contains(null)) { yield return $"{doorway.Key}: does not join two rooms"; continue; }
            foreach (var room in rooms.Where(r => HallPlan.SideOf(doorway, r) == null)) yield return $"{doorway.Key}: no wall of {room.Key} stands there, so none can close it";
            if (doorway.Pieces != null)
                foreach (string room in plan.Faces(doorway).Where(r => doorway.Walls?.ContainsKey(r) != true)) yield return $"{doorway.Key}: nothing says what its wall looks like in {room}";
            if (doorway.Width < TwoAbreast) yield return $"{doorway.Key}: {doorway.Width} wide, two people need {TwoAbreast}";
        }
    }

    static IEnumerable<string> Places(HallPlan plan, float[] arrival)
    {
        foreach (var room in plan.Rooms)
        {
            if (!room.Inside.IsConvex) yield return $"{room.Key}: its outline is not convex, or not clockwise";
            float far = room.Outside.Corners.Max(c => MathF.Sqrt(MathF.Pow(c.X - arrival[0], 2) + MathF.Pow(c.Y - arrival[1], 2) + MathF.Pow(room.Span.To, 2)));
            if (far > Reach) yield return $"{room.Key}: {far:0} from the entrance, the scripts look {Reach} around it";
        }
        for (int i = 0; i < plan.Rooms.Count; i++)
            for (int j = i + 1; j < plan.Rooms.Count; j++)
            {
                var (one, other) = (plan.Rooms[i], plan.Rooms[j]);
                if (one.Span.To <= other.Span.From || other.Span.To <= one.Span.From) continue;
                // Neighbours share the thickness of the wall between them; two corners of the older rooms also do. The others share nothing with a room that they do not open on.
                bool joined = !IsMeasured(one) && !IsMeasured(other) || plan.Doorways.Any(d => d.Rooms.Contains(one.Key) && d.Rooms.Contains(other.Key));
                float shared = joined ? MathF.Max(one.Inside.Overlap(other.Outside), one.Outside.Overlap(other.Inside)) : one.Outside.Overlap(other.Outside);
                if (shared > Rounding) yield return $"{one.Key} and {other.Key}: {shared:0} in the same place";
            }
    }

    static IEnumerable<string> Kit(HallPlan plan)
    {
        foreach (var room in plan.Rooms)
            for (int side = 0; side < room.Outline.Length; side++)
            {
                var panels = room.Panels(side).ToList();
                float over = panels.Sum(p => p.Width) - room.Inside.Length(side);
                if (over < -Rounding || over > Hidden(panels)) yield return $"{room.Key}: the panels of side {side} do not fill it";
                foreach (var panel in panels.Where(p => p.Width > HallPlan.Column && !IsIn(PanelScales, p.Scale))) yield return $"{room.Key}: a panel at {panel.Scale:0.000} on side {side}";
            }
        foreach (var doorway in plan.Doorways.Where(d => !IsIn(ArchScales, d.Scale))) yield return $"{doorway.Key}: an arch at {doorway.Scale:0.000}";
    }

    /// <summary>What a side can hide of its panels: the thickness of the walls beside it.</summary>
    static float Hidden(IEnumerable<(float X, float Y, float Width, float Scale)> panels) => 2 * HallPlan.PanelThickness * panels.Min(p => p.Scale);

    static bool IsIn((float From, float To) range, float scale) => scale > range.From - 0.001f && scale < range.To + 0.001f;

    static IEnumerable<string> Pieces(HallPlan.Room room)
    {
        var supports = room.Supports ?? [];
        int places = room.CentrePieces + supports.Sum(s => s.Count * s.Holds);
        if (places < room.Pieces) yield return $"{room.Key}: {room.Pieces} pieces for {places} places";
        foreach (var support in supports.Where(s => s.Widest * s.Enlarge + Apart > s.Length / s.Holds || s.Deepest * s.Enlarge > s.Depth)) yield return $"{room.Key}: {support.Holds} pieces do not fit on one support";
        // Two supports against each side, beside the columns, but for the side of the doorway. A row in front has room for one: the sides get shorter towards the middle.
        int sides = room.Outline.Length * (room.Levels?.Heights.Length ?? 1) - 1;
        if (supports.Where((s, row) => s.Count > sides * (row == 0 ? 2 : 1)).Any()) yield return $"{room.Key}: more supports than its walls take";
    }

    static IEnumerable<string> Walk(HallPlan.Room room)
    {
        float middle = room.Inside.Depth(room.Outline.Average(c => c[0]), room.Outline.Average(c => c[1]));
        if (room.Parent != null && room.Patch != null && middle - room.Shelf - room.Centre < TwoAbreast) yield return $"{room.Key}: no room to walk around the middle";
        if (room.Patch == null && 2 * (middle - room.Shelf) < TwoAbreast) yield return $"{room.Key}: no room to walk between its walls";
        if (room.Levels is not { } levels) yield break;

        var well = new Outline(levels.Well);
        float ring = well.Corners.Min(c => room.Inside.Depth(c.X, c.Y));
        if (ring - room.Shelf < TwoAbreast) yield return $"{room.Key}: {ring - room.Shelf:0} to walk on its upper floors";
        var flights = room.Flights ?? [];
        for (int level = 1; level < levels.Heights.Length; level++)
        {
            if (levels.Heights[level] - levels.Slab - levels.Heights[level - 1] < Headroom) yield return $"{room.Key}: floor {level} is too low over the one below";
            if (!flights.Any(f => f.To == level && f.From == level - 1)) yield return $"{room.Key}: no stairs to floor {level}";
        }
        if (room.Height - levels.Heights[^1] < Headroom) yield return $"{room.Key}: the last floor touches the ceiling";
        foreach (var flight in flights)
        {
            float run = MathF.Sqrt(MathF.Pow(flight.Head[0] - flight.Foot[0], 2) + MathF.Pow(flight.Head[1] - flight.Foot[1], 2));
            if (MathF.Atan2(levels.Heights[flight.To] - levels.Heights[flight.From], run) * 180 / MathF.PI > Steepest) yield return $"{room.Key}: the stairs to floor {flight.To} are too steep";
            if (flight.Width < TwoAbreast) yield return $"{room.Key}: the stairs to floor {flight.To} are too narrow";
            if (new[] { flight.Foot, flight.Head }.Any(end => MathF.Abs(well.Depth(end[0], end[1])) > Rounding)) yield return $"{room.Key}: the stairs to floor {flight.To} do not reach the edge of the well";
        }
        foreach (var (low, high) in flights.SelectMany(l => flights.Where(h => h.From > l.From).Select(h => (l, h))))
            foreach (float t in Enumerable.Range(0, 101).Select(i => i / 100f))
            {
                float x = low.Foot[0] + (low.Head[0] - low.Foot[0]) * t, y = low.Foot[1] + (low.Head[1] - low.Foot[1]) * t, step = Rise(low, t);
                if (Along(high, x, y) is { } u && Rise(high, u) - high.Thickness - step < Headroom) { yield return $"{room.Key}: one bumps into the stairs to floor {high.To} on the way to floor {low.To}"; break; }
            }

        float Rise(HallPlan.Flight flight, float t) => levels.Heights[flight.From] + (levels.Heights[flight.To] - levels.Heights[flight.From]) * t;
    }

    /// <summary>Where a point is along a flight, from 0 to 1, when it is under or over it.</summary>
    static float? Along(HallPlan.Flight flight, float x, float y)
    {
        float dx = flight.Head[0] - flight.Foot[0], dy = flight.Head[1] - flight.Foot[1], run = MathF.Sqrt(dx * dx + dy * dy);
        float along = ((x - flight.Foot[0]) * dx + (y - flight.Foot[1]) * dy) / run, aside = MathF.Abs((x - flight.Foot[0]) * dy - (y - flight.Foot[1]) * dx) / run;
        return aside < flight.Width / 2 && along >= 0 && along <= run ? along / run : null;
    }
}
