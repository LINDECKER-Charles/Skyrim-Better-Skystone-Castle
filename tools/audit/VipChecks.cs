using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The VIP Quarters: each bed has its owner, its plate and its night, and whoever has one is sent there and nowhere else.</summary>
sealed class VipChecks
{
    /// The one that BSC_VipQuarters teaches.
    const uint AimedSpell = 0x0F0300;

    readonly PluginSet plugins;
    readonly Report report;
    readonly IQuestGetter quest;
    readonly IScriptEntryGetter house;
    readonly IReadOnlySet<FormKey> room;

    VipChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
        quest = (IQuestGetter)plugins.Records[PurchaseChecks.QuestScript(plugins).One("Vips")];
        house = quest.Script("BSC_VipQuarters");
        room = ((ICellGetter)plugins.Records[house.One("Room")]).Persistent.Select(p => p.FormKey).ToHashSet();
    }

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new VipChecks(plugins, report);
        var spots = checks.house.Many("Spots");
        var plaques = checks.house.Many("Plaques");
        var nights = checks.house.Many("Nights");
        if (plaques.Count != spots.Count || nights.Count != spots.Count) report.Problem("the plates or the nights of the VIP Quarters do not line up with the beds");
        else for (int bed = 0; bed < spots.Count; bed++) checks.CheckBed(bed, spots[bed], plaques[bed], nights[bed]);
        // The saves of the first builds have them all turned towards the wall.
        foreach (var (plaque, bed) in plaques.Select((p, bed) => (p, bed + 1)))
            if (plugins.Links.TryResolve<IPlacedObjectGetter>(plaque, out var plate) && WayBack.Of(plugins, plate, turned: true) == null) report.Problem($"the plate of bed {bed} stays where a save has it");

        // The configuration menu takes the owners by their rank among the aliases, all at once.
        if (!checks.quest.Aliases.Take(spots.Count).Select(a => (int)a.ID).SequenceEqual(Enumerable.Range(0, spots.Count)))
            report.Problem("the beds of the VIP Quarters are not the first aliases of their quest, in order: the menu would give them the owners of others");

        // The alias after the ones of the beds: the follower that a message is about.
        if (checks.AliasOf(spots.Count) is not { } chosen) report.Problem("the VIP Quarters have no alias for the one they talk about");
        else foreach (var message in plugins.Sources.LookedUpIn("BSC_VipQuarters", "FindAnswer").Select(id => new FormKey(plugins.Main.ModKey, id)).Prepend(checks.house.One("SentMessage"))) checks.CheckText(message, chosen);
        checks.CheckHold(spots.Count);
        checks.CheckTome();
        checks.CheckPower();
        checks.CheckAimedSpell();
        checks.CheckSale();
        report.Note($"{spots.Count} beds for the followers");
    }

    IQuestAliasGetter AliasOf(int bed) => quest.Aliases.SingleOrDefault(a => a.ID == bed);

    void CheckBed(int bed, FormKey spot, FormKey plaque, FormKey night)
    {
        string name = $"bed {bed + 1} of the VIP Quarters";
        if (AliasOf(bed) is not { } owner)
        {
            report.Problem($"{name} has no alias for its owner");
            return;
        }
        CheckOwner(owner, bed, name);
        CheckDay(owner, night, name);
        if (!room.Contains(spot) || !room.Contains(plaque)) report.Problem($"{name} leads out of the room");

        var plate = plugins.OnlyScript(plaque);
        if ((int)plate.Number("Bed") != bed) report.Problem($"{name} has the plate of another bed");
        CheckText(plate.One("Menu"), owner);
        if (((IMessageGetter)plugins.Records[plate.One("Menu")]).MenuButtons.Count != 3) report.Problem($"{name}: its menu does not have 3 buttons");
    }

    /// Nobody has the bed until the script fills the alias, and the quest starts all the same.
    void CheckOwner(IQuestAliasGetter owner, int bed, string name)
    {
        if (owner.Flags?.HasFlag(QuestAlias.Flag.Optional) != true) report.Problem($"{name} would keep the quest from starting");
        if (!owner.ForcedReference.IsNull) report.Problem($"{name} is taken from the start");
        if (quest.VirtualMachineAdapter.Aliases.SingleOrDefault(a => a.Property.Alias == bed)?.Scripts.Any(s => s.Name == "BSC_VipGuest") != true) report.Problem($"{name}: nothing brings its owner there");
    }

    /// Their own bed at night, the room the rest of the time, and neither of them on the road with the player.
    void CheckDay(IQuestAliasGetter owner, FormKey night, string name)
    {
        var day = owner.PackageData.Select(p => p.FormKey).ToList();
        if (day.Count != 2 || day[0] != night || day[1] != house.One("Stay"))
        {
            report.Problem($"{name}: its owner does not sleep there, then stay in the room");
            return;
        }
        var packages = day.Select(p => (IPackageGetter)plugins.Records[p]).ToList();
        if (packages[1].ScheduleHour >= 0) report.Problem($"{name}: its owner has nothing to do at some hours");
        if (packages.Any(p => p.Conditions.All(c => c.Data is not IGetPlayerTeammateConditionDataGetter))) report.Problem($"{name}: its owner would leave the player on the road");
        if (packages.SelectMany(HouseholdChecks.Places).Any(p => !room.Contains(p))) report.Problem($"{name}: its owner is sent out of the room");

        var beds = HouseholdChecks.Places(packages[0]).Select(p => plugins.Records.GetValueOrDefault(p)).OfType<IPlacedObjectGetter>().ToList();
        if (beds.Any(b => !owner.Factions.Select(f => f.FormKey).Contains(b.Owner.FormKey))) report.Problem($"{name} belongs to someone else: its owner would not sleep there");
    }

    /// The game only knows the alias of a text when its message belongs to the quest and the alias keeps its name.
    void CheckText(FormKey key, IQuestAliasGetter alias)
    {
        var message = (IMessageGetter)plugins.Records[key];
        if (message.Quest.FormKey != quest.FormKey || message.Description.String?.Contains($"<Alias={alias.Name}>") != true || alias.Flags?.HasFlag(QuestAlias.Flag.StoresText) != true)
            report.Problem($"{message} cannot name {alias.Name}");
    }

    /// Whoever another mod calls back is held by a quest that no follower system outranks, for as long as they wait for the player: nothing else lets them leave with him again.
    void CheckHold(int beds)
    {
        const string name = "the hold of the VIP Quarters";
        const int HighestFramework = 99;
        if (plugins.Sources.LookedUpIn("BSC_VipQuarters", "Keeper") is not [var id] || Told<IQuestGetter>(id) is not { } hold)
        {
            report.Problem($"{name} is not where BSC_VipQuarters looks for it");
            return;
        }
        if (hold.Priority <= HighestFramework) report.Problem($"{name} has the priority {hold.Priority}: Nether's Follower Framework goes up to {HighestFramework}");
        if (!hold.Aliases.Select(a => (int)a.ID).SequenceEqual(Enumerable.Range(0, beds))) report.Problem($"{name} does not have one alias per bed, in order");
        var held = plugins.Sources.LookedUpIn("BSC_VipQuarters", "LivesHere") is [var known] ? Told<IPackageGetter>(known) : null;
        foreach (var alias in hold.Aliases)
        {
            if (alias.Flags?.HasFlag(QuestAlias.Flag.Optional) != true || !alias.ForcedReference.IsNull) report.Problem($"{name}: {alias.Name} would keep the quest from starting, or is taken from the start");
            if (held == null || alias.PackageData.Count != 1 || alias.PackageData[0].FormKey != held.FormKey) report.Problem($"{name}: {alias.Name} does not have the package that BSC_VipQuarters looks for");
        }
        if (held == null) return;
        if (held.Conditions.All(c => c.Data is not IGetPlayerTeammateConditionDataGetter)) report.Problem($"{name} would keep someone who is on the road with the player");
        if (held.Conditions.All(c => c.Data is not IGetActorValueConditionDataGetter { ActorValue: ActorValue.WaitingForPlayer })) report.Problem($"{name} would keep someone who was told to follow");
        if (HouseholdChecks.Places(held).Any(p => !room.Contains(p))) report.Problem($"{name} sends them out of the room");
    }

    /// The spell in a book: within reach of whoever comes in, never in a bag, and nothing for a merchant or a sorting cart to know.
    void CheckTome()
    {
        const string name = "the tome of the VIP Quarters";
        var tomes = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(r => r.Script("BSC_VipTome") != null).ToList();
        if (tomes.Count != 1)
        {
            report.Problem($"{tomes.Count} tomes in the VIP Quarters, not one");
            return;
        }
        if (!room.Contains(tomes[0].FormKey)) report.Problem($"{name} is out of the room");
        if (tomes[0].Script("BSC_VipTome").One("House") != quest.FormKey) report.Problem($"{name} teaches nothing");
        if (plugins.Records.GetValueOrDefault(tomes[0].Base.FormKey) is not IBookGetter book || (book.Teaches as IBookSpellGetter)?.Spell.FormKey != new FormKey(plugins.Main.ModKey, AimedSpell))
        {
            report.Problem($"{name} is no book of the aimed spell");
            return;
        }
        if (!book.Flags.HasFlag(Book.Flag.CantBeTaken)) report.Problem($"{name} can be taken");
        if (book.Keywords is { Count: > 0 }) report.Problem($"{name} has keywords: it would be sold or sorted");
    }

    /// The one for whoever stands in front of the player: its script looks for them, so it stays on the player.
    void CheckPower()
    {
        const string name = "the power of the VIP Quarters";
        if (CheckSending(name, plugins.Records.GetValueOrDefault(house.One("Sending")) as ISpellGetter, SpellType.LesserPower, TargetType.Self, "BSC_VipSending") is not { } effect) return;
        CheckKindness(name, effect);
    }

    /// The one that sends whoever it hits. What is wrong with its delivery shows nowhere: the spell leaves the hand, and nothing happens.
    void CheckAimedSpell()
    {
        const string name = "the aimed spell of the VIP Quarters";
        var spell = Told<ISpellGetter>(AimedSpell);
        if (CheckSending(name, spell, SpellType.Spell, TargetType.Aimed, "BSC_VipAiming") is not { } effect) return;
        CheckKindness(name, effect);
        if (plugins.Records.GetValueOrDefault(effect.Projectile.FormKey) is not IProjectileGetter projectile) report.Problem($"{name} has no projectile of this mod: it would reach nobody, or be heard");
        else if (projectile.SoundLevel != (uint)SoundLevel.Silent || effect.CastingSoundLevel != SoundLevel.Silent) report.Problem($"{name} makes a noise that gives the player away");
        if (spell.EquipmentType.IsNull) report.Problem($"{name} fits in no hand");
        if (spell.BaseCost != 0 || !spell.Flags.HasFlag(SpellDataFlag.ManualCostCalc)) report.Problem($"{name} costs magicka");
        if (!spell.Flags.HasFlag(SpellDataFlag.NoAbsorbOrReflect)) report.Problem($"{name} can be absorbed by the companion it is meant for");
        if (effect.Conditions.Count + spell.Effects[0].Conditions.Count > 0) report.Problem($"{name} has conditions: nobody would be told why it does nothing");
        if (spell.Name?.String == ((ISpellGetter)plugins.Records[house.One("Sending")]).Name?.String) report.Problem($"{name} has the name of the power");

        // Why someone is left alone.
        foreach (uint id in plugins.Sources.LookedUpIn("BSC_VipQuarters", "FindReason"))
            if (Told<IMessageGetter>(id) == null) report.Problem($"{name} has nothing to say with {id:X6}");
            else if (AliasOf(house.Many("Spots").Count) is { } chosen) CheckText(new FormKey(plugins.Main.ModKey, id), chosen);
    }

    /// <returns>Its only effect; null when it does not have one that works.</returns>
    IMagicEffectGetter CheckSending(string name, ISpellGetter spell, SpellType type, TargetType target, string script)
    {
        if (spell == null || spell.Effects.Count != 1 || plugins.Records.GetValueOrDefault(spell.Effects[0].BaseEffect.FormKey) is not IMagicEffectGetter effect)
        {
            report.Problem($"{name} is not there, or does not have one effect");
            return null;
        }
        // The game wants the same delivery on both.
        if (spell.Type != type || spell.TargetType != target || effect.TargetType != target || spell.CastType != CastType.FireAndForget || effect.CastType != CastType.FireAndForget)
            report.Problem($"{name} is not cast the way it should be");
        if (effect.Archetype.Type != MagicEffectArchetype.TypeEnum.Script || effect.VirtualMachineAdapter?.Scripts.SingleOrDefault(s => s.Name == script)?.One("House") != quest.FormKey)
            report.Problem($"{name} does not run {script} for the VIP Quarters");
        if (spell.Effects[0].Data is not { Duration: > 0 }) report.Problem($"{name} ends before its script answers");
        return effect;
    }

    void CheckKindness(string name, IMagicEffectGetter effect)
    {
        const MagicEffect.Flag harm = MagicEffect.Flag.Hostile | MagicEffect.Flag.Detrimental;
        if ((effect.Flags & harm) != 0) report.Problem($"{name} is hostile");
        else if (effect.TargetType != TargetType.Self && !effect.Flags.HasFlag(MagicEffect.Flag.Painless)) report.Problem($"{name} angers whoever it hits");
    }

    T Told<T>(uint id) where T : class => plugins.Records.GetValueOrDefault(new FormKey(plugins.Main.ModKey, id)) as T;

    void CheckSale()
    {
        var sections = PurchaseChecks.QuestScript(plugins).Many("Sections").Select(plugins.OnlyScript).Where(s => s.Name == "BSC_VipSection").ToList();
        if (sections.Count != 1 || sections[0].One("House") != quest.FormKey) report.Problem("no section opens the VIP Quarters");
    }
}
