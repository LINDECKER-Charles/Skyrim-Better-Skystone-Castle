using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Installing this build over a published version loses nothing of the player's. A save finds by its FormID whatever he put something in, keeps a persistent
/// reference where it was, and keeps the properties of a script as they were: a published holder, and what the scripts remember, stay what they are, for ever. A room may
/// still be made anew: a script takes the content out first, and <see cref="Published.Exception"/> says which one and which test proves it.</summary>
static class HoldingChecks
{
    const string Script = "BSC_CollectionVault";

    /// <summary>The rules that a script may make good. Nothing excuses the others: no script opens a holder that is gone.</summary>
    public const string Hidden = "hidden", Follows = "follows", Moved = "moved", OutOfReach = "out of reach", Unlisted = "unlisted", Named = "named", Floor = "floor";

    public static readonly IReadOnlySet<string> Excused = new HashSet<string> { Hidden, Follows, Moved, OutOfReach, Unlisted, Named, Floor };

    /// <summary>Scripts that bring a reference to the marker that it is linked to, as it loads.</summary>
    static readonly string[] ComeBack = ["BSC_Fixture", "BSC_LibraryChest", Script, "MannequinActivatorSCRIPT"];

    /// Units: what BSC_Fixture and the chests let pass.
    const float Near = 1;

    /// <param name="draft">The works were just written, and tools/navmesh.ps1 lays the floors after this: whether he still gets to a place is only judged once they are there.</param>
    public static void Run(PluginSet plugins, Published published, Report report, bool draft = false)
    {
        if (published.Versions.Count == 0) return;
        var now = HoldingsReader.Read(plugins, out var reach);
        var excuses = new Excuses(plugins, published, report);
        // A save may hold what the castle's own containers and stands had before this mod touched them.
        var castle = HoldingsReader.OfCastle(plugins);
        var told = new HashSet<string>();
        int unjudged = 0;
        foreach (var (version, before) in published.Versions)
        {
            var ours = before.Holders.Keys.Select(PluginOf).ToHashSet();
            if (ours.Except(plugins.Ours.Select(m => m.ModKey.FileName.String)).Where(p => p != plugins.Castle.ModKey.FileName.String).ToList() is { Count: > 0 } missing)
                Tell("", $"{string.Join(", ", missing)}: gone with everything that it held");
            CheckHolders(before.Holders.Concat(castle.Where(c => !before.Holders.ContainsKey(c.Key))));
            CheckChests(before.Chests);
            CheckScripts(before.Scripts);
            foreach (var (thing, type) in before.Things)
                if (!now.Things.TryGetValue(thing, out var is_)) Tell(thing, $"{type} {thing} is gone: the game takes it out of every bag, every chest and every script");
                else if (is_ != type) Tell(thing, $"{thing} was a {type} and is a {is_}: what a save holds under this number is no longer the same thing");
            foreach (var (quest, aliases) in before.Aliases)
                foreach (int alias in aliases.Except(now.Aliases.GetValueOrDefault(quest) ?? [])) Tell(quest, $"{quest} lost its alias {alias}: a running quest keeps who filled it by that number");
            CheckRooms(before.Rooms);

            void Tell(string what, string text, string rule = null)
            {
                if (rule != null && excuses.Covers(rule, what, before)) return;
                if (draft && (rule is OutOfReach or Floor))
                {
                    unjudged++;
                    return;
                }
                if (told.Add(text)) report.Problem($"since {version}: {text}");
            }

            void CheckHolders(IEnumerable<KeyValuePair<string, Holdings.Holder>> holders)
            {
                foreach (var (key, was) in holders)
                {
                    string name = $"{was.Kind} {key}";
                    if (!now.Holders.TryGetValue(key, out var holder))
                    {
                        // A castle's own container that this build leaves alone again is as the castle has it.
                        if (PluginOf(key) != plugins.Castle.ModKey.FileName.String || IsDeletedByUs(key)) Tell(key, $"{name} is gone, with what the player put in it");
                        continue;
                    }
                    if (holder.Base != was.Base) Tell(key, $"{name} was {was.Base} and is {holder.Base}: the game compares what a save holds with the content of its base");
                    if (holder.Cell != was.Cell) Tell(key, $"{name} went from the cell {was.Cell} to {holder.Cell}: a save keeps it in the first one");
                    if (was.Stays && !holder.Stays) Tell(key, $"{name} is no longer persistent: the scripts that name it lose it when its cell is not loaded");
                    if (holder.Empties && !was.Empties) Tell(key, $"{name} respawns: the game would empty it");
                    if (!(was.Holds ?? []).SequenceEqual(holder.Holds ?? [])) Tell(key, $"{name}: its base holds something else than before ({string.Join(", ", was.Holds ?? [])}): a save only keeps the difference");
                    if (holder.Hidden && !was.Hidden) Tell(key, $"{name} starts out of sight: what the player put in it stays there", Hidden);
                    if (holder.Follows != was.Follows) Tell(key, $"{name} followed {was.Follows ?? "nothing"} and follows {holder.Follows ?? "nothing"}: a save knows the state of the first one only", Follows);
                    // Without a mesh before, only one that now leaves it aside says something.
                    if ((was.Within == true && holder.Within != true || was.Within == null && holder.Within == false) && !holder.Hidden) Tell(key, $"{name} is out of reach at {Text(holder.At)}: nobody walks near it any more", OutOfReach);
                    if (was.Stays && Apart(was.At, holder.At) > Near && !ComesBack(key, holder)) Tell(key, $"{name} moved from {Text(was.At)} to {Text(holder.At)}, and nothing brings the one of a save there", Moved);
                }
            }

            void CheckChests(IReadOnlyDictionary<string, string[]> chests)
            {
                var elsewhere = now.Chests.SelectMany(c => c.Value.Select(r => (Record: r, Chest: c.Key))).ToLookup(p => p.Record, p => p.Chest);
                foreach (var (chest, records) in chests)
                    foreach (var record in records.Except(now.Chests.GetValueOrDefault(chest) ?? []))
                        Tell(chest + " " + record, $"{chest} no longer knows {record}, which it may hold: neither shown nor counted" + (elsewhere[record].FirstOrDefault() is { } other ? $", while {other} waits for it" : ""), Unlisted);
            }

            void CheckScripts(IReadOnlyDictionary<string, SortedDictionary<string, string[]>> scripts)
            {
                foreach (var (instance, properties) in scripts)
                {
                    if (!now.Scripts.TryGetValue(instance, out var kept))
                    {
                        Tell(instance, $"{instance}: the record or its script is gone, with all that it remembered");
                        continue;
                    }
                    // What its script no longer declares, the game drops from the save.
                    string script = instance[(instance.LastIndexOf(' ') + 1)..];
                    var declared = plugins.Sources.PropertiesOf(script);
                    foreach (var (property, named) in properties.Where(p => declared.ContainsKey(p.Key)))
                    {
                        foreach (var record in named.Distinct().Where(r => OfOurs(r) && !Exists(r))) Tell(instance, $"{instance}: a save keeps {property}, which names {record}, and that record is gone");
                        if (!named.SequenceEqual(kept.GetValueOrDefault(property) ?? []))
                            Tell(instance + " " + property, $"{instance}: {property} changed from {Shorten(named)} to {Shorten(kept.GetValueOrDefault(property) ?? [])}: a save keeps the first", Named);
                    }
                }
            }

            void CheckRooms(IReadOnlyDictionary<string, Holdings.Room> rooms)
            {
                foreach (var (cell, was) in rooms)
                {
                    if (!now.Rooms.TryGetValue(cell, out var room))
                    {
                        Tell(cell, $"the cell {was.Name} is gone, with what lay there");
                        continue;
                    }
                    if (room.Resets && !was.Resets) Tell(cell, $"{was.Name} resets: the game would take away what the player laid there");
                    if (room.Ways == 0 && was.Ways > 0) Tell(cell, $"no door leads to {was.Name} any more");
                    var key = FormKey.Factory(cell);
                    var lost = was.Floor.Chunk(3).Where(p => reach(key, new Vector3(p[0] * HoldingsReader.Square, p[1] * HoldingsReader.Square, p[2])) != true).ToList();
                    if (lost.Count > 0) Tell(cell, $"{was.Name}: what the player laid down is out of reach on {lost.Count} of {was.Floor.Length / 3} squares of its former floor, as at {Text([lost[0][0] * HoldingsReader.Square, lost[0][1] * HoldingsReader.Square, lost[0][2]])}", Floor);
                }
            }
        }
        excuses.CheckUsed();
        if (unjudged > 0) report.Note($"{unjudged} place(s) and floor(s) wait for the navigation meshes: whether he still gets there is judged after tools/navmesh.ps1");
        report.Note($"{published.Versions.Count} published version(s) compared: {published.Versions.Values.Last().Holders.Count} holders, {published.Exceptions.Count} exception(s); "
            + $"{now.Holders.Values.Count(h => h.Within == null && !h.Hidden)} holders in sight stand where no mesh says that people walk: nothing here tells whether he still reaches those");

        bool ComesBack(string key, Holdings.Holder holder)
        {
            if (plugins.Links.TryResolve<IPlacedGetter>(FormKey.Factory(key), out var piece) is false) return false;
            var link = piece switch { IPlacedObjectGetter o => o.LinkedReferences, IPlacedNpcGetter n => n.LinkedReferences, _ => [] };
            if (link.FirstOrDefault(l => l.KeywordOrReference.IsNull) is not { } to || !plugins.Links.TryResolve<IPlacedObjectGetter>(to.Reference.FormKey, out var spot)) return false;
            if (Apart([spot.Placement.Position.X, spot.Placement.Position.Y, spot.Placement.Position.Z], holder.At) > Near) return false;
            return holder.Kind == "MannequinActivatorSCRIPT" || (piece as IPlacedObjectGetter)?.VirtualMachineAdapter?.Scripts.Any(s => ComeBack.Any(b => plugins.Sources.Extends(s.Name, b))) == true;
        }

        bool IsDeletedByUs(string key) => plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).SelectMany(c => c.Persistent.Concat(c.Temporary)).Any(p => p.IsDeleted && p.FormKey.ToString() == key);

        bool Exists(string record) => plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(FormKey.Factory(record), out var found) && !found.IsDeleted;

        static bool OfOurs(string record) => PluginSet.IsOurs(ModKey.FromFileName(PluginOf(record)));
    }

    static string PluginOf(string record) => record[(record.IndexOf(':') + 1)..];

    static float Apart(float[] one, float[] other) => Vector3.Distance(new(one), new(other));

    static string Text(float[] at) => $"({at[0]:0}, {at[1]:0}, {at[2]:0})";

    static string Shorten(string[] records) => records.Length switch { 0 => "nothing", 1 => records[0], _ => $"{records.Length} records" };

    /// <summary>The exceptions, each one checked before it is used.</summary>
    sealed class Excuses
    {
        readonly PluginSet plugins;
        readonly Report report;
        readonly List<(Published.Exception Excuse, HashSet<string> Holders)> valid = new();
        readonly HashSet<Published.Exception> used = new();

        public Excuses(PluginSet plugins, Published published, Report report)
        {
            (this.plugins, this.report) = (plugins, report);
            foreach (var excuse in published.Exceptions)
            {
                string name = $"exception \"{excuse.Rule}\" of {excuse.Script}";
                if (!Excused.Contains(excuse.Rule)) { report.Problem($"{name}: nothing excuses that rule"); continue; }
                if (!plugins.Sources.Knows(excuse.Script)) { report.Problem($"{name}: no such script"); continue; }
                if (string.IsNullOrWhiteSpace(excuse.Test) || string.IsNullOrWhiteSpace(excuse.Why)) { report.Problem($"{name}: it names no test, or does not say why"); continue; }
                if (!FormKey.TryFactory(excuse.Carrier, out var key) || !plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(key, out var found)
                    || (found as IHaveVirtualMachineAdapterGetter)?.VirtualMachineAdapter?.Scripts.FirstOrDefault(s => s.Name == excuse.Script) is not { } script)
                {
                    report.Problem($"{name}: {excuse.Carrier} does not carry that script");
                    continue;
                }
                var holders = (excuse.What ?? []).ToHashSet();
                if (excuse.List != null)
                {
                    var list = plugins.Ours.SelectMany(m => m.FormLists).FirstOrDefault(l => l.EditorID == excuse.List);
                    if (list == null || !script.Properties.OfType<IScriptObjectPropertyGetter>().Any(p => p.Object.FormKey == list.FormKey)) { report.Problem($"{name}: the script is not given the list {excuse.List}"); continue; }
                    holders.UnionWith(list.Items.Select(i => i.FormKey.ToString()));
                }
                valid.Add((excuse, holders));
            }
        }

        public bool Covers(string rule, string what, Holdings before)
        {
            foreach (var (excuse, holders) in valid.Where(v => v.Excuse.Rule == rule && v.Holders.Contains(what)))
            {
                used.Add(excuse);
                // The script remembers in the save that it is done: it would not go again.
                if (excuse.Again == null && before.Scripts.ContainsKey($"{excuse.Carrier} {excuse.Script}")) continue;
                return true;
            }
            return false;
        }

        public void CheckUsed()
        {
            foreach (var (excuse, _) in valid.Where(v => !used.Contains(v.Excuse))) report.Problem($"exception \"{excuse.Rule}\" of {excuse.Script}: it excuses nothing");
        }
    }
}
