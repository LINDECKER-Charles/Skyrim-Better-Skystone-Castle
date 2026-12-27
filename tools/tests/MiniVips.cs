using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The smallest VIP Quarters that pass every check: two beds, and the section that opens them.</summary>
sealed class MiniVips
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;

    readonly PluginBuilder plugin;
    readonly Cell hall;
    readonly P3Float here;
    readonly FormKey hand;

    public Quest Quest { get; }
    public PlacedObject Section { get; }
    public Package Stay { get; }
    public IReadOnlyList<PlacedObject> Beds { get; }

    public Spell Power { get; }

    /// <summary>The spell that sends whoever it hits, and what it needs.</summary>
    public Spell Aimed { get; }
    public Projectile Projectile { get; }
    public MagicEffect PowerEffect { get; }
    public MagicEffect AimedEffect { get; }

    /// <summary>What keeps whoever another mod calls back.</summary>
    public Quest Hold { get; }
    public Package Held { get; }

    /// <summary>The plate of the first bed.</summary>
    public PlacedObject Plaque { get; private set; }

    /// <summary>The spell in a book.</summary>
    public PlacedObject Tome { get; }
    public Book Book { get; }

    /// <summary>Alias of whoever has the first bed.</summary>
    public QuestAlias Owner => Quest.Aliases[0];

    /// <param name="followers">Quest that stands for the one of the followers.</param>
    public MiniVips(PluginBuilder plugin, Cell office, P3Float here, FormKey followers)
    {
        (this.plugin, this.here) = (plugin, here);
        hall = plugin.AddCell("VipQuarters", "BSC_VipQuarters", "VIP Quarters", office);
        Quest = plugin.Add(new Quest(plugin.Key("vip"), Release) { EditorID = "BSC_VipQuest", VirtualMachineAdapter = new QuestAdapter() });
        var faction = plugin.Add(new Faction(plugin.Key("fact:Vip"), Release) { EditorID = "BSC_VipFaction" });
        Beds = new[] { 1, 2 }.Select(n => plugin.PlaceHidden(hall, here, "vip:bed" + n, "BSC_VipBed" + n)).ToList();
        foreach (var bed in Beds) bed.Owner.SetTo(faction);
        var spots = Beds.Select((_, i) => plugin.PlaceHidden(hall, here, "vip:spot" + i, "BSC_VipSpot" + i).FormKey).ToList();

        Stay = plugin.Add(PackageFactory.Sandbox(plugin.Key("pack:VipStay"), "BSC_PackVipStay", PackageArea.Near(spots[0], 500), conditions: PackageCondition.NotFollowing()));
        var nights = Beds.Select((bed, i) => AddOwner(i, plugin.Add(PackageFactory.Sleep(plugin.Key("pack:SleepVip" + i), "BSC_PackSleepVip" + i, PackageArea.Near(bed.FormKey, 48), Schedule.Between(22, 6),
            PackageCondition.NotFollowing())), faction)).ToList();
        Quest.Aliases.Add(new QuestAlias { ID = 2, Name = "Chosen", Flags = QuestAlias.Flag.Optional | QuestAlias.Flag.StoresText });
        var plaques = Beds.Select((_, i) => AddPlaque(i)).ToList();

        var told = plugin.Message("BSC_VipTold", "Well.");
        hand = plugin.Add(new EquipType(plugin.Key("equp:Hand"), Release) { EditorID = "BSC_Hand" }).FormKey;
        (Power, PowerEffect) = AddSending(plugin.Key("spel:VipSending"), plugin.Key("mgef:VipSending"), "BSC_VipSending", SpellType.LesserPower, TargetType.Self);
        (Aimed, AimedEffect) = AddSending(plugin.Fixed("spel:VipAimed", 0x0F0300), plugin.Key("mgef:VipAimed"), "BSC_VipAiming", SpellType.Spell, TargetType.Aimed);
        Projectile = plugin.Add(new Projectile(plugin.Key("proj:VipAimed"), Release) { EditorID = "BSC_VipAimedProjectile", SoundLevel = (uint)SoundLevel.Silent });
        AimedEffect.Projectile.SetTo(Projectile);
        foreach (var (id, reason) in new[] { (0x0F0301u, "BSC_VipDead"), (0x0F0302u, "BSC_VipSummoned"), (0x0F0303u, "BSC_VipAnimal"), (0x0F0482u, "BSC_VipPosted") })
            plugin.MessageAbout(plugin.Fixed("msg:" + reason, id), Quest.FormKey, "Chosen", reason, "<Alias=Chosen> stays.");
        Quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_VipQuarters", Scripts.Of("Spots", spots), Scripts.Of("Plaques", plaques), Scripts.Of("Nights", nights), Scripts.Of("Stay", Stay.FormKey),
            Scripts.Of("Room", hall.FormKey), Scripts.Of("Sending", Power.FormKey), Scripts.Of("FollowerQuest", followers), Scripts.Of("Candidates", faction.FormKey), Scripts.Of("Residents", faction.FormKey),
            Scripts.Of("SentMessage", plugin.MessageAbout(Quest.FormKey, "Chosen", "BSC_VipSent", "<Alias=Chosen> left.")), Scripts.Of("RefusedMessage", told)));
        Section = AddSection(office);

        Held = plugin.Add(PackageFactory.Sandbox(plugin.Fixed("pack:VipHeld", 0x0F0481), "BSC_PackVipHeld", PackageArea.Near(spots[0], 500), conditions: [PackageCondition.NotFollowing(), PackageCondition.Waiting()]));
        Hold = plugin.Add(new Quest(plugin.Fixed("vip:hold", 0x0F0480), Release) { EditorID = "BSC_VipHoldQuest", Flags = Quest.Flag.StartGameEnabled, Priority = 100 });
        foreach (uint bed in new uint[] { 0, 1 })
        {
            var alias = new QuestAlias { ID = bed, Name = $"Held0{bed + 1}", Flags = QuestAlias.Flag.Optional | QuestAlias.Flag.StoresText };
            alias.PackageData.Add(Held);
            Hold.Aliases.Add(alias);
        }

        var lesson = new BookSpell();
        lesson.Spell.SetTo(Aimed);
        Book = plugin.Add(new Book(plugin.Key("book:VipTome"), Release) { EditorID = "BSC_VipTome", Name = "Tome", Flags = Book.Flag.CantBeTaken, Teaches = lesson });
        Tome = plugin.Place(hall, "vip:tome", Book.FormKey, here, default, persistent: true);
        Tome.VirtualMachineAdapter = Scripts.Attach("BSC_VipTome", Scripts.Of("House", Quest.FormKey), Scripts.Of("KnownMessage", told));
    }

    /// <summary>Property of the script of the quest.</summary>
    public T House<T>(string name) where T : ScriptProperty => MiniCastle.Property<T>(Quest, name);

    /// <summary>Sends a package somewhere else.</summary>
    public void Lead(Package package, FormKey place) =>
        package.Data.Values.OfType<PackageDataLocation>().Select(d => d.Location.Target).OfType<LocationTarget>().Single().Link.SetTo(place);

    (Spell, MagicEffect) AddSending(FormKey key, FormKey effectKey, string script, SpellType type, TargetType target)
    {
        var effect = plugin.Add(new MagicEffect(effectKey, Release)
        {
            EditorID = script + "Effect", Archetype = new MagicEffectArchetype(MagicEffectArchetype.TypeEnum.Script), CastType = CastType.FireAndForget, TargetType = target,
            CastingSoundLevel = SoundLevel.Silent, Flags = MagicEffect.Flag.Painless, VirtualMachineAdapter = Scripts.Attach(script, Scripts.Of("House", Quest.FormKey)),
        });
        var spell = plugin.Add(new Spell(key, Release)
        {
            EditorID = script + "Spell", Name = script, Type = type, CastType = CastType.FireAndForget, TargetType = target, Flags = SpellDataFlag.ManualCostCalc | SpellDataFlag.NoAbsorbOrReflect,
        });
        spell.EquipmentType.SetTo(hand);
        var lasting = new Effect { Data = new EffectData { Duration = 1 } };
        lasting.BaseEffect.SetTo(effect);
        spell.Effects.Add(lasting);
        return (spell, effect);
    }

    FormKey AddOwner(int bed, Package night, Faction faction)
    {
        var alias = new QuestAlias { ID = (uint)bed, Name = $"Vip0{bed + 1}", Flags = QuestAlias.Flag.Optional | QuestAlias.Flag.StoresText };
        alias.Factions.Add(faction);
        alias.PackageData.Add(night);
        alias.PackageData.Add(Stay);
        Quest.Aliases.Add(alias);
        Scripts.AttachToAlias(Quest, alias.ID, "BSC_VipGuest");
        return night.FormKey;
    }

    FormKey AddPlaque(int bed)
    {
        var activator = plugin.Activator("vip:plaque" + bed, "BSC_VipPlaque" + (bed + 1), "Free", "Read", "thing.nif", PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1));
        var placed = plugin.Place(hall, "ref:vip:plaque" + bed, activator, here, default, persistent: true);
        placed.VirtualMachineAdapter = Scripts.Attach("BSC_VipPlaque", Scripts.Of("House", Quest.FormKey), Scripts.Of("Bed", bed),
            Scripts.Of("Menu", plugin.MessageAbout(Quest.FormKey, $"Vip0{bed + 1}", "BSC_MenuVip" + (bed + 1), $"The bed of <Alias=Vip0{bed + 1}>.", "Bed", "Send for them", "End their stay", "Leave")));
        plugin.Fix(hall, placed, "vip:spot:plaque" + bed);
        Plaque ??= placed;
        return placed.FormKey;
    }

    PlacedObject AddSection(Cell office)
    {
        var shown = plugin.PlaceHidden(office, here, "marker:Vip", "BSC_VipShown", true);
        var section = plugin.PlaceHidden(office, here, "ref:Vip", "BSC_SectionVipRef");
        section.VirtualMachineAdapter = Scripts.Attach("BSC_VipSection", plugin.Priced("SectionVip", "VIP Quarters", 100, "Dig it?", "Build it", "Not now")
            .Append(Scripts.Of("Shown", shown.FormKey)).Append(Scripts.Of("House", Quest.FormKey)).ToArray());
        var boards = plugin.Place(office, "ref:vip:boards", plugin.Activator("vip:boards", "BSC_VipBoards", "Boards", "Build", "thing.nif", PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1)), here, default);
        boards.EnableParent = PluginBuilder.Follow(shown.FormKey, opposite: true);
        boards.VirtualMachineAdapter = Scripts.Attach("BSC_WorksOffer", Scripts.Of("Purchase", section.FormKey));
        return section;
    }
}
