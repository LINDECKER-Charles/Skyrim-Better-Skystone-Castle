using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The Skyshard Arcanaeum, a room of the Collection Hall behind a door that opens without loading: its map lies on a table, and scripts
/// find its entrance by number. What is left of the observatory it replaced is a refuge for the saves made inside: nothing leads there any more,
/// nothing there is of use, and the marker by which a script knows the room is still in it.</summary>
sealed class ArcanaeumChecks
{
    /// <summary>Numbers chosen in the works, among those that scripts look up. No script needs the map nor the door: the patches and these checks do.</summary>
    public const uint EntranceId = 0x0F0040, MapId = 0x0F0041, DoorId = 0x0F0042;

    /// The cell of the former observatory.
    const uint RefugeId = 0x001000;

    const string HallName = "BSC_CollectionHall", HallScript = "BSC_Hall", EntranceFunction = "Arcanaeum", RescueFunction = "LeaveObservatory";

    /// The war map of the game, CivilWarMap01.
    static readonly FormKey WarMap = FormKey.Factory("070BB9:Skyrim.esm");

    /// What a shape still shows of the lights around it: the game drops the others.
    const int MostLights = 4;

    /// The size of the map: SkyMapChecks knows how high its hills are at this one.
    const float Scale = 2.35f;

    /// How far from the middle of its map the room goes: the hall starts beyond.
    const float Around = 1000;

    /// How far from flat the map may lie, in radians.
    const float Flat = 0.001f;

    readonly PluginSet plugins;
    readonly Report report;
    readonly IReadOnlyList<IPlacedGetter> hall;

    ArcanaeumChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
        hall = InHall(plugins);
    }

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new ArcanaeumChecks(plugins, report);
        checks.CheckEntrance();
        checks.CheckMap();
        checks.CheckPieces();
        checks.CheckDoor();
        checks.CheckRefuge();
    }

    /// <summary>What our plugins place in the Collection Hall, the last one winning.</summary>
    public static IReadOnlyList<IPlacedGetter> InHall(PluginSet plugins) => Placed(plugins, plugins.Main.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == HallName)?.FormKey);

    /// <summary>The marker that BSC_Hall.Arcanaeum gives to the scripts. Null when it is no arrival marker of the Collection Hall.</summary>
    public static IPlacedObjectGetter Entrance(PluginSet plugins) =>
        plugins.Sources.LookedUpIn(HallScript, EntranceFunction) is [var id] && Find(plugins, InHall(plugins), id) is { } marker && marker.Base.FormKey == SkyTravelChecks.Heading ? marker : null;

    /// <summary>The map of the arcanaeum. Null when the Collection Hall has none.</summary>
    public static IPlacedObjectGetter Map(PluginSet plugins) => Find(plugins, InHall(plugins), MapId);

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

    /// Every piece of the room, the map first of all: lit by all the lights that should, and nothing to take that a quest is waiting for.
    void CheckPieces()
    {
        if (Map(plugins) is not { } map) return;
        var middle = Placing.ToVector(map.Placement.Position);
        var lights = hall.OfType<IPlacedObjectGetter>().Where(l => plugins.Links.TryResolve<ILightGetter>(l.Base.FormKey, out _)).ToList();
        var counted = new Lazy<HashSet<FormKey>>(CountedByQuests);
        foreach (var piece in hall.OfType<IPlacedObjectGetter>().Except(lights))
        {
            var away = Placing.ToVector(piece.Placement.Position) - middle;
            if (MathF.Abs(away.X) > Around || MathF.Abs(away.Y) > Around || !plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var shown)) continue;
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

    void CheckDoor()
    {
        if (InPlace(DoorId, "door", persistent: true) is not { } door) return;
        if (!plugins.Links.TryResolve<IDoorGetter>(door.Base.FormKey, out _)) report.Problem($"{door} is no door");
        if (door.TeleportDestination != null) report.Problem($"{door} loads another place: the arcanaeum is in the hall");
        if (door.Lock != null) report.Problem($"{door} is locked");
    }

    IPlacedObjectGetter InPlace(uint id, string what, bool persistent)
    {
        if (Find(plugins, hall, id) is not { } placed)
        {
            report.Problem($"the {what} of the arcanaeum, {id:X6}, is not in {HallName}");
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

    /// What follows something shows as soon as that does: only what is hidden on its own account stays so.
    static bool MayShow(IPlacedGetter placed) => !ThemeContext.IsHidden(placed) || placed.EnableParent != null;

    /// People, doors, and whatever has a name: the game offers to use them.
    bool IsUsable(IPlacedGetter placed) =>
        placed is not IPlacedObjectGetter piece
        || plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var shown) && (shown is IDoorGetter || shown is INamedGetter named && !string.IsNullOrWhiteSpace(named.Name));
}
