using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The VIP Quarters: a new room behind the armory, with a bed for each of the followers that the player sends there. The quest
/// holds one alias per bed: whoever is in it lives in the room as long as they do not follow the player.</summary>
sealed class VipWriter
{
    const int Beds = 20;

    const string Passage = "ArmoryPool", Arrival = "arrival";

    /// Over the quests that send a follower or a spouse home (50 at most), under the ones that need them somewhere.
    const byte Priority = 55;

    /// Over every follower system that was read: Nether's Follower Framework goes up to 99. Only for whoever would leave the room without it.
    const byte HoldPriority = 100;

    /// Away from the origin of the cell, like the other rooms of this mod.
    static readonly P3Float Origin = new(8192, 8192, 0);

    /// DialogueFollower, and the faction of the ones who accept to follow the player.
    static readonly FormKey FollowerQuest = FormKey.Factory("0750BA:Skyrim.esm"), Candidates = FormKey.Factory("05C84D:Skyrim.esm");

    /// Slot of the shouts and powers, and what the menu shows for a power.
    static readonly FormKey VoiceSlot = FormKey.Factory("025BEE:Skyrim.esm"), PowerInMenu = FormKey.Factory("0435A5:Skyrim.esm");

    /// Courage: a spell of the game made to be cast at an ally. It gives its delivery, its look and its sounds to ours.
    static readonly FormKey AtAnAlly = FormKey.Factory("04DEE8:Skyrim.esm");

    /// The tome of the game that teaches it.
    static readonly FormKey TomeOfTheSchool = FormKey.Factory("09E2AD:Skyrim.esm");

    /// What the scripts look up. Never change once delivered.
    const uint AimedSpellId = 0x0F0300, DeadId = 0x0F0301, SummonedId = 0x0F0302, AnimalId = 0x0F0303, HoldQuestId = 0x0F0480, HoldPackageId = 0x0F0481, PostedId = 0x0F0482;

    readonly PluginBuilder plugin;
    readonly Cell cell;
    readonly Quest quest;
    readonly FormKey faction;
    readonly Layout.Piece[] layout = Layout.Read<Layout.Piece[]>("vip");
    readonly Dictionary<string, PlacedObject> placed = new();
    Layout.Piece tome;

    /// <param name="like">Room of this mod that gives its light and its sounds.</param>
    public VipWriter(PluginBuilder plugin, Cell like)
    {
        this.plugin = plugin;
        cell = plugin.AddCell(Catalog.VipQuarters, "BSC_VipQuarters", "VIP Quarters", like);
        quest = plugin.Add(new Quest(plugin.Key("vip"), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_VipQuest", Name = "Guests of the VIP Quarters", Flags = HouseholdWriter.Running, Priority = Priority, QuestFormVersion = 0, NextAliasID = 0,
            VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        });
        faction = plugin.Add(new Faction(plugin.Key("fact:Vip"), SkyrimRelease.SkyrimSE) { EditorID = "BSC_VipFaction", Name = "Guests of the VIP Quarters", Flags = Faction.FactionFlag.HiddenFromPC }).FormKey;
    }

    /// <summary>Quest that holds the owners of the beds.</summary>
    public FormKey Key => quest.FormKey;

    /// <param name="sections">Puts the room up for sale.</param>
    /// <returns>Purchase of the section.</returns>
    public FormKey Write(RoomWriter rooms, SectionWriter sections)
    {
        foreach (var piece in layout.Where(p => p.Key != Arrival)) Place(piece);
        var (door, inFront) = PlaceDoor(rooms);
        var section = Catalog.Sections.Single(s => s.Key == Catalog.VipQuarters);
        var control = sections.Write(section, door, rooms.CellOf(Passage), inFront, "BSC_VipSection", Scripts.Of("House", Key));

        var stay = plugin.Add(PackageFactory.Sandbox(plugin.Key("pack:VipStay"), "BSC_PackVipStay", PackageArea.Near(placed["marker:lounge"].FormKey, 1900), habits: new(Sleep: false),
            conditions: WhileHere())).FormKey;
        var nights = Enumerable.Range(0, Beds).Select(bed => AddBed(bed, stay)).ToList();
        // After the ones of the beds: the follower that a message is about.
        AddAlias("Chosen");
        AddRegister();
        AddQuestScript(stay, nights, AddPower());
        AddTome(AddAimedSpell());
        AddHold();
        Console.WriteLine($"{Beds} beds for the followers");
        return control;
    }

    // ---- The room

    void Place(Layout.Piece piece)
    {
        var (kind, number) = Split(piece.Key);
        bool used = kind is "door" or "bed" or "plaque" or "spot" or "marker" or "register" or "tome";
        if (kind == "tome")
        {
            tome = piece;
            return;
        }
        placed[piece.Key] = plugin.Place(cell, "vip", piece, Origin, kind switch
        {
            "plaque" => plugin.Activator("vip:" + piece.Key, "BSC_VipPlaque" + number, FreeName(int.Parse(number)), "Read", piece.Object),
            "register" => plugin.Activator("vip:register", "BSC_VipRegister", "Register of the VIP Quarters", "Read", piece.Object),
            _ => null,
        }, persistent: used);
        if (kind == "bed") placed[piece.Key].Owner.SetTo(faction);
    }

    static (string Kind, string Name) Split(string key) => key.Split(':', 2) is [var kind, var name] ? (kind, name) : (key, null);

    /// <returns>The door in the armory, and where the player arrives in front of it.</returns>
    (PlacedObject Door, P3Float InFront) PlaceDoor(RoomWriter rooms)
    {
        var outside = rooms.PlaceUse(Passage, rooms.Use(Passage, "door"), persistent: true);
        outside.EditorID = "BSC_VipDoorOutside";
        var inside = placed["door:inside"];
        inside.EditorID = "BSC_VipDoorInside";
        var arrival = rooms.Spot(Passage, Arrival);
        var within = layout.Single(p => p.Key == Arrival);
        PluginBuilder.Connect(outside, (arrival.Position, arrival.Rotation.Z), inside, (Origin + within.Position, within.Rotation.Z));
        return (outside, arrival.Position);
    }

    // ---- The beds

    static string FreeName(int number) => $"Bed {number}: Free";

    Condition[] WhileHere() => [PackageCondition.NotFollowing(), plugin.WhenOwned("Section" + Catalog.VipQuarters)];

    /// <returns>Package that sends the owner to sleep.</returns>
    FormKey AddBed(int bed, FormKey stay)
    {
        int number = bed + 1;
        string name = $"Vip{number:00}";
        // Their own bed and no other: the next one is further away.
        var night = plugin.Add(PackageFactory.Sleep(plugin.Key("pack:Sleep" + name), "BSC_PackSleep" + name, PackageArea.Near(placed["bed:" + number].FormKey, 48), Schedule.Between(22, 6), WhileHere())).FormKey;
        var alias = AddAlias(name);
        alias.Factions.Add(faction.ToLink<IFactionGetter>());
        foreach (var package in new[] { night, stay }) alias.PackageData.Add(package.ToLink<IPackageGetter>());
        Scripts.AttachToAlias(quest, alias.ID, "BSC_VipGuest");

        placed["plaque:" + number].VirtualMachineAdapter = Scripts.Attach("BSC_VipPlaque", Scripts.Of("House", Key), Scripts.Of("Bed", bed), Scripts.Of("FreeName", FreeName(number)),
            Scripts.Of("FreeMessage", Tell("BSC_VipBedIsFree", "Nobody has this bed. I can send a follower here with a spell, with a power, or with the register near the door.")),
            Scripts.Of("Menu", About(name, "BSC_MenuVip" + number, $"This is the bed of <Alias={name}>.", $"Bed {number}", "Send for them", "End their stay", "Leave")),
            Scripts.Of("FollowingMessage", Tell("BSC_VipIsFollowing", "They are on the road with me. They will come back here once we part ways.")));
        // The saves of the first builds keep the twenty of them with their back to the room.
        plugin.Fix(cell, placed["plaque:" + number], "vip:spot:plaque:" + number);
        return night;
    }

    /// Filled by the script. The game keeps the name of whoever is in it for the messages.
    QuestAlias AddAlias(string name) => AddAlias(quest, name);

    static QuestAlias AddAlias(Quest quest, string name)
    {
        uint id = quest.NextAliasID ?? 0;
        var alias = new QuestAlias
        {
            ID = id, Type = QuestAlias.TypeEnum.Reference, Name = name,
            Flags = QuestAlias.Flag.Optional | QuestAlias.Flag.AllowReuseInQuest | QuestAlias.Flag.AllowDisabled | QuestAlias.Flag.AllowReserved | QuestAlias.Flag.StoresText,
        };
        alias.VoiceTypes.SetTo(FormKey.Null);
        quest.Aliases.Add(alias);
        quest.NextAliasID = id + 1;
        return alias;
    }

    void AddRegister() => placed["register"].VirtualMachineAdapter = Scripts.Attach("BSC_VipRegister", Scripts.Of("House", Key), Scripts.Of("Menu",
        plugin.Message("BSC_MenuVipRegister", "Beds taken: %.0f of %.0f.\n\nWhoever has a bed here lives in this room while they do not follow me, and comes back to it each time we part ways. The plate of a bed ends the stay of its owner.",
            "Register of the VIP Quarters", "Give a bed to my followers here", "Leave")));

    // ---- The power, and the spell

    FormKey AddPower()
    {
        const string name = "Send to the VIP Quarters";
        var effect = plugin.Add(new MagicEffect(plugin.Key("mgef:VipSending"), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_VipSendingEffect", Name = name, Description = "The follower in front of me, within reach, goes to the VIP Quarters of Skystone Castle. With nobody in front of me, all my followers who stand around can go.",
            Archetype = new MagicEffectArchetype(MagicEffectArchetype.TypeEnum.Script), CastType = CastType.FireAndForget, TargetType = TargetType.Self,
            Flags = MagicEffect.Flag.NoMagnitude | MagicEffect.Flag.NoArea | MagicEffect.Flag.NoHitEffect,
            VirtualMachineAdapter = Scripts.Attach("BSC_VipSending", Scripts.Of("House", Key)),
        });
        var power = plugin.Add(new Spell(plugin.Key("spel:VipSending"), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_VipSendingPower", Name = name, Type = SpellType.LesserPower, CastType = CastType.FireAndForget, TargetType = TargetType.Self, Flags = SpellDataFlag.ManualCostCalc,
            ObjectBounds = new ObjectBounds(),
        });
        power.EquipmentType.SetTo(VoiceSlot);
        power.MenuDisplayObject.SetTo(PowerInMenu);
        // Long enough for its script to answer.
        var lasting = new Effect { Data = new EffectData { Duration = 1 } };
        lasting.BaseEffect.SetTo(effect);
        power.Effects.Add(lasting);
        return power.FormKey;
    }

    /// <summary>The spell that sends the one it hits, from as far as a spell goes. It costs nothing, like the power: it is a service of the castle, not a skill to train. Nobody hears it nor
    /// takes offence. The scripts find it by its FormID: the quest of a save made before it has no property for it.</summary>
    Spell AddAimedSpell()
    {
        const string name = "Send One Companion to the VIP Quarters";
        var model = plugin.Find<ISpellGetter>(AtAnAlly);
        var look = plugin.Find<IMagicEffectGetter>(model.Effects[0].BaseEffect.FormKey);

        // The one of the game makes a noise where it lands.
        var projectile = (Projectile)plugin.Find<IProjectileGetter>(look.Projectile.FormKey).Duplicate(plugin.Key("proj:VipAimed"));
        projectile.EditorID = "BSC_VipAimedProjectile";
        projectile.SoundLevel = (uint)SoundLevel.Silent;
        plugin.Add(projectile);

        // No condition: whoever cannot go is told why by the script. NoDeathDispel is there for the dead: not checked in game.
        var effect = plugin.Add(new MagicEffect(plugin.Key("mgef:VipAimed"), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_VipAimedEffect", Name = name, Description = "The companion I hit goes to the VIP Quarters of Skystone Castle, from near or far. All the others stay with me.",
            Archetype = new MagicEffectArchetype(MagicEffectArchetype.TypeEnum.Script), CastType = look.CastType, TargetType = look.TargetType, CastingSoundLevel = SoundLevel.Silent,
            MagicSkill = look.MagicSkill, SpellmakingCastingTime = look.SpellmakingCastingTime, DualCastScale = look.DualCastScale, Sounds = new(look.Sounds.Select(s => s.DeepCopy())),
            Flags = MagicEffect.Flag.NoMagnitude | MagicEffect.Flag.NoArea | MagicEffect.Flag.NoHitEffect | MagicEffect.Flag.NoHitEvent | MagicEffect.Flag.NoRecast | MagicEffect.Flag.Painless
                | MagicEffect.Flag.NoDeathDispel,
            VirtualMachineAdapter = Scripts.Attach("BSC_VipAiming", Scripts.Of("House", Key)),
        });
        effect.Projectile.SetTo(projectile);
        effect.CastingArt.SetTo(look.CastingArt);
        effect.CastingLight.SetTo(look.CastingLight);
        effect.ImpactData.SetTo(look.ImpactData);
        effect.MenuDisplayObject.SetTo(look.MenuDisplayObject);

        var spell = plugin.Add(new Spell(plugin.Fixed("spel:VipAimed", AimedSpellId), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_VipAimedSpell", Name = name, Type = SpellType.Spell, CastType = model.CastType, TargetType = model.TargetType, ChargeTime = model.ChargeTime, ObjectBounds = new ObjectBounds(),
            // A companion who absorbs or turns back spells must not keep this one from working.
            Flags = SpellDataFlag.ManualCostCalc | SpellDataFlag.IgnoreResistance | SpellDataFlag.NoAbsorbOrReflect | SpellDataFlag.NoDualCastModification,
        });
        spell.EquipmentType.SetTo(model.EquipmentType);
        spell.MenuDisplayObject.SetTo(model.MenuDisplayObject);
        var lasting = new Effect { Data = new EffectData { Duration = 1 } };
        lasting.BaseEffect.SetTo(effect);
        spell.Effects.Add(lasting);

        TellAimed(DeadId, "BSC_VipDead", "<Alias=Chosen> is dead: no bed can help.");
        TellAimed(SummonedId, "BSC_VipSummoned", "<Alias=Chosen> only obeys a spell, and will vanish with it: no bed is needed.");
        TellAimed(AnimalId, "BSC_VipAnimal", "<Alias=Chosen> does not follow me: only the animals that travel with me have a place in the VIP Quarters.");
        TellAimed(PostedId, "BSC_VipPosted", "<Alias=Chosen> works in the castle, and is back at their post.");
        return spell;
    }

    /// <summary>The spell in a book, near the door, for whoever lost it. A tome of the game goes with its first reading: this one is never taken, its script answers instead.
    /// No keyword: it is not for sale.</summary>
    void AddTome(Spell spell)
    {
        var model = plugin.Find<IBookGetter>(TomeOfTheSchool);
        var lesson = new BookSpell();
        lesson.Spell.SetTo(spell);
        var book = plugin.Add(new Book(plugin.Key("book:VipTome"), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_VipTome", Name = "Spell Tome: " + spell.Name?.String, BookText = spell.Name?.String, Description = "", Type = Book.BookType.BookOrTome, Weight = model.Weight,
            Model = model.Model?.DeepCopy(), ObjectBounds = model.ObjectBounds.DeepCopy(), Flags = Book.Flag.CantBeTaken, Teaches = lesson,
        });
        book.InventoryArt.SetTo(model.InventoryArt);
        plugin.Place(cell, "vip", tome, Origin, book.FormKey, persistent: true).VirtualMachineAdapter = Scripts.Attach("BSC_VipTome", Scripts.Of("House", Key),
            Scripts.Of("KnownMessage", Tell("BSC_VipTomeKnown", "I know this spell, and have the power that goes with it.")));
    }

    /// <summary>A quest of its own for whoever a mod calls back: the priority of a quest is the same for all its aliases, and the others may be needed by a story. One alias per bed, in the
    /// same order.</summary>
    void AddHold()
    {
        var hold = plugin.Add(new Quest(plugin.Fixed("vip:hold", HoldQuestId), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_VipHoldQuest", Name = "Guests of the VIP Quarters who are called back", Flags = HouseholdWriter.Running, Priority = HoldPriority, QuestFormVersion = 0, NextAliasID = 0,
        });
        // Day and night in the room: the beds there are theirs by the faction of their other alias.
        var stay = plugin.Add(PackageFactory.Sandbox(plugin.Fixed("pack:VipHeld", HoldPackageId), "BSC_PackVipHeld", PackageArea.Near(placed["marker:lounge"].FormKey, 1900),
            conditions: [.. WhileHere(), PackageCondition.Waiting()]));
        for (int number = 1; number <= Beds; number++) AddAlias(hold, $"Held{number:00}").PackageData.Add(stay);
    }

    void TellAimed(uint id, string editorId, string text) => plugin.MessageAbout(plugin.Fixed("msg:" + editorId, id), Key, "Chosen", editorId, text);

    // ---- The quest

    void AddQuestScript(FormKey stay, IReadOnlyList<FormKey> nights, FormKey power) => quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_VipQuarters",
        Scripts.Of("Spots", All("spot")), Scripts.Of("Plaques", All("plaque")), Scripts.Of("Nights", nights), Scripts.Of("Stay", stay), Scripts.Of("Room", cell.FormKey), Scripts.Of("Sending", power),
        Scripts.Of("FollowerQuest", FollowerQuest), Scripts.Of("Candidates", Candidates), Scripts.Of("Residents", RoomWriter.Residents),
        Scripts.Of("SentMessage", About("Chosen", "BSC_VipSent", "<Alias=Chosen> leaves my service for the VIP Quarters.")),
        Scripts.Of("RefusedMessage", Tell("BSC_VipRefused", "Only someone who follows me, or would, can have a bed in the VIP Quarters.")),
        Scripts.Of("ResidentMessage", Tell("BSC_VipResident", "They live in the castle already.")),
        Scripts.Of("FullMessage", Tell("BSC_VipFull", "Every bed of the VIP Quarters is taken.")),
        Scripts.Of("EveryoneMessage", Tell("BSC_VipEveryone", "Sent to the VIP Quarters: %.0f.")),
        Scripts.Of("NobodyMessage", plugin.Message("BSC_VipNobody", "Nobody is in front of me. Send all my followers who are here to the VIP Quarters?", "VIP Quarters", "Send them all", "Leave"))));

    IEnumerable<FormKey> All(string kind) => Enumerable.Range(1, Beds).Select(n => placed[$"{kind}:{n}"].FormKey);

    readonly Dictionary<string, FormKey> told = new();

    FormKey Tell(string editorId, string text) => told.TryGetValue(editorId, out var known) ? known : told[editorId] = plugin.Message(editorId, text);

    FormKey About(string alias, string editorId, string text, string title = null, params string[] buttons) => plugin.MessageAbout(Key, alias, editorId, text, title, buttons);
}
