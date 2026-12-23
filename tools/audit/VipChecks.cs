using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The VIP Quarters: each bed has its owner, its plate and its night, and whoever has one is sent there and nowhere else.</summary>
sealed class VipChecks
{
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

        // The configuration menu takes the owners by their rank among the aliases, all at once.
        if (!checks.quest.Aliases.Take(spots.Count).Select(a => (int)a.ID).SequenceEqual(Enumerable.Range(0, spots.Count)))
            report.Problem("the beds of the VIP Quarters are not the first aliases of their quest, in order: the menu would give them the owners of others");

        // The alias after the ones of the beds: the follower that a message is about.
        if (checks.AliasOf(spots.Count) is not { } chosen) report.Problem("the VIP Quarters have no alias for the one they talk about");
        else foreach (var property in new[] { "SentMessage", "LaterMessage" }) checks.CheckText(checks.house.One(property), chosen);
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

    void CheckSale()
    {
        var sections = PurchaseChecks.QuestScript(plugins).Many("Sections").Select(plugins.OnlyScript).Where(s => s.Name == "BSC_VipSection").ToList();
        if (sections.Count != 1 || sections[0].One("House") != quest.FormKey) report.Problem("no section opens the VIP Quarters");
    }
}
