using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>The quest that runs the household: its accounts, and what everyone does with their day. The people of the castle keep the
/// packages their author gave them. What is added here comes first, and only at some hours.</summary>
sealed class HouseholdWriter
{
    /// Start game enabled and running: the raw value of the vanilla quests, Mutagen names the first bit only.
    public const Quest.Flag Running = (Quest.Flag)0x11;

    /// Under the quests that make someone follow the player, or marry them: 40 and more.
    const byte Priority = 30;

    /// Marker that the people go to, and how far they go around it.
    record Place(string Room, string Marker, uint Radius);

    static readonly Place Dining = new("DiningHall", "table", 700), Table = new("DiningHall", "feast", 480), Library = new("DiningHall", "library", 500),
        Baths = new("DiningHall", "baths", 450), Throne = new("CompanyHall", "throne", 900), Company = new("CompanyHall", "hall", 500), Pool = new("CompanyHall", "pool", 450), Garden = new("Garden", "garden", 1200);

    /// The nine chairs around the war table are 190 to 360 away from its marker, the next seat 610.
    static readonly Place WarTable = new("Underkeep", "council", 400);

    /// What the guests do with their day, one line per kind of guest, the first that fits. Whatever is not built is left out: they stay in the dining hall.
    static readonly (int From, int To, Place Where)[][] Strolls =
    {
        new[] { (6, 9, Baths), (9, 13, Garden), (13, 17, Library), (17, 19, Pool), (17, 22, Company) },
        new[] { (6, 10, Dining), (10, 14, Throne), (14, 18, Garden), (20, 22, Pool), (18, 22, Company) },
        new[] { (6, 10, Library), (11, 13, Pool), (10, 13, Company), (13, 17, Baths), (17, 22, Throne) },
    };

    /// Packages of the castle that send its people into a section. The last one goes to the terrace at the end of the garden.
    static readonly (string Package, string Section)[] Restricted =
        { ("6B9EE6", "DiningHall"), ("6CE314", "DiningHall"), ("71F50C", "Garden"), ("6B9EE7", "GuardHouse"), ("6B9EE8", "Underkeep"), ("71F50A", "Garden") };

    /// They work where the guests spend their day.
    static readonly string[] Caterers = { "Baker", "Barmaid" };

    readonly PluginBuilder plugin;
    readonly RoomWriter rooms;
    readonly PeopleWriter people;
    readonly GuestWriter guests;
    readonly FormKey served;
    readonly FormKey council;
    readonly GalleryVisits visits;
    readonly Quest quest;
    readonly Dictionary<string, FormKey> packages = new();

    /// <param name="served">Global that is 1 while a meal is on the table.</param>
    /// <param name="council">Global that is 1 while the adventurers are called to the war table.</param>
    /// <param name="visits">Of the guests, to the gallery.</param>
    public HouseholdWriter(PluginBuilder plugin, RoomWriter rooms, PeopleWriter people, GuestWriter guests, FormKey served, FormKey council, GalleryVisits visits)
    {
        this.plugin = plugin;
        this.rooms = rooms;
        this.people = people;
        this.guests = guests;
        this.served = served;
        this.council = council;
        this.visits = visits;
        quest = plugin.Add(new Quest(plugin.Key("household"), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_HouseholdQuest", Name = "Household of Skystone Castle", Flags = Running, Priority = Priority, QuestFormVersion = 0, NextAliasID = 0,
        });
    }

    public FormKey Key => quest.FormKey;

    public void Write()
    {
        foreach (var (package, section) in Restricted)
            foreach (var condition in WhenOpen(section)) plugin.Restrict(FormKey.Factory(package + ":SkystoneCastle.esp"), condition);
        AddGuards();
        AddHousehold();
        foreach (var adventurer in People.Adventurers) AddAdventurer(adventurer);
        AddGuests();
        AddAccounts();
        Console.WriteLine($"{quest.Aliases.Count} people with a day of their own, {packages.Count} packages");
    }

    // ---- Accounts

    void AddAccounts()
    {
        const string hall = "CompanyHall";
        var strongbox = rooms.PlaceUse(hall, rooms.Use(hall, "strongbox"), persistent: true);
        var corner = rooms.Use(hall, "gifts");
        var gifts = plugin.Place(rooms.CellOf(hall), hall, corner, default, new GoodsFactory(plugin).Chest("Gifts", "Gifts of the Guests", corner.Base, PluginBuilder.Bounds(-45, -26, 0, 45, 14, 101)),
            persistent: true);
        foreach (var chest in new[] { strongbox, gifts }) chest.VirtualMachineAdapter = Scripts.Attach("BSC_Coffer", Scripts.Of("Household", Key));

        quest.VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 };
        quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Household",
            Scripts.Of("Staff", People.All.Select(p => people.Controllers[p.Key])), Scripts.Of("Rooms", guests.Rooms), Scripts.Of("Entertainer", people.Controllers["Bard"]),
            Scripts.Of("Caterers", Caterers.Select(c => people.Controllers[c])), Scripts.Of("Strongbox", strongbox.FormKey), Scripts.Of("GiftChest", gifts.FormKey)));

        var book = rooms.Use(hall, "accounts");
        var activator = plugin.Activator("accounts", "BSC_Accounts", "Castle Accounts", "Read", book.Object);
        var summary = plugin.Message("BSC_AccountsSummary",
            "People hired: %.0f\nGuests: %.0f\nRents: %.0f gold per day\nFood and drink sold to the guests: %.0f gold per day\n\n" +
            "Since the last reading\nRents: %.0f gold\nTips: %.0f gold\nFood and drink: %.0f gold\n\nIn the strongbox: %.0f gold", "Castle Accounts", "People I hired", "Close");
        var accounts = plugin.Place(rooms.CellOf(hall), hall, book, default, activator);
        accounts.VirtualMachineAdapter = Scripts.Attach("BSC_AccountBook", Scripts.Of("Household", Key), Scripts.Of("Summary", summary));
        // Where whoever is called arrives. A link, not a property: a save would leave a new one empty.
        var arrival = new LinkedReferences();
        arrival.Reference.SetTo(rooms.Marker(hall, "meeting"));
        accounts.LinkedReferences.Add(arrival);
    }

    // ---- What everyone does

    /// Two of them at night and one in the morning: the throne room is never left alone.
    void AddGuards()
    {
        var night = Sleep("GuardHouse", "dormitory", 22, 6);
        AddPerson("ThroneGuardSouth", night);
        AddPerson("StairGuard", night);
        AddPerson("ThroneGuardNorth", Sleep("GuardHouse", "dormitory", 6, 14));
        AddPerson("YardGuard", night, Stay(new("GuardHouse", "post:YardGuard", 700)));
        AddPerson("Captain", Sleep("GuardHouse", "captain", 22, 6, 250));
        AddPerson("Envoy", Sleep("Gatehouse", "beds", 22, 6));
    }

    void AddHousehold()
    {
        var night = Sleep("Underkeep", "dormitory", 23, 6);
        AddPerson("Chef", night);
        AddPerson("Server", night);
        AddPerson("Bard", night, Stay(Dining));
        var stables = Sleep("Stables", "bed", 22, 6, 250);
        AddPerson("Gardener", stables);
        AddPerson("StableHand", stables);
        // The stools of the customers are 160 away from her.
        AddPerson("Barmaid", Stay(new("CompanyHall", "bar", 130)));
    }

    /// In the Company Hall until they are hired and have a bed, then there every evening. Called to the war table, they sit there first.
    void AddAdventurer(People.Adventurer adventurer)
    {
        string key = "Person" + adventurer.Key, home = "Section" + adventurer.Home;
        var sleep = Once("Sleep" + adventurer.Key, (form, name) => PackageFactory.Sleep(form, name, PackageArea.Near(rooms.Marker(adventurer.Home, adventurer.Bed), 500),
            Schedule.Between(22, 6), PackageCondition.NotFollowing(), plugin.WhenOwned(key), plugin.WhenOwned(home)));
        var evening = Once("EveningCompany", (form, name) => PackageFactory.Sandbox(form, name, Around(Company), Schedule.Between(18, 22), conditions: PackageCondition.NotFollowing()));
        var wait = Once("Wait" + adventurer.Key, (form, name) => PackageFactory.Sandbox(form, name, Around(Company), habits: new(Sleep: false),
            conditions: PackageCondition.Either(plugin.WhenOwned(key, false), plugin.WhenOwned(home, false)).Append(PackageCondition.NotFollowing()).ToArray()));
        var called = Once("Council" + adventurer.Key, (form, name) => PackageFactory.Sandbox(form, name, Around(WarTable),
            habits: new(Eat: false, Sleep: false, IdleMarkers: false, SpecialFurniture: false, Energy: 10),
            conditions: [PackageCondition.GlobalIs(council, 1), PackageCondition.NotFollowing(), plugin.WhenOwned(key), plugin.WhenOwned("Section" + WarTable.Room)]));
        AddPerson(adventurer.Key, called, sleep, evening, wait);
    }

    /// Their bed is next to where they arrive. A meal on the table comes before any stroll. The visit to the gallery, which came with a later version, stands at the
    /// head: it waits for no meal to be served, and never runs at night.
    void AddGuests()
    {
        var sleep = Once("SleepGuest", (form, name) => PackageFactory.Sleep(form, name, PackageArea.NearEditorLocation(200), Schedule.Between(22, 6)));
        var meal = Once("Meal", (form, name) => PackageFactory.Sandbox(form, name, Around(Table), habits: new(Sleep: false, IdleMarkers: false, SpecialFurniture: false),
            conditions: PackageCondition.GlobalIs(served, 1)));
        for (int i = 0; i < guests.Guests.Count; i++)
        {
            var strolls = Strolls[i % Strolls.Length].Select(s => Stroll(s.From, s.To, s.Where));
            AddAlias("Guest" + (i + 1), guests.Guests[i], visits.Of(guests.RoomOfGuest[i], Once).Concat(strolls.Prepend(meal).Prepend(sleep).Append(Stay(Dining))));
        }
    }

    // ---- Packages, each one written once

    /// <summary>Night in the beds kept near a marker, once its section is built. The beds there must outnumber whoever sleeps at the same hours.</summary>
    public FormKey Sleep(string section, string marker, int from, int to, uint radius = 500) => Once($"Sleep{section}{marker}{from}", (form, name) =>
        PackageFactory.Sleep(form, name, PackageArea.Near(rooms.Marker(section, marker), radius), Schedule.Between(from, to), plugin.WhenOwned("Section" + section)));

    FormKey Stay(Place place) => Once("Stay" + place.Room + place.Marker, (form, name) => PackageFactory.Sandbox(form, name, Around(place), habits: new(Sleep: false)));

    FormKey Stroll(int from, int to, Place place) => Once($"Stroll{place.Room}{place.Marker}{from}to{to}", (form, name) => PackageFactory.Sandbox(form, name, Around(place),
        Schedule.Between(from, to), new(Sleep: false, Wander: true), WhenOpen(place.Room)));

    /// The only way to the garden goes through the private chambers.
    Condition[] WhenOpen(string section) =>
        (section == "Garden" ? new[] { section, "PrivateChambers" } : new[] { section }).Select(s => plugin.WhenOwned("Section" + s)).ToArray();

    FormKey Once(string name, Func<FormKey, string, Package> create)
    {
        name = name.Replace(":", "");
        return packages.TryGetValue(name, out var known) ? known : packages[name] = plugin.Add(create(plugin.Key("pack:" + name), "BSC_Pack" + name)).FormKey;
    }

    LocationTargetRadius Around(Place place) => PackageArea.Near(rooms.Marker(place.Room, place.Marker), place.Radius);

    // ---- Aliases

    void AddPerson(string key, params FormKey[] day) => AddAlias(key, people.Persons[key], day);

    /// <param name="day">By precedence: the first one whose hours and conditions fit runs, then the packages of the actor itself.</param>
    void AddAlias(string name, FormKey actor, IEnumerable<FormKey> day)
    {
        uint id = quest.NextAliasID ?? 0;
        var alias = new QuestAlias
        {
            ID = id, Type = QuestAlias.TypeEnum.Reference, Name = name,
            // Optional: one actor missing must not keep the quest from starting.
            Flags = QuestAlias.Flag.Optional | QuestAlias.Flag.AllowDisabled | QuestAlias.Flag.AllowReserved,
        };
        alias.VoiceTypes.SetTo(FormKey.Null);
        alias.ForcedReference.SetTo(actor);
        foreach (var package in day) alias.PackageData.Add(package.ToLink<IPackageGetter>());
        quest.Aliases.Add(alias);
        quest.NextAliasID = id + 1;
    }
}
