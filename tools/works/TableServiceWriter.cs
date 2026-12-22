using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Service at the tables of the Dining Hall: the waitresses walk between the tables, one of them comes over when the player sits down,
/// and talking to her orders a meal from the book of the chef, brings the plate of the player or sells a drink.
/// A quest of its own: the aliases of the household are known to the saves by their number, and its script would keep the properties of an older version.</summary>
sealed class TableServiceWriter
{
    /// <summary>BSC_TableService looks its quest up by this FormID.</summary>
    public const uint QuestId = FormKeyStore.LookedUp;

    /// Over the household (30), whose sleep it leaves alone, under the quests that make someone follow the player (40 and more).
    const byte Priority = 35;

    const string Hall = "DiningHall";

    /// <summary>Who waits at the tables, in the order of their aliases: saves know an alias by its number, so a new waitress comes after the diner.
    /// The waitress comes over when called, and Lielle Caria, the server, when there is no waitress: the server is busy at the long table.</summary>
    public static readonly string[] Waitresses = { "Server", "Waitress" };

    static readonly FormKey Player = FormKey.Factory("000014:Skyrim.esm");

    /// <summary>Serving idle markers of the layout at the round tables. Like the ones that Lazz gave the server at the long table, they belong to
    /// one person: the guests who stroll around would carry the pot too.</summary>
    static readonly string[] Spots = { "serve:RoundEast", "serve:RoundNorth" };

    /// Hours of the service, and how far from the middle of the tables they walk.
    const int Opens = 7, Closes = 23;
    const uint Tables = 820, Beside = 150;

    readonly PluginBuilder plugin;
    readonly RoomWriter rooms;
    readonly PeopleWriter people;
    readonly Quest quest;
    readonly FormKey called;

    /// <param name="key">Fixed FormID of the quest: see <see cref="QuestId"/>.</param>
    public TableServiceWriter(PluginBuilder plugin, RoomWriter rooms, PeopleWriter people, FormKey key)
    {
        if (key.ID != QuestId) throw new InvalidOperationException($"BSC_TableService looks for its quest under {QuestId:X6}");
        this.plugin = plugin;
        this.rooms = rooms;
        this.people = people;
        called = plugin.Global("glob:WaitressCalled", "BSC_WaitressCalled");
        quest = plugin.Add(new Quest(key, SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_TableServiceQuest", Name = "Service at the tables of Skystone Castle", Flags = HouseholdWriter.Running, Priority = Priority, QuestFormVersion = 0,
            NextAliasID = 0, VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        });
    }

    /// <param name="kitchen">Order book of the chef.</param>
    /// <param name="night">Where the new waitress sleeps, in a bed that nobody else of the castle takes at those hours.</param>
    /// <param name="tooPoor">Receives the price.</param>
    public void Write(FormKey kitchen, FormKey night, FormKey tooPoor)
    {
        var middle = rooms.Marker(Hall, "feast");
        var open = plugin.WhenOwned("Section" + Hall);
        var service = Package("WaitTables", PackageArea.Near(middle, Tables), new(Eat: false, Sleep: false, Sit: false, SpecialFurniture: false, Wander: true, Energy: 90), open);
        // Only while the player is in the hall: leaving the seat without getting up, by travelling from the map, would leave the call on.
        var here = PackageCondition.PlayerIn(rooms.CellOf(Hall).FormKey);
        var come = Package("CallToTable", PackageArea.Near(Player, Beside), Standing, PackageCondition.GlobalIs(called, 1), open, here);
        // The server only comes when there is no waitress to.
        var instead = Package("CallToTableInstead", PackageArea.Near(Player, Beside), Standing, PackageCondition.GlobalIs(called, 1), open, here, plugin.WhenOwned("Person" + Waitresses[1], false));

        GiveSpots(Waitresses[1]);
        var properties = WaitressProperties(kitchen, tooPoor);
        AddWaitress(Waitresses[0], properties, instead, service);
        AddWaitress(Waitresses[1], properties, come, service, night);
        var diner = AddAlias("Diner", Player);
        Scripts.AttachToAlias(quest, diner.ID, "BSC_Diner");

        quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_TableService", Scripts.Of("Staff", Waitresses.Select(w => people.Controllers[w])), Scripts.Of("Called", called),
            Scripts.Of("Tables", middle), Scripts.Of("Reach", 1000f)));
        Console.WriteLine($"{Waitresses.Length} waitresses, {Services.Drinks.Length} drinks");
    }

    void GiveSpots(string key)
    {
        var cell = rooms.CellOf(Hall);
        var person = (IPlacedNpcGetter)cell.Persistent.Single(p => p.FormKey == people.Persons[key]);
        foreach (var spot in Spots) ((PlacedObject)cell.Persistent.Single(p => p.FormKey == rooms.Marker(Hall, spot))).Owner.SetTo(person.Base.FormKey);
    }

    static readonly PackageFactory.Habits Standing = new(Eat: false, Sleep: false, IdleMarkers: false, Sit: false, SpecialFurniture: false);

    FormKey Package(string name, LocationTargetRadius area, PackageFactory.Habits habits, params Condition[] conditions) =>
        plugin.Add(PackageFactory.Sandbox(plugin.Key("pack:" + name), "BSC_Pack" + name, area, Schedule.Between(Opens, Closes), habits, conditions)).FormKey;

    ScriptProperty[] WaitressProperties(FormKey kitchen, FormKey tooPoor)
    {
        var drinks = Services.Drinks.Select(id => plugin.Find<IIngestibleGetter>(FormKey.Factory(id + ":Skyrim.esm"))).ToList();
        var prices = drinks.Select(d => (int)d.Value * Services.DrinkMarkup).ToList();
        return
        [
            Scripts.Of("Kitchen", kitchen),
            Scripts.Of("Menu", plugin.Message("BSC_MenuWaitress", "What can I bring you?\n\nA meal is ordered from the chef, and served at the table half an hour later.", "Waitress",
                "Order a meal", "Bring my plate", "Something to drink", "Leave")),
            Scripts.Of("NothingServedMessage", plugin.Message("BSC_WaitressNothingServed", "No meal is on the table yet.")),
            Scripts.Of("DrinkMenu", plugin.Message("BSC_MenuWaitressDrinks", "What will it be?", "Waitress",
                drinks.Zip(prices, (d, p) => $"{d.Name?.String} ({p} gold)").Append("Leave").ToArray())),
            Scripts.Of("Drinks", drinks.Select(d => d.FormKey)), Scripts.Of("DrinkPrices", prices), Scripts.Of("TooPoorMessage", tooPoor),
        ];
    }

    /// <param name="day">By precedence, before the packages of the household and of the actor.</param>
    void AddWaitress(string key, ScriptProperty[] properties, params FormKey[] day)
    {
        var alias = AddAlias(key, people.Persons[key], day);
        Scripts.AttachToAlias(quest, alias.ID, "BSC_Waitress", properties);
    }

    QuestAlias AddAlias(string name, FormKey actor, params FormKey[] day)
    {
        uint id = quest.NextAliasID ?? 0;
        var alias = new QuestAlias
        {
            ID = id, Type = QuestAlias.TypeEnum.Reference, Name = name,
            Flags = QuestAlias.Flag.Optional | QuestAlias.Flag.AllowDisabled | QuestAlias.Flag.AllowReserved,
        };
        alias.VoiceTypes.SetTo(FormKey.Null);
        alias.ForcedReference.SetTo(actor);
        foreach (var package in day) alias.PackageData.Add(package.ToLink<IPackageGetter>());
        quest.Aliases.Add(alias);
        quest.NextAliasID = id + 1;
        return alias;
    }
}
