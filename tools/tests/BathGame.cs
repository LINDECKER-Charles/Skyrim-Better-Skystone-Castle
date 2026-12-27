using CastleWorks;

namespace CastleTests;

/// <summary>The game around the scripts of the two baths: the boxes that people walk into, the spells that undress them, the clothes of the player, and the clock. A door takes someone from cell to
/// cell and tells no box, as in the game.</summary>
sealed class BathGame : Papyrus.IHost
{
    /// <summary>Diziet's mod: not installed, installed with its trigger over the bath of the Company Hall, or with that trigger off, as our patch leaves it in a save.</summary>
    public enum Other { Absent, Live, Off }

    public const string Hall = "Company Hall", Dining = "Dining Hall", Road = "road";

    /// Under the water of each bath, and the floor beside it: the heights of the layouts.
    public const double HallPool = -424, HallFloor = -300, DiningPool = -440, DiningFloor = -256;

    public sealed class Person(string name)
    {
        public string Name => name;
        public string Cell { get; set; } = Road;
        public double Z { get; set; }
        public bool InWater { get; set; }
        public bool Fights { get; set; }

        /// <summary>How many times each spell undressed them, and whether it still does.</summary>
        public int ByCastle { get; set; }
        public int ByOther { get; set; }
        public bool NakedByCastle { get; set; }
        public bool NakedByOther { get; set; }
        public bool IsDressed => !NakedByCastle && !NakedByOther;
        public override string ToString() => Name;
    }

    sealed record Thing(string Name, string Cell = null, double Z = 0, bool Off = false);

    sealed record Piece(string Name, int Slot, int Id);

    sealed record List(object[] Items);

    readonly Other other;
    readonly Papyrus.Instance bather, people, hallWater, diningWater;
    readonly Thing spell = new("CastleSpell"), effect = new("CastleEffect"), otherSpell = new("OtherSpell"), otherEffect = new("OtherEffect"), playerEffect = new("PlayerEffect"),
        castle = new("Castle"), race = new("Race"), wanted = new("Switch"), trigger, surface, hallPool = new("Pool", Hall, -320), diningPool = new("Pool", Dining, -260);
    readonly List<Person> crowd = [];
    readonly List<Piece> worn = [new("Cuirass", 0x4, 11), new("Gauntlets", 0x8, 12), new("Boots", 0x80, 13)], held;
    readonly Dictionary<Papyrus.Instance, double> clock = new(ReferenceEqualityComparer.Instance);
    double now;

    public BathGame(Other other = Other.Absent)
    {
        this.other = other;
        held = [.. worn];
        trigger = new("OtherTrigger", Hall, -363, Off: other == Other.Off);
        surface = new("BSC_PoolSurface", Hall, -330);
        bather = New("BSC_Bather", states: true);
        // What a save of any version has: it knows one bath only.
        (bather["BathCell"], bather["Surface"], bather["Brim"]) = (Dining, -270.0, -264.0);
        people = New("BSC_BathPeople");
        (people["Pools"], people["CastleSpell"], people["CastleEffect"], people["Castle"]) = (new List([diningPool, hallPool]), spell, effect, castle);
        (hallWater, diningWater) = (New("BSC_BathWater"), New("BSC_BathWater"));
        (hallWater["Bath"], hallWater["Undressing"], diningWater["Bath"]) = (new Thing("Towel"), spell, new Thing("Towel"));
        Player = Someone("Player");
    }

    public Person Player { get; }
    public bool Wanted { get; set; } = true;
    public int Rests { get; private set; }

    /// <summary>What the player has on.</summary>
    public IEnumerable<string> Worn => worn.Select(p => p.Name).Order(StringComparer.Ordinal);

    static Papyrus.Instance Read(string script, Papyrus.IHost host, bool states) => new([File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"))], host, states);

    Papyrus.Instance New(string script, bool states = false) => Read(script, this, states);

    public Person Someone(string name)
    {
        var who = new Person(name);
        crowd.Add(who);
        return who;
    }

    /// <summary>On foot, within a room: the boxes see it.</summary>
    public void Walk(Person who, double z)
    {
        who.Z = z;
        bool wet = who.Cell == Hall && z < -330 || who.Cell == Dining && z < -270;
        if (wet == who.InWater) return;
        who.InWater = wet;
        Tell(who, wet);
    }

    /// <summary>By a door, a spell or the map: nothing sees them leave, and the boxes of the other side see them come.</summary>
    public void Take(Person who, string cell, double z)
    {
        (who.Cell, who.InWater) = (cell, false);
        if (who == Player && cell != Road) (cell == Hall ? hallWater : diningWater).Call("OnCellAttach");
        Walk(who, z);
    }

    /// <summary>In rooms where the player is not: no box is there to see it.</summary>
    public static void Wander(Person who, string cell, double z) => (who.Cell, who.Z, who.InWater) = (cell, z, false);

    void Tell(Person who, bool comes)
    {
        var water = who.Cell == Hall ? hallWater : diningWater;
        water.Call(comes ? "OnTriggerEnter" : "OnTriggerLeave", who);
        if (who == Player) return;
        // The triggers of the castle in the Dining Hall, and of the other mod in the Company Hall.
        if (who.Cell == Dining) Undress(who, comes, byCastle: true);
        else if (other == Other.Live) Undress(who, comes, byCastle: false);
    }

    static void Undress(Person who, bool comes, bool byCastle)
    {
        if (byCastle) (who.NakedByCastle, who.ByCastle) = (comes, who.ByCastle + (comes ? 1 : 0));
        else (who.NakedByOther, who.ByOther) = (comes, who.ByOther + (comes ? 1 : 0));
    }

    /// <summary>The updates that the scripts asked for, in their order.</summary>
    public void Wait(double seconds)
    {
        double end = now + seconds;
        while (clock.Count > 0 && clock.MinBy(c => c.Value) is var next && next.Value <= end)
        {
            clock.Remove(next.Key);
            now = next.Value;
            next.Key.Call("OnUpdate");
        }
        now = end;
    }

    public object Cast(object value, string type) => type.ToLowerInvariant() switch
    {
        "actor" => value as Person,
        "armor" => value as Piece,
        _ => value,
    };

    public object Call(object target, string function, object[] arguments)
    {
        switch (target, function)
        {
            case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
            case (Papyrus.Library { Name: "Game" }, "IsPluginInstalled"): return other != Other.Absent;
            case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return Form((int)arguments[0], (string)arguments[1]);
            case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return "ours";
            case (Papyrus.Library { Name: "BSC_Bather" }, _): return bather.Call(function, arguments);
            case (Papyrus.Library { Name: "BSC_BathPeople" }, _): return people.Call(function, arguments);
            case (Papyrus.Instance, "IsRunning"): return true;
            case (Papyrus.Instance, "GetAlias"): return people;
            case (Papyrus.Instance, "GetOwningQuest"): return bather;
            case (Papyrus.Instance script, "RegisterForSingleUpdate"): clock[script] = now + Convert.ToDouble(arguments[0]); return null;
            case (Thing { Name: "Towel" }, "Enter"): Rests++; return null;
            case (Thing { Name: "Switch" }, "GetValueInt"): return Wanted ? 1 : 0;
            case (Thing { Name: "Race" }, "HasKeywordString"): return true;
            case (Thing { Name: "CastleSpell" }, "Cast"): Undress((Person)arguments[1], true, byCastle: true); return null;
            case (Thing thing, "IsDisabled"): return thing.Off;
            case (Thing thing, "GetParentCell"): return thing.Cell;
            case (Thing thing, "GetPositionZ"): return thing.Z;
            case (List list, "GetSize"): return list.Items.Length;
            case (List list, "GetAt"): return list.Items[(int)arguments[0]];
            case (string cell, "GetNumRefs"): return (int)arguments[0] == 62 ? crowd.Count(p => p.Cell == cell) : 0;
            case (string cell, "GetNthRef"): return crowd.Where(p => p.Cell == cell).ElementAt((int)arguments[0]);
            case (Piece piece, "GetName"): return piece.Name;
            case (Piece piece, "GetSlotMask"): return piece.Slot;
            case (Piece, "IsPlayable"): return true;
            case (Piece, "HasKeywordString" or "IsShield"): return false;
            case (Person who, _): return Ask(who, function, arguments);
            default: throw new NotSupportedException($"{target}.{function}");
        }
    }

    object Form(int id, string plugin) => (plugin, id) switch
    {
        ("ours", (int)BathWriter.QuestId) => bather,
        ("ours", (int)BathWriter.SwitchId) => wanted,
        ("ours", (int)BathWriter.SurfaceId) => surface,
        ("dz_skystone.esp", 0xC06) => trigger,
        ("dz_undress_common.esp", 0x801) => otherSpell,
        ("dz_undress_common.esp", 0x800) => otherEffect,
        ("dz_undress_common.esp", 0x817) => playerEffect,
        ("dz_undress_common.esp", 0x821) => new List([]),
        _ => throw new NotSupportedException($"{id:X6} of {plugin}"),
    };

    object Ask(Person who, string function, object[] arguments)
    {
        switch (function)
        {
            case "GetParentCell": return who.Cell;
            case "GetPositionZ": return who.Z;
            case "GetWorldSpace": return null;
            case "GetDistance": return who.InWater ? 200.0 : 900.0;
            case "GetRace": return race;
            case "IsInCombat": return who.Fights;
            case "IsInLocation": return true;
            case "Is3DLoaded": return who.Cell == Player.Cell;
            case "IsDead": return false;
            case "GetActorValueMax" or "GetBaseActorValue" or "GetActorValue": return 100.0;
            case "HasMagicEffect": return arguments[0] == effect ? who.NakedByCastle : arguments[0] == otherEffect && who.NakedByOther;
            case "DispelSpell":
                if (arguments[0] == spell) who.NakedByCastle = false;
                else who.NakedByOther = false;
                return null;
            case "GetWornForm": return worn.FirstOrDefault(p => (p.Slot & (int)arguments[0]) != 0);
            case "GetWornItemId": return worn.First(p => (p.Slot & (int)arguments[0]) != 0).Id;
            case "GetItemCount": return held.Contains((Piece)arguments[0]) ? 1 : 0;
            case "UnequipItemEx": worn.Remove((Piece)arguments[0]); return null;
            case "EquipItemById" or "EquipItemEx": worn.Add((Piece)arguments[0]); return null;
            default: throw new NotSupportedException($"{who}.{function}");
        }
    }
}
