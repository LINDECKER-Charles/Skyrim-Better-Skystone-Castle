using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Our plugins with everything they depend on, as the game would load them.</summary>
sealed class PluginSet : IDisposable
{
    const string MainName = "BetterSkystoneCastle";
    const string CastleName = "SkystoneCastle";

    /// <param name="keys">The FormIDs that the works handed out; null when the audit is not given them.</param>
    public PluginSet(IReadOnlyList<ISkyrimModGetter> masters, IReadOnlyList<ISkyrimModGetter> ours, ScriptSources sources, KeyFiles keys = null)
    {
        Masters = masters;
        Ours = ours;
        Sources = sources;
        Keys = keys;
        Main = ours.SingleOrDefault(m => m.ModKey.Name == MainName) ?? throw new InvalidOperationException($"{MainName}.esp is missing");
        Castle = masters.SingleOrDefault(m => m.ModKey.Name == CastleName) ?? throw new InvalidOperationException($"{CastleName}.esp is missing");
        Links = masters.Concat(ours).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        Records = Main.EnumerateMajorRecords().ToDictionary(r => r.FormKey, r => (IMajorRecordGetter)r);
        var onShow = Main.EnumerateMajorRecords<ICellGetter>().Where(c => c.EditorID == ShowroomChecks.Cell)
            .SelectMany(c => c.Persistent.Concat(c.Temporary)).Select(p => p.FormKey).ToHashSet();
        try
        {
            Hall = HallRooms.Read(Main);
        }
        catch (InvalidOperationException)
        {
            Hall = HallRooms.None; // HallRoomsChecks tells why
        }
        Followers = Records.Values.OfType<IPlacedObjectGetter>().Where(r => r.EnableParent != null && !onShow.Contains(r.FormKey)).ToLookup(r => ParentOf(r).Value);
    }

    public IReadOnlyList<ISkyrimModGetter> Masters { get; }
    public IReadOnlyList<ISkyrimModGetter> Ours { get; }
    public ISkyrimModGetter Main { get; }
    public ISkyrimModGetter Castle { get; }
    public ScriptSources Sources { get; }

    /// <summary>The FormIDs that the works handed out, or null.</summary>
    public KeyFiles Keys { get; }
    public ILinkCache Links { get; }

    /// <summary>Records of the main plugin.</summary>
    public IReadOnlyDictionary<FormKey, IMajorRecordGetter> Records { get; }

    /// <summary>The rooms of the Collection Hall that may close.</summary>
    public HallRooms Hall { get; }

    /// <summary>The reference that shows or hides a piece, null when nothing does. For what a layer has in a room of the hall that may close, it is the layer: see <see cref="HallRooms"/>.</summary>
    public FormKey? ParentOf(IPlacedObjectGetter piece) => piece.EnableParent is { } parent ? Hall.StandsFor(parent.Reference.FormKey) : null;

    /// <summary>References of the main plugin, by <see cref="ParentOf"/>. Without those of the showroom: what a stand shows of
    /// an element is no part of the castle (<see cref="StandChecks"/>).</summary>
    public ILookup<FormKey, IPlacedObjectGetter> Followers { get; }

    /// <param name="keys">Main file of the FormIDs of the works, or null.</param>
    public static PluginSet Load(string folder, string scripts, string keys = null)
    {
        var mods = new Dictionary<ModKey, ISkyrimModGetter>();
        try
        {
            foreach (var file in Directory.GetFiles(folder).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".esm" or ".esp" or ".esl"))
            {
                var key = ModKey.FromFileName(Path.GetFileName(file));
                mods[key] = IsOurs(key) ? SkyrimMod.CreateFromBinary(file, SkyrimRelease.SkyrimSE) : SkyrimMod.CreateFromBinaryOverlay(file, SkyrimRelease.SkyrimSE);
            }
            var ordered = LoadOrder(mods);
            return new(ordered.Where(m => !IsOurs(m.ModKey)).ToList(), ordered.Where(m => IsOurs(m.ModKey)).ToList(), new ScriptSources(scripts), keys == null ? null : KeyFiles.Load(keys));
        }
        catch
        {
            Close(mods.Values);
            throw;
        }
    }

    /// <summary>Closes the masters: they are read from their files as needed.</summary>
    public void Dispose() => Close(Masters);

    static void Close(IEnumerable<ISkyrimModGetter> mods)
    {
        foreach (var file in mods.OfType<IDisposable>()) file.Dispose();
    }

    public static bool IsOurs(ModKey mod) => mod.Name.StartsWith(MainName, StringComparison.OrdinalIgnoreCase);

    /// Each plugin after its masters.
    static List<ISkyrimModGetter> LoadOrder(Dictionary<ModKey, ISkyrimModGetter> mods)
    {
        var ordered = new List<ISkyrimModGetter>();
        var seen = new HashSet<ModKey>();
        void Add(ISkyrimModGetter mod)
        {
            if (!seen.Add(mod.ModKey)) return;
            foreach (var master in mod.MasterReferences.Select(m => m.Master))
                Add(mods.TryGetValue(master, out var known) ? known : throw new InvalidOperationException($"{mod.ModKey} needs {master}, which is missing"));
            ordered.Add(mod);
        }
        foreach (var mod in mods.Values.OrderBy(m => m.ModKey.FileName.String, StringComparer.OrdinalIgnoreCase)) Add(mod);
        return ordered;
    }
}
