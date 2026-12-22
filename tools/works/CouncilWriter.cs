using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>The flag on the map of the war room: calls the adventurers of the castle to sit around the table. Their packages are written with the
/// household, and wait for the same global.</summary>
static class CouncilWriter
{
    const string Room = "Underkeep";

    /// <param name="called">Global that is 1 while they are called.</param>
    public static void Write(PluginBuilder plugin, RoomWriter rooms, PeopleWriter people, FormKey called)
    {
        // Model of the flags of the civil war maps, with their collision, but not their script.
        var flag = rooms.Use(Room, "council");
        var activator = plugin.Activator("council", "BSC_CouncilFlag", "War Council", "Call", flag.Base, PluginBuilder.Bounds(-1, -1, 0, 5, 1, 7));
        plugin.Place(rooms.CellOf(Room), Room, flag, default, activator, persistent: true).VirtualMachineAdapter = Scripts.Attach("BSC_Council",
            Scripts.Of("Company", People.Adventurers.Select(p => people.Controllers[p.Key])), Scripts.Of("Called", called),
            Scripts.Of("Arrival", rooms.Marker(Room, "councilArrival")),
            Scripts.Of("NobodyMessage", plugin.Message("BSC_CouncilNobody",
                "No adventurer can answer: they have to be hired, in the castle, and not travelling with me. Contracts hang in the Company Hall.")),
            Scripts.Of("CalledMessage", plugin.Message("BSC_CouncilGathered",
                "Adventurers called to the war table: %.0f. They sit around it for %.0f hours, or until I send them back with this flag.")),
            Scripts.Of("Menu", plugin.Message("BSC_MenuCouncil", "The adventurers sit around the war table. Hours left: %.0f.", "War Council",
                "Send them back", "Let them stay")));
    }
}
