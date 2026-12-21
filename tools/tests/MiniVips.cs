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

    public Quest Quest { get; }
    public PlacedObject Section { get; }
    public Package Stay { get; }
    public IReadOnlyList<PlacedObject> Beds { get; }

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
        var power = plugin.Add(new Spell(plugin.Key("spel:VipSending"), Release) { EditorID = "BSC_VipSendingPower", Name = "Send" });
        Quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_VipQuarters", Scripts.Of("Spots", spots), Scripts.Of("Plaques", plaques), Scripts.Of("Nights", nights), Scripts.Of("Stay", Stay.FormKey),
            Scripts.Of("Room", hall.FormKey), Scripts.Of("Sending", power.FormKey), Scripts.Of("FollowerQuest", followers), Scripts.Of("Candidates", faction.FormKey), Scripts.Of("Residents", faction.FormKey),
            Scripts.Of("SentMessage", plugin.MessageAbout(Quest.FormKey, "Chosen", "BSC_VipSent", "<Alias=Chosen> left.")),
            Scripts.Of("LaterMessage", plugin.MessageAbout(Quest.FormKey, "Chosen", "BSC_VipLater", "<Alias=Chosen> will leave.")), Scripts.Of("RefusedMessage", told)));
        Section = AddSection(office);
    }

    /// <summary>Property of the script of the quest.</summary>
    public T House<T>(string name) where T : ScriptProperty => MiniCastle.Property<T>(Quest, name);

    /// <summary>Sends a package somewhere else.</summary>
    public void Lead(Package package, FormKey place) =>
        package.Data.Values.OfType<PackageDataLocation>().Select(d => d.Location.Target).OfType<LocationTarget>().Single().Link.SetTo(place);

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
