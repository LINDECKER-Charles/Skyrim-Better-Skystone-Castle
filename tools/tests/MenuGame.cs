using System.Text.RegularExpressions;
using CastleWorks;

namespace CastleTests;

/// <summary>The configuration menu in a whole castle, on the text of the real scripts: every section, person, theme, chest, bed and Skyshard, as many as the plugins hold.</summary>
sealed class MenuGame : Papyrus.IHost
{
    /// <summary>One line of a page.</summary>
    public sealed record Line(int Option, string Kind, string Text, string Value, bool Grey);

    public sealed class Setting(int value) { public int Value { get; set; } = value; }
    public sealed record Item(string Name);
    public sealed record Follower(string Name);
    public sealed record Shelf(int Number);

    public sealed class List(IEnumerable<object> items) { public object[] Items { get; set; } = items.ToArray(); }
    sealed class Bed { public Follower Owner; }
    sealed record Text(string Name);

    /// <summary>The quest that holds the followers another mod calls back: none here.</summary>
    static readonly Text Nobody = new("Hold");

    /// <summary>What SkyUI does for one line, from its script: about fifteen instructions, and no wait.</summary>
    const int PerLine = 20;

    const int Rows = 128;

    static readonly string[] Engine = ["Form", "ObjectReference", "Quest"];
    static readonly Dictionary<string, string> Sources = new(StringComparer.OrdinalIgnoreCase);

    readonly Dictionary<Papyrus.Instance, string[]> kinds = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<string, Papyrus.Instance> libraries = [];
    readonly Dictionary<(string Plugin, int Id), object> records = [];
    readonly Dictionary<object, List<Item>> chests = new(ReferenceEqualityComparer.Instance);
    readonly Setting free = new(0), theme = new(1), preview = new(0), previewUniques = new(0), previewBooks = new(0);
    readonly List absorbed;
    Item[] shards;
    readonly Item gold = new("Gold"), key = new("Key of the castle"), deed = new("Deed of the castle");
    (Func<object, string, bool> When, Action Do)? meanwhile;
    readonly Bed[] beds = Enumerable.Range(0, 21).Select(_ => new Bed()).ToArray();
    int cursor, step, number;
    ScriptTime time;

    /// <param name="full">Everything is bought, placed, planted and found; otherwise nothing is.</param>
    public MenuGame(bool full = true, bool patches = true)
    {
        int owned = full ? 1 : 0;
        Patches = patches;
        foreach (var section in Catalog.Sections) this.sections[section.Key] = Purchase(section.Key switch
        {
            Catalog.VipQuarters => "BSC_VipSection", Catalog.DeepArmory => "BSC_DeepArmory", _ when Catalog.Terraces.Contains(section.Key) => "BSC_GardenPart", _ => "BSC_Section",
        }, section.Title, section.Price, owned);
        string[] later = [Catalog.DeepArmory, Catalog.GreatLibrary, .. Catalog.Terraces];

        var people = People.All.ToDictionary(p => p.Key, p =>
        {
            var person = Purchase("BSC_Person", p.Title, p.Price, owned);
            person["Quarters"] = p.Quarters == null ? null : this.sections[p.Quarters];
            return person;
        });
        var household = New("BSC_Household");
        household["Staff"] = people.Values.ToArray<object>();
        household["Entertainer"] = people.Values.First();
        household["Caterers"] = people.Values.Take(2).ToArray<object>();
        Rooms = Enumerable.Range(0, 10).Select(i =>
        {
            var room = New("BSC_GuestRoom");
            room["Quarters"] = this.sections[i < 5 ? "GuestsWest" : "GuestsEast"];
            room["Guests"] = Enumerable.Range(0, 3).Select(g => new Follower($"Guest {i}.{g}")).ToArray<object>();
            room["Occupant"] = new Setting(full ? 1 + i % 3 : 0);
            (room["Rents"], room["Spendings"]) = (new object[] { 100, 200, 300 }, new object[] { 40, 60, 80 });
            return room;
        }).ToArray();
        household["Rooms"] = Rooms.ToArray<object>();

        var vips = New("BSC_VipQuarters");
        vips["Spots"] = Enumerable.Range(0, 20).Select(i => new Shelf(i)).ToArray<object>();
        vips["Plaques"] = Enumerable.Range(0, 20).Select(i => new Text("Plate")).ToArray<object>();
        if (full) for (int bed = 0; bed < 20; bed++) beds[bed].Owner = new($"Follower {bed + 1}");

        // What it does to the rooms is not played here: OnUpdate goes on after it.
        Works = Record(0x02033E, New("BSC_Works", "Function Apply()\nEverything = False\nEndFunction"));
        Works["Sections"] = this.sections.Where(s => !later.Contains(s.Key)).Select(s => s.Value).ToArray<object>();
        // As a save of 1.0.1 holds them: the merchants hired since are only in their list.
        var merchants = Catalog.Merchants.ToDictionary(m => m, m => Purchase("BSC_Merchant", m.Title, m.Price, owned));
        Works["Merchants"] = merchants.Where(m => !m.Key.Later).Select(m => m.Value).ToArray<object>();
        LaterMerchants = Record((int)MerchantWriter.LaterId, new List(merchants.Where(m => m.Key.Later).Select(m => m.Value)));
        (Works["Household"], Works["Vips"], Works["AllFree"], Works["Session"]) = (household, vips, free, 1);

        Record(0x0F000B, new List(later.Select(k => this.sections[k])));
        Record(0x0F0480, Nobody);
        Record(0x0F0005, this.sections[Catalog.DeepArmory]);
        Record(0x0F0063, this.sections[Catalog.GreatLibrary]);
        Record(0x0F000A, Bath);
        Record(0x0F00A0, Dev);
        Record(0x0F00B0, Detail);
        Record(0x0F0360, Prices);
        Record(0x0F0203, ReplicaCost);
        foreach (int level in new[] { 1, 2, 3 }) Record(0x0F0360 + level, new Text($"Question {level}"));
        Record(0x00000F, gold, "Skyrim.esm");
        Record(0x000862, preview);
        Record(0x0F0002, New("BSC_Progress"));
        var service = Record(0x0F0000, New("BSC_TableService"));
        service["Staff"] = new object[] { people.Values.Last() };
        Table = Record(0x020EDE, New("BSC_WarTable"));
        Table["Destination"] = -1;
        records[("SkystoneCastle.esp", 0x7992BC)] = key;
        records[("SkystoneCastle.esp", 0x7992BB)] = deed;
        records[("SkystoneCastle.esp", 0x7992BD)] = OwnQuestion;
        records[("SkystoneCastle.esp", 0x7992C1)] = null;
        foreach (int room in new[] { 0x001009, 0x0F0060, 0x0F0082 }) Record<object>(room, null); // where a save may have left the player
        Carried = [key, deed];

        AddThemes(owned);
        AddGardens(full);
        AddUniques(full);
        AddBooks(full);
        AddCollections(full);
        absorbed = AddShards(full);

        kinds[Menu = new([Regex.Replace(Source("SKI_ConfigBase", "Stubs"), @"^(?:\w+ )?(?:Function|Event) .*?^End(?:Function|Event)$", "", RegexOptions.Multiline | RegexOptions.Singleline), Source("BSC_ConfigMenu")], this)] = ["BSC_ConfigMenu"];
        Menu["PreviewAll"] = preview;
        Menu["Exhibits"] = new List([]);
        OpenMenu();
    }

    readonly Dictionary<string, Papyrus.Instance> sections = [];

    public Papyrus.Instance Menu { get; }
    public Papyrus.Instance Works { get; }

    /// <summary>BSC_LaterMerchants: the fence.</summary>
    public List LaterMerchants { get; }
    public object[] Themes { get; private set; }
    public Setting Dev { get; } = new(0);
    public Setting Bath { get; } = new(1);
    public Setting Detail { get; } = new(0);
    public Setting Prices { get; } = new(0);
    public Setting ReplicaCost { get; } = new(0);

    /// <summary>What the player has in gold, the messages that were shown with the numbers they received, and the sign that sells the castle.</summary>
    public int Gold { get; set; } = 1;
    public List<(string Message, object[] Numbers)> Shown { get; } = [];
    public Papyrus.Instance Sign { get; private set; }
    public bool SignIsGone { get; set; }
    public object OwnQuestion { get; } = new Text("Question 0");

    /// <summary>The player comes to the gate: the sign is there to be found, and what stands by it wakes up.</summary>
    public void ComeToTheGate()
    {
        if (Sign == null)
        {
            kinds[Sign = new(Source("LA_ForSale", "Stubs"), this)] = ["LA_ForSale"];
            (Sign["Cost"], Sign["MainMenu"]) = (60000, OwnQuestion);
        }
        records[("SkystoneCastle.esp", 0x7992C1)] = Sign;
        var place = New("BSC_SignPrice");
        place.Call("OnCellAttach");
        place.Call("OnUpdate");
    }

    public void LeaveTheGate() => records[("SkystoneCastle.esp", 0x7992C1)] = null;

    /// <summary>A plugin made before the setting of the replicas.</summary>
    public void ForgetReplicaCost() => Record<object>(0x0F0203, null);

    /// <summary>The records that this version brings for the prices are not there.</summary>
    public void ForgetPrices()
    {
        for (int id = 0x0F0360; id <= 0x0F0363; id++) Record<object>(id, null);
    }
    public bool Patches { get; }
    public Papyrus.Instance Table { get; }
    public Papyrus.Instance[] Rooms { get; }
    public List<Papyrus.Instance> UniqueVaults { get; } = [];
    public List<Papyrus.Instance> BookVaults { get; } = [];
    public List<Papyrus.Instance> CollectionVaults { get; } = [];
    public double Now { get; set; } = 10;

    /// <summary>What the player carries of the castle: its key, its deed, or neither.</summary>
    public List<Item> Carried { get; }

    public Setting Free => free;
    public Setting[] Previews => [preview, previewUniques, previewBooks];
    public Papyrus.Instance Cabinet { get; private set; }
    public Papyrus.Instance Library { get; private set; }
    public List Routes { get; private set; }
    public Papyrus.Instance Person(int number) => (Papyrus.Instance)((object[])((Papyrus.Instance)Works["Household"])["Staff"])[number];
    public static object Say(string message) => new Text(message);

    /// <summary>How often the works were asked to count again.</summary>
    public int Awaited { get; private set; }

    /// <summary>Tenths of a second that the scripts of the patches still take to come, on the first load of a save.</summary>
    public int Late { get; set; }
    public List<Line> Lines { get; } = [];
    public string Info { get; private set; }
    public string[] Pages => ((object[])Menu["Pages"]).Cast<string>().ToArray();

    /// <summary>Whatever a script asked the game to change: a value, a reference, a chest, an alias, an update.</summary>
    public List<string> Changes { get; } = [];

    public Papyrus.Instance Section(string key) => sections[key];
    public Follower OwnerOf(int bed) => beds[bed].Owner;
    public void Leave(int bed) => beds[bed].Owner = null;
    public void Absorb(int shard) => absorbed.Items = [.. absorbed.Items, shards[shard]];

    /// <summary>Another script runs whole, once, while a first one waits for the answer to a call: the function, or the type of a cast.</summary>
    public void Meanwhile(Func<object, string, bool> when, Action todo) => meanwhile = (when, todo);

    object Answered(object target, string asked, object answer)
    {
        if (meanwhile is not { } other || !other.When(target, asked)) return answer;
        meanwhile = null;
        other.Do();
        return answer;
    }

    // ---- What the player does

    /// <summary>As SkyUI does it: the page without a name, then the event, then the list of the pages.</summary>
    public void OpenMenu()
    {
        Draw("", 0);
        Menu.Call("OnConfigOpen");
    }

    /// <returns>What the page kept the player waiting for.</returns>
    public ScriptTime Open(string page) => Draw(page, 1 + Array.IndexOf(Pages, page));

    ScriptTime Draw(string page, int place)
    {
        Lines.Clear();
        (cursor, step, number) = (0, 1, place);
        time = new();
        Menu.Call("OnPageReset", page);
        var spent = time;
        time = null;
        return spent;
    }

    public string ValueOf(string text) => Lines.Single(l => l.Text == text).Value;
    public void Select(string text) => Menu.Call("OnOptionSelect", Lines.Single(l => l.Text == text).Option);

    public string Tell(Line line)
    {
        Info = "";
        Menu.Call("OnOptionHighlight", line.Option);
        return Info;
    }

    /// <summary>A game is loaded, and the second that the works wait for has gone by: they count.</summary>
    public void Count()
    {
        LoadGame();
        Works.Call("OnUpdate");
    }

    public void LoadGame() => Works.Call("Loaded");

    public void Put(Papyrus.Instance chest, Item item)
    {
        chests[chest].Add(item);
        chest.Call("OnItemAdded", item, 1, null, null);
    }

    public void Take(Papyrus.Instance chest, Item item)
    {
        chests[chest].Remove(item);
        chest.Call("OnItemRemoved", item, 1, null, null);
    }

    public IReadOnlyList<Item> In(Papyrus.Instance chest) => chests[chest];

    // ---- The castle

    static string Source(string script, string folder = "Source")
    {
        string path = Path.Combine(Repository.Scripts, "..", folder, script + ".psc");
        lock (Sources)
            return Sources.TryGetValue(script, out var known) ? known
                : Sources[script] = Regex.Replace(File.ReadAllText(path).ReplaceLineEndings("\n"), @"^(?:Auto )?State \w+\n.*?^EndState$", "", RegexOptions.Multiline | RegexOptions.Singleline);
    }

    /// <param name="instead">Functions that take the place of those of the script.</param>
    Papyrus.Instance New(string script, string instead = null)
    {
        var chain = new List<string>();
        for (string next = script; next.StartsWith("BSC_", StringComparison.Ordinal); next = Regex.Match(Source(next), @"^ScriptName \w+ Extends (\w+)", RegexOptions.IgnoreCase).Groups[1].Value) chain.Insert(0, next);
        var made = new Papyrus.Instance([.. chain.Select(s => Source(s)), .. instead == null ? Array.Empty<string>() : [instead]], this);
        kinds[made] = [.. chain];
        return made;
    }

    T Record<T>(int id, T record, string plugin = "BetterSkystoneCastle.esp")
    {
        records[(plugin, id)] = record;
        return record;
    }

    Papyrus.Instance Purchase(string script, string title, int price, int owned)
    {
        var purchase = New(script);
        (purchase["Title"], purchase["Price"], purchase["Owned"], purchase["AllFree"]) = (title, price, new Setting(owned), free);
        return purchase;
    }

    void AddThemes(int owned)
    {
        var themes = CastleWorks.Themes.ReadAll().Select(t =>
        {
            var made = New("BSC_Theme");
            (made["Number"], made["Title"]) = (t.Number, t.Title);
            made["Elements"] = new List(t.Elements.Select((e, i) =>
            {
                var element = Purchase("BSC_ThemeElement", e.Title, e.Price, owned);
                (element["Theme"], element["Offer"], element["Needs"]) = (t.Number, new Text(e.Title), new List(i % 3 == 0 ? [sections["DiningHall"]] : []));
                return element;
            }));
            return made;
        }).ToArray<object>();
        Themes = themes;
        var controller = Record(0x0F0001, New("BSC_DecorThemes"));
        (controller["Theme"], controller["Themes"]) = (theme, new List(themes));
    }

    void AddGardens(bool full)
    {
        var gardens = New("BSC_Gardens");
        gardens["Gardener"] = ((object[])((Papyrus.Instance)Works["Household"])["Staff"]).Cast<Papyrus.Instance>().First(p => ((string)p["Title"]).StartsWith("Gardener", StringComparison.Ordinal));
        foreach (var (part, size) in Catalog.Terraces.Zip([13, 9, 10, 10, 10]))
            sections[part]["Beds"] = new List(Enumerable.Range(0, size).Select(_ =>
            {
                var bed = New("BSC_GardenBed");
                (bed["Gardens"], bed["Part"], bed["Sown"]) = (gardens, sections[part], full ? new Text("Crop") : null);
                return bed;
            }));
    }

    static IEnumerable<Item> Items(string name, int count) => Enumerable.Range(0, count).Select(i => new Item($"{name} {i}"));

    /// <summary>As many places as in the Deep Armory. In each chest, one item has a level of its own and a replica, one does not count, and two are a choice.</summary>
    void AddUniques(bool full)
    {
        Record(0x0F0050, New("BSC_Uniques"));
        Record(0x0F0052, previewUniques);
        foreach (int size in new[] { 60, 55, 55, 55, 55, 55 })
        {
            var vault = New("BSC_UniqueVault");
            var items = Items($"Unique {UniqueVaults.Count}", size + 2).ToArray();
            var levels = new List(items[^3..]); // the item, another level of it, its replica
            object[] entries = [.. items[..^3], levels];
            (vault["Items"], vault["Pieces"]) = (new List(entries), new List(entries.Select((_, i) => new Shelf(i))));
            (vault["Variants"], vault["Replicas"], vault["Uncounted"]) = (new List([levels, .. levels.Items]), new List([items[^1]]), new List([items[0]]));
            vault["Choices"] = new List([new List([new List([items[1]]), new List([items[2]])])]);
            chests[vault] = full ? [.. items[..^2], items[^1], new Item("Something else")] : [];
            UniqueVaults.Add(vault);
        }
        Record(0x0F0051, new List(UniqueVaults));
    }

    void AddBooks(bool full)
    {
        Library = Record(0x0F0070, New("BSC_Library"));
        Record(0x0F0072, previewBooks);
        int[] sizes = [80, 55, 28, 60, 24, 86, 63, 110, 17, 24, 26, 17, 28];
        int[][] ofVault = [[0, 1], [2, 3], [4, 5], [6], [7], [8, 9], [10, 11, 12]];
        foreach (var parts in ofVault)
        {
            var vault = New("BSC_LibraryVault");
            var shelves = parts.Select(p => Enumerable.Range(0, sizes[p]).Select(i => (Place: new Shelf(1000 * p + i), Book: new Item($"Book {p}.{i}"))).ToList()).ToList();
            vault["Titles"] = new List(shelves.SelectMany(s => s).SelectMany(b => new object[] { b.Place, b.Book }));
            (vault["Firsts"], vault["Uncounted"]) = (new List(shelves.Select(s => s[0].Place)), new List(shelves.Select(s => s[^1].Place)));
            chests[vault] = full ? shelves.SelectMany(s => s).Select(b => b.Book).ToList() : [];
            BookVaults.Add(vault);
        }
        Record(0x0F0071, new List(BookVaults));
        // The books of the Deep Armory, a chest of the shelves, then the cabinets, each with its records.
        object[] routes = [new Item("Shown elsewhere"), BookVaults[0], .. chests[BookVaults[0]].Take(3)];
        foreach (int size in new[] { 93, 85, 82, 43, 30, 13 })
        {
            var cabinet = New("BSC_LibraryChest");
            var papers = Items($"Paper {size}", size).ToArray();
            chests[cabinet] = full ? [.. papers, new Item("Quill")] : [];
            routes = [.. routes, cabinet, .. papers];
            Cabinet = cabinet;
        }
        Routes = Record(0x0F0073, new List(routes));
    }

    void AddCollections(bool full)
    {
        foreach (var (patch, size) in new[] { ("MoreColorfulCollectibles", 96), ("LovecraftBooks", 73), ("WorldOfDucky", 47), ("GoldenEggs", 50), ("HearthfireDolls", 41), ("UniqueTreasures", 162), ("BadGremlins", 78), ("StolenGoods", 33), ("DemonSkulls", 100), ("AdditionalCheese", 100) })
        {
            var vault = Record(0x000800, New("BSC_CollectionVault"), $"BetterSkystoneCastle-{patch}.esp");
            var items = Items(patch, size).ToArray();
            (vault["Items"], vault["Pieces"]) = (new List(items), new List(items.Select((_, i) => new Shelf(i))));
            chests[vault] = full ? [.. items, new Item("Cheese")] : [];
            CollectionVaults.Add(vault);
        }
    }

    List AddShards(bool full)
    {
        const string Plugin = "BetterSkystoneCastle-Skyshards.esp";
        shards = Items("Skyshard", 108).ToArray();
        var found = new List(full ? shards.Append(new Item("Skyshard of another land")) : []);
        var map = Record(0x000EC8, New("BSC_SkyshardMap"), Plugin);
        (map["Shards"], map["AbsorbedShards"]) = (new List(shards), found);
        int next = 0;
        Record(0x000BDC, new List(new[] { 10, 15, 8, 12, 18, 10, 8, 12, 15 }.Select(size =>
        {
            var zone = New("BSC_SkyZone");
            zone["Members"] = Enumerable.Range(next, size).Cast<object>().ToArray();
            next += size;
            return zone;
        })), Plugin);
        return found;
    }

    // ---- The game

    public void Spend(int instructions) => time?.Ran(instructions);

    public object Cast(object value, string type) => Answered(value, type, Is(value, type));

    object Is(object value, string type)
    {
        if (Late > 0 && type.Equals("BSC_CollectionVault", StringComparison.OrdinalIgnoreCase) && CollectionVaults.Contains(value)) return null;
        string[] types = value switch
        {
            Papyrus.Instance script => [.. kinds[script], .. Engine],
            List => ["FormList"],
            Setting => ["GlobalVariable"],
            Follower => ["Actor", "ObjectReference"],
            Shelf => ["ObjectReference"],
            Bed => ["ReferenceAlias"],
            Text when value == (object)Nobody => ["Quest"],
            Text => ["Message"],
            Item => ["MiscObject"],
            _ => throw new NotSupportedException($"{value} as {type}"),
        };
        return types.Contains(type, StringComparer.OrdinalIgnoreCase) ? value : null;
    }

    Papyrus.Instance Script(string name)
    {
        if (!libraries.TryGetValue(name, out var script)) kinds[libraries[name] = script = new(Source(name), this)] = [name];
        return script;
    }

    static object[] Fill(int count, object with) => Enumerable.Repeat(with, count).ToArray();

    public object Call(object target, string function, object[] arguments) => Answered(target, function, Answer(target, function, arguments));

    object Answer(object target, string function, object[] arguments)
    {
        if (target is Papyrus.Library { Name: var own } && own.StartsWith("BSC_", StringComparison.Ordinal)) return Script(own).Call(function, arguments);
        if (target == Menu) return OfMenu(function, arguments);
        time?.Asked(function);
        switch (target, function)
        {
            case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return records.TryGetValue(((string)arguments[1], (int)arguments[0]), out var record) ? record : throw new KeyNotFoundException($"{arguments[0]:X6} of {arguments[1]}");
            case (Papyrus.Library { Name: "Game" }, "IsPluginInstalled"): return Patches;
            case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return new Follower("Player");
            case (Papyrus.Library { Name: "Utility" }, "GetCurrentGameTime"): return Now;
            case (Papyrus.Library { Name: "Utility" }, "Wait"): Late--; return null;
            case (Papyrus.Library { Name: "Utility" }, "CreateBoolArray"): return Fill((int)arguments[0], arguments.Length > 1 ? arguments[1] : false);
            case (Papyrus.Library { Name: "Utility" }, "CreateIntArray"): return Fill((int)arguments[0], arguments.Length > 1 ? arguments[1] : 0);
            case (Papyrus.Library { Name: "Utility" }, "CreateFormArray"): return Fill((int)arguments[0], null);
            case (Papyrus.Library { Name: "Math" }, "Ceiling"): return (int)Math.Ceiling(Convert.ToDouble(arguments[0]));
            case (Papyrus.Library { Name: "Math" }, "Floor"): return (int)Math.Floor(Convert.ToDouble(arguments[0]));
            case (List list, "ToArray"): return list.Items.ToArray();
            case (List list, "GetSize"): return list.Items.Length;
            case (List list, "GetAt"): return list.Items.ElementAtOrDefault((int)arguments[0]);
            case (List list, "Find"): return Array.IndexOf(list.Items, arguments[0]);
            case (Setting setting, "GetValueInt"): return setting.Value;
            case (Setting setting, "SetValueInt"): setting.Value = (int)arguments[0]; break;
            case (Text text, "GetName"): return text.Name;
            case (Follower who, "GetDisplayName"): return who.Name;
            case (Follower { Name: "Player" }, "GetItemCount"): return arguments[0] == key || arguments[0] == deed ? Carried.Count(i => i == arguments[0]) : arguments[0] == gold ? Gold : 1;
            case (Follower { Name: "Player" }, "RemoveItem") when arguments[0] == gold: Gold -= (int)arguments[1]; break;
            case (Text asked, "Show"): Shown.Add((asked.Name, arguments)); return 0; // the first answer
            case (Follower, "IsDead"): return false;
            case (Papyrus.Instance, "GetAliases"): return beds.ToArray<object>();
            case (Papyrus.Instance, "GetAlias"): return beds[(int)arguments[0]];
            case (Text hold, "GetAlias") when hold == Nobody: return new Bed();
            case (Bed bed, "GetReference"): return bed.Owner;
            case (Bed bed, "Clear"): bed.Owner = null; break;
            case (Papyrus.Instance chest, "GetContainerForms"): return chests[chest].Distinct().ToArray<object>();
            case (Papyrus.Instance chest, "GetItemCount"): return chests[chest].Count(i => arguments[0] is List list ? list.Items.Contains(i) : i == arguments[0]);
            case (Papyrus.Instance sign, "IsDisabled") when sign == Sign: return SignIsGone;
            case (Papyrus.Instance, "IsDisabled"): return true;
            case (Papyrus.Instance asker, "RegisterForSingleUpdateGameTime"): if (asker == Works) Awaited++; break;
            case (Shelf, "EnableNoWait" or "DisableNoWait"): break;
        }
        Changes.Add($"{(target is Papyrus.Instance script ? kinds[script][^1] : target)}.{function}");
        return null;
    }

    // ---- SkyUI

    object OfMenu(string function, object[] arguments)
    {
        switch (function)
        {
            case "SetCursorFillMode": step = (int)arguments[0]; return null;
            case "SetCursorPosition": cursor = (int)arguments[0]; return null;
            case "AddHeaderOption": return Add("header", (string)arguments[0], "", arguments.ElementAtOrDefault(1));
            case "AddEmptyOption": return Add("empty", "", "", null);
            case "AddTextOption": return Add("text", (string)arguments[0], (string)arguments[1], arguments.ElementAtOrDefault(2));
            case "AddToggleOption": return Add("toggle", (string)arguments[0], arguments[1].ToString(), arguments.ElementAtOrDefault(2));
            case "SetInfoText": Info = (string)arguments[0]; return null;
            case "SetTextOptionValue" or "SetToggleOptionValue" or "ForcePageReset" or "UnregisterForUpdate": return null;
            case "ShowMessage": return true;
            default: Changes.Add("BSC_ConfigMenu." + function); return null;
        }
    }

    int Add(string kind, string text, string value, object flags)
    {
        Spend(PerLine);
        if (cursor is < 0 or >= Rows) throw new InvalidOperationException($"no room for {text}: a page holds {Rows} lines");
        int option = cursor + number * 256;
        Lines.Add(new(option, kind, text, value, flags is 1));
        cursor += step;
        return option;
    }
}
