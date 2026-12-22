using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>What the player can ask for in each room: the object they use, and the script that answers.</summary>
sealed class ServiceWriter
{
    const string Hiring = "Contracts hang in the Company Hall.";

    /// Click trigger over a plate, lying on the table with its back down (local +Y up): 24.7 x 34 x 13.6 from the bottom of the plate.
    internal static readonly P3Float PlateTurn = new(-MathF.PI / 2, 0, 0);
    internal const float PlateScale = 0.85f;

    readonly PluginBuilder plugin;
    readonly RoomWriter rooms;
    readonly PeopleWriter people;
    readonly GoodsFactory goods;
    readonly FormKey served;
    readonly FormKey household;
    readonly Cell office;
    readonly P3Float officeOrigin;
    readonly FormKey tooPoor;

    /// <param name="served">Global that is 1 while a meal is on the table.</param>
    /// <param name="household">Quest that collects what the guests pay.</param>
    /// <param name="office">Cell that holds the markers.</param>
    public ServiceWriter(PluginBuilder plugin, RoomWriter rooms, PeopleWriter people, FormKey served, FormKey household, Cell office, P3Float officeOrigin)
    {
        this.plugin = plugin;
        this.rooms = rooms;
        this.people = people;
        this.served = served;
        this.household = household;
        this.office = office;
        this.officeOrigin = officeOrigin;
        goods = new GoodsFactory(plugin);
        tooPoor = plugin.Message("BSC_ServiceTooPoor", "I need %.0f gold for this.");
    }

    /// <summary>Order book of the chef, once written.</summary>
    public FormKey Kitchen { get; private set; }

    /// <summary>Receives the price.</summary>
    public FormKey TooPoor => tooPoor;

    public void Write()
    {
        WriteKitchen();
        WriteBaths();
        WriteStudies();
        WriteHarvest();
        WriteCarriage();
        WriteBounties();
        WriteExpeditions();
        Console.WriteLine($"{Services.Dishes.Length} dishes, {Services.Crops.Length} crops, {Services.Holds.Length} holds, {Services.Expeditions.Length} expeditions");
    }

    // ---- Dining hall

    void WriteKitchen()
    {
        var laid = Hidden("Meal");
        var dishes = Services.Dishes.Select(d => Hidden("Dish" + d.Key)).ToList();
        var menu = Menu("Kitchen", "What should the chef cook?\n\nFeast: health, magicka and stamina +40. Stew: stamina +40, and it comes back faster. Pie: carry weight +50. " +
            "Soups: potato for faster health, cabbage for magicka, tomato for stamina. Sweet rolls: magicka +40. Tart: health +40.\n\n" +
            "Served in the Dining Hall half an hour later, it stays on the table for three hours. Its effects last eight hours, and the guests pay for their plates.",
            "Order Book", Services.Dishes.Select(d => $"{d.Name} ({d.Price} gold)"));
        var kitchen = Place(new("DiningHall", "orders", "Order Book", "Read", "BSC_Kitchen")
            {
                Workers = ["Chef", "Server"], Nobody = "It takes a chef and a server to serve a meal.", Hours = 8, NotYet = "The chef is not ready for another meal. Hours left: %.0f.",
            },
            Scripts.Of("Household", household), Scripts.Of("Menu", menu), Scripts.Of("Prices", Services.Dishes.Select(d => d.Price)), Scripts.Of("Dishes", dishes), Scripts.Of("Laid", laid), Scripts.Of("Served", served),
            Scripts.Of("Meals", Services.Dishes.Select(d => goods.Potion("Meal" + d.Key, d.Name, d.Benefits, Plate(d.Plates[0])))), Scripts.Of("TooPoorMessage", tooPoor),
            Scripts.Of("OrderedMessage", plugin.Message("BSC_MealOrdered", "The chef gets to work.")),
            Scripts.Of("ServedMessage", plugin.Message("BSC_MealServed", "The meal is served in the Dining Hall.")),
            Scripts.Of("EatenMessage", plugin.Message("BSC_MealEaten", "That was a good meal.")),
            Scripts.Of("AlreadyEatenMessage", plugin.Message("BSC_MealAlreadyEaten", "I have had enough.")),
            Scripts.Of("ColdMessage", plugin.Message("BSC_MealCold", "The meal went cold, and the table was cleared.")));
        LayTable(kitchen, laid, dishes);
        Kitchen = kitchen;
    }

    /// One plate per seat and per dish, and an invisible click trigger over each plate for the player to point at.
    void LayTable(FormKey kitchen, FormKey laid, IReadOnlyList<FormKey> dishes)
    {
        var cell = rooms.CellOf("DiningHall");
        var activator = plugin.Activator("plate", "BSC_Plate", "Meal", "Eat", PluginBuilder.ClickTrigger);
        var spots = rooms.Plates("DiningHall");
        for (int seat = 0; seat < spots.Count; seat++)
        {
            var spot = spots[seat];
            var box = plugin.Place(cell, "DiningHall:" + spot.Key, activator, spot.Position, PlateTurn, PlateScale);
            box.EnableParent = PluginBuilder.Follow(laid);
            box.VirtualMachineAdapter = Scripts.Attach("BSC_Plate", Scripts.Of("Kitchen", kitchen));
            foreach (var (dish, marker) in Services.Dishes.Zip(dishes))
                plugin.Place(cell, $"DiningHall:{spot.Key}:{dish.Key}", Plate(dish.Plates[seat % dish.Plates.Length]), spot.Position + new P3Float(0, 0, dish.Lift), spot.Rotation)
                    .EnableParent = PluginBuilder.Follow(marker);
        }
    }

    static FormKey Plate(string id) => FormKey.Factory(id + ":SkystoneCastle.esp");

    /// The bath of the castle (LA_SS_Pool), and its water as wide and long as the trigger 6EC954 of the castle. It goes from the bottom of the pool
    /// to under the surface (-260), so that walking on the floor (-256) or sitting on the ledges (-247) does not count as a bath.
    static readonly FormKey Pool = FormKey.Factory("938EE8:SkystoneCastle.esp");
    static readonly P3Float PoolMiddle = new(-1, -3660, -357.5f), PoolWater = new(1496, 784, 175);

    /// The towel, or stepping into the water.
    void WriteBaths()
    {
        var towel = Place(new("DiningHall", "bath", "Towel", "Bathe", "BSC_Refreshment") { Hours = 24, NotYet = "Another bath would do me no good yet. Hours left: %.0f." },
            Scripts.Of("Benefit", goods.Potion("Bath", "Hot Bath", Services.Bath, null)),
            Scripts.Of("DoneMessage", plugin.Message("BSC_Bathed", "The hot water washes away dirt, weariness and disease.")));
        var water = plugin.BoxActivator("bathWater", "BSC_BathWater", null, null, PoolWater);
        var box = plugin.PlaceBox(rooms.CellOf("DiningHall"), "DiningHall:bathWater", water, PoolMiddle, PoolWater, 0, BoxLayer.Enter);
        box.EnableParent = PluginBuilder.Follow(Pool);
        box.VirtualMachineAdapter = Scripts.Attach("BSC_BathWater", Scripts.Of("Bath", towel));
    }

    // ---- Lessons

    void WriteStudies()
    {
        var mastered = plugin.Message("BSC_StudyMastered", "There is nothing left to learn here about this.");
        var confirm = plugin.Message("BSC_StudyConfirm", "My level: %.0f\nPrice of the lesson: %.0f gold\n\nThe skill goes up by one point.", "Lesson", "Learn", "Not now");
        Study(new("DiningHall", "study", "Reading Desk", "Study", "BSC_Study")
        {
            Workers = ["Librarian"], Nobody = "It takes a librarian to find the right books.", NotYet = "I have read enough for now. Hours left: %.0f.",
        }, Services.Schools, 60, 8);
        Study(new("GuardHouse", "training", "Training Ledger", "Train", "BSC_Study")
        {
            Workers = ["Captain"], Nobody = "It takes a captain to train me.", NotYet = "My arms are sore. Hours before the next lesson: %.0f.",
        }, [Services.Combat], 90, 12);

        void Study(Service service, Services.School[] schools, int highest, int feePerLevel)
        {
            string key = service.Title.Replace(" ", "");
            var menus = schools.Select(s => Menu(key + s.Name, schools.Length > 1 ? "What do I want to work on?" : $"One lesson a day, up to level {highest}.", service.Title, s.Skills.Select(k => k.Shown))).ToList();
            var properties = new List<ScriptProperty>
            {
                Scripts.Of("Menus", menus), Scripts.Of("Skills", schools.SelectMany(s => s.Skills).Select(s => s.Name)), Scripts.Of("SkillsPerSchool", schools[0].Skills.Length),
                Scripts.Of("HighestLevel", highest), Scripts.Of("FeePerLevel", feePerLevel), Scripts.Of("ConfirmMessage", confirm), Scripts.Of("TooPoorMessage", tooPoor),
                Scripts.Of("MasteredMessage", mastered),
            };
            if (schools.Length > 1) properties.Add(Scripts.Of("SchoolMenu", Menu(key, $"One lesson a day, up to level {highest}.", service.Title, schools.Select(s => s.Name))));
            Place(service with { Hours = 24 }, properties.ToArray());
        }
    }

    // ---- Garden, stables, gatehouse

    void WriteHarvest() => Place(new("Garden", "harvest", "Garden Basket", "Fill", "BSC_Harvest")
        {
            Workers = ["Gardener"], Nobody = "It takes a gardener to tend the beds.", Hours = 24, NotYet = "Nothing more to pick yet. Hours left: %.0f.",
        },
        Scripts.Of("Menu", Menu("Harvest", "What should the gardener pick?", "Garden Basket", Services.Crops.Select(c => c.Name))),
        Scripts.Of("Crops", Services.Crops.Select(c => goods.LeveledList("Crop" + c.Key, c.Items))));

    void WriteCarriage() => Place(new("Stables", "carriage", "Carriage Book", "Read", "BSC_Carriage") { Workers = ["StableHand"], Nobody = "It takes a stable hand to drive the carriage." },
        Scripts.Of("Menu", Menu("Carriage", "The carriage is ready. Any trip costs %.0f gold.\n\nWhere to?", "Carriage Book", Services.Holds.Select(h => h.Capital))),
        Scripts.Of("Destinations", Services.Holds.Select(h => GoodsFactory.Vanilla(h.Marker))), Scripts.Of("Fare", Services.CarriageFare), Scripts.Of("TooPoorMessage", tooPoor),
        Scripts.Of("CannotTravelMessage", plugin.Message("BSC_CannotTravel", "I cannot travel in a fight, or with such a heavy load.")));

    void WriteBounties() => Place(new("Gatehouse", "bounty", "Bounty Book", "Read", "BSC_BountyBook") { Workers = ["Envoy"], Nobody = "It takes an envoy to deal with the holds." },
        Scripts.Of("Menu", Menu("Bounties", "The envoy pays my bounty in any hold, without a trial and without jail.\n\nWhich one?", "Bounty Book", Services.Holds.Select(h => h.Name))),
        Scripts.Of("Holds", Services.Holds.Select(h => GoodsFactory.Vanilla(h.Crimes))), Scripts.Of("EnvoyFee", Services.EnvoyFee), Scripts.Of("TooPoorMessage", tooPoor),
        Scripts.Of("ConfirmMessage", plugin.Message("BSC_BountyConfirm", "Bounty: %.0f gold\nThe trip of the envoy: %.0f gold", "Bounty Book", "Pay", "Not now")),
        Scripts.Of("CleanMessage", plugin.Message("BSC_BountyClean", "I owe nothing there.")));

    // ---- War room

    void WriteExpeditions()
    {
        const string room = "Underkeep";
        var spoils = rooms.Use(room, "spoils");
        var chest = plugin.Place(rooms.CellOf(room), room, spoils, default, goods.Chest("Spoils", "Spoils of the Company", spoils.Base, PluginBuilder.Bounds(-42, -18, 0, 42, 18, 78)), persistent: true);
        Place(new(room, "war", "War Table", "Plan", "BSC_WarTable"),
            Scripts.Of("Company", People.Adventurers.Select(p => people.Controllers[p.Key])), Scripts.Of("Guards", People.Guards.Select(p => people.Controllers[p.Key])),
            Scripts.Of("Menu", Menu("Expeditions", "Every hired adventurer who is in the castle takes part. What they find ends up in the chest of this room.\n\nWhere to?", "War Table",
                Services.Expeditions.Select(e => $"{e.Name} ({e.Needed}+, {e.Days} {(e.Days == 1 ? "day" : "days")})"))),
            Scripts.Of("Needed", Services.Expeditions.Select(e => e.Needed)), Scripts.Of("Days", Services.Expeditions.Select(e => e.Days)),
            Scripts.Of("Danger", Services.Expeditions.Select(e => e.Danger)), Scripts.Of("Loot", Services.Expeditions.Select(e => goods.LeveledList("Loot" + e.Key, e.Loot))),
            Scripts.Of("LootChest", chest.FormKey),
            Scripts.Of("TooFewMessage", plugin.Message("BSC_ExpeditionTooFew", $"Adventurers needed: %.0f. Ready to leave: %.0f. {Hiring}")),
            Scripts.Of("ConfirmMessage", plugin.Message("BSC_ExpeditionConfirm", "Adventurers: %.0f\nDays away: %.0f\nChances of success: %.0f percent\n\n" +
                "The guards of the castle back them up: each one adds to the chances. A failure brings back half as much, and everyone comes home.", "War Table", "Send them", "Not now")),
            Scripts.Of("AwayMessage", plugin.Message("BSC_ExpeditionAway", "The expedition is still away. Hours left: %.0f.")),
            Scripts.Of("SuccessMessage", plugin.Message("BSC_ExpeditionSuccess", "The expedition is back, and it went well. The spoils are in the war room.")),
            Scripts.Of("FailureMessage", plugin.Message("BSC_ExpeditionFailure", "The expedition is back, and it went badly. What was saved is in the war room.")));
    }

    // ---- Records

    /// <param name="Use">Place of the object in the layout of the room.</param>
    /// <param name="Verb">What the player does with it.</param>
    sealed record Service(string Room, string Use, string Title, string Verb, string Script)
    {
        /// <summary>People it takes. None when it works alone.</summary>
        public string[] Workers { get; init; } = [];

        /// <summary>Said when one of them is missing.</summary>
        public string Nobody { get; init; }

        /// <summary>Before it can be used again.</summary>
        public int Hours { get; init; }

        /// <summary>Receives the hours left.</summary>
        public string NotYet { get; init; }
    }

    FormKey Place(Service service, params ScriptProperty[] properties)
    {
        string name = service.Script["BSC_".Length..] + service.Room;
        var place = rooms.Use(service.Room, service.Use);
        var activator = plugin.Activator("service:" + name, "BSC_Service" + name, service.Title, service.Verb, place.Object);
        var control = plugin.Place(rooms.CellOf(service.Room), service.Room, place, default, activator, persistent: true);

        var all = properties.Append(Scripts.Of("RestHours", (float)service.Hours)).ToList();
        if (service.Workers.Length > 0)
        {
            all.Add(Scripts.Of("Workers", service.Workers.Select(w => people.Controllers[w])));
            all.Add(Scripts.Of("NobodyMessage", plugin.Message("BSC_Nobody" + name, $"{service.Nobody} {Hiring}")));
        }
        if (service.Hours > 0) all.Add(Scripts.Of("NotYetMessage", plugin.Message("BSC_NotYet" + name, service.NotYet)));
        control.VirtualMachineAdapter = Scripts.Attach(service.Script, all.ToArray());
        return control.FormKey;
    }

    FormKey Menu(string key, string text, string title, IEnumerable<string> choices) => plugin.Message("BSC_Menu" + key, text, title, choices.Append("Leave").ToArray());

    FormKey Hidden(string name) => plugin.PlaceHidden(office, officeOrigin, "marker:" + name, $"BSC_{name}Marker", true).FormKey;
}
