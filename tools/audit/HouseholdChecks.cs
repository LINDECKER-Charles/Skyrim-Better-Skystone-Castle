using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>People of the castle and what the rooms do: everyone can be hired or invited, has somewhere to go, and every menu has a button for each of its choices.</summary>
sealed class HouseholdChecks
{
    /// <summary>Aliases of each quest of people as saves know them: by their number, from 0. A save keeps who stands in each one, so new aliases come
    /// after these, and none of these ever changes its number. Append only.</summary>
    static readonly Dictionary<string, string[]> SavedAliases = new()
    {
        ["BSC_HouseholdQuest"] = new[]
        {
            "ThroneGuardSouth", "StairGuard", "ThroneGuardNorth", "YardGuard", "Captain", "Envoy", "Chef", "Server", "Bard", "Gardener", "StableHand", "Barmaid",
            "Synette", "Frelene", "Allena", "Helviane", "Sosia", "Outcast", "Durgash", "Rime",
        }.Concat(Enumerable.Range(1, 30).Select(n => "Guest" + n)).ToArray(),
        ["BSC_TableServiceQuest"] = new[] { "Server", "Waitress", "Diner" },
    };

    readonly PluginSet plugins;
    readonly Report report;
    readonly IQuestGetter quest;
    readonly IScriptEntryGetter household;
    readonly ILookup<string, (IPlacedObjectGetter Placed, IScriptEntryGetter Script)> scripted;

    HouseholdChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
        quest = QuestOf(plugins);
        household = quest.Script("BSC_Household");
        scripted = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(p => p.FormKey.ModKey == plugins.Main.ModKey && p.VirtualMachineAdapter != null)
            .SelectMany(p => p.VirtualMachineAdapter.Scripts.Select(s => (p, s))).ToLookup(s => s.s.Name);
    }

    /// <summary>Everyone who can be hired.</summary>
    public static IReadOnlyList<FormKey> Staff(PluginSet plugins) => QuestOf(plugins).Script("BSC_Household").Many("Staff");

    static IQuestGetter QuestOf(PluginSet plugins) => (IQuestGetter)plugins.Records[PurchaseChecks.QuestScript(plugins).One("Household")];

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new HouseholdChecks(plugins, report);
        var staff = Staff(plugins);
        var people = staff.Select(checks.CheckPerson).Concat(checks.household.Many("Rooms").SelectMany(checks.CheckRoom)).ToList();
        foreach (var twice in people.GroupBy(p => p).Where(g => g.Count() > 1)) report.Problem($"{plugins.Records[twice.Key]} is hired or invited in two ways");
        checks.CheckAliases(people);
        checks.CheckRegister(checks.household.Many("Rooms"));
        foreach (var saved in plugins.Main.Quests.Where(q => q.EditorID != null && SavedAliases.ContainsKey(q.EditorID))) checks.CheckAliasNumbers(saved);
        checks.CheckWaitresses(staff);
        BedChecks.Run(plugins, report, staff.Select(s => plugins.OnlyScript(s).One("Who")).ToHashSet());
        if (checks.household.Many("Caterers") is not { Count: > 0 } caterers || caterers.Except(staff).Any()) report.Problem("nobody who can be hired sells food and drink to the guests");
        checks.CheckServices(staff);
        checks.CheckMenus();
        checks.CheckAccounts(staff);
        report.Note($"{staff.Count} people for hire, {people.Count - staff.Count} guests, {checks.quest.Aliases.Count} of them with a day of their own");
    }

    /// <returns>The actor.</returns>
    FormKey CheckPerson(FormKey key)
    {
        var script = plugins.OnlyScript(key);
        var actor = script.One("Who");
        if (script.One("Shown") != actor) report.Problem($"hiring {script.Title()} shows someone else");
        if (!PurchaseChecks.StartsDisabled(plugins, actor)) report.Problem($"{script.Title()} is there before being hired");
        CheckContract(key, script);
        if (script.One("Quarters").IsNull != script.One("NoQuartersMessage").IsNull) report.Problem($"{script.Title()} waits for quarters without a word, or the other way round");
        return actor;
    }

    /// Units between a page and its contract, whose trigger stands in front of it.
    const float PageReach = 32;

    /// The page and what is activated over it leave the boards together, with the marker that BSC_Person finds by its link.
    void CheckContract(FormKey key, IScriptEntryGetter person)
    {
        var contracts = scripted["BSC_Contract"].Where(c => c.Script.One("Person") == key).Select(c => c.Placed).ToList();
        if (contracts.Count != 1)
        {
            report.Problem($"{person.Title()} does not have one contract");
            return;
        }
        var linked = ((IPlacedObjectGetter)plugins.Records[key]).LinkedReferences.Where(l => l.KeywordOrReference.IsNull).Select(l => l.Reference.FormKey).ToList();
        if (linked.Count != 1 || !plugins.Records.ContainsKey(linked[0]))
        {
            report.Problem($"{person.Title()} has no marker that takes the page off the boards");
            return;
        }
        var pieces = plugins.Followers[linked[0]].ToList();
        if (!PurchaseChecks.StartsDisabled(plugins, linked[0])) report.Problem($"{person.Title()} cannot be hired: the page is off the boards from the start");
        if (pieces.All(p => p.FormKey != contracts[0].FormKey) || pieces.Any(p => p.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent) != true)) report.Problem($"{person.Title()} still has a page on the boards once hired");
        // The activator shows nothing: what is seen is another piece, right behind it.
        var at = contracts[0].Placement.Position;
        if (!pieces.Any(p => p.FormKey != contracts[0].FormKey && p.Placement != null && (p.Placement.Position - at).Magnitude < PageReach && plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(p.Base.FormKey, out var sheet) && sheet is IModeledGetter { Model: not null } and not IActivatorGetter))
            report.Problem($"{person.Title()} still has a page to see on the boards once hired: nothing there but the contract follows its marker");
    }

    /// The pages of the people hired are gone: the book is the only way to call them or to end their contract.
    void CheckAccounts(IReadOnlyList<FormKey> staff)
    {
        const string Book = "BSC_AccountBook";
        var books = scripted[Book].ToList();
        if (books.Count != 1)
        {
            report.Problem($"{books.Count} books of accounts, not one");
            return;
        }
        var (placed, script) = books[0];
        CheckMenu(placed, script, "Summary", 2);
        if (placed.LinkedReferences.Count != 1 || !plugins.Records.ContainsKey(placed.LinkedReferences[0].Reference.FormKey)) report.Problem($"{placed} has nowhere to call people to");

        var (lists, questions) = (plugins.Sources.LookedUpIn(Book, "PeopleOf"), plugins.Sources.LookedUpIn(Book, "QuestionAbout"));
        if (lists.Count != questions.Count || plugins.Sources.LookedUpIn(Book, "OpenContracts") is not [var trades]) report.Problem($"{Book} does not look for as many menus as lists");
        else
        {
            CheckButtons(placed, Own(trades), lists.Count + 1);
            var named = new List<FormKey>();
            foreach (var (list, question) in lists.Zip(questions))
            {
                var items = (plugins.Records.GetValueOrDefault(Own(list)) as IFormListGetter)?.Items.Select(i => i.FormKey).ToList() ?? [];
                CheckButtons(placed, Own(question), items.Count / 2 + 1);
                named.AddRange(items.Where((_, i) => i % 2 == 0));
                foreach (var menu in items.Where((_, i) => i % 2 == 1)) CheckButtons(placed, menu, 3);
            }
            if (named.Count != staff.Count || !named.ToHashSet().SetEquals(staff)) report.Problem($"{placed} does not name everyone for hire once");
        }
    }

    FormKey Own(uint id) => new(plugins.Main.ModKey, id);

    /// <returns>The guests.</returns>
    IReadOnlyList<FormKey> CheckRoom(FormKey key)
    {
        var script = plugins.OnlyScript(key);
        var guests = script.Many("Guests");
        if (new[] { script.Numbers("Rents").Count, script.Numbers("Spendings").Count, script.Numbers("Tips").Count, script.Many("Gifts").Count, script.Numbers("GiftCounts").Count, script.Many("LivingMessages").Count }.Any(count => count != guests.Count))
            report.Problem($"{plugins.Records[key]}: rents, spendings, tips, gifts or messages do not line up with the guests");
        foreach (var living in script.Many("LivingMessages")) CheckButtons(plugins.Records[key], living, 2);
        foreach (var guest in guests.Where(g => !PurchaseChecks.StartsDisabled(plugins, g))) report.Problem($"{plugins.Records[guest]} is there before being invited");
        CheckMenu(plugins.Records[key], script, "Menu", guests.Count + 2);
        return guests;
    }

    /// The register reads its lists by the rank of each room, and of each guest room after room: one missing would shift every name after it.
    /// The works always place it, since its spot in the layout must be used: a plugin that the works were not replayed on yet has none.
    void CheckRegister(IReadOnlyList<FormKey> rooms)
    {
        var registers = scripted["BSC_GuestRegister"].ToList();
        if (registers.Count > 1) report.Problem($"{registers.Count} guest registers, not one");
        var guests = rooms.SelectMany(r => plugins.OnlyScript(r).Many("Guests")).ToList();
        foreach (var (placed, script) in registers)
        {
            if (script.One("Household") != quest.FormKey) report.Problem($"{placed} reads the rooms of another household");
            var names = script.Texts("Names");
            if (script.Texts("RoomTitles").Count != rooms.Count || new[] { names, script.Texts("Trades"), script.Texts("GiftNames") }.Any(l => l.Count != guests.Count))
                report.Problem($"{placed}: the lists of the guest register do not line up with the guest rooms");
            else
                foreach (var (guest, name) in guests.Zip(names).Where(g => NameOf(g.First) != g.Second))
                    report.Problem($"{placed} gives the name {name} to {plugins.Records[guest]}");

            var wings = script.Texts("Wings");
            var starts = script.Numbers("WingStarts");
            if (wings.Count == 0 || starts.Count != wings.Count || starts[0] != 0 || starts.Zip(starts.Skip(1)).Any(s => s.First >= s.Second) || starts[^1] >= rooms.Count)
                report.Problem($"{placed}: the wings of the guest register do not split the rooms");
            CheckMenu(placed, script, "Menu", wings.Count + 1);
        }
    }

    string NameOf(FormKey placed) => plugins.Links.Resolve<INpcGetter>(((IPlacedNpcGetter)plugins.Records[placed]).Base.FormKey).Name?.String;

    /// Whoever has a day of their own is one of us, and each place they go to is known to the game when they are elsewhere.
    void CheckAliases(IReadOnlyCollection<FormKey> people)
    {
        var guests = household.Many("Rooms").SelectMany(r => plugins.OnlyScript(r).Many("Guests")).ToHashSet();
        foreach (var alias in quest.Aliases)
        {
            string name = $"alias {alias.Name}";
            var actor = alias.ForcedReference.FormKey;
            if (!people.Contains(actor)) report.Problem($"{name} is nobody of the household");
            if (alias.Flags?.HasFlag(QuestAlias.Flag.Optional) != true) report.Problem($"{name} would keep the household from starting");
            var day = alias.PackageData.Select(p => (IPackageGetter)plugins.Records[p.FormKey]).ToList();
            if (guests.Remove(actor) && (day.Count == 0 || day[^1].Conditions.Count > 0 || day[^1].ScheduleHour >= 0)) report.Problem($"{name} has nothing to do at some hours");
            foreach (var package in day)
                foreach (var place in Places(package).Concat(VisitChecks.Stops(plugins, package)))
                    if (!plugins.Links.TryResolve<IPlacedGetter>(place, out var marker) || (((ISkyrimMajorRecordGetter)marker).MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0)
                        report.Problem($"{package} leads to {place}, which is not a persistent reference");
        }
        foreach (var guest in guests) report.Problem($"{plugins.Records[guest]} has no day of their own");
    }

    void CheckAliasNumbers(IQuestGetter people)
    {
        var known = SavedAliases[people.EditorID];
        foreach (var alias in people.Aliases)
        {
            int saved = Array.IndexOf(known, alias.Name);
            if (saved >= 0 && alias.ID != saved) report.Problem($"alias {alias.Name} is number {alias.ID}, saves know it as number {saved}");
            else if (saved < 0 && alias.ID < known.Length) report.Problem($"alias {alias.Name} takes number {alias.ID}, which saves know as {known[alias.ID]}");
        }
        foreach (var twice in people.Aliases.GroupBy(a => a.ID).Where(g => g.Count() > 1)) report.Problem($"two aliases of {people.EditorID} are number {twice.Key}");
    }

    /// Whoever waits at the tables is someone for hire, and the quest is where its script looks for it.
    void CheckWaitresses(IReadOnlyCollection<FormKey> staff)
    {
        var hired = staff.Select(s => plugins.OnlyScript(s).One("Who")).ToHashSet();
        foreach (var service in plugins.Main.Quests.Where(q => q.VirtualMachineAdapter != null))
        {
            if (service.VirtualMachineAdapter.Scripts.Any(s => s.Name == "BSC_TableService"))
            {
                if (service.FormKey.ID != plugins.Sources.LookedUp("BSC_TableService")) report.Problem($"{service} is not where BSC_TableService looks for it");
                if (service.Script("BSC_TableService").Many("Staff").Except(staff).Any()) report.Problem($"{service} lists someone who cannot be hired");
            }
            foreach (var scripted in service.VirtualMachineAdapter.Aliases)
                foreach (var script in scripted.Scripts.Where(s => s.Name == "BSC_Waitress"))
                {
                    var alias = service.Aliases.FirstOrDefault(a => a.ID == scripted.Property.Alias);
                    string name = $"{service}: alias {alias?.Name}";
                    if (alias == null || !hired.Contains(alias.ForcedReference.FormKey)) report.Problem($"{name} waits at the tables, and is nobody for hire");
                    CheckMenu(name, script, "Menu", 4);
                    CheckChoices(name, script, "DrinkMenu", script.Many("Drinks").Count, script.Numbers("DrinkPrices").Count);
                }
        }
    }

    /// <summary>References that a package leads to.</summary>
    public static IEnumerable<FormKey> Places(IPackageGetter package) =>
        package.Data.Values.OfType<IPackageDataLocationGetter>().Select(d => d.Location.Target).OfType<ILocationTargetGetter>().Select(t => t.Link.FormKey);

    void CheckServices(IReadOnlyCollection<FormKey> staff)
    {
        foreach (var (placed, script) in scripted.Where(g => plugins.Sources.Extends(g.Key, "BSC_Service")).SelectMany(g => g))
        {
            var workers = script.Many("Workers");
            if (workers.Except(staff).Any()) report.Problem($"{placed} needs someone who cannot be hired");
            if (workers.Count > 0 && script.One("NobodyMessage").IsNull) report.Problem($"{placed} does not say who is missing");
            if (script.Number("RestHours") > 0 && script.One("NotYetMessage").IsNull) report.Problem($"{placed} does not say when it can be used again");
        }
    }

    // ---- Menus: one button per choice, then one to leave

    void CheckMenus()
    {
        foreach (var (placed, script) in scripted["BSC_Kitchen"])
        {
            CheckChoices(placed, script, script.Numbers("Prices").Count, script.Many("Meals").Count, script.Many("Dishes").Count);
            if (script.Many("Dishes").Append(script.One("Laid")).Any(m => !PurchaseChecks.StartsDisabled(plugins, m))) report.Problem($"{placed}: a meal is served from the start");
            if (script.Many("Dishes").Append(script.One("Laid")).Select(m => plugins.Followers[m].Count()).Distinct().Count() != 1) report.Problem($"{placed}: some plates are missing");
        }
        foreach (var (placed, script) in scripted["BSC_Harvest"]) CheckChoices(placed, script, script.Many("Crops").Count);
        foreach (var (placed, script) in scripted["BSC_Carriage"]) CheckChoices(placed, script, script.Many("Destinations").Count);
        foreach (var (placed, script) in scripted["BSC_BountyBook"]) CheckChoices(placed, script, script.Many("Holds").Count);
        foreach (var (placed, script) in scripted["BSC_WarTable"])
            CheckChoices(placed, script, script.Numbers("Needed").Count, script.Numbers("Days").Count, script.Numbers("Danger").Count, script.Many("Loot").Count);
        foreach (var (placed, script) in scripted["BSC_Study"]) CheckStudy(placed, script);
    }

    void CheckStudy(IPlacedObjectGetter placed, IScriptEntryGetter script)
    {
        var menus = script.Many("Menus");
        int skills = (int)script.Number("SkillsPerSchool");
        if (script.Texts("Skills").Count != menus.Count * skills) report.Problem($"{placed}: the skills do not line up with the menus");
        foreach (var menu in menus) CheckButtons(placed, menu, skills + 1);
        if (menus.Count > 1) CheckMenu(placed, script, "SchoolMenu", menus.Count + 1);
    }

    void CheckChoices(object owner, IScriptEntryGetter script, params int[] choices) => CheckChoices(owner, script, "Menu", choices);

    void CheckChoices(object owner, IScriptEntryGetter script, string menu, params int[] choices)
    {
        if (choices.Distinct().Count() != 1) report.Problem($"{owner}: the lists of {script.Name} do not line up");
        else CheckMenu(owner, script, menu, choices[0] + 1);
    }

    void CheckMenu(object owner, IScriptEntryGetter script, string property, int buttons) => CheckButtons(owner, script.One(property), buttons);

    void CheckButtons(object owner, FormKey menu, int buttons)
    {
        if (plugins.Records.GetValueOrDefault(menu) is not IMessageGetter message)
        {
            report.Problem($"{owner}: no message at {menu}");
            return;
        }
        if (message.MenuButtons.Count != buttons) report.Problem($"{owner}: {message} has {message.MenuButtons.Count} buttons, not {buttons}");
    }
}
