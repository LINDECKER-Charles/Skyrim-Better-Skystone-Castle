using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Racks, plaques, cases and mannequins of our plugins: they only work linked the way the game links them in a player's house, and nothing tells
/// the player why one does not. A rack without its handle takes nothing; a mannequin without its marker goes to the origin of the cell.</summary>
static class DisplayChecks
{
    /// <summary>In one cell. The Display Hall of the castle holds as many, and was played with; no room was seen with more.</summary>
    public const int MostMannequins = 36, MostRacks = 240;

    /// What the script of the support looks for, and what the script of the handle looks for.
    static readonly FormKey ToHandle = Vanilla("06D95F"), ToSupport = Vanilla("06D95E");
    static readonly FormKey Mannequin = Vanilla("089A85"), Trigger = Vanilla("0D750D"), Heading = Vanilla("000034");

    /// <summary>The room where everything that opens is furniture, there for good: nothing in it is bought piece by piece.</summary>
    public const string Furnished = "BSC_DeepArmory";

    /// The glass cases of the game: a weapon, whatever is laid in it, a dagger.
    static readonly HashSet<FormKey> Cases = new[] { "0C5891", "0C5892", "0C5893" }.Select(Vanilla).ToHashSet();

    /// Support and handle: single rack, middle, left and right of a plaque, large case, dagger case.
    static readonly Dictionary<FormKey, FormKey> Handles = new[]
    {
        ("06A4A3", "06A4A4"), ("0E49CA", "0E49CB"), ("0E49C8", "0E49C9"), ("0E49CC", "0E49CD"), ("0E946E", "0E946D"), ("0D505B", "0D5081"),
    }.ToDictionary(k => Vanilla(k.Item1), k => Vanilla(k.Item2));

    /// L_NONCOLLIDABLE, as on every such box of the game: the crosshair meets it.
    const uint Clicked = 15;
    const int Persistent = 0x400, Disabled = 0x800;
    /// Units, and radians.
    const float Near = 2, Turned = .02f;

    /// <summary>True for the box through which the player dresses a mannequin: the game's own way, seen working in the Display Hall, and judged here.</summary>
    public static bool IsMannequinBox(IPlacedObjectGetter box) => box.Base.FormKey == Trigger;

    public static void Run(PluginSet plugins, Report report)
    {
        int racks = 0, mannequins = 0;
        foreach (var mod in plugins.Ours)
            foreach (var cell in mod.EnumerateMajorRecords<ICellGetter>())
            {
                var ours = cell.Persistent.Concat(cell.Temporary).Where(p => p.FormKey.ModKey == mod.ModKey && !p.IsDeleted).ToList();
                // Holders of the earlier Deep Armory wait out of sight to be emptied: they are linked like the others, but nobody uses them any more.
                var retired = ArmoryMoveChecks.Retired(mod);
                if (ours.Count == 0) continue;
                var here = new Room(cell, ours.ToDictionary(p => p.FormKey), retired, report);
                var supports = ours.OfType<IPlacedObjectGetter>().Where(p => Handles.ContainsKey(p.Base.FormKey)).ToList();
                var bodies = ours.OfType<IPlacedNpcGetter>().Where(p => p.Base.FormKey == Mannequin).ToList();
                foreach (var support in supports) here.CheckRack(support);
                foreach (var body in bodies) here.CheckMannequin(body);
                if (cell.EditorID == Furnished)
                    foreach (var piece in ours.OfType<IPlacedObjectGetter>())
                        if (plugins.Links.TryResolve<IContainerGetter>(piece.Base.FormKey, out _)) here.CheckChest(piece);
                        else if (Cases.Contains(piece.Base.FormKey)) here.CheckCase(piece);
                here.CheckLeft(supports, bodies);
                if (supports.Count(s => !retired.Contains(s.FormKey)) is var used and > MostRacks) report.Problem($"{cell.EditorID}: {used} rack slots, more than {MostRacks}");
                if (bodies.Count(b => !retired.Contains(b.FormKey)) is var dressed and > MostMannequins) report.Problem($"{cell.EditorID}: {dressed} mannequins, more than {MostMannequins}");
                racks += supports.Count(s => !retired.Contains(s.FormKey));
                mannequins += bodies.Count(b => !retired.Contains(b.FormKey));
            }
        report.Note($"{racks} rack slots and {mannequins} mannequins of ours");
    }

    static FormKey Vanilla(string id) => FormKey.Factory(id + ":Skyrim.esm");

    /// <summary>What our plugin placed in a cell: a rack or a mannequin never links out of it.</summary>
    sealed class Room(ICellGetter cell, IReadOnlyDictionary<FormKey, IPlacedGetter> placed, IReadOnlySet<FormKey> retired, Report report)
    {
        readonly HashSet<FormKey> used = new();

        public void CheckRack(IPlacedObjectGetter support)
        {
            string name = $"{cell.EditorID}: rack {support.FormKey}";
            var handle = Linked(support.LinkedReferences, ToHandle) as IPlacedObjectGetter;
            if (handle == null || handle.Base.FormKey != Handles[support.Base.FormKey])
            {
                report.Problem($"{name}: no handle of its kind behind the link that its script follows: nothing can be put on it");
                return;
            }
            if (!used.Add(handle.FormKey)) report.Problem($"{name}: shares the handle {handle.FormKey} with another rack");
            if (Linked(handle.LinkedReferences, ToSupport)?.FormKey != support.FormKey) report.Problem($"{name}: its handle {handle.FormKey} does not link back");
            if (!Has(handle, Disabled)) report.Problem($"{name}: its handle {handle.FormKey} does not start disabled: its script turns it on");
            if (Has(support, Disabled) && !retired.Contains(support.FormKey)) report.Problem($"{name}: starts disabled");
            CheckKept(name, support);
            CheckKept(name, handle);
            if (Apart(support.Placement, handle.Placement)) report.Problem($"{name}: its handle {handle.FormKey} is not at its place");
        }

        public void CheckMannequin(IPlacedNpcGetter body)
        {
            string name = $"{cell.EditorID}: mannequin {body.FormKey}";
            CheckKept(name, body);
            if (Has(body, Disabled) && !retired.Contains(body.FormKey)) report.Problem($"{name}: starts disabled: its script would never dress it again");
            if (Linked(body.LinkedReferences, FormKey.Null) is not IPlacedObjectGetter marker || marker.Base.FormKey != Heading)
                report.Problem($"{name}: no marker to stand on: its script sends it nowhere");
            else
            {
                if (!used.Add(marker.FormKey)) report.Problem($"{name}: shares the marker {marker.FormKey} with another mannequin");
                CheckKept(name, marker);
                if (Apart(marker.Placement, body.Placement)) report.Problem($"{name}: its marker {marker.FormKey} is not at its place");
            }

            var parents = body.ActivateParents?.Parents ?? [];
            if (parents.Count != 1 || !placed.TryGetValue(parents[0].Reference.FormKey, out var found) || found is not IPlacedObjectGetter box || box.Base.FormKey != Trigger)
            {
                report.Problem($"{name}: no box that passes the hand of the player on: it cannot be dressed");
                return;
            }
            if (!used.Add(box.FormKey)) report.Problem($"{name}: shares the box {box.FormKey} with another mannequin");
            CheckKept(name, box);
            if (box.Primitive?.Type != PlacedPrimitive.TypeEnum.Box || box.CollisionLayer != Clicked) report.Problem($"{name}: its box {box.FormKey} is not one that the crosshair meets");
            else if (!Holds(box, body)) report.Problem($"{name}: its box {box.FormKey} is not around it");
        }

        public void CheckChest(IPlacedObjectGetter chest) => CheckKept($"{cell.EditorID}: container {chest.FormKey}", chest);

        /// Nothing refers to it: it needs not be persistent.
        public void CheckCase(IPlacedObjectGetter glass) => CheckFree($"{cell.EditorID}: glass case {glass.FormKey}", glass);

        /// <summary>What belongs to none of them.</summary>
        public void CheckLeft(IReadOnlyCollection<IPlacedObjectGetter> supports, IReadOnlyCollection<IPlacedNpcGetter> bodies)
        {
            foreach (var alone in placed.Values.OfType<IPlacedObjectGetter>().Where(p => !used.Contains(p.FormKey)))
            {
                if (Handles.ContainsValue(alone.Base.FormKey)) report.Problem($"{cell.EditorID}: rack handle {alone.FormKey} without a rack");
                if (IsMannequinBox(alone)) report.Problem($"{cell.EditorID}: mannequin box {alone.FormKey} without a mannequin");
            }
        }

        /// Scripts keep them by reference, and what the player left on them must not vanish with a purchase or a theme.
        void CheckKept(string name, IPlacedGetter piece)
        {
            if (!Has(piece, Persistent)) report.Problem($"{name}: {piece.FormKey} is not persistent");
            CheckFree(name, piece);
        }

        void CheckFree(string name, IPlacedGetter piece)
        {
            if (piece.EnableParent != null) report.Problem($"{name}: {piece.FormKey} follows a marker: what the player left there would stay behind");
        }

        IPlacedGetter Linked(IReadOnlyList<ILinkedReferencesGetter> links, FormKey keyword) =>
            links.Where(l => l.KeywordOrReference.FormKey == keyword).Select(l => placed.GetValueOrDefault(l.Reference.FormKey)).FirstOrDefault();

        static bool Has(IPlacedGetter piece, int flag) => (piece.MajorRecordFlagsRaw & flag) != 0;

        static bool Holds(IPlacedObjectGetter box, IPlacedNpcGetter body)
        {
            var apart = body.Placement.Position - box.Placement.Position;
            var half = box.Primitive.Bounds;
            return MathF.Abs(apart.X) < half.X / 2 && MathF.Abs(apart.Y) < half.Y / 2 && MathF.Abs(apart.Z) <= half.Z / 2;
        }

        static bool Apart(IPlacementGetter one, IPlacementGetter other) =>
            (one.Position - other.Position).Magnitude > Near || MathF.Abs(MathF.IEEERemainder(one.Rotation.Z - other.Rotation.Z, 2 * MathF.PI)) > Turned;
    }
}
