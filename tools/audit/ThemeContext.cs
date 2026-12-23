using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The decoration themes of the main plugin, read once for all their checks: the controller, the themes and their elements as
/// <see cref="ThemeStates"/> finds them, the copies that the key files name, and the castle's decoration as <see cref="CastleDecor"/> classifies it.</summary>
sealed class ThemeContext
{
    const int Disabled = 0x800, Deleted = 0x20;

    IReadOnlyList<Decorated> decor;
    Dictionary<FormKey, Decorated> decorByKey;
    Zones zones;
    Dictionary<FormKey, string> cells;

    public ThemeContext(PluginSet plugins, ThemeRules rules, Report report, IPlacedObjectGetter controller)
    {
        Plugins = plugins;
        Rules = rules;
        Report = report;
        Controller = controller;
        ControllerScript = controller.Script(ThemeStates.ControllerScript);
        States = ThemeStates.Read(plugins.Main);
        Members = States.Themes.SelectMany(t => t.Elements.Select(e => new Member(t, e, ((IPlacedObjectGetter)plugins.Records[e.Reference]).Script(ThemeStates.ElementScript)))).ToList();
        if (plugins.Keys != null)
        {
            Restyles = Copies(KeyFiles.Restyle);
            Relights = Copies(KeyFiles.Relight);
        }
    }

    /// <summary>An element in the list of its theme.</summary>
    public sealed record Member(ThemeStates.Theme Theme, ThemeStates.Element Element, IScriptEntryGetter Script)
    {
        public override string ToString() => $"{Theme.Key}.{Element.Key}";
    }

    /// <summary>A copy that the key files name and the plugin holds.</summary>
    /// <param name="Element">The element of the key; null when its theme lists no element of that key.</param>
    public sealed record Copy(KeyFiles.Copy Key, ThemeStates.Theme Theme, Member Element, IPlacedObjectGetter Placed);

    /// <summary>A piece of the castle's decoration: a piece that a kind tags, the plants of its pot, or a glow that hangs with a chandelier.</summary>
    public sealed record Decorated(IPlacedObjectGetter Placed, string Kind, string Zone, int Family);

    public PluginSet Plugins { get; }
    public ThemeRules Rules { get; }
    public Report Report { get; }
    public IPlacedObjectGetter Controller { get; }
    public IScriptEntryGetter ControllerScript { get; }
    public ThemeStates States { get; }

    /// <summary>Every element of every theme's list, in order.</summary>
    public IReadOnlyList<Member> Members { get; }

    /// <summary>Restyle and relight copies; empty without the key files.</summary>
    public IReadOnlyList<Copy> Restyles { get; } = [];
    public IReadOnlyList<Copy> Relights { get; } = [];

    /// <summary>The castle's decoration, and that of the rooms of this mod, as the works classify it.</summary>
    public IReadOnlyList<Decorated> Decor => decor ??= Classify();

    /// <summary>The piece of decoration a FormKey names, or null.</summary>
    public Decorated DecorOf(FormKey key) => (decorByKey ??= Decor.GroupBy(d => d.Placed.FormKey).ToDictionary(g => g.Key, g => g.First())).GetValueOrDefault(key);

    /// <summary>The zones of the castle, as the works cut its cells.</summary>
    public Zones Zones => zones ??= Layout.Zones();

    /// <summary>The zone where a reference of the main plugin stands; null outside the cells that have zones.</summary>
    public Zones.Zone ZoneOf(IPlacedObjectGetter placed)
    {
        cells ??= Plugins.Main.EnumerateMajorRecords<ICellGetter>().SelectMany(c => Placed(c).Select(p => (p.FormKey, c.EditorID)))
            .GroupBy(p => p.FormKey).ToDictionary(g => g.Key, g => g.First().EditorID);
        return cells.TryGetValue(placed.FormKey, out string cell) && cell != null && Zones.Cells.Contains(cell) && placed.Placement is { } at
            ? Zones[Zones.Of(cell, at.Position)] : null;
    }

    public bool StartsOn(FormKey key) => (Plugins.Records[key].MajorRecordFlagsRaw & Disabled) == 0;

    public static bool IsHidden(IMajorRecordGetter record) => (record.MajorRecordFlagsRaw & (Disabled | Deleted)) != 0;

    /// <summary>EditorID of a record of the main plugin, or its FormKey.</summary>
    public string Name(FormKey key) => Plugins.Records.TryGetValue(key, out var record) && !string.IsNullOrEmpty(record.EditorID) ? record.EditorID : key.ToString();

    /// <summary>Items of a FormList of the main plugin; null when the key names no FormList.</summary>
    public IReadOnlyList<FormKey> List(FormKey key) =>
        Plugins.Records.TryGetValue(key, out var record) && record is IFormListGetter list ? list.Items.Select(i => i.FormKey).ToList() : null;

    public IReadOnlyList<FormKey> ControllerList(string property) => List(ControllerScript.One(property)) ?? [];

    /// <summary>References of the main plugin whose script is <paramref name="script"/>.</summary>
    public IEnumerable<IPlacedObjectGetter> Carrying(string script) =>
        Plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(p => p.Script(script) != null);

    public ThemeStates.Theme ThemeKeyed(string key) => States.Themes.FirstOrDefault(t => t.Key == key);

    IReadOnlyList<Copy> Copies(string kind) => Plugins.Keys.Copies(kind)
        .Select(k => (Key: k, Theme: ThemeKeyed(k.Theme), Placed: Plugins.Records.TryGetValue(new FormKey(Plugins.Main.ModKey, k.Id), out var r) ? r as IPlacedObjectGetter : null))
        .Where(c => c.Theme != null && c.Placed != null)
        .Select(c => new Copy(c.Key, c.Theme, Members.FirstOrDefault(m => m.Theme == c.Theme && m.Element.Key == c.Key.Element), c.Placed)).ToList();

    /// <summary>As the works do: the castle's cells in the order of their records, with the room pieces that are decoration, then our rooms,
    /// whose own pieces only are below the works' FormIDs, and the lamps of the gallery.</summary>
    List<Decorated> Classify()
    {
        var classifier = new CastleDecor.Classifier(Plugins.Links, Zones.Of);
        var roomDecor = (Plugins.Keys?.Main ?? new Dictionary<string, uint>()).Where(p => p.Key.Split(':', 2) is [var room, var piece] && CastleDecor.IsRoomDecor(room, piece))
            .Select(p => new FormKey(Plugins.Main.ModKey, p.Value)).ToHashSet();
        var lamps = (Plugins.Keys?.Main ?? new Dictionary<string, uint>()).Where(p => p.Key.StartsWith(GalleryWriter.DecorPrefix + ":", StringComparison.Ordinal)).Select(p => p.Value).ToHashSet();
        var ownCells = Plugins.Main.EnumerateMajorRecords<ICellGetter>().ToLookup(c => c.FormKey);
        var found = new List<CastleDecor.CellDecor>();
        foreach (var cell in Plugins.Castle.EnumerateMajorRecords<ICellGetter>().Where(c => CastleDecor.Cells.Contains(c.EditorID)))
        {
            var ours = ownCells[cell.FormKey].SelectMany(Placed).Where(p => roomDecor.Contains(p.FormKey)).ToList();
            found.Add(classifier.Castle(cell.EditorID, Placed(cell).ToList(), _ => false, ours));
        }
        foreach (var hall in Rooms.All)
        {
            var cell = Plugins.Main.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == hall.Cell && c.FormKey.ModKey == Plugins.Main.ModKey);
            if (cell == null) continue;
            var pieces = Placed(cell).Where(p => p.FormKey.ModKey == Plugins.Main.ModKey).ToList();
            // Without the reference that locates the room, no plant counts as standing on its floor.
            float floor = pieces.FirstOrDefault(p => p.FormKey.ID == hall.Anchor)?.Placement is { } anchor ? anchor.Position.Z - hall.AnchorAt.Z : float.MinValue;
            found.Add(classifier.OurRoom(hall.Cell, pieces.Where(p => p.FormKey.ID < FormKeyStore.First || lamps.Contains(p.FormKey.ID)).ToList(), floor));
        }
        foreach (var cell in Plugins.Castle.EnumerateMajorRecords<ICellGetter>().Where(c => c.EditorID != null && CastleDecor.HandDecor.ContainsKey(c.EditorID)))
            found.Add(classifier.Hand(cell.EditorID, ownCells[cell.FormKey].SelectMany(Placed).Where(p => p.FormKey.ModKey == Plugins.Main.ModKey).ToList()));
        var outside = Exterior.OwnReferences(Plugins.Castle).Where(p => p.Placement != null && Zones[Zones.Of(Exterior.World, p.Placement.Position)].Themed).ToList();
        found.Add(classifier.Castle(Exterior.World, outside, _ => false));
        return found.SelectMany(c => c.Pieces.SelectMany(p => p.Held.Select(held => new Decorated(held, p.Kind.Key, p.Zone, -1)).Prepend(new Decorated(p.Placed, p.Kind.Key, p.Zone, p.Family)))
            .Concat(c.Glows.Select(g => new Decorated(g.Placed, "Glow", g.Fixture.Zone, -1)))).ToList();
    }

    static IEnumerable<IPlacedObjectGetter> Placed(ICellGetter cell) => cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>();
}
