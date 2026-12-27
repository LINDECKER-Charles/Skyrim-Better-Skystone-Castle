using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>Baths: nobody undresses where the water is gone, and what undresses the player in the bath of the castle knows where it is.</summary>
sealed class BathChecks
{
    const string Water = "BSC_BathWater", Watch = "BSC_BathWatch", Bather = "BSC_Bather", People = "BSC_BathPeople", Racks = "BSC_PoolRacks";

    /// <summary>EditorID of the global that the menu switches: 1 at the start.</summary>
    const string Switch = "BSC_BathUndress";

    /// Our box over the bath of the Dining Hall stops a little under the surface.
    const float Slack = 20;

    const int DisabledFlag = 0x800, DeletedFlag = 0x20;

    /// Side of a cell of the outside.
    const float CellSize = 4096;

    static readonly FormKey Player = FormKey.Factory("000014:Skyrim.esm");

    readonly PluginSet plugins;
    readonly Report report;
    readonly HashSet<FormKey> held;

    BathChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
        held = Held();
    }

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new BathChecks(plugins, report);
        checks.CheckTriggers();
        checks.CheckRacks();
        var bather = checks.CheckQuest();
        if (bather != null) checks.CheckWater(bather);
    }

    // ---- Who undresses people, and where

    /// The castle and other mods undress people with a box laid over a pool: draining the pool leaves the box, which nobody sees. A mod that
    /// replaces the boxes of the castle hides what we forgot of them, so the castle is checked with our plugins alone too.
    void CheckTriggers()
    {
        var others = plugins.Masters.Where(m => m == plugins.Castle || m.MasterReferences.Any(r => r.Master == plugins.Castle.ModKey)).ToList();
        CheckTriggers("with the castle alone", new[] { plugins.Castle }.Concat(plugins.Ours));
        if (others.Count > 1) CheckTriggers($"with {string.Join(", ", others.Skip(1).Select(m => m.ModKey))}", others.Concat(plugins.Ours));
    }

    void CheckTriggers(string played, IEnumerable<ISkyrimModGetter> mods)
    {
        var placed = Placed(mods);
        var pools = placed.Where(p => IsWater(p.Reference)).ToList();
        int live = 0, off = 0;
        var over = new Dictionary<IPlacedObjectGetter, List<IPlacedObjectGetter>>();
        foreach (var (trigger, place) in placed.Where(p => Undresses(p.Reference)))
        {
            if (IsGone(trigger))
            {
                off++;
                continue;
            }
            live++;
            var under = pools.Where(p => p.Place == place && !IsGone(p.Reference) && Lasts(p.Reference, trigger) && Covers(p.Reference, trigger, IsOurs(trigger) ? Slack : 0)).ToList();
            foreach (var (pool, _) in under)
            {
                if (!over.TryGetValue(pool, out var triggers)) over[pool] = triggers = [];
                triggers.Add(trigger);
            }
            if (under.Count == 0)
                report.Problem($"{trigger} undresses people at {trigger.Placement?.Position}, where there is no water ({played}): it must go with the pool");
        }
        // Each of them gives its own clothes back: with ours and another, someone gets dressed in the water, or never again.
        foreach (var (pool, triggers) in over)
            for (int i = 0; i < triggers.Count; i++)
                foreach (var other in triggers.Skip(i + 1).Where(o => (IsOurs(o) || IsOurs(triggers[i])) && !Yields(o, triggers[i]) && !Yields(triggers[i], o)))
                    report.Problem($"{triggers[i]} and {other} both undress people in {pool} ({played})");
        report.Note($"triggers that undress people, {played}: {live} over water, {off} off");
    }

    /// <summary>Every reference of these plugins, as the last one leaves it. All of the outside is one place: a persistent reference is not in the
    /// cell where it stands.</summary>
    static List<(IPlacedObjectGetter Reference, FormKey Place)> Placed(IEnumerable<ISkyrimModGetter> mods)
    {
        var last = new Dictionary<FormKey, (IPlacedObjectGetter, FormKey)>();
        foreach (var cell in mods.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()))
            foreach (var reference in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>())
                last[reference.FormKey] = (reference, cell.Flags.HasFlag(Cell.Flag.IsInteriorCell) ? cell.FormKey : FormKey.Null);
        return last.Values.ToList();
    }

    IActivatorGetter BaseOf(IPlacedObjectGetter reference) => plugins.Links.TryResolve<IActivatorGetter>(reference.Base.FormKey, out var activator) ? activator : null;

    bool IsWater(IPlacedObjectGetter reference) => BaseOf(reference)?.WaterType.IsNull == false;

    /// Our box over the bath whose own trigger is gone for good.
    static bool IsOurs(IPlacedObjectGetter trigger) => trigger.Script(Water)?.One("Undressing").IsNull == false;

    /// Our box looks this trigger up, and leaves people to it while it is there.
    bool Yields(IPlacedObjectGetter trigger, IPlacedObjectGetter other) => IsOurs(trigger) && plugins.Sources.OptionalLookups.Any(l => l.Script == Water && l.Record == other.FormKey);

    /// By its script: LA_NakedActivator of the castle, or one of Diziet's Player Home Bath Undressing. A box, not a switch that the player uses.
    bool Undresses(IPlacedObjectGetter reference) => reference.Primitive != null && (IsOurs(reference)
        || new[] { reference.VirtualMachineAdapter, BaseOf(reference)?.VirtualMachineAdapter }.Where(v => v != null).SelectMany(v => v.Scripts)
            .Any(s => s.Name.Equals("LA_NakedActivator", StringComparison.OrdinalIgnoreCase) || s.Name.StartsWith("dz_undress_", StringComparison.OrdinalIgnoreCase)));

    /// <summary>True when nothing can show a reference: it is off by itself, or follows a marker of ours that is off and that nothing holds.</summary>
    bool IsGone(IPlacedObjectGetter reference)
    {
        if ((reference.MajorRecordFlagsRaw & DeletedFlag) != 0) return true;
        if (reference.EnableParent is not { } parent) return (reference.MajorRecordFlagsRaw & DisabledFlag) != 0;
        var key = parent.Reference.FormKey;
        return !IsOpposite(parent) && plugins.Records.TryGetValue(key, out var marker) && key.ModKey == plugins.Main.ModKey
            && (marker.MajorRecordFlagsRaw & DisabledFlag) != 0 && !held.Contains(key);
    }

    static bool IsOpposite(IEnableParentGetter parent) => parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);

    /// <summary>What a script, a list or a quest of ours can switch: everything that links to it but the references that follow it.</summary>
    HashSet<FormKey> Held()
    {
        var links = new HashSet<FormKey>();
        foreach (var record in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords()))
            switch (record)
            {
                case ICellGetter or IWorldspaceGetter:
                    break;
                case IPlacedGetter:
                    if (record is IHaveVirtualMachineAdapterGetter { VirtualMachineAdapter: { } scripts }) links.UnionWith(scripts.EnumerateFormLinks().Select(l => l.FormKey));
                    break;
                default:
                    links.UnionWith(record.EnumerateFormLinks().Select(l => l.FormKey));
                    break;
            }
        return links;
    }

    /// The water is there whenever the trigger is: always, or both follow the same marker.
    static bool Lasts(IPlacedObjectGetter pool, IPlacedObjectGetter trigger) =>
        pool.EnableParent is not { } parent
        || trigger.EnableParent is { } other && other.Reference.FormKey == parent.Reference.FormKey && IsOpposite(other) == IsOpposite(parent);

    /// <summary>True when the surface of the pool lies inside the box, seen from above and from the side.</summary>
    /// <param name="slack">How far over the box the surface may be.</param>
    bool Covers(IPlacedObjectGetter pool, IPlacedObjectGetter trigger, float slack = 0)
    {
        if (pool.Placement is not { } surface || trigger.Placement is not { } at) return false;
        var bounds = BaseOf(pool).ObjectBounds;
        float scale = pool.Scale ?? 1;
        var wet = Turned(new P3Float((bounds.Second.X - bounds.First.X) * scale / 2, (bounds.Second.Y - bounds.First.Y) * scale / 2, 0), surface.Rotation.Z);
        var half = Turned(trigger.Primitive.Bounds * 0.5f, at.Rotation.Z);
        var apart = surface.Position - at.Position;
        return Math.Abs(apart.X) < wet.X + half.X && Math.Abs(apart.Y) < wet.Y + half.Y && Math.Abs(apart.Z) <= half.Z + slack;
    }

    /// Half extents of the box around a turned one.
    static P3Float Turned(P3Float half, float angle)
    {
        float cos = Math.Abs(MathF.Cos(angle)), sin = Math.Abs(MathF.Sin(angle));
        return new(half.X * cos + half.Y * sin, half.X * sin + half.Y * cos, half.Z);
    }

    // ---- What stood in a bath that was dry

    /// <summary>The script takes each rack of a save to its marker: the one of a new game stands there already. <see cref="PlaceChecks"/> and <see cref="HoldingChecks"/> count on it.</summary>
    void CheckRacks()
    {
        foreach (var carrier in Placed([plugins.Main]).Select(p => p.Reference).Where(r => r.Script(Racks) != null))
        {
            var script = carrier.Script(Racks);
            var (supports, racks, spots) = (script.Many("Supports"), script.Many("Racks"), script.Many("Spots"));
            if (supports.Count != racks.Count || racks.Count != spots.Count)
            {
                report.Problem($"{carrier}: {supports.Count} supports, {racks.Count} racks and {spots.Count} places, which should be as many");
                continue;
            }
            for (int i = 0; i < spots.Count; i++)
                foreach (var piece in new[] { supports[i], racks[i] })
                    if (!IsAt(piece, spots[i])) report.Problem($"{carrier}: {piece} does not stand at {spots[i]}, where the script takes it");
        }

        bool IsAt(FormKey piece, FormKey spot) =>
            plugins.Links.TryResolve<IPlacedObjectGetter>(piece, out var one) && plugins.Links.TryResolve<IPlacedObjectGetter>(spot, out var other)
            && one.Placement is { } here && other.Placement is { } there && here.Position == there.Position && here.Rotation == there.Rotation;
    }

    // ---- What undresses the player

    /// <returns>The script of the quest, or null.</returns>
    IScriptEntryGetter CheckQuest()
    {
        var found = plugins.Main.Quests.Where(q => q.Script(Bather) != null).ToList();
        if (found.Count != 1)
        {
            report.Problem($"{found.Count} quests with {Bather}, not one: the player would not undress in the bath");
            return null;
        }
        var quest = found[0];
        var looked = plugins.Sources.LookedUpBy(Bather);
        if (!looked.Contains(quest.FormKey.ID)) report.Problem($"{quest} is not where {Bather} looks for it");
        if (plugins.Main.Globals.FirstOrDefault(g => g.EditorID == Switch) is not { } wanted) report.Problem($"the global {Switch} is missing: the player would never undress in the bath");
        else
        {
            if (!looked.Contains(wanted.FormKey.ID)) report.Problem($"{wanted} is not where {Bather} looks for it");
            if (wanted is not IGlobalShortGetter { Data: 1 }) report.Problem($"{wanted} does not start at 1");
        }

        // GetAlias(0) of BSC_Bather.WatchPeople.
        var people = quest.VirtualMachineAdapter.Aliases.SingleOrDefault(a => a.Property.Alias == 0)?.Scripts.FirstOrDefault(s => s.Name == People);
        if (people == null || quest.Aliases.SingleOrDefault(a => a.ID == 0)?.ForcedReference.FormKey != Player)
            report.Problem($"{quest}: its first alias is not the player with {People}");
        else CheckPools(people);
        return quest.Script(Bather);
    }

    /// Whoever stands beside one of these keeps their clothes off.
    void CheckPools(IScriptEntryGetter people)
    {
        if (!plugins.Links.TryResolve<IFormListGetter>(people.One("Pools"), out var pools)) return;
        var boxes = Placed([plugins.Main]).Where(p => (p.Reference.Script(Water) ?? p.Reference.Script(Watch)) != null && p.Reference.Primitive != null
            && p.Reference.EnableParent == null && !IsGone(p.Reference)).ToList();
        foreach (var link in pools.Items)
        {
            if (!plugins.Links.TryResolve<IPlacedObjectGetter>(link.FormKey, out var pool) || !IsWater(pool)) report.Problem($"{pools}: {link.FormKey} is not the water of a bath");
            else if (IsGone(pool)) report.Problem($"{pools}: {pool} is gone: people would stay undressed beside it");
            else if ((pool.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0) report.Problem($"{pools}: {pool} is not persistent: scripts would not find it");
            else CheckWatch(pool, people.One("Castle"), boxes);
        }
    }

    /// Whoever leaves this bath without their clothes is looked for, and freed where they are found.
    void CheckWatch(IPlacedObjectGetter pool, FormKey castle, IEnumerable<(IPlacedObjectGetter Reference, FormKey Place)> boxes)
    {
        var cell = CellOf(pool);
        if (cell == null || !IsWithin(cell.Location.FormKey, castle)) report.Problem($"{pool} is out of the location where {People} frees people: {cell}");
        // From room to room the location stays the same. Outside, every door leads to another one.
        else if (cell.Flags.HasFlag(Cell.Flag.IsInteriorCell) && !boxes.Any(b => b.Place == cell.FormKey && Covers(pool, b.Reference, Slack)))
            report.Problem($"no box of ours over {pool}: someone who leaves it by a door would stay undressed");
    }

    /// <summary>Cell where a reference stands. Outside, a persistent one is recorded in the cell of its world, and only its place tells.</summary>
    ICellGetter CellOf(IPlacedObjectGetter placed)
    {
        if (!plugins.Links.TryResolveSimpleContext<IPlacedObjectGetter>(placed.FormKey, out var context)) return null;
        var cell = (ICellGetter)context.Parent.Record;
        if (cell.Flags.HasFlag(Cell.Flag.IsInteriorCell)) return plugins.Links.Resolve<ICellGetter>(cell.FormKey);
        var up = context.Parent;
        while (up != null && up.Record is not IWorldspaceGetter) up = up.Parent;
        if (up == null || placed.Placement is not { } at) return cell;
        var here = new P2Int((int)MathF.Floor(at.Position.X / CellSize), (int)MathF.Floor(at.Position.Y / CellSize));
        return plugins.Links.ResolveAll<IWorldspaceGetter>(((IWorldspaceGetter)up.Record).FormKey)
            .SelectMany(w => w.SubCells).SelectMany(b => b.Items).SelectMany(b => b.Items).FirstOrDefault(c => c.Grid?.Point == here);
    }

    /// True for the location itself and for its parts, as the game takes it.
    bool IsWithin(FormKey location, FormKey whole)
    {
        var seen = new HashSet<FormKey>();
        while (location != whole)
        {
            if (!seen.Add(location) || !plugins.Links.TryResolve<ILocationGetter>(location, out var part)) return false;
            location = part.ParentLocation.FormKey;
        }
        return !whole.IsNull;
    }

    void CheckWater(IScriptEntryGetter bather)
    {
        var (cell, surface, brim) = (bather.One("BathCell"), bather.Number("Surface"), bather.Number("Brim"));
        if (brim <= surface) report.Problem($"{Bather}: the brim, {brim}, is not over the surface, {surface}: the player would be dressed again in the water");
        var boxes = plugins.Main.EnumerateMajorRecords<ICellGetter>()
            .SelectMany(c => c.Persistent.Concat(c.Temporary).OfType<IPlacedObjectGetter>().Where(r => r.Script(Water) != null).Select(r => (Box: r, Cell: c.FormKey))).ToList();
        // The bath that a save made before it existed does not know: the script finds this marker by its number.
        var looked = plugins.Sources.LookedUpBy(Bather);
        var marks = Placed([plugins.Main]).Where(p => looked.Contains(p.Reference.FormKey.ID)).ToList();
        if (boxes.Count == 0) report.Problem($"no {Water}: nothing undresses the player");
        foreach (var (box, place) in boxes)
        {
            if (box.EnableParent != null) report.Problem($"{box} follows {box.EnableParent.Reference.FormKey}: the bath would stop with it");
            float top = surface;
            if (place != cell)
            {
                if (marks.FirstOrDefault(m => m.Place == place).Reference is { Placement: { } mark }) top = mark.Position.Z;
                else
                {
                    report.Problem($"{box} is in {place}, but {Bather} looks for the player in {cell}");
                    continue;
                }
            }
            if (box.Primitive == null || box.Placement == null) report.Problem($"{box} has no box to walk into");
            else if (Math.Abs(box.Placement.Position.Z + box.Primitive.Bounds.Z / 2 - top) > 1) report.Problem($"{box}: its top is not at {top}, where {Bather} believes the water to be");
        }
    }
}
