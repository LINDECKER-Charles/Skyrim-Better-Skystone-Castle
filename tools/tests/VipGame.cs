using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>The game around the scripts of the VIP Quarters: the followers of the game or of Nether's Follower Framework, the beds, and what the player knows. How the framework
/// dismisses is told from its behaviour (docs/mods/nethers-follower-framework.md): it lets go of whoever is in the alias of the one the player talks to.</summary>
sealed class VipGame : Papyrus.IHost
{
    public const int Beds = 20;
    public const string SpellName = "The aimed spell";

    const string Framework = "nwsFollowerFramework.esp", Dracula = "DraculasCastle.esp";

    public sealed class Person(string name)
    {
        public string Name { get; } = name;
        public string Place { get; set; } = "road";
        public int Rank { get; set; }
        public bool Teammate, Dead, Commanded, Child, Animal, Candidate, Resident, Imported;

        /// <summary>Told to wait for the player: the mark that every follower system reads.</summary>
        public int Waits;

        /// <summary>Priority of the quest of another mod that makes them follow whatever they are, as Leo Belmont's did: 0 for none.</summary>
        public int CalledBy;

        /// <summary>Near the player.</summary>
        public bool Near => Place == "road";
        public List<object> Spells { get; } = [];
        public object[] Hands { get; } = [null, null];
        public override string ToString() => Name;
    }

    public sealed class Slot(string name)
    {
        public string Name { get; set; } = name;
        public Person Who { get; set; }
    }

    sealed record Thing(string Name);

    sealed record Bought(bool Owned);

    sealed class Setting(int value) { public int Value { get; set; } = value; }

    readonly bool framework;
    readonly Slot[] beds = [.. Enumerable.Range(0, Beds + 1).Select(i => new Slot("Vip" + i))];
    readonly Slot speaker = new("followerSpeaker"), first = new("Follower"), animal = new("Animal");
    readonly List<Person> slots = [];
    readonly Slot[] holds = [.. Enumerable.Range(0, Beds).Select(i => new Slot("Held" + i))];
    readonly Slot leo = new("Leo"), serana = new("ResponsiveNPC");
    readonly Setting recruited = new(1);
    readonly Thing hunt = new("Leo's quest"), keeper = new("Hold"), held = new("Held"), night = new("Night"), follow = new("Follow");
    readonly Papyrus.Instance mind, works, household;
    readonly List<object> staff = [];
    readonly Thing controller = new("Controller"), candidates = new("Candidates"), residents = new("Residents"), animals = new("ActorTypeAnimal");
    readonly Papyrus.Instance section, aiming, sending, following;
    readonly Dictionary<string, Papyrus.Instance> libraries = [];
    Person inFront;
    Bought owned;

    public VipGame(bool framework = false, bool owned = true)
    {
        (this.framework, this.owned) = (framework, new(owned));
        Quarters = New("BSC_VipQuarters");
        following = new("ReferenceAlias Property pFollowerAlias Auto\nReferenceAlias Property pAnimalAlias Auto", this);
        (following["pFollowerAlias"], following["pAnimalAlias"]) = (first, animal);
        Quarters["Spots"] = Enumerable.Range(0, Beds).Select(i => new Thing("bed " + i)).ToArray<object>();
        Quarters["Plaques"] = Enumerable.Range(0, Beds).Select(i => new Thing("Plaque")).ToArray<object>();
        Quarters["Nights"] = Enumerable.Repeat(night, Beds).ToArray<object>();
        (Quarters["Stay"], Quarters["Room"], Quarters["Sending"]) = (new Thing("Stay"), new Thing("Room"), Power);
        (Quarters["FollowerQuest"], Quarters["Candidates"], Quarters["Residents"]) = (following, candidates, residents);
        foreach (string answer in new[] { "Sent", "Refused", "Resident", "Full", "Everyone", "Nobody" }) Quarters[answer + "Message"] = new Thing(answer);
        section = new([.. new[] { "BSC_VipSection" }.Select(Source), "Function Owns()\nEndFunction"], this);
        section["House"] = Quarters;
        (aiming, sending) = (New("BSC_VipAiming"), New("BSC_VipSending"));
        aiming["House"] = sending["House"] = Quarters;
        mind = new("ReferenceAlias Property RNPC Auto\nBool Property CanBeDismissed Auto", this);
        mind["RNPC"] = serana;
        household = New("BSC_Household");
        household["Staff"] = Array.Empty<object>();
        works = new("BSC_Household Property Household Auto\nBSC_VipQuarters Property Vips Auto", this);
        (works["Household"], works["Vips"]) = (household, Quarters);
    }

    public Papyrus.Instance Quarters { get; }
    public Person Player { get; } = new("Player");
    public object Power { get; } = new Thing("The power");
    public object Aimed { get; } = new Thing(SpellName);
    public bool HasAimed { get; set; } = true;
    public string SpeakerName { set => speaker.Name = value; }

    /// <summary>What the messages of the quest said: the name of the property, or the FormID of the message.</summary>
    public List<string> Said { get; } = [];

    /// <summary>Whom each of these messages named.</summary>
    public List<Person> Named { get; } = [];
    public List<string> Told { get; } = [];
    public List<Person> Dismissed { get; } = [];
    public Person Chosen => beds[Beds].Who;
    public Person[] Owners => [.. beds.Take(Beds).Select(b => b.Who)];
    public ScriptTime Time { get; private set; } = new();

    sealed class Postponed : Exception;

    readonly List<Action> waiting = [];
    bool interrupting;

    bool holding;

    readonly Thing crowd = new("where the player stands");
    Person[] around = [];

    /// <summary>Tenths of a second that scripts waited with nothing else going on.</summary>
    public int Waited { get; private set; }

    /// <summary>Runs once, while a script waits for the answer to this function. If it waits in its turn, it starts again once that script is done: nothing before its wait changes anything.</summary>
    public (string During, Action Do)? Meanwhile { get; set; }

    /// <summary>Frames between the hit and the first answer.</summary>
    public int? Answered { get; private set; }

    public bool IsHeld(Person who) => holds.Any(h => h.Who == who);

    /// <summary>Whoever does what a mod tells them walks with the player; otherwise they are where they were left.</summary>
    public bool Follows(Person who) => Doing(who) == follow;

    /// <summary>Leo Belmont: in an alias of his own quest, unknown to every framework.</summary>
    public Person MeetLeo()
    {
        leo.Who = Meet("Leo", teammate: true);
        return leo.Who;
    }

    public bool LeoIsRecruited => leo.Who != null || recruited.Value != 0;

    public string LeoAlias { set => leo.Name = value; }

    public Person MeetSerana(bool canBeDismissed = true)
    {
        serana.Who = Meet("Serana", teammate: true);
        mind["CanBeDismissed"] = canBeDismissed;
        return serana.Who;
    }

    /// <summary>Someone who works in the castle, with a post there or where the castle placed them.</summary>
    public Person Hire(string name, bool paid = true, bool post = true)
    {
        var who = new Person(name) { Resident = true };
        var contract = new Papyrus.Instance([.. new[] { "BSC_Purchase", "BSC_Person" }.Select(Source)], this);
        (contract["Who"], contract["Owned"], contract["Post"]) = (who, new Setting(paid ? 1 : 0), post ? new Thing("post") : null);
        staff.Add(contract);
        household["Staff"] = staff.ToArray();
        return who;
    }

    /// <summary>The game tells the alias of their bed that they start something else.</summary>
    public void Notice(Person who) => Quarters.Call("Judge", Array.FindIndex(beds, b => b.Who == who));

    /// <summary>The five seconds after a sending are over.</summary>
    public void Later()
    {
        Assert.True(watching);
        watching = false;
        Quarters.Call("OnUpdate");
    }

    bool watching;

    /// <summary>What they do: the quest of the highest priority that has something for them decides.</summary>
    Thing Doing(Person who)
    {
        var choices = new List<(int Priority, Thing Package)>();
        if (IsHeld(who) && !who.Teammate && who.Waits == 1) choices.Add((100, held));
        if (slots.Contains(who)) choices.Add((55, follow));
        if (leo.Who == who) choices.Add((60, follow));
        if (who.CalledBy > 0) choices.Add((who.CalledBy, follow));
        if (beds.Take(Beds).Any(b => b.Who == who) && !who.Teammate) choices.Add((55, (Thing)Quarters["Stay"]));
        return choices.Count == 0 ? null : choices.MaxBy(c => c.Priority).Package;
    }

    public Person OwnerOf(int bed) => beds[bed].Who;
    public void House(Person who, int bed) => beds[bed].Who = who;
    public Person Meet(string name, bool teammate = false) => new(name) { Teammate = teammate };
    public void TalkTo(Person who) => speaker.Who = who;

    public void Import(Person who)
    {
        who.Imported = true;
        slots.Add(who);
    }

    public Person Follow(string name, bool animal = false) => Follow(new Person(name) { Animal = animal });

    /// <summary>Recruited with the words of the game: into a slot of the framework, or as the one follower, or the one animal, that the game knows.</summary>
    public Person Follow(Person who)
    {
        (who.Teammate, who.Place) = (true, "road");
        if (framework) slots.Add(who);
        else if (who.Animal && animal.Who == null) animal.Who = who;
        else if (!who.Animal && first.Who == null) first.Who = who;
        else throw new InvalidOperationException("the game knows one follower and one animal");
        return who;
    }

    public void Cast(Person target, Person caster = null)
    {
        (Time, Answered) = (new(), null);
        aiming.Call("OnEffectStart", target, caster ?? Player);
        if (interrupting) return;
        foreach (var later in waiting.ToList())
        {
            waiting.Remove(later);
            later();
        }
    }

    public void UsePower(Person target)
    {
        inFront = target;
        sending.Call("OnEffectStart", Player, Player);
    }

    /// <summary>The second button of the power, with these people around.</summary>
    public void SendAll(params Person[] here)
    {
        around = here;
        Quarters.Call("SendEveryone");
    }

    /// <summary>A game is loaded: the works apply every section.</summary>
    public void Load() => section.Call("Apply");

    public void Own(bool built)
    {
        owned = new(built);
        Load();
    }

    static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n");

    Papyrus.Instance New(string script) => new(Source(script), this);

    public void Spend(int instructions) => Time.Ran(instructions);

    /// <summary>No object of this game is another kind of thing than the one a script takes it for, but for the quest of the framework.</summary>
    public object Cast(object value, string type) => value;

    public object Call(object target, string function, object[] arguments)
    {
        if (target is Papyrus.Library { Name: "BSC_Hall" } hall)
        {
            if (!libraries.TryGetValue(hall.Name, out var script)) libraries[hall.Name] = script = New(hall.Name);
            return script.Call(function, arguments);
        }
        Time.Asked(function);
        var answer = Answer(target, function, arguments);
        if (Meanwhile is { } other && other.During == function)
        {
            (Meanwhile, interrupting) = (null, true);
            try { other.Do(); }
            catch (Postponed) { waiting.Add(other.Do); }
            finally { interrupting = false; }
        }
        return answer;
    }

    object Answer(object target, string function, object[] arguments)
    {
        switch (target, function)
        {
            case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
            case (Papyrus.Library { Name: "Game" }, "GetCurrentCrosshairRef"): return inFront;
            case (Papyrus.Library { Name: "Game" }, "IsPluginInstalled"): return framework && (string)arguments[0] == Framework || leo.Who != null && (string)arguments[0] == Dracula;
            case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return Lookup((int)arguments[0], (string)arguments[1]);
            case (Papyrus.Library { Name: "BSC_Works" }, "Get"): return works;
            case (Papyrus.Library { Name: "BSC_TableService" }, "Get"): return null;
            case (Setting setting, "GetValueInt"): return setting.Value;
            case (Setting setting, "SetValueInt"): setting.Value = (int)arguments[0]; return null;
            case (Papyrus.Library { Name: "Utility" }, "Wait"):
                if (interrupting) throw new Postponed();
                Waited++;
                return null;
            case (Papyrus.Library { Name: "Debug" }, "Notification"): Told.Add((string)arguments[0]); return null;
            case (Papyrus.Instance, "IsOwned"): return owned.Owned;
            case (Papyrus.Instance, "Apply"): return null; // the part of the section that any purchase has
            case (Papyrus.Instance, "IsRunning"): return true;
            case (Papyrus.Instance quest, "RegisterForSingleUpdate") when quest == Quarters: watching = true; return null;
            case (Papyrus.Instance quest, "Dismiss" or "DisengageFollowBehavior") when quest == mind:
                Assert.True((bool)mind["CanBeDismissed"] || function != "Dismiss");
                serana.Who.Teammate = false;
                Dismissed.Add(serana.Who);
                return null;
            case (Thing thing, "IsRunning") when thing == keeper: return holding;
            case (Thing thing, "Start") when thing == keeper: return holding = true;
            case (Thing thing, "GetAlias") when thing == keeper: return holds[(int)arguments[0]];
            case (Thing thing, "GetAlias") when thing == hunt && (int)arguments[0] == 0: return leo;
            case (Papyrus.Instance, "GetAliases"): return beds.ToArray<object>();
            case (Papyrus.Instance, "GetAlias"): return beds[(int)arguments[0]];
            case (Thing thing, "GetAlias") when thing == controller && (int)arguments[0] == 2: return speaker;
            case (Slot slot, "GetName"): return slot.Name;
            case (Slot slot, "GetReference"): return slot.Who;
            case (Slot slot, "ForceRefTo"):
                if (holds.Contains(slot)) Assert.True(holding);
                slot.Who = (Person)arguments[0]; return null;
            case (Slot slot, "Clear"): slot.Who = null; return null;
            case (Thing thing, "GetNumRefs") when thing == crowd: return around.Length;
            case (Thing thing, "GetNthRef") when thing == crowd: return around[(int)arguments[0]];
            case (Papyrus.Instance quest, "GetNumAliases") when quest == following: return 0;
            case (Thing thing, "GetName"): return thing.Name;
            case (Thing thing, "Show"): Said.Add(thing.Name); Named.Add(Chosen); Answered ??= Time.Frames; return 1;
            case (Thing, "ShowName"): return null;
            case (Papyrus.Instance quest, "DismissFollower") when quest == following: Dismiss((int)arguments[1]); return null;
            case (Papyrus.Instance quest, "DismissAnimal") when quest == following: DismissAnimal(); return null;
            case (Person who, _): return Answer(who, function, arguments);
        }
        throw new NotSupportedException($"{function} of {target}");
    }

    object Answer(Person who, string function, object[] arguments)
    {
        switch (function)
        {
            case "IsDead": return who.Dead;
            case "IsCommandedActor": return who.Commanded;
            case "IsChild": return who.Child;
            case "IsPlayerTeammate": return who.Teammate;
            case "HasKeyword": return who.Animal && Equals(arguments[0], animals);
            case "SetPlayerTeammate": who.Teammate = (bool)arguments[0]; return null;
            case "GetRelationshipRank": return who.Rank;
            case "IsInFaction": return Equals(arguments[0], candidates) ? who.Candidate : Equals(arguments[0], residents) && who.Resident;
            case "Is3DLoaded": return who.Near;
            case "GetActorValue" when (string)arguments[0] == "WaitingForPlayer": return who.Waits;
            case "SetActorValue" when (string)arguments[0] == "WaitingForPlayer": who.Waits = Convert.ToInt32(arguments[1]); return null;
            case "StopCombatAlarm" or "AddToFaction" or "RemoveFromFaction": return null;
            case "MoveTo": who.Place = ((Thing)arguments[0]).Name; return null;
            case "MoveToMyEditorLocation": who.Place = "home"; return null;
            case "GetParentCell" when who == Player: return crowd;
            case "GetParentCell": return who.Place.StartsWith("bed ", StringComparison.Ordinal) ? Quarters["Room"] : null;
            case "GetCurrentPackage": return Doing(who);
            case "EvaluatePackage": return null;
            case "HasSpell": return who.Spells.Contains(arguments[0]);
            case "AddSpell":
                who.Spells.Add(arguments[0]);
                if (arguments.Length < 2 || (bool)arguments[1]) Told.Add(((Thing)arguments[0]).Name + " added");
                return true;
            case "RemoveSpell": return who.Spells.Remove(arguments[0]);
            case "GetEquippedSpell": return who.Hands[(int)arguments[0]];
            case "UnequipSpell":
                Assert.Same(arguments[0], who.Hands[(int)arguments[1]]);
                who.Hands[(int)arguments[1]] = null;
                return null;
        }
        throw new NotSupportedException($"{function} of {who}");
    }

    object Lookup(int id, string plugin) => (plugin, id) switch
    {
        (Framework, 0x00434F) => controller,
        ("Dawnguard.esm", 0x002B6E) => mind,
        (Dracula, 0x118555) => hunt,
        (Dracula, 0x122853) => recruited,
        ("Skyrim.esm", 0x05C84C or 0x0BD738) => new Thing(id.ToString("X6")),
        ("BetterSkystoneCastle.esp", 0x0F0480) => keeper,
        ("BetterSkystoneCastle.esp", 0x0F0481) => held,
        ("BetterSkystoneCastle.esp", 0x0F0482) => new Thing("Posted"),
        ("Skyrim.esm", 0x013798) => animals,
        ("BetterSkystoneCastle.esp", 0x0F0300) => HasAimed ? Aimed : null,
        ("BetterSkystoneCastle.esp", >= 0x0F0301 and <= 0x0F0303) => new Thing(id.ToString("X6")),
        _ => throw new KeyNotFoundException($"{id:X6} of {plugin}"),
    };

    /// The game empties the alias of its animal, and leaves it the mark of a follower.
    void DismissAnimal()
    {
        if (framework) throw new NotSupportedException("the framework puts off the dismissal of an animal");
        Dismissed.Add(animal.Who);
        animal.Who = null;
    }

    /// The framework takes the one in the alias, if they are in a slot, and empties the alias. The game takes the one it knows. A line to say puts it off.
    void Dismiss(int line)
    {
        if (line != 0) throw new NotSupportedException("the framework puts off a dismissal with a line to say");
        var who = framework ? speaker.Who : first.Who;
        if (framework) speaker.Who = null;
        else first.Who = null;
        if (who == null || framework && !slots.Remove(who)) return;
        // One that it borrowed only leaves its slots.
        if (who.Imported) return;
        (who.Teammate, who.Waits) = (false, 0);
        Dismissed.Add(who);
    }
}
