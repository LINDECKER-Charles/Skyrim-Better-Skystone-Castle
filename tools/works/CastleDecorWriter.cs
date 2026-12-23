using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using static CastleWorks.CastleDecor;

namespace CastleWorks;

/// <summary>Lazz's decoration as the themes use it, and the player's own in <see cref="CastleDecor.HandDecor"/>. Every free piece that
/// <see cref="CastleDecor"/> tags follows the layer of its group, with what it holds; the layer starts off, so the castle stays bare until
/// something is bought; the chandeliers and the glows that hang with them follow the fixtures of their zone, which start on. Variant groups
/// and the lights of a zone are only written when a theme asks for them, but their FormIDs are kept from the start: a theme that changes
/// never changes the main FormID file.</summary>
sealed class CastleDecorWriter
{
    /// <summary>Rooms of this mod whose navigation meshes may grow to several records.</summary>
    static readonly string[] MeshedRooms = ["BSC_CollectionHall", "BSC_CraftingWing", "BSC_DeepArmory", "BSC_GreatLibrary", "BSC_Showroom", "BSC_TerracedGardens", "BSC_VipQuarters"];
    const int MostMeshes = 4;

    readonly PluginBuilder plugin;
    readonly ILinkCache cache;
    readonly ISkyrimModGetter castle;
    readonly Zones zones;
    readonly Func<string, string, bool, PlacedObject> marker;
    readonly IReadOnlyList<Rooms.Hall> halls;
    readonly IReadOnlyList<Layout.Room> rooms;
    readonly FormKeyStore keys;
    readonly IReadOnlySet<FormKey> dressed;
    readonly Dictionary<string, Cell> cells = new(StringComparer.Ordinal);
    readonly List<Placed> pieces = new();
    readonly List<Lamp> lamps = new();
    readonly Dictionary<Group, FormKey> layers = new();
    readonly Dictionary<Fixture, FormKey> fixtures = new();
    readonly IReadOnlySet<string> wallModels;
    IReadOnlyDictionary<FormKey, Thing> things;
    HashSet<FormKey> linked;

    /// <summary>A classified piece and the cell of the plugin where its copies go.</summary>
    /// <param name="Ours">A record of this plugin, whose enable parent is set rather than borrowed.</param>
    public sealed record Placed(CastleDecor.Piece Piece, string Cell, bool Ours)
    {
        public FormKey FormKey => Piece.Placed.FormKey;
        public IPlacedObjectGetter Reference => Piece.Placed;
    }

    /// <summary>A free light, of the castle or of a room of this mod, that a theme may relight.</summary>
    public sealed record Lamp(IPlacedObjectGetter Reference, string Cell, string Zone)
    {
        public FormKey FormKey => Reference.FormKey;
    }

    /// <summary>Anything that stands in a room that the themes decorate.</summary>
    /// <param name="IsFree">Nothing shows or hides it yet, and nobody changed it.</param>
    /// <param name="Ours">A record of this plugin, whose enable parent is set rather than borrowed.</param>
    public sealed record Thing(IPlacedObjectGetter Reference, ISkyrimMajorRecordGetter Base, string Cell, string Zone, bool IsFree, bool Ours)
    {
        public Fixture Fixture => new(FixturePart.Hidden, Zone, Reference.FormKey);
    }

    /// <param name="plugin">The main builder: layers, fixtures and variant copies take FormIDs of the main file.</param>
    /// <param name="cache">Masters, the plugin and its patches.</param>
    /// <param name="marker">Places a hidden marker: key, EditorID, starts disabled.</param>
    /// <param name="halls">Rooms of this mod whose own pieces are classified too.</param>
    /// <param name="rooms">The rooms of <c>rooms.json</c>, for <see cref="CastleDecor.RoomDecor"/>.</param>
    /// <param name="dressed">What the works placed in the halls for a theme to change, like what was made by hand there.</param>
    public CastleDecorWriter(PluginBuilder plugin, FormKeyStore keys, ILinkCache cache, ISkyrimModGetter castle, Zones zones,
        Func<string, string, bool, PlacedObject> marker, IReadOnlyList<Rooms.Hall> halls, IReadOnlyList<Layout.Room> rooms, IEnumerable<string> wallModels = null, IReadOnlySet<FormKey> dressed = null)
    {
        this.dressed = dressed ?? new HashSet<FormKey>();
        if (plugin.Theme != null) throw new InvalidOperationException("Lazz's decoration takes FormIDs of the main file");
        this.wallModels = WallModels(wallModels);
        (this.plugin, this.keys, this.cache, this.castle, this.zones, this.marker, this.halls, this.rooms) = (plugin, keys, cache, castle, zones, marker, halls, rooms);
    }

    /// <summary>The models that make the walls, floors, ceilings and pillars of the castle and of our rooms, by path under meshes, in lower case with
    /// backslashes.</summary>
    /// <param name="models">Those of <c>layouts/walls.json</c> by default.</param>
    public static IReadOnlySet<string> WallModels(IEnumerable<string> models = null) => (models ?? Layout.Read<string[]>("walls")).ToHashSet(StringComparer.Ordinal);

    /// <summary>True for a static that makes the walls.</summary>
    /// <param name="models">As <see cref="WallModels"/> gives them.</param>
    public static bool IsWall(IStaticGetter piece, IReadOnlySet<string> models)
    {
        string path = piece.Model?.File.GivenPath.Replace('/', '\\').ToLowerInvariant();
        return path != null && models.Contains(path.StartsWith(@"meshes\", StringComparison.Ordinal) ? path[@"meshes\".Length..] : path);
    }

    /// <inheritdoc cref="IsWall(IStaticGetter, IReadOnlySet{string})"/>
    public bool IsWall(IStaticGetter piece) => IsWall(piece, wallModels);

    /// <summary>Every piece classified, in the order of the classification.</summary>
    public IReadOnlyList<Placed> Pieces => pieces;

    /// <summary>The free lights in the cells of the castle, then in the rooms of this mod.</summary>
    public IReadOnlyList<Lamp> Lamps => lamps;

    /// <summary>Layers written so far: every group of originals, and the variant groups that a theme carried.</summary>
    public IReadOnlyDictionary<Group, FormKey> Layers => layers;

    /// <summary>Fixtures written so far: the chandeliers of each zone, and the lights of a zone once a theme relit it.</summary>
    public IReadOnlyDictionary<Fixture, FormKey> Fixtures => fixtures;

    /// <summary>Groups that exist, originals and variants: a group of a variant exists where the family pieces of its kind stand.</summary>
    public IReadOnlyList<Group> Groups { get; private set; } = [];

    /// <summary>Pieces that a group holds. A variant group holds the family pieces it stands in for.</summary>
    public IReadOnlyList<Placed> In(Group group) => pieces.Where(p => p.Piece.Kind.Key == group.Kind && p.Piece.Zone == group.Zone
        && (group.IsOriginal ? !p.Piece.Kind.IsFixture && p.Piece.Style == group.Style : p.Piece.Family >= 0)).ToList();

    /// <summary>Classifies the castle, then our rooms, and writes the layers of the originals and the fixtures.</summary>
    public void Write()
    {
        var classifier = new Classifier(cache, zones.Of);
        var glows = new List<Glow>();
        // The castle's own order of records: a piece's turn picks the base of a variant, as the copies of the kinds for sale did.
        foreach (var cell in castle.EnumerateMajorRecords<ICellGetter>().Where(c => Cells.Contains(c.EditorID)))
        {
            var target = plugin.CellOf(cell.FormKey);
            cells[cell.EditorID] = target;
            var own = cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().ToList();
            var decor = classifier.Castle(cell.EditorID, own, plugin.IsTaken, RoomDecorIn(cell.EditorID, target));
            pieces.AddRange(decor.Pieces.Select(p => new Placed(p, cell.EditorID, p.Placed.FormKey.ModKey == plugin.ModKey)));
            glows.AddRange(decor.Glows);
            foreach (var light in own.Where(p => IsFree(p) && !plugin.IsTaken(p.FormKey) && cache.TryResolve<ILightGetter>(p.Base.FormKey, out _)).OrderBy(p => p.FormKey.ID))
                lamps.Add(new Lamp(light, cell.EditorID, zones.Of(cell.EditorID, light.Placement.Position)));
        }
        foreach (var hall in halls)
        {
            var cell = plugin.OwnCell(hall.Cell);
            cells[hall.Cell] = cell;
            // What the works placed stays neutral, and so does what something else already shows or hides.
            var own = cell.Persistent.Concat(cell.Temporary).OfType<PlacedObject>().Where(p => (p.FormKey.ID < FormKeyStore.First || dressed.Contains(p.FormKey)) && IsFree(p)).ToList();
            pieces.AddRange(classifier.OurRoom(hall.Cell, own, hall.OriginIn(cell).Z).Pieces.Select(p => new Placed(p, hall.Cell, true)));
            foreach (var light in own.Where(p => cache.TryResolve<ILightGetter>(p.Base.FormKey, out _)).OrderBy(p => p.FormKey.ID))
                lamps.Add(new Lamp(light, hall.Cell, zones.Of(hall.Cell, light.Placement.Position)));
        }
        // Last, so that they shift the turn of no other piece.
        foreach (var (name, ids) in HandDecor.Where(h => cells.ContainsKey(h.Key)))
        {
            var own = cells[name].Persistent.Concat(cells[name].Temporary).OfType<PlacedObject>().Where(p => p.FormKey.ModKey == plugin.ModKey).ToDictionary(p => p.FormKey.ID);
            foreach (uint id in ids.Where(i => !own.ContainsKey(i))) Console.WriteLine($"castle decoration: {id:X6}, named as decoration made by hand in {name}, is gone");
            // One that something else already shows or hides stays as it is.
            pieces.AddRange(classifier.Hand(name, own.Values.Where(IsFree).ToList()).Pieces.Select(p => new Placed(p, name, true)));
        }
        // The outside too: a kind keeps the turns of the pieces inside.
        var outside = Exterior.OwnReferences(castle).Where(p => p.Placement != null && zones[zones.Of(Exterior.World, p.Placement.Position)].Themed).ToList();
        if (outside.Count > 0)
        {
            cells[Exterior.World] = plugin.OwnCell(Exterior.World);
            pieces.AddRange(classifier.Castle(Exterior.World, outside, plugin.IsTaken).Pieces.Select(p => new Placed(p, Exterior.World, false)));
            foreach (var light in outside.Where(p => IsFree(p) && !plugin.IsTaken(p.FormKey) && cache.TryResolve<ILightGetter>(p.Base.FormKey, out _)).OrderBy(p => p.FormKey.ID))
                lamps.Add(new Lamp(light, Exterior.World, zones.Of(Exterior.World, light.Placement.Position)));
        }

        Groups = pieces.Where(p => p.Piece.Group is { }).Select(p => p.Piece.Group.Value)
            .Concat(pieces.Where(p => p.Piece.Family >= 0).SelectMany(p => p.Piece.Kind.Variants.Select(v => new Group(p.Piece.Kind.Key, v.Key, p.Piece.Zone))))
            .Distinct().OrderBy(g => g.Name, StringComparer.Ordinal).ToList();
        Reserve();
        foreach (var group in Groups.Where(g => g.IsOriginal))
        {
            var layer = marker(group.Key, group.EditorId, true).FormKey;
            layers[group] = layer;
            foreach (var piece in In(group)) FollowWithHeld(piece, layer);
        }
        foreach (var piece in pieces.Where(p => p.Piece.Kind.IsFixture).OrderBy(p => p.Piece.Fixture.Value.Name, StringComparer.Ordinal).ThenBy(p => p.FormKey.ID))
            FollowWithHeld(piece, Fixture(piece.Piece.Fixture.Value, on: true));
        foreach (var glow in glows) Follow(glow.Placed, Fixture(glow.Fixture, on: true), ours: false);
        // A light that hangs with a chandelier, or that a layer holds, is no longer free.
        var decorated = pieces.SelectMany(p => p.Piece.Held.Prepend(p.Reference)).Select(p => p.FormKey).ToHashSet();
        lamps.RemoveAll(l => plugin.IsTaken(l.FormKey) || decorated.Contains(l.FormKey));

        var byKind = All.Select(k => (k.Key, Count: pieces.Count(p => p.Piece.Kind == k))).Where(k => k.Count > 0);
        Console.WriteLine($"castle decoration: {string.Join(", ", byKind.Select(k => $"{k.Key} {k.Count}"))}; {layers.Count} layers, {fixtures.Count} fixtures, {lamps.Count} lights that a theme may relight");
    }

    /// <summary>The variant group, written the first time a theme carries it: a copy of each family piece of its zone, at the same FormID
    /// as the style copies of the kinds that were for sale.</summary>
    public FormKey Variant(Group group)
    {
        if (group.IsOriginal) throw new InvalidOperationException($"{group.Name} is a group of originals");
        if (layers.TryGetValue(group, out var known)) return known;
        if (!Groups.Contains(group)) throw new InvalidOperationException($"there is no group {group.Name}");
        var layer = marker(group.Key, group.EditorId, true).FormKey;
        foreach (var piece in In(group))
        {
            var (now, scale) = piece.Piece.Variant(group.Style).Value;
            plugin.Place(cells[piece.Cell], piece.Piece.VariantKey(group.Style), now, piece.Piece.VariantPosition, piece.Reference.Placement.Rotation, scale)
                .EnableParent = PluginBuilder.Follow(layer);
        }
        return layers[group] = layer;
    }

    /// <summary>The lights of a zone, written the first time a theme relights them: Lazz's lights follow it from then on, and it hides them
    /// while a relight shows.</summary>
    /// <param name="lights">Every light of the zone that some theme relights: each of them takes the place of all of them.</param>
    public FormKey Lights(string zone, IEnumerable<Lamp> lights)
    {
        var fixture = new Fixture(FixturePart.Lights, zone);
        if (fixtures.TryGetValue(fixture, out var known)) return known;
        var parent = Fixture(fixture, on: true);
        foreach (var light in lights.OrderBy(l => l.FormKey.ID)) Follow(light.Reference, parent, light.FormKey.ModKey == plugin.ModKey);
        return parent;
    }

    /// <summary>What a delivered plugin put behind a marker that a theme could turn off follows that marker still: in a save made while it was off, nothing else shows it
    /// again. The walls follow theirs, that the controller does not know; the marker of lights or things that no theme hides any more is one that nothing replaces, hence
    /// on. To call once every theme is written.</summary>
    /// <param name="delivered">As <see cref="Delivered.Read"/> gives it.</param>
    /// <returns>For each delivered zone, the marker of its walls and those that are still there.</returns>
    public IReadOnlyList<Walled> Keep(IReadOnlyList<Delivered.Group> delivered)
    {
        var kept = new List<Walled>();
        var known = new Dictionary<FormKey, (IPlacedObjectGetter Placed, bool Ours, string Cell)>();
        foreach (var piece in zones.All.Select(z => z.Cell).Distinct().Where(c => c != Exterior.World).SelectMany(c => Around(c).Select(p => (p.Placed, p.Ours, Cell: c)))
            .Concat(Exterior.OwnReferences(castle).Select(p => (Placed: p, Ours: false, Cell: Exterior.World)))) known[piece.Placed.FormKey] = piece;
        foreach (var group in delivered.Where(g => g.Fixture != null).OrderBy(g => g.Fixture.Value.Name, StringComparer.Ordinal))
        {
            var fixture = group.Fixture.Value;
            bool walls = fixture.Part == FixturePart.Shell;
            var left = group.References.Where(known.ContainsKey).Select(r => known[r]).Where(p => p.Ours ? p.Placed.EnableParent == null : !plugin.IsTaken(p.Placed.FormKey)).ToList();
            if (!walls && left.Count == 0) continue;
            var parent = walls ? marker(fixture.Key, fixture.EditorId, false).FormKey : Fixture(fixture, on: true);
            foreach (var piece in left) Follow(piece.Placed, parent, piece.Ours);
            if (walls) kept.Add(new(fixture.Zone, parent, left.Select(p => new Wall(p.Placed, p.Cell)).ToList()));
        }
        return kept;

        IEnumerable<(IPlacedObjectGetter Placed, bool Ours)> Around(string cell)
        {
            var original = castle.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == cell);
            foreach (var piece in original == null ? [] : original.Persistent.Concat(original.Temporary).OfType<IPlacedObjectGetter>()) yield return (piece, false);
            if (!plugin.Holds(cell)) yield break;
            foreach (var piece in CellOf(cell).Persistent.Concat(CellOf(cell).Temporary).OfType<PlacedObject>().Where(p => p.FormKey.ModKey == plugin.ModKey)) yield return (piece, true);
        }
    }

    /// <summary>The walls of a zone that a delivered plugin could hide.</summary>
    /// <param name="Marker">What they follow. It starts on, and only <c>BSC_ThemeShells</c> touches it.</param>
    public sealed record Walled(string Zone, FormKey Marker, IReadOnlyList<Wall> Walls);

    public sealed record Wall(IPlacedObjectGetter Reference, string Cell)
    {
        public bool IsOutside => Cell == Exterior.World;
        public bool IsPersistent => (Reference.MajorRecordFlagsRaw & (int)PluginBuilder.PersistentFlag) != 0;
    }

    /// <summary>What a reference is, in a room that the themes decorate; null anywhere else.</summary>
    public Thing Find(FormKey reference) => (things ??= FindThings()).GetValueOrDefault(reference);

    /// <summary>Hides one thing of the castle while an element shows: its marker, that it follows from then on.</summary>
    public FormKey Hide(Thing thing)
    {
        if (fixtures.TryGetValue(thing.Fixture, out var known)) return known;
        var parent = Fixture(thing.Fixture, on: true);
        Follow(thing.Reference, parent, thing.Ours);
        return parent;
    }

    /// <summary>True when a record of the castle or of this mod names the reference: something would miss it.</summary>
    public bool IsLinked(FormKey reference)
    {
        linked ??= castle.EnumerateMajorRecords().Concat(plugin.Records).SelectMany(r => r.EnumerateFormLinks()).Select(l => l.FormKey).Where(things.ContainsKey).ToHashSet();
        return linked.Contains(reference);
    }

    /// <summary>True when people walk on a thing or along it (<see cref="Ground.IsWalked"/>): by the meshes of the castle and those of this mod.</summary>
    public bool IsWalked(Thing thing) => Ground.IsWalked(thing.Reference, MeshesAround(thing), cache);

    /// <summary>True when people stand on a thing (<see cref="Ground.IsStoodOn"/>), by the same meshes.</summary>
    public bool IsStoodOn(Thing thing) => Ground.IsStoodOn(thing.Reference, MeshesAround(thing), cache);

    IEnumerable<INavigationMeshGetter> MeshesAround(Thing thing) =>
        castle.EnumerateMajorRecords<ICellGetter>().Where(c => c.EditorID == thing.Cell).SelectMany(c => c.NavigationMeshes).Concat(CellOf(thing.Cell).NavigationMeshes);

    /// <summary>What the player uses or takes and that lies on a piece: it would be left in the air. Nothing lies on a flat piece, but on the floor under it. Of a
    /// MSTT, only the top counts: most are fires and mists, whose bounds hold half the room.</summary>
    public Thing HeldBy(Thing thing)
    {
        const float Flat = 16, Under = 4, Over = 8;
        if (Geometry.FootprintOf(thing.Reference, cache) is not { } box || box.Max.Z - box.Min.Z < Flat) return null;
        float lowest = thing.Base is IStaticGetter ? box.Min.Z + Under : box.Max.Z - Over;
        return things.Values.FirstOrDefault(t => t.Cell == thing.Cell && t != thing && Ground.IsUsed(t.Base) && t.Reference.Placement.Position is var at
            && at.X > box.Min.X && at.X < box.Max.X && at.Y > box.Min.Y && at.Y < box.Max.Y && at.Z > lowest && at.Z < box.Max.Z + Over);
    }

    Dictionary<FormKey, Thing> FindThings()
    {
        var found = new Dictionary<FormKey, Thing>();
        foreach (string name in zones.All.Where(z => z.Themed).Select(z => z.Cell).Distinct())
        {
            var original = castle.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == name);
            foreach (var piece in original == null ? [] : original.Persistent.Concat(original.Temporary).OfType<IPlacedObjectGetter>()) Add(piece, name, ours: false);
            if (plugin.Holds(name))
                foreach (var piece in CellOf(name).Persistent.Concat(CellOf(name).Temporary).OfType<PlacedObject>().Where(p => p.FormKey.ModKey == plugin.ModKey)) Add(piece, name, ours: true);
        }
        return found;

        void Add(IPlacedObjectGetter piece, string cell, bool ours)
        {
            if (piece.Placement == null || !cache.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var model)) return;
            string zone = zones.Of(cell, piece.Placement.Position);
            if (zones[zone].Themed) found[piece.FormKey] = new(piece, model, cell, zone, IsFree(piece) && (ours || !plugin.IsTaken(piece.FormKey)), ours);
        }
    }

    /// <summary>FormID key of a second copy of a wall of a zone, which tells when the originals are back.</summary>
    public static string WitnessKey(string zone, int number) => $"witness:{zone}:{number}";

    /// <inheritdoc cref="FormKeyStore.Fixed"/>
    public FormKey Fixed(string name, uint id) => keys.Fixed(name, id);

    /// <summary>The cell of the plugin that a cell of the castle stands for, or a cell of this mod.</summary>
    public Cell CellOf(string cell)
    {
        if (cells.TryGetValue(cell, out var known)) return known;
        var own = castle.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == cell);
        return cells[cell] = own != null ? plugin.CellOf(own.FormKey) : plugin.OwnCell(cell);
    }

    /// <summary>FormIDs that a theme may ask for later: the layer of every group, its variant copies, every fixture of a themed zone, and the
    /// extra navigation meshes of our rooms. Kept in a fixed order, so that two runs give the same numbers.</summary>
    void Reserve()
    {
        foreach (var group in Groups) keys.Reserve(group.Key);
        foreach (var piece in pieces.Where(p => p.Piece.Family >= 0).OrderBy(p => p.Piece.Kind.Key, StringComparer.Ordinal).ThenBy(p => p.FormKey.ID))
            foreach (var variant in piece.Piece.Kind.Variants) keys.Reserve(piece.Piece.VariantKey(variant.Key));
        foreach (var zone in zones.All.Where(z => z.Themed))
            foreach (var part in CastleWorks.CastleDecor.Fixture.ZoneParts) keys.Reserve(new Fixture(part, zone.Key).Key);
        foreach (string room in MeshedRooms)
            for (int i = 2; i <= MostMeshes; i++) keys.Reserve($"nav:{room}:{i}");
        foreach (var zone in zones.All.Where(z => z.Themed))
            for (int i = 1; i <= ShellWriter.Witnesses; i++) keys.Reserve(WitnessKey(zone.Key, i));
        foreach (var zone in zones.All.Where(z => z.Themed && z.Cell == Exterior.World))
            for (int i = ShellWriter.Witnesses + 1; i <= ShellWriter.CellWitnesses * Exterior.CastleCells.Count; i++) keys.Reserve(WitnessKey(zone.Key, i));
    }

    FormKey Fixture(Fixture fixture, bool on)
    {
        if (!fixtures.TryGetValue(fixture, out var key)) fixtures[fixture] = key = marker(fixture.Key, fixture.EditorId, !on).FormKey;
        return key;
    }

    void FollowWithHeld(Placed piece, FormKey parent)
    {
        Follow(piece.Reference, parent, piece.Ours);
        foreach (var held in piece.Piece.Held) Follow(held, parent, held.FormKey.ModKey == plugin.ModKey);
    }

    void Follow(IPlacedObjectGetter piece, FormKey parent, bool ours)
    {
        if (!ours) plugin.Borrow(piece.FormKey, parent);
        else if (piece is PlacedObject own) own.EnableParent = PluginBuilder.Follow(parent);
        else throw new InvalidOperationException($"{piece.FormKey} is ours but read only");
    }

    /// <summary>Pieces that the rooms placed in this cell and that are decoration all the same.</summary>
    IReadOnlyList<IPlacedObjectGetter> RoomDecorIn(string cell, Cell target)
    {
        var placed = target.Persistent.Concat(target.Temporary).OfType<PlacedObject>().ToDictionary(p => p.FormKey);
        var found = new List<IPlacedObjectGetter>();
        foreach (var room in rooms.Where(r => r.Cell == cell && RoomDecor.ContainsKey(r.Key)))
            foreach (var piece in (room.Pieces ?? []).Where(p => IsRoomDecor(room.Key, p.Key)))
            {
                var key = keys.Find($"{room.Key}:{piece.Key}") ?? throw new InvalidOperationException($"{room.Key}:{piece.Key} was not placed");
                found.Add(placed.TryGetValue(key, out var reference) ? reference : throw new InvalidOperationException($"{room.Key}:{piece.Key} is not in {cell}"));
            }
        return found;
    }
}
