using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The bath of the Dining Hall: the water that the player steps into, what undresses them there and dresses them again, and what frees
/// the people who left a bath without their clothes.</summary>
sealed class BathWriter(PluginBuilder plugin, RoomWriter rooms)
{
    /// <summary>BSC_Bather looks these two up by number.</summary>
    public const uint QuestId = 0x0F0004, SwitchId = 0x0F000A;

    const string Room = "DiningHall";

    /// As wide and long as the trigger 6EC954 of the castle. It goes from the bottom of the pool to under the surface (-260), so that walking
    /// on the floor (-256) or sitting on the ledges (-247) does not count as a bath.
    static readonly P3Float PoolMiddle = new(-1, -3660, -357.5f), PoolWater = new(1496, 784, 175);

    /// Between the water and the floor around it.
    const float Brim = -264;

    /// <summary>00SkystoneLocation, the location of every room of the castle, and of its grounds.</summary>
    static readonly FormKey Castle = FormKey.Factory("3EEDE1:SkystoneCastle.esp");

    static readonly FormKey Player = FormKey.Factory("000014:Skyrim.esm");

    /// The spell that undresses people in the baths of the castle (LA_SS_NakedSpell), and its effect.
    static readonly FormKey CastleSpell = FormKey.Factory("6EC950:SkystoneCastle.esp"), CastleEffect = FormKey.Factory("6EC94F:SkystoneCastle.esp");

    /// Water of the real baths of the castle: both halves of the one of the Dining Hall, the garden, the blood bath of the Underkeep, outside.
    static readonly FormKey[] Pools = new[] { "0C5E90", "B76DB0", "64F713", "AC4D15", "6FBD65" }.Select(id => FormKey.Factory(id + ":SkystoneCastle.esp")).ToArray();

    /// <param name="towel">Keeps the time of the last bath.</param>
    public void Write(FormKey towel)
    {
        var cell = rooms.CellOf(Room);
        var water = plugin.BoxActivator("bathWater", "BSC_BathWater", null, null, PoolWater);
        plugin.PlaceBox(cell, Room + ":bathWater", water, PoolMiddle, PoolWater, 0, BoxLayer.Enter).VirtualMachineAdapter = Scripts.Attach("BSC_BathWater", Scripts.Of("Bath", towel));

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
        Scripts.AttachToAlias(quest, alias.ID, "BSC_BathPeople", Scripts.Of("Pools", plugin.FormList("Baths", "BSC_Baths", Pools)),
            Scripts.Of("CastleSpell", CastleSpell), Scripts.Of("CastleEffect", CastleEffect), Scripts.Of("Castle", Castle));
    }
}
