namespace CastleWorks;

/// <summary>Everyone the player can hire, with their price and where they work.</summary>
static class People
{
    /// <param name="Name">On their contract.</param>
    /// <param name="Text">What they do for the player.</param>
    /// <param name="Price">Paid once: nobody asks for more afterwards.</param>
    /// <param name="Reference">Person of the castle. Without one, they are new: see <see cref="Newcomers"/>.</param>
    /// <param name="Quarters">Section that must be built first: they work or wait there.</param>
    /// <param name="Post">Room and marker where they appear, when it is not where the castle puts them.</param>
    /// <param name="Stand">Another place in the room for a person of the castle, clear of the decoration of the three themes.</param>
    public record Hire(string Key, string Name, string Job, int Price, string Text, string Reference = null, string Quarters = null, (string Room, string Marker)? Post = null, float[] Stand = null)
    {
        public string Title => $"{Job} ({Name})";

        /// <summary>What the player pays for, in full.</summary>
        public virtual string Duties => Text;
    }

    /// <summary>Someone who waits for a contract in the Company Hall, then travels with the player or goes on expeditions.</summary>
    /// <param name="Home">Section where they sleep once hired. Until it is built, they stay in the Company Hall.</param>
    /// <param name="Bed">Marker of that section, next to their bed.</param>
    public sealed record Adventurer(string Key, string Name, string Job, int Price, string Text, string Home, string Bed, string Reference = null)
        : Hire(Key, Name, Job, Price, Text, Reference, "CompanyHall", ("CompanyHall", "post:" + Key))
    {
        public override string Duties => Text + " Follows me when asked, or goes on expeditions from the war room of the Underkeep.";
    }

    /// <param name="Face">NPC of the game whose face, voice and race they borrow.</param>
    /// <param name="Class">Adventurers only, like <paramref name="Style"/>, <paramref name="Items"/> and <paramref name="Spells"/>.</param>
    public sealed record Newcomer(string Key, string Face, string Class, string Style, string Outfit, string[] Items, string[] Spells);

    const string Guard = "Skystone Guard";

    public static readonly Hire[] Guards =
    {
        new("GateGuardWest", Guard, "Gate Guard, West", 500, "A guard to watch the west side of the gate, day and night.", "6B9ECE"),
        new("GateGuardEast", Guard, "Gate Guard, East", 500, "A guard to watch the east side of the gate, day and night.", "6B9ECF"),
        new("RampartGuardWest", Guard, "Rampart Guard, West", 500, "A guard to walk the west rampart, day and night.", "8C976E"),
        new("RampartGuardEast", Guard, "Rampart Guard, East", 500, "A guard to walk the east rampart, day and night.", "8C9773"),
        new("ThroneGuardSouth", Guard, "Throne Room Guard, South", 500, "A guard for the south side of the throne room, who sleeps in the Guard House once it is built.", "6C40F0"),
        new("ThroneGuardNorth", Guard, "Throne Room Guard, North", 500, "A guard for the north side of the throne room, who sleeps in the Guard House once it is built.", "6C40F1"),
        new("StairGuard", Guard, "Stair Guard", 500, "A guard for the stairs and the upper floor of the keep, who sleeps in the Guard House once it is built.", "6C40F2", "PrivateChambers"),
        new("YardGuard", Guard, "Yard Guard", 500, "A guard for the training yard.", "8C9781", "GuardHouse", ("GuardHouse", "post:YardGuard")),
        new("Envoy", Guard, "Envoy", 800, "Keeps the bounty book of the Gatehouse, and rides to the nine holds to settle what I owe there.", "8C9784", "Gatehouse"),
        new("Captain", "Areas Varro", "Captain of the Guard", 1500, "Trains me in the yard of the Guard House, up to the highest levels.", "6C4108", "GuardHouse"),
    };

    public static readonly Hire[] Household =
    {
        new("Chef", "Aren Scerius", "Chef", 1000, "Cooks the dishes I order in the kitchen. They take a server to reach the table.", "6C4101", "DiningHall"),
        new("Server", "Lielle Caria", "Server", 500, "Lays the table of the Dining Hall, brings in what the chef cooked, and takes my orders at the tables.", "6C4102", "DiningHall"),
        new("Baker", "Arielle Dralor", "Baker", 500, "Sells food and drink in the Dining Hall, to me and to the guests of the castle.", "6C4103", "DiningHall"),
        new("Canteen", "Virene Desele", "Canteen Keeper", 500, "Sells food and drink in the Guard House.", "6C4104", "GuardHouse"),
        new("Bard", "Cinia Adruin", "Bard", 750, "Plays on request in the Dining Hall. The guests of the castle pay a quarter more rent.", "6C4100", "DiningHall"),
        new("Librarian", "Adelaisa Ranius", "Librarian", 800, "Sells books, and helps me study any skill at the desk of the library.", "9A8844", "DiningHall"),
        new("Wizard", "Yvara Dalomax", "Court Wizard", 1000, "Sells spell tomes, scrolls, robes and soul gems.", "6D8532", "DiningHall"),
        new("Blacksmith", "Elyna Geles", "Blacksmith", 1000, "Sells weapons, armor and metals in the armory.", "B25A03"),
        new("Gardener", "Fadia Rane", "Gardener", 600, "Fills the basket of the Garden every day, and sells ingredients and potions.", "6D3417", "Stables"),
        new("StableHand", "Larrius Rane", "Stable Hand", 500, "Keeps the carriage ready to take me to any hold.", "6D3418", "Stables"),
        new("Housecarl", "Mabrelle Jeline", "Housecarl", 1500, "Sworn to protect me and all I own, in the castle or on the road.", "6C4109", Stand: [3130, 1640, 0]),
        new("Barmaid", "Kyan", "Barmaid", 500, "Sells food and drink at the bar of the Company Hall, to me and to the guests of the castle.", "B2AB36", "CompanyHall", ("CompanyHall", "bar")),
        new("Waitress", "Elise Duvant", "Waitress", 500, "Walks between the tables of the Dining Hall and comes to mine when I sit down: she passes my orders to the chef, brings my plate, and sells drinks. A meal still takes a chef and a server.",
            null, "DiningHall", ("DiningHall", "post:Waitress")),
    };

    public static readonly Adventurer[] Adventurers =
    {
        new("Synette", "Synette Stoine", "Blade", 1000, "Quick with a sword, and quicker with a knife.", "GuardHouse", "dormitory", "6C4105"),
        new("Frelene", "Frelene Tailas", "Shield", 1000, "Holds the line with sword and shield.", "GuardHouse", "dormitory", "6C4106"),
        new("Allena", "Allena", "Scout", 1000, "Knows the woods, and moves without a sound.", "GuardHouse", "dormitory", "6F6C54"),
        new("Helviane", "Helviane Maston", "Heavy Hitter", 1500, "Swings weapons that most people cannot lift.", "Underkeep", "dormitory", "6F6C56"),
        new("Sosia", "Sosia Valtieri", "Knife", 1200, "Prefers the dark, and a short blade.", "Underkeep", "dormitory", "6D8528"),
        new("Outcast", "The Outcast", "Dremora", 2500, "Cast out of Oblivion, and never short of fire.", "Underkeep", "dormitory", "7AD6DD"),
        new("Durgash", "Durgash gro-Khar", "Berserker", 1500, "Raised in a stronghold, in heavy armor since childhood.", "GuardHouse", "eastRoom"),
        new("Rime", "Stands-In-Rime", "Healer", 1500, "Mends wounds with one hand and throws ice with the other.", "GuardHouse", "northRoom"),
    };

    public static readonly Newcomer[] Newcomers =
    {
        new("Durgash", "109A80", "01CE15", "03DECF", "0579A3", ["0571A4", "065A45"], []),
        new("Rime", "106118", "013276", "03BE1C", "0D3E00", ["0571A7", "065A45"], ["0C969C", "0BB96A", "07231C", "0F95EB", "07231A", "101066"]),
        // A Breton commoner, in the clothes of a tavern.
        new("Waitress", "0457FF", null, null, "0F966E", [], []),
    };

    public static IEnumerable<Hire> All => Guards.Concat(Household).Concat(Adventurers);
}
