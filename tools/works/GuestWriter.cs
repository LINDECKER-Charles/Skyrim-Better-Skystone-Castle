using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Guest rooms: one bed each, and three people who would like to live there. The keys hang over the desk of the Company Hall.</summary>
sealed class GuestWriter
{
    const string Hall = "CompanyHall";

    /// Click trigger over a plaque and its key, from the origin of the plaque: 12 x 21.8 x 30.2, its back against the plaque, turned to face the room (+X).
    internal static readonly P3Float PlaqueTrigger = new(1, 0, 0), PlaqueTurn = new(0, 0, MathF.PI / 2);
    internal const float PlaqueScale = 0.75f;

    readonly PluginBuilder plugin;
    readonly RoomWriter rooms;
    readonly NpcFactory npcs;
    readonly PeopleWriter people;
    readonly IReadOnlyDictionary<string, FormKey> sections;
    readonly FormKey welcome;
    readonly Layout.GuestRoom[] all = Layout.Read<Layout.GuestRoom[]>("guests");

    public GuestWriter(PluginBuilder plugin, RoomWriter rooms, NpcFactory npcs, PeopleWriter people, IReadOnlyDictionary<string, FormKey> sections)
    {
        this.plugin = plugin;
        this.rooms = rooms;
        this.npcs = npcs;
        this.people = people;
        this.sections = sections;
        welcome = plugin.Message("BSC_GuestWelcome", "The room is let for %.0f gold per day.");
    }

    /// <summary>Key plaque of each room: it carries the script.</summary>
    public List<FormKey> Rooms { get; } = new();

    /// <summary>Placed actor of each guest, room after room.</summary>
    public List<FormKey> Guests { get; } = new();

    /// <summary>For each of the <see cref="Guests"/>, the place of their room among the <see cref="Rooms"/>.</summary>
    public List<int> RoomOfGuest { get; } = new();

    public void Write()
    {
        for (int i = 0; i < all.Length; i++) Write(all[i], i + 1);
        Console.WriteLine($"{Rooms.Count} guest rooms, {Guests.Count} guests");
    }

    /// <param name="number">Place of the key on the board, from 1.</param>
    void Write(Layout.GuestRoom room, int number)
    {
        // Their rooms are all in the cell of the dining hall.
        var cell = rooms.CellOf("DiningHall");
        plugin.Reserve(FormKey.Factory(room.Bed), room.Key, RoomWriter.Residents);
        var at = new P3Float(room.At[0], room.At[1], room.At[2]);
        var guests = room.Guests.Select(g => plugin.PlacePerson(cell, "guest:" + g.Key, "BSC_" + g.Key, npcs.Guest(g).FormKey, at, room.Turn * Geometry.Degree).FormKey).ToList();
        Guests.AddRange(guests);
        RoomOfGuest.AddRange(guests.Select(_ => number - 1));

        string wishes = string.Join("\n\n", room.Guests.Select(g => $"{g.Name}, {g.Trade}\n{Terms(g)}"));
        var menu = plugin.Message("BSC_MenuGuest" + room.Key, "Who gets this room?\n\n" + wishes, room.Title, room.Guests.Select(g => g.Name).Append("Nobody").Append("Leave").ToArray());

        var living = room.Guests.Select(g => plugin.Message("BSC_Lives" + g.Key, $"{g.Name} lives here.\n\n{Terms(g)}\n\n" +
            "The gold goes to the strongbox, and the gifts to the sideboard on the other side of the stairs. The baker and the barmaid each sell half of the food and drink.", room.Title, "Choose someone else", "Leave"));

        var plaque = rooms.Use(Hall, $"room:{number}");
        rooms.PlaceUse(Hall, plaque);
        var key = rooms.PlaceUse(Hall, rooms.Use(Hall, $"key:{number}"), persistent: true);
        var activator = plugin.Activator("room:" + room.Key, "BSC_GuestKey" + room.Key, $"Key: {room.Title}", "Read", PluginBuilder.ClickTrigger);
        var control = plugin.Place(rooms.CellOf(Hall), "guestRoom:" + room.Key, activator, plaque.Position + PlaqueTrigger, PlaqueTurn, PlaqueScale, persistent: true);
        control.VirtualMachineAdapter = Scripts.Attach("BSC_GuestRoom",
            Scripts.Of("Quarters", sections[room.Section]), Scripts.Of("NoQuartersMessage", people.NoQuarters(room.Section)), Scripts.Of("Guests", guests),
            Scripts.Of("Rents", room.Guests.Select(g => g.Rent)), Scripts.Of("Spendings", room.Guests.Select(g => g.Spending)), Scripts.Of("Tips", room.Guests.Select(g => g.Tip)), Scripts.Of("Gifts", room.Guests.Select(g => FormKey.Factory(g.Gift))),
            Scripts.Of("GiftCounts", room.Guests.Select(g => g.GiftCount)), Scripts.Of("Menu", menu), Scripts.Of("LivingMessages", living), Scripts.Of("WelcomeMessage", welcome),
            Scripts.Of("HangingKey", key.FormKey), Scripts.Of("Occupant", plugin.Global("glob:Guest" + room.Key, "BSC_Occupant" + room.Key)));
        // Saves made before the click trigger keep the box where it stood, unturned.
        plugin.Fix(rooms.CellOf(Hall), control, $"guestRoom:{room.Key}:spot");
        Rooms.Add(control.FormKey);
    }

    /// <summary>Register beside the boards: who stays in each room and what they bring in, or who asks for a free one. Its lists follow the rooms
    /// in their order, then the guests of each room, as <see cref="Rooms"/> and the Guests of each room do.</summary>
    /// <param name="household">Quest whose rooms it reads.</param>
    public void WriteRegister(FormKey household)
    {
        var wings = all.Select((room, rank) => (room.Section, rank)).GroupBy(w => w.Section).Select(g => (Title: Catalog.Sections.Single(s => s.Key == g.Key).Title, Start: g.First().rank)).ToList();
        var guests = all.SelectMany(r => r.Guests).ToList();
        var menu = plugin.Message("BSC_MenuGuestRegister", "Which rooms?", "Guest Register", wings.Select(w => w.Title).Append("Leave").ToArray());

        var book = rooms.Use(Hall, "register");
        var activator = plugin.Activator("register", "BSC_GuestBook", "Guest Register", "Read", book.Object);
        plugin.Place(rooms.CellOf(Hall), Hall, book, default, activator).VirtualMachineAdapter = Scripts.Attach("BSC_GuestRegister",
            Scripts.Of("Household", household), Scripts.Of("Menu", menu), Scripts.Of("Wings", wings.Select(w => w.Title)), Scripts.Of("WingStarts", wings.Select(w => w.Start)),
            Scripts.Of("RoomTitles", all.Select(r => r.Title)), Scripts.Of("Names", guests.Select(g => g.Name)), Scripts.Of("Trades", guests.Select(g => g.Trade)),
            Scripts.Of("GiftNames", guests.Select(g => g.GiftName)));
    }

    static string Terms(Layout.Guest guest) =>
        $"Rent {guest.Rent}, food and drink {guest.Spending}, {(guest.Tip > 0 ? $"tip up to {guest.Tip}" : "no tip")} (gold per day). Gift: {guest.GiftName}.";
}
