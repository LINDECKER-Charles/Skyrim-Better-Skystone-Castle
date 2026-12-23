using System.Numerics;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The Skyshard Arcanaeum, the middle of the Great Library: its map lies on a table, and scripts find its entrance by number. It took the place of
/// two former rooms. The observatory is a refuge for the saves made inside: nothing leads there any more, nothing there is of use, and the marker by
/// which a script knows the room is still in it. The room at the north end of the Collection Hall is empty, and a script takes out whoever saved there.</summary>
sealed class ArcanaeumChecks
{
    /// <summary>Numbers chosen in the works, among those that scripts look up. No script needs the map: the patches and these checks do.</summary>
    public const uint EntranceId = 0x0F0060, MapId = 0x0F0061;

    /// <summary>What stood in the Collection Hall north of the first and west of the second was the arcanaeum that it held until 2026-12-23. BSC_Hall.LeaveFormerArcanaeum has the same numbers.</summary>
    public const float FormerLine = 13056, FormerSide = 10240;

    /// BSC_HallEntrance, by which that script knows the hall.
    const uint HallEntranceId = 0x00095F;

    /// The cell of the former observatory.
    const uint RefugeId = 0x001000;

    const string RoomName = "BSC_GreatLibrary", HallName = "BSC_CollectionHall", HallScript = "BSC_Hall", EntranceFunction = "Arcanaeum", RescueFunction = "LeaveObservatory", FormerFunction = "LeaveFormerArcanaeum";

    /// The war map of the game, CivilWarMap01.
    static readonly FormKey WarMap = FormKey.Factory("070BB9:Skyrim.esm");

    /// What a shape still shows of the lights around it: the game drops the others.
    public const int MostLights = 7;

    /// The size of the map: SkyMapChecks knows how high its hills are at this one.
    const float Scale = 2.35f;

    /// The floors of the library: the well, the hall and the two galleries. How far from one a floor still is that storey, and the least of it that people must reach.
    static readonly float[] Storeys = [-48, 0, 352, 744];
    const float StoreyMargin = 4, LeastStorey = 100_000;

    /// How far from flat the map may lie, in radians.
    const float Flat = 0.001f;

    readonly PluginSet plugins;
    readonly Report report;
    readonly IReadOnlyList<IPlacedGetter> room;

    ArcanaeumChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
        room = InRoom(plugins);
    }

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new ArcanaeumChecks(plugins, report);
        checks.CheckEntrance();
        checks.CheckMap();
        checks.CheckPieces();
        checks.CheckWayOut();
        checks.CheckStoreys();
        checks.CheckRefuge();
        checks.CheckFormer();
    }

    /// <summary>What our plugins place in the Great Library, the last one winning.</summary>
    public static IReadOnlyList<IPlacedGetter> InRoom(PluginSet plugins) => Placed(plugins, CellOf(plugins, RoomName));

    static FormKey? CellOf(PluginSet plugins, string name) => plugins.Main.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == name)?.FormKey;

    /// <summary>The marker that BSC_Hall.Arcanaeum gives to the scripts. Null when it is no arrival marker of the Great Library.</summary>
    public static IPlacedObjectGetter Entrance(PluginSet plugins) =>
        plugins.Sources.LookedUpIn(HallScript, EntranceFunction) is [var id] && Find(plugins, InRoom(plugins), id) is { } marker && marker.Base.FormKey == SkyTravelChecks.Heading ? marker : null;

    /// <summary>The map of the arcanaeum. Null when the Great Library has none.</summary>
    public static IPlacedObjectGetter Map(PluginSet plugins) => Find(plugins, InRoom(plugins), MapId);

    static IReadOnlyList<IPlacedGetter> Placed(PluginSet plugins, FormKey? cell) =>
        plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey == cell))
            .SelectMany(c => c.Persistent.Concat(c.Temporary)).GroupBy(r => r.FormKey).Select(g => g.Last()).ToList();

    static IPlacedObjectGetter Find(PluginSet plugins, IEnumerable<IPlacedGetter> room, uint id) =>
        room.OfType<IPlacedObjectGetter>().FirstOrDefault(r => r.FormKey == new FormKey(plugins.Main.ModKey, id));

    // ---- The room

    void CheckEntrance()
    {
        if (plugins.Sources.LookedUpIn(HallScript, EntranceFunction) is not [EntranceId]) report.Problem($"{HallScript}.{EntranceFunction} does not look for {EntranceId:X6}, the entrance of the arcanaeum");
        if (InPlace(EntranceId, "entrance", persistent: true) is { } entrance && entrance.Base.FormKey != SkyTravelChecks.Heading) report.Problem($"{entrance} is no arrival marker: nothing tells which way to look");
    }

    void CheckMap()
    {
        if (InPlace(MapId, "map", persistent: false) is not { } map) return;
        if (map.Base.FormKey != WarMap) report.Problem($"{map} does not show the war map of the game, {WarMap}");
        if (Math.Abs((map.Scale ?? 1) - Scale) > 0.001f) report.Problem(FormattableString.Invariant($"{map} is shown at scale {map.Scale ?? 1}, not {Scale}"));
        if (Math.Abs(map.Placement.Rotation.X) > Flat || Math.Abs(map.Placement.Rotation.Y) > Flat) report.Problem($"{map} does not lie flat: what stands on it would lean");
    }

    /// Every piece of the library, the map first of all: lit by all the lights that should, and nothing to take that a quest is waiting for.
    void CheckPieces()
    {
        var lights = room.OfType<IPlacedObjectGetter>().Where(l => plugins.Links.TryResolve<ILightGetter>(l.Base.FormKey, out _)).ToList();
        var counted = new Lazy<HashSet<FormKey>>(CountedByQuests);
        foreach (var piece in room.OfType<IPlacedObjectGetter>().Except(lights))
        {
            if (!plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var shown)) continue;
            if (shown is IModeledGetter { Model: not null } && Placing.Bounds(plugins.Links, piece) is var (low, high) && lights.Count(l => Reaches(l, low, high)) is var reaching and > MostLights)
                report.Problem($"{piece} is reached by {reaching} lights, more than {MostLights}: the game drops the others");
            if (shown is IItemGetter && counted.Value.Contains(shown.FormKey)) report.Problem($"{piece} can be taken, and a quest counts how many the player holds: {shown}");
        }
    }

    /// What the quests of the game and their dialogues look for on someone: one more of it can close the way to the reward.
    HashSet<FormKey> CountedByQuests() =>
        plugins.Masters.SelectMany(m => m.EnumerateMajorRecords<IQuestGetter>().SelectMany(ConditionsOf).Concat(m.EnumerateMajorRecords<IDialogResponsesGetter>().SelectMany(r => r.Conditions)))
            .Select(c => c.Data).OfType<IGetItemCountConditionDataGetter>().Select(c => c.ItemOrList.Link.FormKey).ToHashSet();

    static IEnumerable<IConditionGetter> ConditionsOf(IQuestGetter quest) =>
        quest.DialogConditions.Concat(quest.EventConditions).Concat(quest.Stages.SelectMany(s => s.LogEntries).SelectMany(l => l.Conditions))
            .Concat(quest.Objectives.SelectMany(o => o.Targets).SelectMany(t => t.Conditions)).Concat(quest.Aliases.SelectMany(a => a.Conditions));

    /// The journeys bring people here who never built the library, and whoever bought it: the door out is never closed.
    void CheckWayOut()
    {
        var doors = room.OfType<IPlacedObjectGetter>().Where(r => r.TeleportDestination != null).ToList();
        if (doors.Count == 0) report.Problem($"no door leads out of {RoomName}: a star brings the player there");
        foreach (var door in doors)
        {
            if (door.Lock != null) report.Problem($"{door} is locked: a star may bring the player behind it");
            if (ThemeContext.IsHidden(door) || door.EnableParent != null) report.Problem($"{door} must show from the start and follow nothing: a star may bring the player behind it");
        }
    }

    /// The navigation mesh only holds what the door leads to: a gap at the top of a stair leaves a whole gallery out of it without a word.
    void CheckStoreys()
    {
        var meshes = plugins.Main.EnumerateMajorRecords<ICellGetter>().Where(c => c.EditorID == RoomName).SelectMany(c => c.NavigationMeshes).Where(m => m.Data?.DoorTriangles.Count > 0).ToList();
        if (meshes.Count == 0) return; // Not written yet: tools/navmesh.ps1 -Check tells.
        foreach (float storey in Storeys)
            if (meshes.Sum(m => AreaAt(m.Data, storey)) < LeastStorey) report.Problem(FormattableString.Invariant($"people cannot walk from the door of {RoomName} to its floor at {storey}: something breaks the way up"));
    }

    static float AreaAt(INavigationMeshDataGetter mesh, float height) =>
        mesh.Triangles.Select(t => new[] { t.Vertices.X, t.Vertices.Y, t.Vertices.Z }.Select(v => Placing.ToVector(mesh.Vertices[v])).ToArray())
            .Where(c => c.All(p => Math.Abs(p.Z - height) <= StoreyMargin)).Sum(c => Vector3.Cross(c[1] - c[0], c[2] - c[0]).Length() / 2);

    IPlacedObjectGetter InPlace(uint id, string what, bool persistent)
    {
        if (Find(plugins, room, id) is not { } placed)
        {
            report.Problem($"the {what} of the arcanaeum, {id:X6}, is not in {RoomName}");
            return null;
        }
        if (ThemeContext.IsHidden(placed) || placed.EnableParent != null) report.Problem($"{placed} must show from the start and follow nothing: the arcanaeum is always open");
        if (persistent && (placed.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0) report.Problem($"{placed}, the {what} of the arcanaeum, must be persistent");
        return placed;
    }

    /// A reference that has a radius of its own adds it to the one of its light.
    bool Reaches(IPlacedObjectGetter light, Vector3 low, Vector3 high)
    {
        if (!plugins.Links.TryResolve<ILightGetter>(light.Base.FormKey, out var shone)) return false;
        var at = Placing.ToVector(light.Placement.Position);
        return Vector3.Distance(at, Vector3.Clamp(at, low, high)) <= shone.Radius + (light.Radius ?? 0);
    }

    // ---- The refuge

    void CheckRefuge()
    {
        var refuge = Placed(plugins, new FormKey(plugins.Main.ModKey, RefugeId));
        if (plugins.Sources.LookedUpIn(HallScript, RescueFunction) is not [var id] || Find(plugins, refuge, id) is not { } marker || (marker.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0)
            report.Problem($"{HallScript}.{RescueFunction} does not look for a persistent marker of the cell {RefugeId:X6}: a save made in the observatory would keep the player there");

        var inside = refuge.Select(r => r.FormKey).ToHashSet();
        foreach (var door in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(r => r.TeleportDestination != null))
            if (inside.Contains(door.FormKey) || inside.Contains(door.TeleportDestination.Door.FormKey)) report.Problem($"{door} still opens on the former observatory, {RefugeId:X6}");
        foreach (var placed in refuge.Where(r => MayShow(r) && IsUsable(r))) report.Problem($"{placed} can be used in the former observatory, where nothing is left to do");
    }

    // ---- The room of the hall

    static bool IsInFormerRoom(IPlacedGetter placed) =>
        placed switch { IPlacedObjectGetter piece => piece.Placement?.Position, IPlacedNpcGetter person => person.Placement?.Position, _ => null } is { } at && at.Y >= FormerLine && at.X <= FormerSide;

    /// The hall as a save knows it: whoever saved in its north room is now in the void, and only a place that nobody else can be in tells.
    void CheckFormer()
    {
        var former = Placed(plugins, CellOf(plugins, HallName));
        foreach (var placed in former.Where(p => MayShow(p) && IsInFormerRoom(p)))
            report.Problem($"{placed} stands in the corner of {HallName} where the former arcanaeum was: {HallScript}.{FormerFunction} would take whoever saved there to the library");
        if (plugins.Sources.LookedUpIn(HallScript, FormerFunction) is not [HallEntranceId] || Find(plugins, former, HallEntranceId) == null)
            report.Problem($"{HallScript}.{FormerFunction} does not know the hall by {HallEntranceId:X6}, a marker of {HallName}: a save made in the former arcanaeum would leave the player in the void");
        CheckBookcases(former);
    }

    /// The player could store things in the bookcases of the former room: they stay, out of sight, for one of the library to empty.
    void CheckBookcases(IReadOnlyList<IPlacedGetter> hall)
    {
        var list = plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == ArcanaeumWriter.RetiredName);
        var listed = list?.Items.Select(i => i.FormKey).ToHashSet() ?? [];
        var there = hall.OfType<IPlacedObjectGetter>().Where(p => ThemeContext.IsHidden(p) && IsInFormerRoom(p) && plugins.Links.TryResolve<IContainerGetter>(p.Base.FormKey, out _)).ToList();
        foreach (var bookcase in there.Where(b => !listed.Contains(b.FormKey))) report.Problem($"{bookcase} was a bookcase of the former arcanaeum and {ArcanaeumWriter.RetiredName} does not list it: what the player left there is lost");
        foreach (var key in listed.Where(k => there.All(b => b.FormKey != k || (b.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0))) report.Problem($"{ArcanaeumWriter.RetiredName} lists {key}, which is not a persistent bookcase of the former arcanaeum, out of sight");
        var script = Find(plugins, room, ArcanaeumWriter.MoveId)?.VirtualMachineAdapter?.Scripts.SingleOrDefault(s => s.Name == ArcanaeumWriter.MoveScript);
        if (script == null || !plugins.Sources.LookedUpBy(ArcanaeumWriter.MoveScript).Contains(ArcanaeumWriter.MoveId)
            || !script.Properties.OfType<IScriptObjectPropertyGetter>().Any(p => p.Name == "Retired" && list != null && p.Object.FormKey == list.FormKey))
            report.Problem($"no bookcase of {RoomName} is where {ArcanaeumWriter.MoveScript} looks for it with {ArcanaeumWriter.RetiredName}: what the player left in the former arcanaeum stays there");
    }

    /// What follows something shows as soon as that does: only what is hidden on its own account stays so.
    static bool MayShow(IPlacedGetter placed) => !ThemeContext.IsHidden(placed) || placed.EnableParent != null;

    /// People, doors, and whatever has a name: the game offers to use them.
    bool IsUsable(IPlacedGetter placed) =>
        placed is not IPlacedObjectGetter piece
        || plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var shown) && (shown is IDoorGetter || shown is INamedGetter named && !string.IsNullOrWhiteSpace(named.Name));
}
