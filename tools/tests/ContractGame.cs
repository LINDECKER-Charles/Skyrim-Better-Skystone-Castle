namespace CastleTests;

/// <summary>The Company Hall around the scripts of the contracts: two people for hire, their pages, and the castle accounts.</summary>
sealed class ContractGame : Papyrus.IHost
{
    public const int Price = 500, SendFor = 0, EndContract = 1;

    sealed class Setting(int value) { public int Value { get; set; } = value; }

    sealed record Thing(string Name);

    sealed record List(object[] Items);

    /// <summary>Turned on while someone is hired: the page follows it the other way round.</summary>
    sealed class Marker { public bool On; }

    public sealed class Hire
    {
        readonly ContractGame game;
        readonly Setting owned = new(0);
        readonly Marker page = new();

        internal Hire(ContractGame game, string name)
        {
            (this.game, Name) = (game, name);
            Contract = game.New("BSC_Purchase", "BSC_Person");
            foreach (var (property, value) in new (string, object)[]
            {
                ("Who", this), ("Shown", this), ("Owned", owned), ("AllFree", new Setting(0)), ("Price", Price), ("Post", new Thing("post")), ("Quarters", game.section), ("Offer", new Thing("Offer")),
                ("TooPoorMessage", new Thing("TooPoor")), ("NoQuartersMessage", new Thing("NoQuarters")), ("FollowingMessage", new Thing("Following")), ("DismissMessage", new Thing("Dismiss")),
            }) Contract[property] = value;
            Page = game.New("BSC_Contract");
            Page["Person"] = Contract;
        }

        internal Papyrus.Instance Contract { get; }
        internal Papyrus.Instance Page { get; }
        internal object Link => page;

        public string Name { get; }
        public string Place { get; set; } = "home";
        public bool Dead, Teammate, Around;
        public List<string> Bag { get; } = [];
        public bool IsHired { get => owned.Value == 1; set => owned.Value = value ? 1 : 0; }
        public bool HasPage => !page.On;
        public bool IsUpToDate => (bool)Contract.Call("IsUpToDate");

        public void ReadPage(bool accept)
        {
            Assert.True(HasPage);
            game.answers.Enqueue(accept ? 0 : 1);
            Page.Call("Use");
            game.answers.Clear();
        }
    }

    readonly Queue<int> answers = new();
    readonly Papyrus.Instance works, household, vips, section, book;
    readonly Thing chest = new("Gifts"), player = new("Player");
    readonly Dictionary<int, object> records = [];

    public ContractGame()
    {
        section = New("BSC_Purchase");
        section["Owned"] = new Setting(1);
        (Cook, Guard) = (new(this, "Cook"), new(this, "Guard"));
        // Accounts are not kept here.
        household = new([Source("BSC_Household"), "Function Settle()\nEndFunction"], this);
        household["Staff"] = new object[] { Cook.Contract, Guard.Contract };
        household["GiftChest"] = chest;
        vips = new("", this);
        works = new("BSC_Household Property Household Auto\nBSC_VipQuarters Property Vips Auto\nInt Property Purchased Auto", this);
        (works["Household"], works["Vips"]) = (household, vips);
        book = New("BSC_AccountBook");
        book["Household"] = household;

        (records[0x0F0483], records[0x0F0484], records[0x0F0489]) = (new Thing("Trades"), new Thing("Away"), new Thing("Guards"));
        records[0x0F0485] = new List([.. new[] { Cook, Guard }.SelectMany(h => new object[] { h.Contract, new Thing("Menu of " + h.Name) })]);
    }

    public Hire Cook { get; }
    public Hire Guard { get; }
    public int Gold { get; set; } = 5000;
    public List<string> Gifts { get; } = [];

    /// <summary>Whom the VIP Quarters were told to let go.</summary>
    public List<Hire> Forgotten { get; } = [];

    /// <summary>The messages of the accounts, in order.</summary>
    public List<string> Asked { get; } = [];

    public bool HasSection { set => ((Setting)section["Owned"]).Value = value ? 1 : 0; }

    /// <summary>The menus of the people hired, with the button pressed in each.</summary>
    public void OpenAccounts(params int[] pressed)
    {
        Asked.Clear();
        foreach (int button in pressed) answers.Enqueue(button);
        book.Call("OpenContracts");
        Assert.Empty(answers);
    }

    /// <summary>A game is loaded: the works apply every contract.</summary>
    public void Load()
    {
        foreach (var hire in new[] { Cook, Guard }) hire.Contract.Call("Apply");
    }

    public void EnterHall() => book.Call("OnCellAttach");

    static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n");

    Papyrus.Instance New(params string[] scripts) => new([.. scripts.Select(Source)], this);

    Hire HireOf(object contract) => new[] { Cook, Guard }.Single(h => h.Contract == contract);

    public void Spend(int instructions) { }

    public object Cast(object value, string type) => value;

    public object Call(object target, string function, object[] arguments)
    {
        switch (target, function)
        {
            case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return player;
            case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return records[(int)arguments[0]];
            case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return "BetterSkystoneCastle.esp";
            case (Papyrus.Library { Name: "BSC_Works" }, "Get"): return works;
            case (Papyrus.Library { Name: "BSC_TableService" }, "Get"): return null;
            case (Papyrus.Library { Name: "BSC_PriceLevel" }, "Scale"): return arguments[0];
            case (Papyrus.Library { Name: "BSC_Purse" }, "Gold"): return "gold";
            case (Papyrus.Library { Name: "BSC_Purse" }, "Pay"):
                if (Gold < (int)arguments[0]) return false;
                Gold -= (int)arguments[0];
                return true;
            case (Thing thing, "GetItemCount") when thing == player: return Gold;
            case (Thing thing, "Show"):
                Asked.Add(thing.Name);
                return thing.Name is "TooPoor" or "Following" or "Away" ? 0 : answers.Dequeue();
            case (Setting setting, "GetValueInt"): return setting.Value;
            case (Setting setting, "SetValueInt"): setting.Value = (int)arguments[0]; return null;
            case (List list, "GetSize"): return list.Items.Length;
            case (List list, "GetAt"): return list.Items[(int)arguments[0]];
            case (Papyrus.Instance quest, "CountSoon") when quest == works: return null;
            case (Papyrus.Instance quest, "Forget") when quest == vips: Forgotten.Add((Hire)arguments[0]); return null;
            case (Papyrus.Instance placed, "GetLinkedRef"): return placed == book ? new Thing("meeting") : HireOf(placed).Link;
            case (Marker marker, "IsDisabled"): return !marker.On;
            case (Marker marker, "EnableNoWait"): marker.On = true; return null;
            case (Marker marker, "DisableNoWait"): marker.On = false; return null;
            case (Hire who, _): return Answer(who, function, arguments);
        }
        throw new NotSupportedException($"{function} of {target}");
    }

    object Answer(Hire who, string function, object[] arguments)
    {
        switch (function)
        {
            case "IsDead": return who.Dead;
            case "IsPlayerTeammate": return who.Teammate;
            case "IsDisabled": return !who.Around;
            case "EnableNoWait": who.Around = true; return null;
            case "DisableNoWait" or "Disable": who.Around = false; return null;
            case "MoveTo": who.Place = ((Thing)arguments[0]).Name; return null;
            case "MoveToMyEditorLocation": who.Place = "home"; return null;
            case "EvaluatePackage" or "RemoveFromFaction": return null;
            case "RemoveAllItems":
                Assert.Same(chest, arguments[0]);
                Gifts.AddRange(who.Bag);
                who.Bag.Clear();
                return null;
            case "Resurrect":
                who.Dead = false;
                who.Bag.Clear(); // the game may give them the bag of their first day
                return null;
        }
        throw new NotSupportedException($"{function} of {who.Name}");
    }
}
