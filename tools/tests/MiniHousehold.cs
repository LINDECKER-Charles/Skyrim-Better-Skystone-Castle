using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The smallest household that passes every check: a cook for hire, a guest with a room, a kitchen with one dish and one seat, and the cook
/// who also waits at the tables.</summary>
sealed class MiniHousehold
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;

    /// <summary>Name of the NPC the guest is made of.</summary>
    public const string GuestName = "Hilde";

    readonly PluginBuilder plugin;
    readonly Cell hall;
    readonly P3Float here;

    public PlacedNpc Cook { get; }
    public PlacedObject CookHired { get; }
    public PlacedObject Contract { get; }

    /// <summary>What the player sees on the board, behind the contract.</summary>
    public PlacedObject Page { get; }

    /// <summary>On while the cook is hired: takes the contract and the page off the boards.</summary>
    public PlacedObject PageGone { get; }

    /// <summary>The castle accounts, that call the people hired and end their contracts.</summary>
    public PlacedObject Accounts { get; }

    /// <summary>For each menu of the accounts, the purchase of someone, then the menu about them.</summary>
    public IReadOnlyList<FormKey> Hired { get; }
    public PlacedNpc Guest { get; }
    public PlacedObject GuestRoom { get; }
    public PlacedObject Register { get; }
    public PlacedObject Kitchen { get; }
    public PlacedObject Plate { get; }
    public PlacedObject Table { get; }
    public Package Stroll { get; }
    public Package Tour { get; }
    /// <summary>The way of the <see cref="Tour"/>, a ring.</summary>
    public IReadOnlyList<PlacedObject> Stops { get; }
    public Quest Quest { get; }
    public Quest TableService { get; }
    public QuestAlias Waitress { get; }

    /// <param name="castle">Plugin with an NPC, a leveled item and a dish named in the arguments.</param>
    /// <param name="section">Purchase that must come before the cook and the guest.</param>
    public MiniHousehold(PluginBuilder plugin, Cell hall, P3Float here, FormKey npc, FormKey gift, FormKey dish, FormKey section)
    {
        this.plugin = plugin;
        this.hall = hall;
        this.here = here;
        var wait = plugin.Message("BSC_NoQuarters", "Not yet.");
        Table = plugin.PlaceHidden(hall, here, "marker:table", "BSC_Table");
        var chest = plugin.PlaceHidden(hall, here, "ref:strongbox", "BSC_Strongbox");

        Cook = plugin.PlacePerson(hall, "person:Cook", "BSC_PersonCook", npc, here, 0);
        CookHired = plugin.PlaceHidden(hall, here, "ref:PersonCook", "BSC_PersonCookRef");
        CookHired.VirtualMachineAdapter = Scripts.Attach("BSC_Person", plugin.Priced("PersonCook", "Cook", 100, "Hungry?", "Hire", "Not now").Concat(new[]
        {
            Scripts.Of("Shown", Cook.FormKey), Scripts.Of("Who", Cook.FormKey), Scripts.Of("Quarters", section), Scripts.Of("NoQuartersMessage", wait),
        }).ToArray());
        Contract = Place("contract", "BSC_Contract", Scripts.Of("Person", CookHired.FormKey));
        PageGone = plugin.PlaceHidden(hall, here, "marker:hired:Cook", "BSC_HiredCook", disabled: true);
        Lead(CookHired, PageGone);
        Contract.EnableParent = PluginBuilder.Follow(PageGone.FormKey, opposite: true);
        var sheet = plugin.Add(new Static(plugin.Key("stat:Page"), Release) { EditorID = "BSC_PageOfTheCook", Model = new Model { File = "thing.nif" }, ObjectBounds = PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1) });
        Page = plugin.Place(hall, "page:Cook", sheet.FormKey, here, default);
        Page.EnableParent = PluginBuilder.Follow(PageGone.FormKey, opposite: true);

        Guest = plugin.PlacePerson(hall, "guest:Bed", "BSC_GuestBed", npc, here, 0);
        GuestRoom = Place("room", "BSC_GuestRoom", Scripts.Of("Quarters", section), Scripts.Of("NoQuartersMessage", wait), Scripts.Of("Guests", new[] { Guest.FormKey }), Scripts.Of("Rents", new[] { 10 }), Scripts.Of("Spendings", new[] { 5 }), Scripts.Of("Tips", new[] { 0 }),
            Scripts.Of("Gifts", new[] { gift }), Scripts.Of("GiftCounts", new[] { 1 }), Scripts.Of("Menu", plugin.Message("BSC_MenuRoom", "Who?", "Room", "A guest", "Nobody", "Leave")),
            Scripts.Of("LivingMessages", new[] { plugin.Message("BSC_Lives", "A guest lives here.", "Room", "Choose someone else", "Leave") }),
            Scripts.Of("WelcomeMessage", plugin.Message("BSC_Welcome", "Welcome.")), Scripts.Of("HangingKey", Table.FormKey), Scripts.Of("Occupant", plugin.Global("glob:Room", "BSC_OccupantRoom")));

        Stroll = plugin.Add(PackageFactory.Sandbox(plugin.Key("pack:Stroll"), "BSC_PackStroll", PackageArea.Near(Table.FormKey, 500)));
        Stops = new[] { "West", "East" }.Select(side =>
        {
            var stop = plugin.PlaceHidden(hall, here, "stop:" + side, "BSC_GalleryStop_" + side);
            stop.Patrol = new Patrol { IdleTime = 12 };
            return stop;
        }).ToList();
        Lead(Stops[0], Stops[1]);
        Lead(Stops[1], Stops[0]);
        Tour = plugin.Add(PackageFactory.Patrol(plugin.Key("pack:Tour"), "BSC_PackTour", Stops[0].FormKey, 150, Schedule.Between(10, 12)));
        Quest = plugin.Add(new Quest(plugin.Key("household"), Release) { EditorID = "BSC_HouseholdQuest", VirtualMachineAdapter = new QuestAdapter() });
        Quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Household", Scripts.Of("Staff", new[] { CookHired.FormKey }), Scripts.Of("Rooms", new[] { GuestRoom.FormKey }),
            Scripts.Of("Entertainer", CookHired.FormKey), Scripts.Of("Strongbox", chest.FormKey), Scripts.Of("GiftChest", chest.FormKey), Scripts.Of("Caterers", new[] { CookHired.FormKey })));
        Accounts = Place("accounts", "BSC_AccountBook", Scripts.Of("Household", Quest.FormKey), Scripts.Of("Summary", plugin.Message("BSC_MenuAccounts", "%.0f in all.", "Accounts", "People", "Close")));
        Lead(Accounts, Table);
        Hired = AddContracts(plugin.Message("BSC_MenuCook", "The cook.", "Cook", "Send for them", "Let them go", "Leave"));
        // After the aliases that saves already know.
        var alias = new QuestAlias { ID = 50, Name = "Guest", Flags = QuestAlias.Flag.Optional };
        alias.ForcedReference.SetTo(Guest);
        alias.PackageData.Add(Tour);
        alias.PackageData.Add(Stroll);
        Quest.Aliases.Add(alias);
        Register = Place("register", "BSC_GuestRegister", Scripts.Of("Household", Quest.FormKey), Scripts.Of("Menu", plugin.Message("BSC_MenuRegister", "Which rooms?", "Register", "The rooms", "Leave")),
            Scripts.Of("Wings", new[] { "The rooms" }), Scripts.Of("WingStarts", new[] { 0 }), Scripts.Of("RoomTitles", new[] { "Room" }), Scripts.Of("Names", new[] { GuestName }),
            Scripts.Of("Trades", new[] { "baker" }), Scripts.Of("GiftNames", new[] { "a loaf" }));

        var laid = plugin.PlaceHidden(hall, here, "marker:laid", "BSC_Laid", true);
        var served = plugin.PlaceHidden(hall, here, "marker:soup", "BSC_Soup", true);
        var meal = plugin.Add(new Ingestible(plugin.Key("alch:Soup"), Release) { EditorID = "BSC_SoupMeal", Name = "Soup" });
        Kitchen = Place("kitchen", "BSC_Kitchen", Scripts.Of("Household", Quest.FormKey), Scripts.Of("Workers", new[] { CookHired.FormKey }), Scripts.Of("NobodyMessage", wait), Scripts.Of("RestHours", 8f),
            Scripts.Of("NotYetMessage", wait), Scripts.Of("Menu", plugin.Message("BSC_MenuKitchen", "What?", "Kitchen", "Soup", "Leave")), Scripts.Of("Prices", new[] { 10 }), Scripts.Of("Meals", new[] { meal.FormKey }),
            Scripts.Of("Dishes", new[] { served.FormKey }), Scripts.Of("Laid", laid.FormKey), Scripts.Of("Served", plugin.Global("glob:Served", "BSC_Served")));
        Plate = Place("plate", "BSC_Plate", Scripts.Of("Kitchen", Kitchen.FormKey));
        Plate.EnableParent = PluginBuilder.Follow(laid.FormKey);
        plugin.Place(hall, "dish", dish, here, default).EnableParent = PluginBuilder.Follow(served.FormKey);

        TableService = plugin.Add(new Quest(new FormKey(Quest.FormKey.ModKey, TableServiceWriter.QuestId), Release) { EditorID = "BSC_TableServiceQuest", VirtualMachineAdapter = new QuestAdapter() });
        TableService.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_TableService", Scripts.Of("Staff", new[] { CookHired.FormKey }),
            Scripts.Of("Called", plugin.Global("glob:Called", "BSC_Called")), Scripts.Of("Tables", Table.FormKey)));
        // The number that saves know her by.
        Waitress = new QuestAlias { ID = 1, Name = "Waitress", Flags = QuestAlias.Flag.Optional };
        Waitress.ForcedReference.SetTo(Cook);
        TableService.Aliases.Add(Waitress);
        Scripts.AttachToAlias(TableService, Waitress.ID, "BSC_Waitress", Scripts.Of("Kitchen", Kitchen.FormKey),
            Scripts.Of("Menu", plugin.Message("BSC_MenuWaitress", "What?", "Waitress", "Order", "Plate", "Drink", "Leave")),
            Scripts.Of("DrinkMenu", plugin.Message("BSC_MenuDrinks", "What?", "Waitress", "Soup", "Leave")),
            Scripts.Of("Drinks", new[] { meal.FormKey }), Scripts.Of("DrinkPrices", new[] { 10 }), Scripts.Of("TooPoorMessage", wait), Scripts.Of("NothingServedMessage", wait));
    }

    /// The cook is alone in the first menu of the accounts.
    List<FormKey> AddContracts(FormKey menu)
    {
        plugin.Message(plugin.Fixed("msg:BSC_MenuContracts", 0x0F0483), "BSC_MenuContracts", "Whom?", "People", "Kitchen", "Second", "Third", "Fourth", "Leave");
        plugin.Message(plugin.Fixed("msg:BSC_PersonAway", 0x0F0484), "BSC_PersonAway", "Away.");
        return Enumerable.Range(0, 4).Select(i =>
        {
            string[] buttons = i == 0 ? ["Cook", "Leave"] : ["Leave"];
            plugin.Message(plugin.Fixed("msg:Contracts" + i, 0x0F0489 + (uint)i), "BSC_MenuContracts" + i, "Whom?", "People", buttons);
            return plugin.FormList(plugin.Fixed("flst:Contracts" + i, 0x0F0485 + (uint)i), "BSC_Contracts" + i, i == 0 ? [CookHired.FormKey, menu] : []);
        }).ToList();
    }

    static void Lead(PlacedObject from, PlacedObject to)
    {
        var link = new LinkedReferences();
        link.Reference.SetTo(to);
        from.LinkedReferences.Add(link);
    }

    PlacedObject Place(string name, string script, params ScriptProperty[] properties)
    {
        var activator = plugin.Activator("home:" + name, "BSC_Home" + name, name, null, "thing.nif", PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1));
        var placed = plugin.Place(hall, "ref:home:" + name, activator, here, default, persistent: true);
        placed.VirtualMachineAdapter = Scripts.Attach(script, properties);
        return placed;
    }
}
