using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>People for hire: each one has a contract on the boards of the Company Hall.</summary>
sealed class PeopleWriter
{
    const string Hall = "CompanyHall";

    /// Click trigger over a page, from the origin of the page: 19.7 x 10.9 x 27.2, its back just in front of the frame of the board, whose collision
    /// would hide it.
    internal static readonly P3Float PageTrigger = new(0, -2.25f, 0);
    internal const float PageScale = 0.68f;

    /// Faction of the ones who follow the player when asked.
    static readonly FormKey Followers = FormKey.Factory("05C84D:Skyrim.esm");

    readonly PluginBuilder plugin;
    readonly RoomWriter rooms;
    readonly NpcFactory npcs;
    readonly Cell office;
    readonly P3Float officeOrigin;
    readonly IReadOnlyDictionary<string, FormKey> sections;
    readonly Dictionary<string, FormKey> noQuarters = new();
    readonly Dictionary<string, FormKey> persons = new();
    readonly Dictionary<string, FormKey> controllers = new();
    readonly FormKey following, away, dismiss;

    /// <param name="office">Cell that holds the controllers.</param>
    /// <param name="sections">Purchase of each section.</param>
    public PeopleWriter(PluginBuilder plugin, RoomWriter rooms, NpcFactory npcs, Cell office, P3Float officeOrigin, IReadOnlyDictionary<string, FormKey> sections)
    {
        this.plugin = plugin;
        this.rooms = rooms;
        this.npcs = npcs;
        this.office = office;
        this.officeOrigin = officeOrigin;
        this.sections = sections;
        following = plugin.Message("BSC_StillFollowing", "They are on the road with me. We should part ways first.");
        away = plugin.Message("BSC_StillAway", "They are on an expedition.");
        dismiss = plugin.Message("BSC_EndContract", "End this contract?\n\nWhat was paid is not given back. Hiring them again would cost %.0f gold.", "Contract", "End it", "Keep them");
    }

    /// <summary>Purchase of each person, by key.</summary>
    public IReadOnlyDictionary<string, FormKey> Controllers => controllers;

    /// <summary>Placed actor of each person, by key.</summary>
    public IReadOnlyDictionary<string, FormKey> Persons => persons;

    public void Write()
    {
        foreach (var person in People.All) Write(person);
        Console.WriteLine($"{controllers.Count} people for hire");
    }

    void Write(People.Hire person)
    {
        var actor = persons[person.Key] = person.Reference is { } reference
            ? plugin.Promote(FormKey.Factory(reference + ":SkystoneCastle.esp"), person.Key, stand: person.Stand is { } at ? new(at[0], at[1], at[2]) : null).FormKey
            : PlaceNewcomer(person);

        string key = "Person" + person.Key;
        var properties = plugin.Priced(key, person.Title, person.Price, person.Duties, "Hire", "Not now").Concat(new[]
        {
            Scripts.Of("Shown", actor), Scripts.Of("Who", actor),
            Scripts.Of("IsCompanion", person is People.Adventurer or { Key: "Housecarl" }), Scripts.Of("Followers", Followers), Scripts.Of("FollowingMessage", following), Scripts.Of("DismissMessage", dismiss),
        });
        if (person.Quarters is { } quarters) properties = properties.Append(Scripts.Of("Quarters", sections[quarters])).Append(Scripts.Of("NoQuartersMessage", NoQuarters(quarters)));
        if (person.Post is { } post) properties = properties.Append(Scripts.Of("Post", rooms.Marker(post.Room, post.Marker)));

        var control = plugin.PlaceHidden(office, officeOrigin, "ref:" + key, $"BSC_{key}Ref");
        control.VirtualMachineAdapter = Scripts.Attach(person is People.Adventurer ? "BSC_Adventurer" : "BSC_Person", properties.ToArray());
        controllers[person.Key] = control.FormKey;
        PlaceContract(person, control.FormKey);
    }

    FormKey PlaceNewcomer(People.Hire person)
    {
        var newcomer = People.Newcomers.Single(n => n.Key == person.Key);
        var npc = person is People.Adventurer ? npcs.Adventurer(newcomer, person.Name) : npcs.Household(newcomer, person.Name);
        var (room, marker) = person.Post.Value;
        var post = rooms.Spot(room, marker);
        return plugin.PlacePerson(rooms.CellOf(room), "person:" + person.Key, "BSC_Person_" + person.Key, npc.FormKey, post.Position, post.Rotation.Z).FormKey;
    }

    /// The pages have nothing the player could point at: an invisible click trigger over each one does.
    void PlaceContract(People.Hire person, FormKey control)
    {
        var page = rooms.Use(Hall, "page:" + person.Key);
        rooms.PlaceUse(Hall, page);
        var activator = plugin.Activator("page:" + person.Key, "BSC_Page" + person.Key, person.Title, "Read", PluginBuilder.ClickTrigger);
        var menu = plugin.Message("BSC_MenuPerson" + person.Key, person.Duties, person.Title, "Send for them", "End the contract", "Leave");
        plugin.Place(rooms.CellOf(Hall), "contract:person:" + person.Key, activator, page.Position + PageTrigger, default, PageScale).VirtualMachineAdapter =
            Scripts.Attach("BSC_Contract", Scripts.Of("Person", control), Scripts.Of("Menu", menu), Scripts.Of("MeetingPlace", rooms.Marker(Hall, "meeting")), Scripts.Of("AwayMessage", away));
    }

    /// <summary>Tells that a section must be built first.</summary>
    public FormKey NoQuarters(string section) => noQuarters.TryGetValue(section, out var known) ? known
        : noQuarters[section] = plugin.Message("BSC_NoQuarters" + section, $"{Catalog.Sections.Single(s => s.Key == section).Title}: this section has to be built first.");
}
