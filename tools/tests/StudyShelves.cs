using System.Text.RegularExpressions;
using CastleWorks;

namespace CastleTests;

/// <summary>The library beside the Dining Hall, with the real scripts of its register and of its hands. The shelves are those of the game: what their script does is written here in our words, in
/// the version of the game and in the one of the unofficial patch, as both were read on 2026-12-25.
/// Every script runs on its own, as in the game: it stops at each question, which is answered one frame later, and the others go on meanwhile. That the game answers several scripts in the same
/// frame is what this takes for granted: only the game can prove it.</summary>
sealed class StudyShelves : Papyrus.IHost
{
    /// <summary>A record.</summary>
    public sealed record Item(string Name, bool IsBook = true, string Model = @"Clutter\Books\Book01.nif");

    public sealed class Chest
    {
        public Dictionary<Item, int> Items { get; } = [];

        public int Count(Item item) => Items.GetValueOrDefault(item);

        public void Add(Item item, int count)
        {
            Items[item] = Count(item) + count;
            if (Items[item] == 0) Items.Remove(item);
        }
    }

    /// <summary>A copy that stands on a shelf, or that the player took.</summary>
    public sealed class Copy(Item item, Shelf shelf, int slot)
    {
        public Item Item { get; } = item;
        public Shelf Shelf { get; } = shelf;
        public int Slot { get; } = slot;
        public bool Gone, Taken, Blocked;
    }

    sealed record Marker(Shelf Shelf, int Slot);

    public sealed class Trigger
    {
        public string State = "WaitForBooks";
    }

    sealed record Text(string Name);

    sealed class Stopped : Exception;

    /// <summary>What the script of the game keeps about a shelf, as the properties that ours read.</summary>
    public sealed class Shelf
    {
        public Papyrus.Instance Script { get; init; }
        public Chest Inside { get; } = new();
        public Trigger Trigger { get; } = new();
        public int Size { get; init; }
        public string State = "";
        public bool Rejecting;
        /// The player has just closed it, and its script is not done yet.
        public bool Opened;

        public Item Book(int slot) => (Item)Script[$"PlacedBook{slot + 1:00}"];
        public void Write(int slot, Item item) => Script[$"PlacedBook{slot + 1:00}"] = item;
        public Copy Shown(int slot) => (Copy)Script[$"PlacedBook{slot + 1:00}Ref"];
        public void Show(int slot, Copy copy) => Script[$"PlacedBook{slot + 1:00}Ref"] = copy;
        public int Amount { get => (int)Script["CurrentBookAmount"]; set => Script["CurrentBookAmount"] = value; }
        public IEnumerable<Item> Written => Enumerable.Range(0, 18).Select(Book).Where(b => b != null);
        public IEnumerable<Copy> Standing => Enumerable.Range(0, 18).Select(Shown).Where(c => c != null);
    }

    /// <summary>A script at work: one of ours on a thread of its own, or one of the game as a list of steps, each with the frames before the next one.</summary>
    sealed class Stack
    {
        public double Wake;
        public double Order;
        public Papyrus.Instance Owner;
        public IEnumerator<int> Steps;
        public Thread Thread;
        public readonly SemaphoreSlim Go = new(0);
        public bool Over, Cut;
        public int Instructions, Calls;
        public Exception Failure;
    }

    static readonly HashSet<string> AtOnce = new(StringComparer.OrdinalIgnoreCase)
    {
        "GetFormFromFile", "DisableNoWait", "RegisterForSingleUpdate", "UnregisterForUpdate", "GoToState", "PluginName", "Get", "Spare", "GetDeed", "IsNeeded",
    };

    readonly Random random;
    readonly bool patched;
    readonly List<Stack> stacks = [];
    readonly Dictionary<Papyrus.Instance, double> updates = [];
    readonly Dictionary<Papyrus.Instance, Shelf> shelfOf = [];
    readonly SemaphoreSlim back = new(0);
    Stack running;

    public Papyrus.Instance All { get; }
    public Papyrus.Instance Register { get; }
    public List<Papyrus.Instance> Hands { get; } = [];
    public List<Shelf> Shelves { get; } = [];
    public Chest Spare { get; } = new();
    public Chest Player { get; } = new();
    /// <summary>What a script of the game has destroyed, because the player holds the copy that stood for it.</summary>
    public Chest Destroyed { get; } = new();
    public List<Item> Known { get; } = [];
    public Item Paper { get; } = new("Sealed letter", Model: @"Clutter\Books\Note01.nif");
    public Item Foreign { get; } = new("Book of another mod", Model: @"Mod\Tome.nif");
    public Item ForeignNote { get; } = new("Note of another mod", Model: @"Mod\Note.nif");
    public Item Needed { get; } = new("Book of a quest");
    public Item Deed { get; } = new("Deed of the castle");
    public List<string> Said { get; } = [];
    public string Answer { get; set; } = "Leave";
    public bool IsBuilt { get; set; } = true;
    public bool Attached { get; set; } = true;
    public double Now { get; private set; }
    /// <summary>How late the script of a shelf hears of a book, at most, in frames.</summary>
    public int Late { get; init; } = 4;

    public StudyShelves(int seed = 1, bool patched = false, int shelves = 80, int size = 11, int titles = 300, int hands = 8)
    {
        random = new(seed);
        this.patched = patched;
        for (int i = 0; i < titles; i++) Known.Add(new($"Title {i}"));
        Known.AddRange([Needed, Deed]);
        for (int i = 0; i < shelves; i++) Shelves.Add(MakeShelf(size));
        All = new(Read("BSC_StudyShelves"), this);
        for (int i = 0; i < hands; i++) Hands.Add(new(Read("BSC_ShelfHand"), this));
        Register = new([Read("BSC_Usable"), Read("BSC_StudyRegister")], this);
        All["Places"] = shelves * size;
        foreach (string name in new[] { "FullMessage", "NoMoreMessage", "LeftMessage", "NoneMessage", "AlreadyFullMessage", "BackMessage", "NothingBackMessage", "BackLeftMessage" }) All[name] = new Text(name);
        foreach (string name in new[] { "Menu", "NotBuiltMessage", "BusyMessage" }) Register[name] = new Text(name);
    }

    /// <summary>The states of BSC_Usable are left out: a test calls what they lead to.</summary>
    static string Read(string script) => Regex.Replace(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")), @"^(Auto )?State \w+.*?^EndState\s*$", "",
        RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    Shelf MakeShelf(int size)
    {
        var lines = Enumerable.Range(1, 18).SelectMany(i => new[] { $"Form Property PlacedBook{i:00} Auto", $"ObjectReference Property PlacedBook{i:00}Ref Auto", $"ObjectReference Property BookMarker{i:00} Auto" })
            .Concat(Enumerable.Range(1, 4).Select(i => $"ObjectReference Property BookShelfTrigger{i:00}Ref Auto"))
            .Concat(["Int Property MaxBooksAllowed Auto", "Int Property CurrentBookAmount Auto", "Bool Property AlreadyLoaded Auto"]);
        var shelf = new Shelf { Script = new(string.Join('\n', lines), this), Size = size };
        shelfOf[shelf.Script] = shelf;
        for (int i = 0; i < size; i++) shelf.Script[$"BookMarker{i + 1:00}"] = new Marker(shelf, i);
        shelf.Script["BookShelfTrigger01Ref"] = shelf.Trigger;
        shelf.Script["MaxBooksAllowed"] = size;
        shelf.Script["AlreadyLoaded"] = true;
        return shelf;
    }

    // ---- Time

    void Start(double frames, IEnumerable<int> steps) => stacks.Add(new() { Wake = Now + frames, Order = random.NextDouble(), Steps = steps.GetEnumerator() });

    void Start(double frames, Papyrus.Instance owner, string function, object[] arguments)
    {
        var stack = new Stack { Wake = Now + frames, Order = random.NextDouble(), Owner = owner };
        stack.Thread = new(() =>
        {
            stack.Go.Wait();
            try
            {
                if (stack.Cut) throw new Stopped();
                owner.Call(function, arguments);
            }
            catch (Stopped) { }
            catch (Exception failure) { stack.Failure = failure; }
            stack.Over = true;
            back.Release();
        }, 1 << 20) { IsBackground = true };
        stack.Thread.Start();
        stacks.Add(stack);
    }

    void Resume(Stack stack)
    {
        running = stack;
        if (stack.Steps != null)
        {
            if (stack.Steps.MoveNext()) (stack.Wake, stack.Order) = (Now + stack.Steps.Current, random.NextDouble());
            else stack.Over = true;
        }
        else
        {
            stack.Go.Release();
            back.Wait();
        }
        running = null;
        if (stack.Over) stacks.Remove(stack);
        if (stack.Failure != null) throw new InvalidOperationException($"{stack.Failure.Message} at frame {Now}", stack.Failure);
    }

    /// <summary>The script that runs waits: the hundred instructions of a frame count too.</summary>
    void Pause(double frames)
    {
        var stack = running;
        stack.Calls++;
        (stack.Wake, stack.Order) = (Now + frames + stack.Instructions / ScriptTime.InstructionsPerFrame, random.NextDouble());
        stack.Instructions %= ScriptTime.InstructionsPerFrame;
        back.Release();
        stack.Go.Wait();
        if (stack.Cut) throw new Stopped();
    }

    /// <summary>One thing happens. False when nothing will any more.</summary>
    public bool Step()
    {
        var next = stacks.MinBy(s => (s.Wake, s.Order));
        var update = updates.Count == 0 ? default : updates.MinBy(u => u.Value);
        if (next == null && update.Key == null) return false;
        if (update.Key != null && (next == null || update.Value <= next.Wake))
        {
            Now = Math.Max(Now, update.Value);
            updates.Remove(update.Key);
            Start(0, update.Key, "OnUpdate", []);
            return true;
        }
        Now = Math.Max(Now, next.Wake);
        Resume(next);
        return true;
    }

    public void Until(double frame)
    {
        while (stacks.Any(s => s.Wake <= frame) || updates.Values.Any(u => u <= frame)) Step();
        Now = Math.Max(Now, frame);
    }

    public void Settle(int minutes = 10)
    {
        double limit = Now + minutes * 60 * ScriptTime.FramesPerSecond;
        while (Step())
            if (Now > limit) throw new TimeoutException($"still at work after {minutes} minutes");
    }

    /// <summary>Scripts of ours that a new version of the mod stops where they are. Those of the game go on.</summary>
    public int Cut(Func<Papyrus.Instance, bool> which)
    {
        var all = stacks.Where(s => s.Owner != null && which(s.Owner)).ToList();
        foreach (var stack in all)
        {
            stack.Cut = true;
            Resume(stack);
        }
        return all.Count;
    }

    // ---- What the player does

    /// <summary>He uses the register. Gives the frames until the menu shows, or the message that takes its place.</summary>
    public int Open(string answer)
    {
        Answer = answer;
        var (before, said) = (Now, Said.Count);
        Start(0, Register, "Use", []);
        while (Said.Count == said && Step()) { }
        return (int)(Now - before);
    }

    /// <summary>He uses the register, and the job is under way.</summary>
    public void Begin(string answer)
    {
        Open(answer);
        while (!IsBusy)
            if (!Step()) throw new InvalidOperationException($"{answer} began nothing: {Said[^1]}");
    }

    /// <summary>He uses the register, and waits for the end. Gives the seconds of the job.</summary>
    public double Do(string answer)
    {
        Open(answer);
        double before = Now;
        while (IsBusy || stacks.Any(s => s.Owner == Register)) Step();
        double seconds = (Now - before) / ScriptTime.FramesPerSecond;
        Settle();
        return seconds;
    }

    public bool IsBusy => (int)All["Job"] != 0;

    public void WalkIn()
    {
        Start(0, All, "CountStrangers", []);
        Settle();
    }

    /// <summary>He opens a shelf, puts books there or takes some, and closes it. He is not so quick that he opens it again before its script is done: the game alone loses books then.</summary>
    public void Use(Shelf shelf, Dictionary<Item, int> given, int taken)
    {
        if (shelf.State == "PickingUp" || shelf.Opened) return;
        shelf.Opened = true;
        Start(0, Activated(shelf, given, taken));
    }

    IEnumerable<int> Activated(Shelf shelf, Dictionary<Item, int> given, int taken)
    {
        if (patched) shelf.Amount = shelf.Written.Count();
        foreach (var copy in shelf.Standing) copy.Blocked = true;
        yield return 2;
        shelf.Trigger.State = "IgnoreBooks";
        yield return 10; // no menu opens faster than this, and no hand moves a book before it has
        foreach (var (item, count) in given)
        {
            int most = Math.Min(count, Player.Count(item));
            if (most > 0) Move(item, most, Player, shelf.Inside);
        }
        for (int i = 0; i < taken && shelf.Inside.Items.Count > 0; i++) Move(shelf.Inside.Items.Keys.OrderBy(k => k.Name).ElementAt(random.Next(shelf.Inside.Items.Count)), 1, shelf.Inside, Player);
        yield return 15;
        if (patched && !shelf.Written.Any())
        {
            foreach (var (item, count) in shelf.Inside.Items.ToList()) Move(item, count, shelf.Inside, Player);
            yield return 15;
            shelf.Amount = 0;
        }
        if (shelf.State != "PlacingBooks")
        {
            shelf.State = "PlacingBooks";
            for (int slot = 0; slot < 18; slot++)
            {
                if (shelf.Shown(slot) is { } old)
                {
                    yield return 2;
                    TakeOff(old, 1);
                }
                Copy placed = null;
                if (shelf.Book(slot) is { } book && slot < shelf.Size)
                {
                    yield return 2;
                    placed = new(book, shelf, slot);
                }
                shelf.Show(slot, placed);
            }
            yield return 1 + shelf.Standing.Count(); // it gives the books back to the player one at a time
            foreach (var copy in shelf.Standing) copy.Blocked = false;
            shelf.State = "";
        }
        shelf.Trigger.State = "WaitForBooks";
        shelf.Opened = false;
    }

    /// <summary>He takes a book that stands on a shelf.</summary>
    public bool Take(Copy copy)
    {
        if (copy.Gone || copy.Taken || copy.Blocked || copy.Shelf.Opened) return false;
        copy.Taken = true;
        Player.Add(copy.Item, 1);
        Start(random.Next(1, Late + 1), Leaves(copy));
        return true;
    }

    // ---- What the script of a shelf does

    /// <summary>A copy is no longer in the trigger of its shelf: taken by the player, or taken off.</summary>
    IEnumerable<int> Leaves(Copy copy)
    {
        var shelf = copy.Shelf;
        if (shelf.Trigger.State == "IgnoreBooks" || !Attached) yield break;
        yield return 1;
        if (!patched)
        {
            if (shelf.Inside.Count(copy.Item) < 1) yield break;
            Move(copy.Item, 1, shelf.Inside, Destroyed);
            yield return 1;
            shelf.Amount--;
            Forget(shelf, copy.Item, 1);
            yield break;
        }
        int slot = Enumerable.Range(0, 18).FirstOrDefault(s => shelf.Shown(s) == copy, -1);
        if (slot < 0) yield break;
        shelf.Write(slot, null);
        shelf.Show(slot, null);
        shelf.State = "PickingUp";
        foreach (var other in shelf.Standing) other.Blocked = true;
        yield return 1;
        if (shelf.Inside.Count(copy.Item) > 0) Move(copy.Item, 1, shelf.Inside, Destroyed);
        yield return 15;
        foreach (var other in shelf.Standing) other.Blocked = false;
        shelf.State = "";
    }

    void TakeOff(Copy copy, int late)
    {
        if (copy.Gone) return;
        copy.Gone = true;
        if (!copy.Taken) Start(random.Next(1, late + 1), Leaves(copy));
    }

    static void Forget(Shelf shelf, Item item, int count)
    {
        for (; count > 0; count--)
        {
            int slot = Enumerable.Range(0, 18).FirstOrDefault(s => shelf.Book(s) == item, -1);
            if (slot >= 0) shelf.Write(slot, null);
        }
    }

    void Move(Item item, int count, Chest from, Chest to)
    {
        count = Math.Min(count, from.Count(item));
        if (count <= 0) return;
        from.Add(item, -count);
        to.Add(item, count);
        if (Shelves.Find(s => s.Inside == from) is { } left) Start(random.Next(0, Late + 1), Removed(left, item, count));
        if (Shelves.Find(s => s.Inside == to) is { } entered) Start(random.Next(0, Late + 1), Added(entered, item, count));
    }

    IEnumerable<int> Removed(Shelf shelf, Item item, int count)
    {
        if (patched && shelf.State == "PickingUp") shelf.Amount -= count;
        else if (shelf.Rejecting) shelf.Rejecting = false;
        else
        {
            Forget(shelf, item, count);
            shelf.Amount -= count;
        }
        yield break;
    }

    IEnumerable<int> Added(Shelf shelf, Item item, int count)
    {
        if (count + shelf.Amount <= shelf.Size)
        {
            for (int i = 0; i < count; i++)
            {
                int slot = Enumerable.Range(0, 18).FirstOrDefault(s => shelf.Book(s) == null, -1);
                if (slot >= 0) shelf.Write(slot, item);
            }
            shelf.Amount += count;
            yield break;
        }
        yield return 1;
        shelf.Rejecting = true;
        Move(item, count, shelf.Inside, Player);
    }

    // ---- What the game answers

    public object Cast(object value, string type) => type.ToLowerInvariant() switch
    {
        "book" => value is Item { IsBook: true } ? value : null,
        "playerbookshelfcontainerscript" => value is Papyrus.Instance shelf && shelfOf.ContainsKey(shelf) ? value : null,
        "bsc_shelfhand" => value is Papyrus.Instance hand && Hands.Contains(hand) ? value : null,
        _ => value,
    };

    public void Spend(int instructions)
    {
        if (running != null) running.Instructions += instructions;
    }

    public object Call(object target, string function, object[] arguments)
    {
        if (function == "Wait")
        {
            Pause(Math.Max(1, Math.Ceiling(Convert.ToDouble(arguments[0]) * ScriptTime.FramesPerSecond)));
            return null;
        }
        if (function == "Show")
        {
            var text = (Text)target;
            Said.Add(string.Join(' ', arguments.Select(a => a.ToString()).Prepend(text.Name)));
            Pause(1);
            return text.Name == "Menu" ? Array.IndexOf(StudyShelvesWriter.MenuButtons, Answer) : 0;
        }
        // The question goes out, then the frame passes, then the script has the answer: what it moves is moved at once.
        object answer = Do(target, function, arguments);
        // A function of BSC_Library: it only runs instructions, unless a quest looks for the book.
        if (function == "IsNeeded") Spend(12);
        if (!AtOnce.Contains(function) || answer is true && function == "IsNeeded") Pause(1);
        return answer;
    }

    object Do(object target, string function, object[] arguments)
    {
        if (target is Papyrus.Instance asked && shelfOf.TryGetValue(asked, out var shelf))
            return function switch
            {
                "GetState" => shelf.State,
                "GoToState" => shelf.State = (string)arguments[0],
                "UnBlockActivate" => shelf.Standing.Select(c => c.Blocked = false).ToList(),
                _ => InChest(shelf.Inside, function, arguments),
            };
        return target switch
        {
            Chest chest => InChest(chest, function, arguments),
            Trigger trigger when function == "GoToState" => trigger.State = (string)arguments[0],
            Marker marker when function == "PlaceAtMe" => new Copy((Item)arguments[0], marker.Shelf, marker.Slot),
            Copy copy => OfCopy(copy, function, arguments),
            object[] list => function switch { "ToArray" => list.ToArray(), "GetSize" => list.Length, "GetAt" => list[(int)arguments[0]], _ => throw new NotSupportedException(function) },
            Item item when function == "GetWorldModelPath" => item.Model,
            string room when room == "Room" && function == "IsAttached" => Attached,
            string library when library == "Library" => function switch
            {
                "GuardedForms" => new object[] { Needed },
                "IsNeeded" => Equals(arguments[0], Needed),
                "IsBuilt" => IsBuilt,
                _ => throw new NotSupportedException(function),
            },
            Papyrus.Instance self => OfScript(self, function, arguments),
            Papyrus.Library { Name: var name } => (name.ToLowerInvariant(), function) switch
            {
                ("game", "GetFormFromFile") => (int)arguments[0] switch
                {
                    0x0F0370 => All,
                    0x0F0371 => Shelves.Select(s => (object)s.Script).ToArray(),
                    0x0F0372 => Hands.ToArray<object>(),
                    0x0F0373 => Known.ToArray<object>(),
                    var other => throw new NotSupportedException($"{other:X6}"),
                },
                ("bsc_hall", "PluginName") => "BetterSkystoneCastle.esp",
                ("bsc_studyshelves", "Get") => All,
                ("bsc_library", "Get") => "Library",
                ("bsc_library", "Spare") => Spare,
                ("bsc_library", "RouteList") => Known.Append(Paper).ToArray<object>(),
                ("bsc_questitems", "HeldBy") => new object[] { Needed },
                ("bsc_castle", "GetDeed") => Deed,
                ("stringutil", "Find") => ((string)arguments[0]).IndexOf((string)arguments[1], StringComparison.OrdinalIgnoreCase),
                ("utility", "CreateIntArray") => Enumerable.Repeat<object>(0, (int)arguments[0]).ToArray(),
                _ => throw new NotSupportedException($"{name}.{function}"),
            },
            _ => throw new NotSupportedException($"{target}.{function}"),
        };
    }

    object OfScript(Papyrus.Instance self, string function, object[] arguments)
    {
        switch (function)
        {
            case "RegisterForSingleUpdate": updates[self] = Now + Convert.ToDouble(arguments[0]) * ScriptTime.FramesPerSecond; return null;
            case "GetParentCell": return "Room";
            case "GoToState": return null;
            default: throw new NotSupportedException(function);
        }
    }

    object OfCopy(Copy copy, string function, object[] arguments)
    {
        switch (function)
        {
            case "GetBaseObject": return copy.Item;
            case "GetParentCell": return copy.Taken || copy.Gone ? null : "Room";
            case "IsDisabled": return copy.Gone;
            case "GetDistance": return copy.Shelf == ((Marker)arguments[0]).Shelf && copy.Slot == ((Marker)arguments[0]).Slot ? 0.0 : 1000.0;
            case "IsActivationBlocked": return copy.Blocked;
            case "DisableNoWait" or "Delete": TakeOff(copy, Late); return null;
            default: throw new NotSupportedException(function);
        }
    }

    object InChest(Chest chest, string function, object[] arguments)
    {
        switch (function)
        {
            case "GetItemCount": return arguments[0] is object[] list ? list.Cast<Item>().Distinct().Sum(chest.Count) : chest.Count((Item)arguments[0]);
            case "GetNumItems": return chest.Items.Count;
            case "GetContainerForms": return chest.Items.Keys.ToArray<object>();
            case "RemoveItem":
                Move((Item)arguments[0], (int)arguments[1], chest, arguments.Length < 4 || arguments[3] == null ? Destroyed : arguments[3] as Chest ?? shelfOf[(Papyrus.Instance)arguments[3]].Inside);
                return null;
            default: throw new NotSupportedException(function);
        }
    }

    // ---- What the tests look at

    /// <summary>Every book there is, wherever it is. What the script of a shelf destroyed stood for a copy that the player holds: it counts on neither side.</summary>
    public Dictionary<Item, int> Total() => Shelves.Select(s => s.Inside).Append(Spare).Append(Player).SelectMany(c => c.Items).GroupBy(i => i.Key, i => i.Value).ToDictionary(g => g.Key, g => g.Sum());

    /// <summary>A copy that stands on a shelf before anything happens.</summary>
    public void Stand(Shelf shelf, int slot, Item item) => shelf.Show(slot, new(item, shelf, slot));

    public int OnShelves => Shelves.Sum(s => s.Inside.Items.Values.Sum());

    /// <summary>What is wrong with a shelf at rest: it shows each book that it holds, once, and nothing else.</summary>
    public IEnumerable<string> Problems() => Shelves.SelectMany((shelf, i) => Problems(shelf).Select(p => $"shelf {i}: {p}"));

    static IEnumerable<string> Problems(Shelf shelf)
    {
        string List(IEnumerable<Item> items) => string.Join(", ", items.Select(b => b.Name).Order(StringComparer.Ordinal));
        string held = List(shelf.Inside.Items.SelectMany(i => Enumerable.Repeat(i.Key, i.Value))), written = List(shelf.Written), shown = List(shelf.Standing.Select(c => c.Item));
        if (held != written) yield return $"holds [{held}] and has written [{written}]";
        if (held != shown) yield return $"holds [{held}] and shows [{shown}]";
        if (shelf.Standing.Any(c => c.Gone || c.Taken)) yield return "shows a copy that is gone";
        if (shelf.Standing.Any(c => c.Blocked)) yield return "keeps its books from the player";
        if (shelf.Amount != shelf.Written.Count()) yield return $"counts {shelf.Amount} for {shelf.Written.Count()}";
        if (shelf.State != "") yield return $"stays in the state {shelf.State}";
        if (shelf.Trigger.State != "WaitForBooks") yield return "does not see its books leave";
    }
}
