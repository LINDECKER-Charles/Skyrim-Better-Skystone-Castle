using Noggog;

namespace CastleWorks;

/// <summary>Rooms that have a decoration ledger. Coordinates are relative to <see cref="Hall.Origin"/>, so a cell can be moved as a
/// whole without touching this file.</summary>
static class Rooms
{
    /// <param name="Heading">Direction the player looks in when entering, in degrees clockwise from north.</param>
    /// <param name="Spots">Places for the lectern, best first. The first one that is free is taken.</param>
    /// <param name="Depth">Free floor from the middle of the room, along <paramref name="Heading"/>, where a pier cuts it short.</param>
    public record Room(string Key, P2Float Min, P2Float Max, float Heading, Spot[] Spots, float Depth = float.PositiveInfinity)
    {
        public P2Float Middle => new((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2);
        public bool Holds(P3Float p) => p.X >= Min.X && p.X < Max.X && p.Y >= Min.Y && p.Y < Max.Y;
    }

    /// <param name="Turn">Direction the reader looks in, in degrees clockwise from north.</param>
    public record Spot(float X, float Y, float Turn);

    /// <param name="Anchor">Reference of the main plugin that moves with the rooms.</param>
    /// <param name="AnchorAt">Its coordinates relative to the origin.</param>
    public record Hall(string Cell, uint Anchor, P3Float AnchorAt, Room[] Rooms)
    {
        public P3Float Origin(P3Float anchor) => anchor - AnchorAt;
    }

    const float Half = 512;

    /// The register and the chest of a collection stand against one side wall of its chapel: the ledger faces them.
    /// The pier at the end stands out from the wall, up to 1188 from the axis of the nave.
    static Room Chapel(string key, int side, int number)
    {
        float y = 256 + 1024 * (number - 1);
        return new(key, new(side < 0 ? -1280 : 380, y - Half), new(side < 0 ? -380 : 1280, y + Half), side * 90,
            new Spot[] { new(side * 768, y - 392, 180), new(side * 768, y + 392, 0) }, Depth: 356);
    }

    /// Nave from south to north, four chapels on each side, treasury at the end.
    public static readonly Hall Collections = new("BSC_CollectionHall", 0x95F, new(0, 64, 2), new Room[]
    {
        new("Nave", new(-380, -256), new(380, 3840), 0, new Spot[] { new(-190, 40, 270) }),
        Chapel("ChapelWest1", -1, 1), Chapel("ChapelEast1", 1, 1),
        Chapel("ChapelWest2", -1, 2), Chapel("ChapelEast2", 1, 2),
        Chapel("ChapelWest3", -1, 3), Chapel("ChapelEast3", 1, 3),
        Chapel("ChapelWest4", -1, 4), Chapel("ChapelEast4", 1, 4),
        new("Treasury", new(-768, 3840), new(768, 4900), 0, new Spot[] { new(-512, 3950, 180), new(512, 3950, 180) }),
    });

    /// Lounge from south to north, two sections on each side, two more at the end.
    public static readonly Hall Crafting = new("BSC_CraftingWing", 0x10001, new(0, -512, 0), new Room[]
    {
        new("Lounge", new(-768, -768), new(768, 1792), 0, new Spot[] { new(-215, -62, 180), new(215, -62, 180) }),
        Section("Enchanting", -1, 256), Section("Alchemy", -1, 1280),
        Section("Smithy", 1, 256), Section("Armory", 1, 1280),
        new("Kitchen", new(-1280, 1792), new(0, 2816), 0, new Spot[] { new(-768, 2005, 180) }),
        new("Vault", new(0, 1792), new(1280, 2816), 0, new Spot[] { new(768, 2005, 180) }),
    });

    /// A pier separates each section from the lounge, between two passages: the ledger stands against it, or beside it.
    static Room Section(string key, int side, float y) => new(key, new(side < 0 ? -1792 : 768, y - Half), new(side < 0 ? -768 : 1792, y + Half), side * 90,
        new Spot[] { new(side * 965, y, side * -90), new(side * 905, y + 190, 180), new(side * 905, y - 190, 0) });

    public static readonly Hall[] All = { Collections, Crafting };
}
