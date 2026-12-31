using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>New people. They borrow the face, the voice and the race of an NPC of the game: no face file is shipped.</summary>
sealed class NpcFactory
{
    /// Stays around the place where the plugin puts them, when nothing else sends them somewhere.
    static readonly FormKey StayAround = FormKey.Factory("01B217:Skyrim.esm");

    /// Stands where the plugin puts them, as the merchants of the crafting wing do.
    static readonly FormKey StayAtPost = FormKey.Factory("025BFC:Skyrim.esm");

    /// Rank -1: ready to follow the player, as the followers of the game are.
    static readonly FormKey CurrentFollowers = FormKey.Factory("05C84E:Skyrim.esm");

    static readonly FormKey Servant = FormKey.Factory("6C920B:SkystoneCastle.esp"), Fighter = FormKey.Factory("6B9ED6:SkystoneCastle.esp");

    readonly PluginBuilder plugin;

    public NpcFactory(PluginBuilder plugin) => this.plugin = plugin;

    /// <summary>Peaceful guest.</summary>
    public Npc Guest(Layout.Guest guest) =>
        Create(guest.Key, guest.Name, FormKey.Factory(guest.Face), FormKey.Factory(guest.Outfit), plugin.Find<INpcGetter>(Servant));

    /// <summary>Someone who works for the household, with the temper and skills of the people of the castle.</summary>
    public Npc Household(People.Newcomer newcomer, string name) =>
        Create(newcomer.Key, name, Vanilla(newcomer.Face), Vanilla(newcomer.Outfit), plugin.Find<INpcGetter>(Servant));

    /// <summary>Someone of the household who keeps to a desk: they never leave the place where the plugin puts them, out of the way of who walks by.</summary>
    /// <param name="face">An NPC of the masters whose face, voice and race they borrow.</param>
    public Npc Clerk(string key, string name, FormKey face, FormKey outfit)
    {
        var npc = Create(key, name, face, outfit, plugin.Find<INpcGetter>(Servant));
        npc.Packages.Clear();
        npc.Packages.Add(StayAtPost.ToLink<IPackageGetter>());
        return npc;
    }

    /// <summary>Adventurer who grows with the player, like the hirelings of the game.</summary>
    public Npc Adventurer(People.Newcomer newcomer, string name)
    {
        var npc = Create(newcomer.Key, name, Vanilla(newcomer.Face), Vanilla(newcomer.Outfit), plugin.Find<INpcGetter>(Fighter));
        npc.Configuration.Level = new PcLevelMult { LevelMult = 1 };
        npc.Configuration.CalcMinLevel = 10;
        npc.Configuration.CalcMaxLevel = 50;
        npc.Class.SetTo(Vanilla(newcomer.Class));
        npc.CombatStyle.SetTo(Vanilla(newcomer.Style));
        Join(npc, CurrentFollowers, -1);
        npc.Items = new();
        foreach (var item in newcomer.Items) npc.Items.Add(new ContainerEntry { Item = new ContainerItem { Item = Vanilla(item).ToLink<IItemGetter>(), Count = 1 } });
        npc.ActorEffect = new();
        foreach (var spell in newcomer.Spells) npc.ActorEffect.Add(Vanilla(spell).ToLink<ISpellRecordGetter>());
        return npc;
    }

    /// <param name="like">Someone of the castle whose temper and skills they share.</param>
    Npc Create(string key, string name, FormKey faceOf, FormKey outfit, INpcGetter like)
    {
        var face = plugin.Find<INpcGetter>(faceOf);
        var npc = plugin.Add(new Npc(plugin.Key("npc:" + key), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_Npc" + key, Name = name, ObjectBounds = like.ObjectBounds.DeepCopy(), AIData = like.AIData.DeepCopy(), PlayerSkills = like.PlayerSkills.DeepCopy(),
            Height = face.Height, Weight = face.Weight, SoundLevel = like.SoundLevel, NAM5 = like.NAM5,
            Configuration = new NpcConfiguration
            {
                Flags = NpcConfiguration.Flag.Essential | NpcConfiguration.Flag.AutoCalcStats | NpcConfiguration.Flag.Unique | (face.Configuration.Flags & NpcConfiguration.Flag.Female),
                Level = new NpcLevel { Level = 5 }, SpeedMultiplier = 100, DispositionBase = 80, TemplateFlags = NpcConfiguration.TemplateFlag.Traits,
            },
        });
        npc.Template.SetTo(faceOf);
        npc.Race.SetTo(face.Race);
        npc.Voice.SetTo(face.Voice);
        npc.Class.SetTo(like.Class);
        npc.DefaultOutfit.SetTo(outfit);
        npc.Packages.Add(StayAround.ToLink<IPackageGetter>());
        Join(npc, RoomWriter.Residents, 0);
        return npc;
    }

    static void Join(Npc npc, FormKey faction, sbyte rank) =>
        npc.Factions.Add(new RankPlacement { Faction = faction.ToLink<IFactionGetter>(), Rank = rank, Fluff = new byte[3] });

    static FormKey Vanilla(string id) => FormKey.Factory(id + ":Skyrim.esm");
}
