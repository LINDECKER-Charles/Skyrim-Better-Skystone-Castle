using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>The people hired, in the castle accounts: their pages leave the boards once they are hired, and the book calls them or ends their contract.</summary>
/// <remarks>Everything has a FormID that <c>BSC_AccountBook</c> looks up: the book is in the saves already, and a save leaves a new property empty.</remarks>
static class ContractsWriter
{
    /// <summary>A menu of the book, and the button of each person in it.</summary>
    /// <param name="List">For each button, the purchase of the person, then the menu about them.</param>
    public sealed record Trade(string Key, string Button, uint List, uint Question, (string Person, string Button)[] People);

    /// <summary>What the first menu leads to, in the order of its buttons, and what is said about someone on an expedition.</summary>
    public const uint TradesId = 0x0F0483, AwayId = 0x0F0484;

    public static readonly Trade[] Trades =
    [
        new("Guards", "Guards", 0x0F0485, 0x0F0489, [("GateGuardWest", "Gate, west"), ("GateGuardEast", "Gate, east"), ("RampartGuardWest", "Wall, west"), ("RampartGuardEast", "Wall, east"),
            ("ThroneGuardSouth", "Hall, south"), ("ThroneGuardNorth", "Hall, north"), ("StairGuard", "Stairs"), ("YardGuard", "Yard")]),
        new("Household", "Household", 0x0F0486, 0x0F048A, [("Captain", "Captain"), ("Envoy", "Envoy"), ("Librarian", "Librarian"), ("Wizard", "Wizard"), ("Blacksmith", "Blacksmith"),
            ("Gardener", "Gardener"), ("StableHand", "Stable hand"), ("Housecarl", "Housecarl")]),
        new("Tables", "Kitchen and tables", 0x0F0487, 0x0F048B, [("Chef", "Chef"), ("Server", "Server"), ("Waitress", "Waitress"), ("Baker", "Baker"), ("Barmaid", "Barmaid"), ("Canteen", "Canteen"),
            ("Bard", "Bard")]),
        new("Adventurers", "Adventurers", 0x0F0488, 0x0F048C, [("Synette", "Synette"), ("Frelene", "Frelene"), ("Allena", "Allena"), ("Helviane", "Helviane"), ("Sosia", "Sosia"), ("Outcast", "Outcast"),
            ("Durgash", "Durgash"), ("Rime", "Rime")]),
    ];

    const string Title = "People of the Castle", Leave = "Leave";

    /// <param name="controllers">Purchase of each person.</param>
    /// <param name="menus">What each of them is hired for, with a button to call them and one to end their contract.</param>
    public static void Write(PluginBuilder plugin, IReadOnlyDictionary<string, FormKey> controllers, IReadOnlyDictionary<string, FormKey> menus)
    {
        var trades = plugin.Message(plugin.Fixed("msg:BSC_MenuContracts", TradesId), "BSC_MenuContracts",
            "Whoever is hired has no page on the notice boards any more. From here, I call them to this hall, or end their contract. Only the ones I hired are listed.", Title,
            [.. Trades.Select(t => t.Button), Leave]);
        for (int i = 0; i < Trades.Length; i++) plugin.OnlyWhen(trades, i, PackageCondition.Any(Trades[i].People.Select(p => plugin.WhenOwned("Person" + p.Person))));
        plugin.Message(plugin.Fixed("msg:BSC_PersonAway", AwayId), "BSC_PersonAway", "They are on an expedition.");

        foreach (var trade in Trades)
        {
            string name = "BSC_MenuContracts" + trade.Key;
            var question = plugin.Message(plugin.Fixed("msg:" + name, trade.Question), name, "Whom?", Title, [.. trade.People.Select(p => p.Button), Leave]);
            for (int i = 0; i < trade.People.Length; i++) plugin.OnlyWhen(question, i, WhileHired(plugin, trade.People[i].Person));
            plugin.FormList(plugin.Fixed("flst:Contracts" + trade.Key, trade.List), "BSC_Contracts" + trade.Key, trade.People.SelectMany(p => new[] { controllers[p.Person], menus[p.Person] }));
        }
    }

    /// While their section is taken back, nobody is there to be called.
    static Condition[] WhileHired(PluginBuilder plugin, string key) => People.All.Single(p => p.Key == key).Quarters is { } quarters
        ? [plugin.WhenOwned("Person" + key), plugin.WhenOwned("Section" + quarters)] : [plugin.WhenOwned("Person" + key)];
}
