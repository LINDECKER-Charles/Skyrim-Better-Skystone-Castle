namespace CastleAudit;

/// <summary>Every check, on plugins that are read and never changed. What they expect is written here a second time on purpose:
/// the checks share nothing with the code that writes the plugins.</summary>
static class Audit
{
    /// <param name="sorted">Items by EditorID, and the container the sorting chest must send them to.</param>
    /// <param name="themes">What the decoration themes must be; the game's, with nothing pending, when not given.</param>
    /// <param name="losses">What the quests take back; the game's, when not given.</param>
    /// <param name="published">What the published versions let the player store; not compared, when not given.</param>
    /// <param name="places">Where they had what a save can keep in place; not compared, when not given.</param>
    /// <param name="draft">The plugins are a draft of the works, which tools/supports.ps1 has not followed yet.</param>
    public static Report Run(PluginSet plugins, IReadOnlyList<(string Item, string Bin)> sorted, ThemeRules themes = null, bool draft = false, IReadOnlyList<ReplicaChecks.Loss> losses = null, Published published = null, Places places = null)
    {
        themes = (themes ?? ThemeRules.Game) with { Draft = draft };
        var report = new Report();
        report.Note($"{plugins.Ours.Count} plugins of ours, {plugins.Masters.Count} masters");
        Check("records", (p, r) => RecordChecks.Run(p, draft, r));
        Check("scripts", ScriptChecks.Run);
        Check("menus", MenuChecks.Run);
        Check("configuration menu", ConfigMenuChecks.Run);
        Check("collections", CollectionChecks.Run);
        Check("hints of the empty places", HintChecks.Run);
        Check("glass", GlassChecks.Run);
        Check("unique items", UniqueChecks.Run);
        Check("sections of the Deep Armory", SectionChecks.Run);
        Check("registers of the sections", SectionRegisterChecks.Run);
        Check("registers of a whole room", MasterRegisterChecks.Run);
        Check("registers on their lectern", RegisterChecks.Run);
        Check("books", (set, report) => BookChecks.Run(set, report, themes.DeliveredBooks));
        Check("replicas", (p, r) => ReplicaChecks.Run(p, losses ?? ReplicaChecks.Game, r));
        Check("pedestals", (p, r) => SupportChecks.Run(p, draft, r));
        Check("sorting", (p, r) => SortingChecks.Run(p, sorted, r));
        Check("show of the sorting", SortShowChecks.Run);
        Check("shelves of the study", StudyShelfChecks.Run);
        Check("purchases", PurchaseChecks.Run);
        Check("prices", PriceChecks.Run);
        Check("loading sign", ProgressChecks.Run);
        Check("move into the new Deep Armory", ArmoryMoveChecks.Run);
        Check("move around the shaft", ShaftMoveChecks.Run);
        Check("move into the rebuilt crafting wing", WingMoveChecks.Run);
        Check("move into the gallery", HallMoveChecks.Run);
        Check("decoration themes", (p, r) => ThemeChecks.Run(p, themes, r));
        Check("FormID blocks", (p, r) => BlockChecks.Run(p, themes, r));
        Check("retired FormIDs", (p, r) => RetiredChecks.Run(p, themes.Retired, draft, r));
        Check("household", HouseholdChecks.Run);
        Check("rooms of the hall", HallRoomsChecks.Run);
        Check("visits to the gallery", VisitChecks.Run);
        Check("gatherings", GatheringChecks.Run);
        Check("VIP Quarters", VipChecks.Run);
        Check("Terraced Gardens", (p, r) => GardenChecks.Run(p, draft, r));
        Check("locks", LockChecks.Run);
        Check("boxes", BoxChecks.Run);
        Check("furniture that shares a container", SharedShelfChecks.Run);
        Check("room markers", ZoneChecks.Run);
        Check("displays", DisplayChecks.Run);
        Check("fixtures", FixtureChecks.Run);
        if (published != null) Check("things of the player since the published versions", (p, r) => HoldingChecks.Run(p, published, r, draft));
        if (places != null) Check("places since the published versions", (p, r) => PlaceChecks.Run(p, places, r));
        Check("counters", CounterChecks.Run);
        Check("outside", ExteriorChecks.Run);
        Check("water", WaterChecks.Run);
        Check("vendors", VendorChecks.Run);
        Check("Skyshard Arcanaeum", ArcanaeumChecks.Run);
        Check("Skyshard map", SkyMapChecks.Run);
        Check("baths", BathChecks.Run);
        Check("cells of the patches", PatchCellChecks.Run);
        Check("journeys of the arcanaeum", SkyTravelChecks.Run);
        return report;

        // A plugin broken enough to stop a check must not hide what the next ones find.
        void Check(string name, Action<PluginSet, Report> check)
        {
            try { check(plugins, report); }
            catch (Exception stop) when (stop is KeyNotFoundException or InvalidOperationException or InvalidCastException or NullReferenceException or ArgumentException)
            {
                report.Problem($"the check of the {name} stopped: {stop.Message}");
            }
        }
    }
}

/// <summary>What the checks found.</summary>
sealed class Report
{
    readonly List<string> problems = new();
    readonly List<string> notes = new();

    public IReadOnlyList<string> Problems => problems;
    public IReadOnlyList<string> Notes => notes;

    public void Problem(string text) => problems.Add(text);
    public void Note(string text) => notes.Add(text);
}
