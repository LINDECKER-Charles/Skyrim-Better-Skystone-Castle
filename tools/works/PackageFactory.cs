using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>AI packages built on the vanilla templates, laid out like the packages the Creation Kit writes.</summary>
static class PackageFactory
{
    /// <summary>Templates of the game that every stay and every night are made from.</summary>
    public static readonly FormKey SandboxTemplate = FormKey.Factory("01C254:Skyrim.esm");
    public static readonly FormKey SleepTemplate = FormKey.Factory("019717:Skyrim.esm");
    public static readonly FormKey PatrolTemplate = FormKey.Factory("017723:Skyrim.esm");
    public static readonly FormKey TravelTemplate = FormKey.Factory("016FAA:Skyrim.esm");

    /// Greets, chats and reacts to the world. Raw value of the vanilla packages, one of its bits has no name in Mutagen.
    const Package.InterruptFlag Sociable = (Package.InterruptFlag)0xFEFF;

    /// Number used by the vanilla template. Mutagen names it otherwise (TouchActorEffects).
    const TargetObjectType Beds = (TargetObjectType)26;

    /// <summary>What an actor may do while it sandboxes.</summary>
    /// <param name="Wander">Walks about the whole area instead of keeping to its furniture and idle markers.</param>
    /// <param name="Energy">0 to 100: how often it moves on to something else.</param>
    public sealed record Habits(bool Eat = true, bool Sleep = true, bool Talk = true, bool IdleMarkers = true, bool Sit = true,
        bool SpecialFurniture = true, bool Wander = false, float Energy = 50);

    /// <summary>Lives in an area: sits, eats, chats, uses the furniture and the idle markers.</summary>
    public static Package Sandbox(FormKey key, string editorId, LocationTargetRadius area, Schedule schedule = null, Habits habits = null,
        params Condition[] conditions)
    {
        habits ??= new Habits();
        return Create(key, editorId, SandboxTemplate, 10, 0x0A, schedule, conditions, new()
        {
            [0] = At(area),
            [14] = Is(false), // unlock on arrival
            [1] = Is(habits.Eat),
            [3] = Is(habits.Sleep),
            [4] = Is(habits.Talk),
            [5] = Is(habits.IdleMarkers),
            [6] = Is(habits.Sit),
            [31] = Is(habits.SpecialFurniture),
            [7] = Is(habits.Wander),
            [25] = Is(false), // preferred path only
            [27] = Is(false), // ride a horse
            [29] = Number(habits.Energy),
        });
    }

    /// <summary>Sleeps in a free bed of the area. The bed must belong to a faction of the actor: without an owner of its own, it takes the one of its cell.</summary>
    public static Package Sleep(FormKey key, string editorId, LocationTargetRadius area, Schedule schedule, params Condition[] conditions) =>
        Create(key, editorId, SleepTemplate, 6, 0x1B, schedule, conditions, new()
        {
            [0] = At(area),
            [1] = new PackageDataTarget(new PackageTargetObjectType { Type = Beds }) { Type = PackageDataTarget.Types.Target },
            [15] = Is(false), // lock the doors
            [13] = Is(false), // warn before locking
            [11] = Is(false), // ride a horse
            [2] = new PackageDataObjectList { Data = 0 }, // bed found
            [8] = Is(false),
            [17] = Is(false), // eat
            [18] = Is(true), // sleep
            [19] = Is(true), // talk
            [20] = Is(true), // idle markers
            [21] = Is(true), // sit
            [25] = Is(true), // special furniture
            [22] = Is(true), // wander, when there is no bed
            [26] = Number(300), // shortest walk
            [6] = Is(false), // preferred path only
            [24] = Number(50), // energy
        });

    /// <summary>Walks from one marker to the next, along the links without a keyword that join them, and stops at each for as long as its patrol data say. Starts
    /// with the nearest one, and goes round again.</summary>
    /// <param name="first">A marker of the way. All of them must be persistent.</param>
    /// <param name="near">How near a marker the actor has to come.</param>
    public static Package Patrol(FormKey key, string editorId, FormKey first, float near, Schedule schedule = null, params Condition[] conditions)
    {
        var start = new PackageTargetSpecificReference();
        start.Reference.SetTo(first);
        return Create(key, editorId, PatrolTemplate, 3, 0x09, schedule, conditions, new()
        {
            [0] = new PackageDataTarget(start) { Type = PackageDataTarget.Types.SingleRef },
            [1] = Number(near),
            [2] = Is(true), // go round again
            [4] = Is(true), // start at the nearest
            [6] = Is(false), // ride a horse
            [8] = Is(false), // static pathing
        });
    }

    /// <summary>Goes to a place and stands there, turned as its marker is: what the game calls to stay put.</summary>
    public static Package Stay(FormKey key, string editorId, LocationTargetRadius place, Schedule schedule = null, params Condition[] conditions) =>
        Create(key, editorId, TravelTemplate, 3, 0x05, schedule, conditions, new()
        {
            [0] = At(place),
            [2] = Is(false), // ride a horse
            [4] = Is(false), // preferred path only
        });

    /// <param name="version">Version of the inputs of the template.</param>
    /// <param name="marker">Byte that closes the inputs, as in the vanilla packages of the template.</param>
    static Package Create(FormKey key, string editorId, FormKey template, int version, byte marker, Schedule schedule,
        Condition[] conditions, Dictionary<sbyte, APackageData> inputs)
    {
        schedule ??= Schedule.Always;
        var package = new Package(key, SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId,
            Type = Package.Types.Package,
            PreferredSpeed = Package.Speed.Run, // read only with the flag of the same name: the actor walks
            InterruptFlags = Sociable,
            ScheduleMonth = -1,
            ScheduleDayOfWeek = Package.DayOfWeek.Any,
            ScheduleHour = schedule.Hour,
            ScheduleMinute = -1,
            ScheduleDurationInMinutes = schedule.Minutes,
            DataInputVersion = version,
            XnamMarker = new[] { marker },
            OnBegin = NoEvent(),
            OnEnd = NoEvent(),
            OnChange = NoEvent(),
        };
        package.PackageTemplate.SetTo(template);
        package.Conditions.AddRange(conditions);
        foreach (var (index, input) in inputs) package.Data.Add(index, input);
        return package;
    }

    static PackageDataLocation At(LocationTargetRadius location) => new() { Location = location };

    static PackageDataBool Is(bool value) => new() { Data = value };

    static PackageDataFloat Number(float value) => new() { Data = value };

    static PackageEvent NoEvent()
    {
        var none = new PackageEvent();
        none.Topics.Add(new TopicReference());
        return none;
    }
}

/// <summary>Hours at which a package runs. A window may go past midnight.</summary>
sealed record Schedule
{
    public static readonly Schedule Always = new(-1, 0);

    public sbyte Hour { get; }
    public int Minutes { get; }

    Schedule(sbyte hour, int minutes)
    {
        Hour = hour;
        Minutes = minutes;
    }

    /// <summary>From one hour to the other: 22 to 6 lasts eight hours.</summary>
    public static Schedule Between(int from, int to)
    {
        if (from is < 0 or > 23 || to is < 0 or > 24 || from == to) throw new ArgumentOutOfRangeException(nameof(to), $"{from} to {to}");
        return new((sbyte)from, ((to - from + 24) % 24 is var hours and > 0 ? hours : 24) * 60);
    }
}

/// <summary>Places a package sends an actor to. The references must be persistent.</summary>
static class PackageArea
{
    /// <param name="reference">Marker, piece of furniture...</param>
    public static LocationTargetRadius Near(FormKey reference, uint radius)
    {
        var target = new LocationTarget();
        target.Link.SetTo(reference);
        return new() { Target = target, Radius = radius };
    }

    /// <summary>Where the actor stands in the plugin.</summary>
    public static LocationTargetRadius NearEditorLocation(uint radius) => new()
    {
        Target = new LocationFallback { Type = LocationTargetRadius.LocationType.NearEditorLocation }, Radius = radius,
    };
}

/// <summary>Conditions of a package. All must hold.</summary>
static class PackageCondition
{
    static readonly FormKey PlayerRef = FormKey.Factory("000014:Skyrim.esm");

    public static Condition GlobalIs(FormKey global, float value)
    {
        var data = new GetGlobalValueConditionData { RunOnTypeIndex = -1 };
        data.Global.Link.SetTo(global);
        return Equal(data, value);
    }

    /// <summary>Whoever travels with the player does nothing else. The factions of the followers do not tell: some mods leave them there once they part ways.</summary>
    public static Condition NotFollowing() => Equal(new GetPlayerTeammateConditionData { RunOnTypeIndex = -1 }, 0);

    /// <summary>The player is in a cell. Run on the player, it does not depend on where the actor of the package is.</summary>
    public static Condition PlayerIn(FormKey cell)
    {
        var data = new GetInCellConditionData { RunOnType = Condition.RunOnType.Reference, RunOnTypeIndex = -1 };
        data.Reference.SetTo(PlayerRef);
        data.Cell.Link.SetTo(cell);
        return Equal(data, 1);
    }

    /// <summary>They were told to wait for the player: the mark that every follower system reads, and that none removes from someone else's follower.</summary>
    public static Condition Waiting() => Equal(new GetActorValueConditionData { RunOnTypeIndex = -1, ActorValue = ActorValue.WaitingForPlayer }, 1);

    /// <summary>One of them is enough.</summary>
    public static Condition[] Any(IEnumerable<Condition> choices)
    {
        var all = choices.ToArray();
        foreach (var one in all[..^1]) one.Flags |= Condition.Flag.OR;
        return all;
    }

    /// <summary>One of the two is enough.</summary>
    public static Condition[] Either(Condition one, Condition other)
    {
        one.Flags |= Condition.Flag.OR;
        return [one, other];
    }

    static ConditionFloat Equal(ConditionData data, float value) => new() { CompareOperator = CompareOperator.EqualTo, ComparisonValue = value, Data = data };
}
