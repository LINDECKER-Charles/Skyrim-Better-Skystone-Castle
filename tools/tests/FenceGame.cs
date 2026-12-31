namespace CastleTests;

/// <summary>The sorting hall around the fence: the cart and its bins, the player and his gold, and the hold under the floor. Played on the text of the real script.
/// What the game does with owners is as the saves of a player show it, before and after a paid visit on 2026-12-31: a container that is emptied into another keeps every
/// owner, whatever abKeepOwnership says; RemoveAllStolenItems only finds something on a person; and more than one piece let go of at once comes back to one of them.</summary>
sealed class FenceGame : Papyrus.IHost
{
    public const int Price = 1000, Clean = 0, Leave = 1;

    /// <summary>Some of one item, with what makes it what it is: its owners, and what it carries (an enchantment, a temper).</summary>
    public sealed class Stack(string item, int count)
    {
        public string Item => item;
        public int Count { get; set; } = count;
        public string Owner { get; set; }
        public string Faction { get; set; }
        public string Carries { get; init; }

        /// <summary>The player wears it or holds it.</summary>
        public bool Worn { get; set; }

        /// <summary>The game will not let it go: a quest item.</summary>
        public bool Quest { get; init; }

        public bool Stolen => Owner != null || Faction != null;

        public Stack Split(int count)
        {
            Count -= count;
            return new(item, count) { Owner = Owner, Faction = Faction, Carries = Carries, Quest = Quest };
        }
    }

    /// <summary>What the player, a bin or the hold carries.</summary>
    public sealed class Box(string name)
    {
        public string Name => name;
        public List<Stack> Stacks { get; } = [];
        public int StolenTaken { get; set; }
        public int Emptied { get; set; }

        /// <summary>Pieces let go of one by one.</summary>
        public int Dropped { get; set; }

        public Box With(params Stack[] stacks)
        {
            Stacks.AddRange(stacks);
            return this;
        }

        public IEnumerable<string> Items => Stacks.Select(s => s.Item).Distinct();

        public int CountOf(string item) => Stacks.Where(s => s.Item == item).Sum(s => s.Count);

        public override string ToString() => name;
    }

    /// <summary>A piece let go of: a reference to its stack.</summary>
    sealed record Piece(Stack Stack);

    public sealed record Said(string Message, object[] Arguments);

    sealed record Thing(string Name);

    readonly Queue<int> answers = new();
    readonly ScriptTime time = new();
    readonly Papyrus.Instance cart;

    public FenceGame(Box[] ruleBins, Box otherBin)
    {
        cart = new([Source("BSC_SortChest")], this);
        (cart["RuleBins"], cart["OtherBin"]) = (ruleBins.Cast<object>().ToArray(), otherBin);
        Fence = new([Source("BSC_Fence")], this, states: true);
        foreach (var (property, value) in new (string, object)[]
        {
            ("SortChest", cart), ("Hold", Hold), ("Fee", Price), ("Menu", new Thing("Menu")), ("WorkingMessage", new Thing("Working")),
            ("NothingStolenMessage", new Thing("NothingStolen")), ("TooPoorMessage", new Thing("TooPoor")), ("CleanedMessage", new Thing("Cleaned")),
            ("KeptMessage", new Thing("Kept")), ("CartBusyMessage", new Thing("CartBusy")),
        }) Fence[property] = value;
    }

    public static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n");

    public Papyrus.Instance Fence { get; }
    public Box Player { get; } = new("player");
    public Box Hold { get; } = new("hold");
    public int Gold { get; set; } = 5000;
    public bool Sorting { get; set; }

    /// <summary>What the player left in the cart itself.</summary>
    public Box CartBox { get; } = new("cart");

    /// <summary>What <c>Form.GetType</c> says of an item: miscellaneous when it is not told.</summary>
    public Dictionary<string, int> Types { get; } = new() { ["sword"] = 41, ["dagger"] = 41, ["ring"] = 26, ["necklace"] = 26, ["cuirass"] = 26, ["petty soul gem"] = 52, ["common soul gem"] = 52 };

    /// <summary>The slot that an armor takes, as a mask.</summary>
    static readonly Dictionary<string, int> Slots = new() { ["ring"] = 0x40, ["necklace"] = 0x20, ["cuirass"] = 0x4 };

    /// <summary>Frames that the whole visit took.</summary>
    public int Frames => time.Frames;
    public List<Said> Told { get; } = [];

    /// <summary>Frames between the click and the menu.</summary>
    public int MenuFrames { get; private set; } = -1;

    public IEnumerable<string> Messages => Told.Select(t => t.Message);

    /// <summary>The player talks to him and presses a button.</summary>
    public void Talk(int button = Clean, object who = null)
    {
        answers.Enqueue(button);
        Fence.Call("OnActivate", who ?? Player);
        answers.Clear();
    }

    public void Spend(int instructions) => time.Ran(instructions);

    public object Cast(object value, string type) => value;

    public object Call(object target, string function, object[] arguments)
    {
        time.Asked(function);
        switch (target, function)
        {
            case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
            case (Papyrus.Library { Name: "Debug" }, "Trace"): return null;
            case (Papyrus.Library { Name: "BSC_Purse" }, "Gold"): return "gold";
            case (Papyrus.Library { Name: "BSC_Purse" }, "Pay"):
                if (Gold < (int)arguments[0]) return false;
                Gold -= (int)arguments[0];
                return true;
            case (Papyrus.Instance, "BlockActivation"): return null;
            case (Papyrus.Instance chest, "IsActivationBlocked") when chest == cart: return Sorting;
            case (Papyrus.Instance chest, _) when chest == cart: return Answer(CartBox, function, arguments);
            case (string item, "GetType"): return Types.GetValueOrDefault(item, 32);
            case (Thing { Name: "Menu" } menu, "Show"):
                MenuFrames = time.Frames;
                Told.Add(new(menu.Name, arguments));
                return answers.Dequeue();
            case (Thing message, "Show"):
                Told.Add(new(message.Name, arguments));
                return 0;
            case (Box box, "GetItemCount") when box == Player && Equals(arguments[0], "gold"): return Gold;
            case (Box box, _): return Answer(box, function, arguments);
            case (Piece piece, _): return Answer(piece.Stack, function, arguments);
        }
        throw new NotSupportedException($"{function} of {target}");
    }

    object Answer(Box box, string function, object[] arguments)
    {
        switch (function)
        {
            case "GetNumItems": return box.Items.Count();
            case "GetNthForm": return box.Items.ElementAtOrDefault((int)arguments[0]);
            case "GetItemCount": return box.CountOf((string)arguments[0]);
            case "RemoveAllStolenItems":
                box.StolenTaken++;
                // As his save of 2026-12-31 shows it: a container that is not a person gives up nothing, whatever it holds.
                if (box != Player) return null;
                var stolen = box.Stacks.Where(s => s.Stolen).ToList();
                box.Stacks.RemoveAll(stolen.Contains);
                stolen.ForEach(s => s.Worn = false);
                ((Box)arguments[0]).Stacks.AddRange(stolen);
                return null;
            case "DropObject":
                if ((int)arguments[1] != 1) throw new NotSupportedException("the game mixes up the owners of several pieces let go of at once");
                var stack = box.Stacks.FirstOrDefault(s => s.Item == (string)arguments[0] && !s.Quest);
                if (stack == null) return null;
                box.Dropped++;
                var dropped = stack.Count == 1 ? stack : stack.Split(1);
                if (dropped == stack) box.Stacks.Remove(stack);
                return new Piece(dropped);
            case "RemoveAllItems":
                // The owners stay on the goods, whatever abKeepOwnership says; quest items move only when asked.
                box.Emptied++;
                var (into, quests) = ((Box)arguments[0], arguments.Length > 2 && (bool)arguments[2]);
                var all = box.Stacks.Where(s => quests || !s.Quest).ToList();
                box.Stacks.RemoveAll(all.Contains);
                into.Stacks.AddRange(all);
                return null;
            case "AddItem" when arguments[0] is string made:
                // New goods: nobody's, and plain.
                box.Stacks.Add(new(made, (int)arguments[1]));
                return null;
            case "AddItem":
                // "Forcing item count to 1 - cannot add more then one copy of a reference to a container" (Papyrus.0.log).
                if ((int)arguments[1] != 1) throw new NotSupportedException("a reference goes into a container alone");
                box.Stacks.Add(((Piece)arguments[0]).Stack);
                return null;
            case "RemoveItem":
                var (item, left, to) = ((string)arguments[0], (int)arguments[1], arguments.Length > 3 ? (Box)arguments[3] : null);
                foreach (var some in box.Stacks.Where(s => s.Item == item).ToList())
                {
                    var moved = some.Count <= left ? some : some.Split(left);
                    if (moved == some) box.Stacks.Remove(some);
                    to?.Stacks.Add(moved);
                    left -= moved.Count;
                    if (left == 0) break;
                }
                return null;
        }
        return box == Player ? Dressed(function, arguments) : throw new NotSupportedException($"{function} of {box}");
    }

    /// <summary>What the player wears and holds: a weapon in the right hand (1), or in the left one (0).</summary>
    object Dressed(string function, object[] arguments)
    {
        string Held(int hand) => Player.Stacks.Where(s => s.Worn && Types.GetValueOrDefault(s.Item) == 41).Select(s => s.Item).ElementAtOrDefault(1 - hand);
        switch (function)
        {
            case "GetEquippedObject": return Held((int)arguments[0]);
            case "GetWornForm": return Player.Stacks.FirstOrDefault(s => s.Worn && Slots.GetValueOrDefault(s.Item) == (int)arguments[0])?.Item;
            case "IsEquipped": return Player.Stacks.Any(s => s.Worn && s.Item == (string)arguments[0]);
            case "EquipItem" or "EquipItemEx":
                (Player.Stacks.FirstOrDefault(s => s.Item == (string)arguments[0] && !s.Worn) ?? throw new NotSupportedException($"he has no {arguments[0]} to put on")).Worn = true;
                return null;
        }
        throw new NotSupportedException($"{function} of the player");
    }

    static object Answer(Stack stack, string function, object[] arguments)
    {
        switch (function)
        {
            case "GetActorOwner": return stack.Owner;
            case "GetFactionOwner": return stack.Faction;
            case "SetActorOwner": stack.Owner = (string)arguments[0]; return null;
            case "SetFactionOwner": stack.Faction = (string)arguments[0]; return null;
        }
        throw new NotSupportedException($"{function} of a piece of {stack.Item}");
    }
}
