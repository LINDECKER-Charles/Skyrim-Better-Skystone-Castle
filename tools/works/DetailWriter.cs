using System.Numerics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Writes the levels of detail, once the themes and what older saves hold are written: what is left free is all they may touch.</summary>
/// <remarks>
/// Level 0 is the castle as it is. A layer whose clutter is thinned is never touched: below it, the controller keeps it off and turns on copies of a part of its pieces, in sets
/// that start off. A is the share of level 3, A and B that of level 2, and C, for the books only, what is left at level 1, where every big book is a lighter one of the same
/// cover. What nothing shows or hides follows one of three markers that start on, by the level at which it goes. The lists are read side by side by <c>BSC_DecorThemes</c>.
/// </remarks>
sealed class DetailWriter
{
    const Light.Flag Shadows = Light.Flag.ShadowSpotlight | Light.Flag.ShadowHemisphere | Light.Flag.ShadowOmnidirectional;
    const int MarkersInRow = 8;

    /// <summary>What a placed light says of itself, apart from its shadow.</summary>
    const PlacedObject.LightMajorFlag Manners = PlacedObject.LightMajorFlag.DoesNotLightWater | PlacedObject.LightMajorFlag.NeverFades | PlacedObject.LightMajorFlag.DoesNotLightLandscape;

    readonly PluginBuilder plugin;
    readonly ILinkCache cache;
    readonly ISkyrimModGetter castle;
    readonly IReadOnlyList<ISkyrimModGetter> patches;
    readonly (Cell Cell, P3Float Origin) office;
    readonly Func<string, Look> models;
    readonly Detail.Rules rules;
    readonly IReadOnlyDictionary<FormKey, int> delivered;
    readonly Dictionary<string, FormKey> twins = new(StringComparer.OrdinalIgnoreCase);
    HashSet<FormKey> linked;
    int markers;

    /// <summary>What is drawn of a model, and its box.</summary>
    public readonly record struct Look(int Shapes, P3Float Low, P3Float High)
    {
        public static Look Of(CastleScenery.Mesh mesh)
        {
            if (mesh.Parts.Count == 0) return default;
            var (low, high) = (mesh.Body.Aggregate(Vector3.Min), mesh.Body.Aggregate(Vector3.Max));
            return new(mesh.Parts.Count, new(low.X, low.Y, low.Z), new(high.X, high.Y, high.Z));
        }
    }

    /// <summary>The markers that the controller must know.</summary>
    /// <param name="Sets">They start off.</param>
    /// <param name="Until">They start on.</param>
    public sealed record Written(IReadOnlyList<FormKey> Sets, IReadOnlyList<FormKey> Until);

    /// <param name="cache">Masters, the plugin and its patches.</param>
    /// <param name="patches">Their pieces may lie on ours.</param>
    /// <param name="office">Where the markers stand, out of sight.</param>
    /// <param name="models">What is drawn of a model, by its path in a record.</param>
    public DetailWriter(PluginBuilder plugin, ILinkCache cache, ISkyrimModGetter castle, IReadOnlyList<ISkyrimModGetter> patches, (Cell Cell, P3Float Origin) office, Func<string, Look> models,
        Detail.Rules rules = null, IReadOnlyDictionary<FormKey, int> delivered = null)
    {
        (this.plugin, this.cache, this.castle, this.patches, this.office, this.models) = (plugin, cache, castle, patches, office, models);
        this.rules = rules ?? Detail.Rules.Read();
        this.delivered = delivered ?? Detail.Delivered();
    }

    /// <summary>One per reference, compared by identity: two reads of a record do not always have the same hash.</summary>
    sealed class Placed(IPlacedObjectGetter reference, ISkyrimMajorRecordGetter model, string path, bool ours)
    {
        public IPlacedObjectGetter Reference { get; } = reference;
        public ISkyrimMajorRecordGetter Base { get; } = model;
        public string Path { get; } = path;
        public bool Ours { get; } = ours;
    }

    /// <summary>A layer worth its copies.</summary>
    sealed record Layer(CastleDecor.Group Group, FormKey Marker, string Cell, IReadOnlyList<Placed> Pieces, bool HasTwins);

    /// <param name="carried">Layers that some theme shows, with their markers.</param>
    public Written Write(IEnumerable<KeyValuePair<CastleDecor.Group, FormKey>> carried)
    {
        var rooms = Rooms();
        var layers = Layers(rooms, carried.ToDictionary(l => l.Value, l => l.Key));
        var until = Enumerable.Range(1, DetailPlan.Lowest).Select(level => PlaceMarker($"marker:DetailUntil:{level}", Detail.UntilStart + level, disabled: false)).ToList();
        var sets = layers.ToDictionary(l => l.Marker, l => (l.HasTwins ? Detail.Sets : Detail.Sets[..2]).ToDictionary(s => s,
            s => PlaceMarker($"marker:DetailSet:{s}:{l.Group.Name}", $"{Detail.SetStart}{s}_{l.Group.Kind}_{l.Group.Style}_{l.Group.Zone}", disabled: true)));
        // Before anything follows a marker: what was published has its part in the plan, or each version would thin what the last one left.
        var clutter = rooms.Where(r => !rules.Whole.Contains(r.Key)).ToDictionary(r => r.Key, r => r.Value.Where(p => WasClutter(p) || IsClutter(p)).ToHashSet());
        int copies = 0, gone = 0, lights = 0;
        foreach (var (key, level) in delivered.OrderBy(d => d.Key.ToString(), StringComparer.Ordinal))
        {
            if (rooms.Values.SelectMany(r => r.Select(p => (Room: r, Piece: p))).FirstOrDefault(p => p.Piece.Reference.FormKey == key) is not { Piece: { } piece } found) continue;
            if (!IsFree(piece)) throw new InvalidOperationException($"detail: {key} was published behind the marker of level {level}, and something else shows or hides it now");
            if (piece.Base is ILightGetter)
            {
                Shade(found.Room.Cell, piece, until[level - 1]);
                lights++;
            }
            else
            {
                Follow(piece, until[level - 1]);
                gone++;
            }
        }

        foreach (var (cell, pieces) in rooms)
        {
            var own = layers.Where(l => l.Cell == cell).ToList();
            var free = clutter.GetValueOrDefault(cell) ?? [];
            var last = DetailPlan.Of(Plan(pieces, own, free, cell), rules.Shares);
            foreach (var layer in own)
                foreach (var piece in layer.Pieces.Where(MayBeCopied))
                {
                    int until3 = last.GetValueOrDefault(piece.Reference.FormKey, DetailPlan.Lowest);
                    char set = until3 == 3 ? 'A' : until3 == 2 ? 'B' : 'C';
                    if (!sets[layer.Marker].TryGetValue(set, out var parent)) continue;
                    Copy(pieces.Cell, piece, set, parent);
                    copies++;
                }
            foreach (var piece in free.Where(p => last.ContainsKey(p.Reference.FormKey) && !delivered.ContainsKey(p.Reference.FormKey)).OrderBy(p => p.Reference.FormKey.ID))
            {
                Follow(piece, until[last[piece.Reference.FormKey]]);
                gone++;
            }
            foreach (var piece in pieces.Where(p => p.Path != null && rules.AirOf(p.Path) != null && IsStill(p) && IsFree(p)).OrderBy(p => p.Reference.FormKey.ID))
            {
                Follow(piece, until[rules.AirOf(piece.Path).Value - 1]);
                gone++;
            }
            foreach (var light in pieces.Where(p => p.Base is ILightGetter l && rules.Lights.Contains(l.EditorID) && IsFree(p)).OrderBy(p => p.Reference.FormKey.ID))
            {
                Shade(pieces.Cell, light, until[1]);
                lights++;
            }
        }

        plugin.Global(plugin.Fixed("glob:DetailLevel", Detail.LevelId), Detail.Level);
        WriteList(Detail.Layers, Detail.LayersId, layers.Select(l => l.Marker));
        WriteList(Detail.Always, Detail.AlwaysId, until);
        WriteList(Detail.First, Detail.FirstId, layers.Select(l => sets[l.Marker]['A']));
        WriteList(Detail.Half, Detail.HalfId, layers.Select(l => sets[l.Marker]['B']));
        WriteList(Detail.Rest, Detail.RestId, layers.Where(l => l.HasTwins).Select(l => sets[l.Marker]['C']));
        plugin.Message(plugin.Fixed("msg:" + Detail.NoExtender, Detail.NoExtenderId), Detail.NoExtender,
            "Without powerofthree's Papyrus Extender, the empty places of the Great Library keep their glass books at the lowest level.");
        Console.WriteLine($"levels of detail: {layers.Count} layers thinned, {layers.Count(l => l.HasTwins)} of them with books, {copies} copies, {gone} free pieces that go, {lights} lights with a twin without shadow");
        return new(sets.Values.SelectMany(s => s.Values).ToList(), until);
    }

    void WriteList(string editorId, uint id, IEnumerable<FormKey> items) => plugin.FormList(plugin.Fixed("flst:" + editorId["BSC_".Length..], id), editorId, items);

    FormKey PlaceMarker(string key, string editorId, bool disabled)
    {
        // In rows of their own: those of the other markers of the room stay where a save knows them.
        var at = office.Origin + new P3Float(-3000 - 64 * (markers % MarkersInRow), 64 * (markers / MarkersInRow), 0);
        markers++;
        return plugin.Place(office.Cell, key, PluginBuilder.Marker, at, default, 1, editorId, persistent: true, disabled: disabled).FormKey;
    }

    /// <summary>A room, and everything that stands in it as our plugins leave it.</summary>
    sealed class Room(Cell cell, IEnumerable<Placed> pieces) : List<Placed>(pieces)
    {
        /// <summary>As the plugin holds it.</summary>
        public Cell Cell { get; } = cell;
    }

    /// <summary>The rooms that a level may change, by EditorID. Not the outside, where a copy would need its own distant twin, nor the showroom.</summary>
    SortedDictionary<string, Room> Rooms()
    {
        var found = new SortedDictionary<string, Room>(StringComparer.Ordinal);
        var written = plugin.Written.EnumerateMajorRecords<ICellGetter>().Where(c => c.EditorID != null && c.EditorID != office.Cell.EditorID && c.Flags.HasFlag(Cell.Flag.IsInteriorCell)).ToList();
        var keys = written.Select(c => c.FormKey).ToHashSet();
        var originals = castle.EnumerateMajorRecords<ICellGetter>().Where(c => keys.Contains(c.FormKey)).ToDictionary(c => c.FormKey);
        var added = patches.SelectMany(p => p.EnumerateMajorRecords<ICellGetter>()).ToLookup(c => c.FormKey);
        foreach (var cell in written)
        {
            var pieces = new Dictionary<FormKey, IPlacedObjectGetter>();
            foreach (var version in new[] { originals.GetValueOrDefault(cell.FormKey), cell }.Concat(added[cell.FormKey]).Where(c => c != null))
                foreach (var placed in version.Persistent.Concat(version.Temporary).OfType<IPlacedObjectGetter>().Where(p => p.Placement != null)) pieces[placed.FormKey] = placed;
            found[cell.EditorID] = new((Cell)cell, pieces.Values.OrderBy(p => p.FormKey.ToString(), StringComparer.Ordinal)
                .Select(p => cache.TryResolve<ISkyrimMajorRecordGetter>(p.Base.FormKey, out var known) || plugin.RecordOf(p.Base.FormKey) is ISkyrimMajorRecordGetter { } made && (known = made) != null
                    ? new Placed(p, known, (known as IModeledGetter)?.Model?.File.GivenPath, p.FormKey.ModKey == plugin.ModKey) : null).Where(p => p != null));
        }
        return found;
    }

    /// <summary>Books first: their list C lies beside the start of the others.</summary>
    List<Layer> Layers(IReadOnlyDictionary<string, Room> rooms, IReadOnlyDictionary<FormKey, CastleDecor.Group> carried)
    {
        var found = new List<Layer>();
        foreach (var (cell, pieces) in rooms.Where(r => !rules.Whole.Contains(r.Key)))
            foreach (var layer in pieces.Where(p => p.Reference.EnableParent is { } parent && carried.ContainsKey(parent.Reference.FormKey)).GroupBy(p => p.Reference.EnableParent.Reference.FormKey))
            {
                var group = carried[layer.Key];
                if (!rules.Kinds.Contains(group.Kind) || rules.Last.GetValueOrDefault(group.Name) == DetailPlan.Lowest || layer.Sum(p => models(p.Path).Shapes) < rules.Least) continue;
                found.Add(new(group, layer.Key, cell, layer.ToList(), layer.Any(p => TwinOf(p) != null)));
            }
        if (found.GroupBy(l => l.Marker).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidOperationException($"detail: the layer {twice.First().Group.Name} stands in two rooms");
        return found.OrderBy(l => !l.HasTwins).ThenBy(l => l.Group.Name, StringComparer.Ordinal).ToList();
    }

    IEnumerable<DetailPlan.Piece> Plan(Room room, IReadOnlyList<Layer> layers, IReadOnlySet<Placed> free, string cell)
    {
        var thinned = layers.SelectMany(l => l.Pieces.Select(p => (Piece: p, l.Group.Name))).ToDictionary(p => p.Piece, p => p.Name);
        foreach (var piece in room)
        {
            string group = thinned.GetValueOrDefault(piece) ?? (free.Contains(piece) ? cell : null);
            if (group == null)
            {
                // The bounds of some records are empty: the model first.
                if (piece.Path != null && models(piece.Path) is { Shapes: > 0 } seen)
                    yield return new(piece.Reference.FormKey, BoxOf(piece, seen), 0, null, false, Root: RootOf(piece), Holds: rules.IsHolder(piece.Path));
                else if (Geometry.BoxOf(piece.Reference.Base.FormKey, piece.Reference.Placement.Position, piece.Reference.Placement.Rotation, piece.Reference.Scale ?? 1, cache) is { } bounds)
                    yield return new(piece.Reference.FormKey, bounds, 0, null, false, Root: RootOf(piece), Holds: rules.IsHolder(piece.Path));
                continue;
            }
            var model = models(piece.Path);
            bool published = delivered.TryGetValue(piece.Reference.FormKey, out int level);
            bool goes = published || SizeOf(piece) <= rules.Largest && !rules.IsKept(piece.Path);
            yield return new(piece.Reference.FormKey, BoxOf(piece, model), TwinOf(piece) is { } twin ? models(twin.Model).Shapes : model.Shapes, group, goes, published ? level - 1 : rules.LastOf(group, piece.Reference.FormKey, piece.Path), Lost: !MayBeCopied(piece), RootOf(piece), rules.IsHolder(piece.Path));
        }
    }

    static Geometry.Footprint BoxOf(Placed piece, Look model) => Geometry.BoxOf(model.Low, model.High, piece.Reference.Placement.Position, piece.Reference.Placement.Rotation, piece.Reference.Scale ?? 1);

    static P3Float? RootOf(Placed piece) => piece.Base is ITreeGetter or IFloraGetter || piece.Path?.Contains(@"\plants\", StringComparison.OrdinalIgnoreCase) == true ? piece.Reference.Placement.Position : null;

    float SizeOf(Placed piece)
    {
        var model = models(piece.Path);
        var size = model.High - model.Low;
        return MathF.Max(size.X, MathF.Max(size.Y, size.Z)) * (piece.Reference.Scale ?? 1);
    }

    /// <summary>Scenery and nothing else. A plant that gives something is not copied: it would give twice.</summary>
    static bool MayBeCopied(Placed piece) => (piece.Base is IStaticGetter or IMoveableStaticGetter || piece.Base is ITreeGetter tree && tree.Ingredient.IsNull) && piece.Reference.VirtualMachineAdapter == null;

    static bool IsStill(Placed piece) => piece.Base is IStaticGetter or IMoveableStaticGetter;

    /// <summary>Clutter that a published version thinned, whatever the rules say of it today.</summary>
    bool WasClutter(Placed piece) => delivered.ContainsKey(piece.Reference.FormKey) && piece.Base is not ILightGetter && piece.Path != null && rules.AirOf(piece.Path) == null;

    /// <summary>A small thing of a thinned kind that nothing shows, hides or names.</summary>
    bool IsClutter(Placed piece) => IsStill(piece) && piece.Path != null && CastleDecor.Of(piece.Path) is { } kind && rules.Kinds.Contains(kind.Key) && !rules.IsKept(piece.Path)
        && models(piece.Path).Shapes > 0 && SizeOf(piece) <= rules.Largest && IsFree(piece);

    /// <summary>Nothing decides of it yet, and nothing would miss it.</summary>
    bool IsFree(Placed piece)
    {
        var reference = piece.Reference;
        if (!CastleDecor.IsFree(reference) || reference.FormKey.ID >= FormKeyStore.LookedUp && piece.Ours || reference.LinkedReferences.Count > 0 || delivered.ContainsKey(reference.FormKey) && reference.EnableParent != null) return false;
        if (!piece.Ours && (reference.FormKey.ModKey != castle.ModKey || plugin.IsTaken(reference.FormKey))) return false;
        linked ??= castle.EnumerateMajorRecords().Concat(plugin.Records).Concat(patches.SelectMany(p => p.EnumerateMajorRecords())).SelectMany(r => r.EnumerateFormLinks()).Select(l => l.FormKey).ToHashSet();
        return !linked.Contains(reference.FormKey);
    }

    void Follow(Placed piece, FormKey marker, bool opposite = false)
    {
        if (!piece.Ours) plugin.Borrow(piece.Reference.FormKey, marker, opposite);
        else if (piece.Reference is PlacedObject own) own.EnableParent = PluginBuilder.Follow(marker, opposite);
        else throw new InvalidOperationException($"{piece.Reference.FormKey} is ours but read only");
    }

    (string Model, float Scale)? TwinOf(Placed piece) => piece.Base is IModeledGetter { Model.AlternateTextures: null or { Count: 0 } } ? rules.TwinOf(piece.Path) : null;

    void Copy(Cell home, Placed piece, char set, FormKey parent)
    {
        var (reference, twin) = (piece.Reference, TwinOf(piece));
        var copy = plugin.Place(home, Detail.CopyKey(set, reference.FormKey), twin is { } low ? StaticOf(low.Model) : reference.Base.FormKey, reference.Placement.Position, reference.Placement.Rotation,
            (reference.Scale ?? 1) * (twin?.Scale ?? 1));
        copy.EnableParent = PluginBuilder.Follow(parent);
    }

    FormKey StaticOf(string model)
    {
        if (twins.TryGetValue(model, out var known)) return known;
        string name = Path.GetFileNameWithoutExtension(model);
        var seen = models(model);
        if (seen.Shapes == 0) throw new InvalidOperationException($"detail: {model} is missing or empty");
        return twins[model] = plugin.Add(new Static(plugin.Key("stat:detail:" + name), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_Detail_" + name, Model = new() { File = model }, ObjectBounds = Rounded(seen.Low, seen.High),
        }).FormKey;
    }

    static ObjectBounds Rounded(P3Float low, P3Float high) =>
        PluginBuilder.Bounds((short)MathF.Floor(low.X), (short)MathF.Floor(low.Y), (short)MathF.Floor(low.Z), (short)MathF.Ceiling(high.X), (short)MathF.Ceiling(high.Y), (short)MathF.Ceiling(high.Z));

    /// <summary>From a level on, a light that casts shadows gives way to the same one that casts none.</summary>
    void Shade(Cell home, Placed piece, FormKey until)
    {
        var (reference, light) = (piece.Reference, (ILightGetter)piece.Base);
        string name = "stat:detail:" + light.EditorID;
        if (!twins.TryGetValue(name, out var plain))
        {
            var copy = (Light)light.Duplicate(plugin.Key("ligh:detail:" + light.EditorID));
            copy.EditorID = "BSC_Detail_" + light.EditorID;
            copy.Flags &= ~Shadows;
            plain = twins[name] = plugin.Add(copy).FormKey;
        }
        var twin = plugin.Place(home, Detail.LightStart + reference.FormKey, plain, reference.Placement.Position, reference.Placement.Rotation, reference.Scale ?? 1);
        twin.MajorRecordFlagsRaw |= reference.MajorRecordFlagsRaw & (int)Manners;
        twin.Radius = reference.Radius;
        twin.LightData = reference.LightData?.DeepCopy();
        twin.Emittance.SetTo(reference.Emittance.FormKeyNullable);
        twin.EnableParent = PluginBuilder.Follow(until, opposite: true);
        Follow(piece, until);
    }
}
