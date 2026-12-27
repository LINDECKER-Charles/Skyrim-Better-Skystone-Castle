using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The bath of the Dining Hall and the one of the Company Hall: the water that the player steps into, what undresses them there and dresses them again, and what
/// frees the people who left a bath without their clothes.</summary>
sealed class BathWriter(PluginBuilder plugin, RoomWriter rooms)
{
    /// <summary>BSC_Bather looks these up by number.</summary>
    public const uint QuestId = 0x0F0004, SwitchId = 0x0F000A, SurfaceId = 0x0F0440;

    /// <summary>The exceptions of tools/audit name it.</summary>
    public const uint RacksId = 0x0F0441;

    const string Room = "DiningHall", Guests = "CompanyHall";

    /// As wide and long as the trigger 6EC954 of the castle. It goes from the bottom of the pool to under the surface (-260), so that walking
    /// on the floor (-256) or sitting on the ledges (-247) does not count as a bath.
    static readonly P3Float PoolMiddle = new(-1, -3660, -357.5f), PoolWater = new(1496, 784, 175);

    /// Between the water and the floor around it.
    const float Brim = -264;

    /// The bath of the Company Hall, from wall to wall. Its box is as far under the water (-320) as the other one: the floor around is at -300.
    static readonly P3Float GuestPoolMiddle = new(6123, 1773, -385), GuestPoolWater = new(720, 706, 110);

    /// Middle of the row of racks that stood in it from 0.1.0 to 0.4.2.
    static readonly P3Float DryRacks = new(6180, 1417.6f, -428);

    /// <summary>00SkystoneExtLocation, the location of the grounds. The one of every room, 00SkystoneLocation (3EEDE1), is a child of it.</summary>
    static readonly FormKey Castle = FormKey.Factory("3EEDE2:SkystoneCastle.esp");

    static readonly FormKey Player = FormKey.Factory("000014:Skyrim.esm");

    /// The spell that undresses people in the baths of the castle (LA_SS_NakedSpell), and its effect.
    static readonly FormKey CastleSpell = FormKey.Factory("6EC950:SkystoneCastle.esp"), CastleEffect = FormKey.Factory("6EC94F:SkystoneCastle.esp");

    /// Water of the real baths of the castle: both halves of the one of the Dining Hall, the garden, the blood bath of the Underkeep, outside.
    static readonly FormKey[] Pools = new[] { "0C5E90", "B76DB0", "64F713", "AC4D15", "6FBD65" }.Select(id => FormKey.Factory(id + ":SkystoneCastle.esp")).ToArray();

    /// The other baths inside, with the trigger of the castle that undresses people there. The one outside needs none: every door around it leads to
    /// another location, which BSC_BathPeople is told.
    static readonly (string Room, FormKey Trigger)[] Watched = [("Garden", FormKey.Factory("6EC955:SkystoneCastle.esp")), ("Underkeep", FormKey.Factory("AF26B6:SkystoneCastle.esp"))];

    /// <param name="towel">Keeps the time of the last bath.</param>
    public void Write(FormKey towel)
    {
        var cell = rooms.CellOf(Room);
        var water = plugin.BoxActivator("bathWater", "BSC_BathWater", null, null, PoolWater);
        plugin.PlaceBox(cell, Room + ":bathWater", water, PoolMiddle, PoolWater, 0, BoxLayer.Enter).VirtualMachineAdapter = Scripts.Attach("BSC_BathWater", Scripts.Of("Bath", towel));

        var guestPool = AddGuestPool(towel);

        foreach (var (bath, trigger) in Watched) Watch(bath, plugin.Find<IPlacedObjectGetter>(trigger));

        plugin.Global(plugin.Fixed("bathundress", SwitchId), "BSC_BathUndress", 1);
        var quest = plugin.Add(new Quest(plugin.Fixed("bather", QuestId), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_BatherQuest", Name = "Baths of Skystone Castle", Flags = HouseholdWriter.Running, QuestFormVersion = 0, NextAliasID = 1,
            VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        });
        quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Bather", Scripts.Of("BathCell", cell.FormKey), Scripts.Of("Surface", PoolMiddle.Z + PoolWater.Z / 2), Scripts.Of("Brim", Brim)));
        var alias = new QuestAlias
        {
            ID = 0, Type = QuestAlias.TypeEnum.Reference, Name = "Player", Flags = QuestAlias.Flag.Optional | QuestAlias.Flag.AllowReserved,
        };
        alias.VoiceTypes.SetTo(FormKey.Null);
        alias.ForcedReference.SetTo(Player);
        quest.Aliases.Add(alias);
        Scripts.AttachToAlias(quest, alias.ID, "BSC_BathPeople", Scripts.Of("Pools", plugin.FormList("Baths", "BSC_Baths", [.. Pools, guestPool])),
            Scripts.Of("CastleSpell", CastleSpell), Scripts.Of("CastleEffect", CastleEffect), Scripts.Of("Castle", Castle));
    }

    /// <summary>The bath of the Company Hall. Version 0.1.0 dried it: a save keeps hidden what a marker hid, the water and the trigger of the castle with it. So the water is a new
    /// one, and our box does what that trigger did.</summary>
    /// <returns>Its water.</returns>
    FormKey AddGuestPool(FormKey towel)
    {
        var cell = rooms.CellOf(Guests);
        var surface = rooms.PlaceUse(Guests, rooms.Use(Guests, "pool"), persistent: true);
        surface.EditorID = "BSC_GuestPool";
        var water = plugin.BoxActivator("guestWater", "BSC_GuestBathWater", null, null, GuestPoolWater);
        plugin.PlaceBox(cell, Guests + ":bathWater", water, GuestPoolMiddle, GuestPoolWater, 0, BoxLayer.Enter).VirtualMachineAdapter =
            Scripts.Attach("BSC_BathWater", Scripts.Of("Bath", towel), Scripts.Of("Undressing", CastleSpell));
        plugin.Place(cell, plugin.Fixed("pool:surface", SurfaceId), PluginBuilder.Marker, GuestPoolMiddle + new P3Float(0, 0, GuestPoolWater.Z / 2), default, editorId: "BSC_PoolSurface", persistent: true);

        var racks = rooms.Racks(Guests);
        var spots = racks.Select((r, i) => plugin.Place(cell, $"{Guests}:rack:{i + 1}:spot", PluginBuilder.Heading, r.Support.Placement.Position, r.Support.Placement.Rotation, persistent: true).FormKey).ToList();
        var row = plugin.Place(cell, Guests + ":racks:from", PluginBuilder.Marker, DryRacks, default, persistent: true);
        plugin.PlaceHidden(cell, default, plugin.Fixed("pool:racks", RacksId), "BSC_PoolRacks").VirtualMachineAdapter = Scripts.Attach("BSC_PoolRacks",
            Scripts.Of("Supports", racks.Select(r => r.Support.FormKey)), Scripts.Of("Racks", racks.Select(r => r.Handle.FormKey)), Scripts.Of("Spots", spots), Scripts.Of("Bath", row.FormKey));
        return surface.FormKey;
    }

    /// <summary>A box of ours over a trigger that undresses people: a door from room to room tells no script that they left.</summary>
    void Watch(string bath, IPlacedObjectGetter trigger)
    {
        var (at, size) = (trigger.Placement, trigger.Primitive.Bounds);
        var box = plugin.BoxActivator("bathWatch:" + bath, "BSC_BathWatch" + bath, null, null, size);
        plugin.PlaceBox(rooms.CellOf(bath), bath + ":bathWatch", box, at.Position, size, at.Rotation.Z, BoxLayer.Enter).VirtualMachineAdapter = Scripts.Attach("BSC_BathWatch");
    }
}
