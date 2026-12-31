using System.Collections.Concurrent;
using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Something placed in a room.</summary>
/// <param name="Name">EditorID of its base object.</param>
/// <param name="IsOurs">Placed by one of our plugins, not by the castle.</param>
/// <param name="IsUsed">The player activates it: container, door, activator other than a sheet of water, crafting station or book.</param>
/// <param name="IsBox">An activator that nothing shows, only its collision: without a model, that the Creation Kit draws as a box, or with an
/// invisible one, such as the click trigger of the weapon plaques. It has no front.</param>
/// <param name="Parent">The reference that shows and hides it, its enable parent; null when nothing does.</param>
/// <param name="IsSeat">People sit on it.</param>
sealed record Piece(string Id, string Name, string Model, Mesh Mesh, Vector3 Position, Matrix4x4 Turn, float Scale, bool IsOurs, bool IsUsed, bool IsDoor, bool IsBox = false, string Parent = null, bool IsSeat = false)
{
    IReadOnlyList<Vector3> body, standing, collision;

    public IReadOnlyList<Vector3> Body => body ??= Mesh.Body.Select(ToRoom).ToList();

    /// <summary>What it stands with: its body without the loose shapes that its author left under its foot. They may be sunk in what holds it, never carry it.</summary>
    public IReadOnlyList<Vector3> Standing => standing ??= Mesh.Foot is { } foot ? Mesh.Body.Chunk(3).Where(t => t.All(p => p.Z >= foot)).SelectMany(t => t).Select(ToRoom).ToList() : Body;

    public IReadOnlyList<Vector3> Collision => collision ??= Mesh.Collision.Select(ToRoom).ToList();

    /// <summary>The triangles of the collision that the crosshair meets.</summary>
    public IReadOnlyList<Vector3> Picked(CollisionLayers layers) =>
        Mesh.Layers == null ? Collision : Collision.Where((_, i) => Mesh.IsPicked(i / 3, layers)).ToList();

    public Vector3 ToRoom(Vector3 p) => Vector3.Transform(p * Scale, Turn) + Position;

    /// <summary>A direction of the model, in the room.</summary>
    public Vector3 Direction(Vector3 local) => Vector3.TransformNormal(local, Turn);

    /// <summary>Rotation of a reference, from the three angles of its record.</summary>
    public static Matrix4x4 Rotation(float x, float y, float z) => Matrix4x4.CreateRotationZ(-z) * Matrix4x4.CreateRotationY(-y) * Matrix4x4.CreateRotationX(-x);

    public override string ToString() => $"{Name} [{Id}] at ({Position.X:0}, {Position.Y:0}, {Position.Z:0})";
}

/// <summary>Reads the rooms in a state of the decoration themes: as a new game shows them, or with every other purchase bought.</summary>
/// <remarks>The markers of the themes are on or off as <see cref="ThemeStates"/> decides for the state; everything else as the plugin starts it,
/// or, once bought, as the purchase shows it. A plugin made before the themes chose its decorations by styles: see <see cref="LegacyStyle"/>.</remarks>
sealed class SceneReader
{
    const int StartsDisabled = 0x800, IsMarker = 0x800000;
    public const string MainName = "BetterSkystoneCastle";
    /// The fence of the crafting wing: his property <c>Hold</c> names his chest.
    public const string FenceScript = "BSC_Fence";
    readonly IReadOnlyList<ISkyrimModGetter> mods;
    readonly ILinkCache links;
    readonly MeshReader meshes;
    readonly IReadOnlyList<ITeleportDestinationGetter> teleports;
    /// Chests that hold the goods of a merchant, the books of the library, what goes into a garden bed or what the fence cleans: out of sight on purpose.
    readonly IReadOnlySet<FormKey> stocks;
    /// Markers that a purchase shows.
    readonly IReadOnlySet<FormKey> bought;
    /// Script properties that name what a purchase shows, or what a meal lays on the table: the plates that the player clicks.
    static readonly string[] Showing = { "Shown", "Laid" };
    /// The markers of the styles of each decoration kind, in a plugin made before the themes. Empty in a plugin with themes.
    readonly IReadOnlyList<IReadOnlyList<FormKey>> styles;
    readonly ConcurrentDictionary<ThemeState, IReadOnlyDictionary<FormKey, bool>> decided = new();
    /// Each reference is read once, whatever the state: its body is turned into the room once.
    readonly ConcurrentDictionary<(FormKey, bool), Piece> read = new();

    public SceneReader(IReadOnlyList<ISkyrimModGetter> mods, MeshReader meshes)
    {
        this.mods = mods;
        this.meshes = meshes;
        links = mods.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        Outside = new(mods);
        ground = new(Outside.Ground);
        nearOurs = new(ReadNearOurs);
        teleports = mods.Where(m => m.ModKey.Name.Contains("SkystoneCastle")).SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>())
            .Select(r => r.TeleportDestination).Where(t => t != null).ToList();
        var main = mods.Where(m => m.ModKey.Name == MainName).ToList();
        var scripts = main.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).SelectMany(r => r.VirtualMachineAdapter?.Scripts ?? []).SelectMany(s => s.Properties).ToList();
        // The unique items of the Deep Armory count as placed: each hides its cast, and is judged like the rest.
        bought = scripts.OfType<IScriptObjectPropertyGetter>().Where(p => Showing.Contains(p.Name)).Select(p => p.Object.FormKey)
            .Concat(main.SelectMany(m => m.FormLists).Where(l => l.EditorID?.StartsWith("BSC_Unique_") == true && l.EditorID.EndsWith("_Pieces")).SelectMany(l => l.Items).Select(i => i.FormKey)).ToHashSet();
        styles = scripts.OfType<IScriptObjectListPropertyGetter>().Where(p => p.Name == "Styles").Select(p => (IReadOnlyList<FormKey>)p.Objects.Select(o => o.Object.FormKey).ToList()).ToList();
        stocks = mods.SelectMany(m => m.Factions).Select(f => f.MerchantContainer.FormKey)
            .Concat(main.SelectMany(m => m.FormLists).Where(l => l.EditorID == "BSC_LibraryVaults").SelectMany(l => l.Items).Select(i => i.FormKey))
            .Concat(main.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(r => r.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_GardenBag") == true).Select(r => r.FormKey))
            // Where the fence of the crafting wing keeps the stolen pieces while he works.
            .Concat(main.SelectMany(m => m.EnumerateMajorRecords<IPlacedNpcGetter>()).SelectMany(r => r.VirtualMachineAdapter?.Scripts ?? []).Where(s => s.Name == FenceScript)
                .SelectMany(s => s.Properties).OfType<IScriptObjectPropertyGetter>().Where(p => p.Name == "Hold").Select(p => p.Object.FormKey)).ToHashSet();
        Themes = main.Count == 1 ? ThemeStates.Read(main[0]) : ThemeStates.Read(new SkyrimMod(ModKey.FromFileName(MainName + ".esp"), SkyrimRelease.SkyrimSE));
        var elements = Themes.Themes.SelectMany(t => t.Elements).ToList();
        ElementMarkers = elements.ToDictionary(e => e.Marker, e => e);
        Carried = elements.SelectMany(e => e.Carries).ToHashSet();
        themeParents = Parents(ElementMarkers.Keys.Concat(Carried));
        followers = new(() => main.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(r => r.EnableParent != null)
            .ToLookup(r => Themes.Hall.StandsFor(r.EnableParent.Reference.FormKey)));
        progress = new(ReadProgress);
    }

    readonly Lazy<ILookup<FormKey, IPlacedObjectGetter>> followers;

    readonly IReadOnlySet<string> themeParents;

    readonly Lazy<IReadOnlySet<FormKey>> progress;

    /// Script properties that name what never shows where the plugin has it: what a sorting show throws from one chest to another, the holders of an earlier room that are
    /// emptied out of sight, and the sign that is carried to a stand before it shows.
    static readonly string[] Elsewhere = ["Goods", "Retired", "TrialSign"];

    /// <summary>The references of our plugins that start hidden and that the player's progress shows: a book to find, a crystal to light, the contract of
    /// someone to hire, or the marker that such things follow. A script or a form list names each of them: what nothing names was given up in some version,
    /// and stays hidden. What the themes and the levels of detail decide is not among them, nor what never shows where it stands: see <see cref="Elsewhere"/>.</summary>
    public IReadOnlySet<FormKey> Progress => progress.Value;

    IReadOnlySet<FormKey> ReadProgress()
    {
        var ours = mods.Where(m => m.ModKey.Name.StartsWith(MainName, StringComparison.Ordinal)).ToList();
        var scripted = ours.SelectMany(m => m.EnumerateMajorRecords()).Where(r => r is IHaveVirtualMachineAdapterGetter { VirtualMachineAdapter: not null }).ToList();
        var listed = ours.SelectMany(m => m.FormLists).SelectMany(l => l.Items).Select(i => i.FormKey).ToHashSet();
        var names = scripted.ToLookup(r => r.FormKey, r => ((IHaveVirtualMachineAdapterGetter)r).VirtualMachineAdapter.EnumerateFormLinks().Select(l => l.FormKey).ToHashSet());
        // A lectern put away for good, that nothing else names, brings its book back to nobody.
        var away = scripted.OfType<IPlacedObjectGetter>().Where(IsPutAway).Select(r => r.FormKey).Where(k => !listed.Contains(k) && !names.Any(l => l.Key != k && l.Any(n => n.Contains(k)))).ToHashSet();
        var adapters = scripted.Where(r => !away.Contains(r.FormKey)).Select(r => ((IHaveVirtualMachineAdapterGetter)r).VirtualMachineAdapter).ToList();
        var named = names.Where(l => !away.Contains(l.Key)).SelectMany(l => l).SelectMany(n => n).Concat(listed).ToHashSet();
        var elsewhere = adapters.SelectMany(a => a.Scripts).SelectMany(s => s.Properties).Where(p => Elsewhere.Contains(p.Name))
            .SelectMany(p => p is IScriptObjectListPropertyGetter list ? list.Objects.Select(o => o.Object.FormKey) : p is IScriptObjectPropertyGetter one ? [one.Object.FormKey] : []).ToHashSet();
        named.ExceptWith(elsewhere.Concat(ours.SelectMany(m => m.FormLists).Where(l => elsewhere.Contains(l.FormKey)).SelectMany(l => l.Items).Select(i => i.FormKey)));
        var decided = Themes.Of(new ThemeState.Bare());
        return ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(r => (r.MajorRecordFlagsRaw & StartsDisabled) != 0 && IsOurs(r))
            .Select(r => r.FormKey).Where(k => named.Contains(k) && !decided.ContainsKey(k)).ToHashSet();
    }

    static bool IsPutAway(IPlacedObjectGetter reference) => (reference.MajorRecordFlagsRaw & StartsDisabled) != 0 && reference.EnableParent == null
        && reference.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_RegisterStand") == true;

    /// <summary>What of <see cref="Progress"/> shows a piece: the piece itself, or the marker that it follows in the end. Null when nothing does.</summary>
    public FormKey? ShownBy(Piece piece)
    {
        for (var key = FormKey.Factory(piece.Id); ; )
        {
            if (Progress.Contains(key)) return key;
            if (!links.TryResolve<IPlacedObjectGetter>(key, out var reference) || reference.EnableParent is not { } parent) return null;
            key = parent.Reference.FormKey;
        }
    }

    /// <summary>The rooms of the Collection Hall that show in every state that does not say it (<see cref="ThemeState.Rooms"/>). All of them by default.</summary>
    public string Rooms { get; init; }

    /// <summary>The decoration themes of the main plugin; none in a plugin made before them.</summary>
    public ThemeStates Themes { get; }

    /// <summary>The marker of each element, and that element.</summary>
    public IReadOnlyDictionary<FormKey, ThemeStates.Element> ElementMarkers { get; }

    /// <summary>The layers that some element carries.</summary>
    public IReadOnlySet<FormKey> Carried { get; }

    /// <summary>A piece that an element shows: one of its own, or one of the castle through a layer it carries.</summary>
    public bool IsThemePiece(Piece piece) => piece.Parent != null && themeParents.Contains(piece.Parent);

    /// <summary>The markers, as <see cref="Piece.Parent"/> names them.</summary>
    public static IReadOnlySet<string> Parents(IEnumerable<FormKey> markers) => markers.Select(m => m.ToString()).ToHashSet();

    /// <summary>The states that every cell is judged in: a new game, everything bought with no element, then each theme with all its elements.
    /// A plugin made before the themes is judged as a new game, then everything bought in each of its styles.</summary>
    public IReadOnlyList<ThemeState> Judged => Themes.HasThemes ? Themes.Judged.ToList()
        : new ThemeState[] { new ThemeState.NewGame(), new ThemeState.Bare() }.Concat(Enumerable.Range(1, Math.Max(0, Styles - 1)).Select(s => new LegacyStyle(s))).ToList();

    /// <summary>Interior cells that our main plugin adds or changes, then the outside when it places something there.</summary>
    public IEnumerable<string> Cells => mods.Single(m => m.ModKey.Name == MainName).Cells.Records
        .SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Select(c => c.EditorID).Concat(Outside.References.Any(IsOurs) ? [CastleScenery.Outside.World] : []);

    /// <summary>The world around the castle.</summary>
    public Outside Outside { get; }

    static bool IsOurs(IPlacedGetter reference) => reference.FormKey.ModKey.Name.StartsWith(MainName, StringComparison.Ordinal);

    /// <summary>Whether our main plugin adds the cell, rather than changing one of the castle.</summary>
    public bool IsOurs(string cell) => cell != CastleScenery.Outside.World && Cell(cell).First().FormKey.ModKey.Name.StartsWith(MainName, StringComparison.Ordinal);

    /// <summary>Where each door that leads to the cell drops the player.</summary>
    public IReadOnlyList<Vector3> Arrivals(string cell)
    {
        var doors = References(cell).Select(r => r.FormKey).ToHashSet();
        return teleports.Where(t => doors.Contains(t.Door.FormKey)).Select(t => new Vector3(t.Position.X, t.Position.Y, t.Position.Z)).ToList();
    }

    /// <summary>The other cells of <see cref="Cells"/> that a reference of this one points at, or that point at one of its references, either way: a load
    /// door (where people arrive is read from the other side), an enable parent (most pieces of the themes follow a marker of the showroom), a linked
    /// reference, a script property. What one of them shows can follow from the other.</summary>
    public IEnumerable<string> Neighbours(string cell)
    {
        var placed = Cells.Distinct().ToDictionary(c => c, c => References(c).ToList());
        if (!placed.TryGetValue(cell, out var mine)) return [];
        var own = mine.Select(r => r.FormKey).ToHashSet();
        var pointedAt = Targets(mine).ToHashSet();
        return placed.Where(other => other.Key != cell && (other.Value.Any(r => pointedAt.Contains(r.FormKey)) || Targets(other.Value).Any(own.Contains)))
            .Select(other => other.Key).ToList();
    }

    static IEnumerable<FormKey> Targets(IEnumerable<IPlacedGetter> references) =>
        references.SelectMany(r => r.EnumerateFormLinks()).Where(l => !l.IsNull).Select(l => l.FormKey);

    /// <summary>Where each door that leads to the cell drops people, for any cell: read from the other side of its own doors.</summary>
    public IReadOnlyList<Vector3> ArrivalsByDoors(string cell) => References(cell).OfType<IPlacedObjectGetter>().Select(r => r.TeleportDestination).Where(t => t != null)
        .Select(t => links.TryResolve<IPlacedObjectGetter>(t.Door.FormKey, out var door) ? door.TeleportDestination : null).Where(t => t != null)
        .Select(t => new Vector3(t.Position.X, t.Position.Y, t.Position.Z)).ToList();

    /// <summary>Most styles that something can be bought in, the one it was built with included. 1 in a plugin with themes.</summary>
    int Styles => styles.Max(s => (int?)s.Count) ?? 1;

    /// <summary>The references that the state shows in the cell, its markers and lights included, the hidden stocks of the merchants, of the library, of the gardens and of the fence left out.</summary>
    /// <param name="state">A new game when left out.</param>
    public IReadOnlyList<IPlacedObjectGetter> Shown(string cell, ThemeState state = null)
    {
        state ??= new ThemeState.NewGame();
        state = state.Rooms == null ? state with { Rooms = Rooms } : state;
        var themes = decided.GetOrAdd(state, Themes.Of);
        int style = state is LegacyStyle legacy ? legacy.Number : 0;
        var shown = state.OthersBought ? bought.Concat(styles.Select(s => s[style < s.Count ? style : 0])).ToHashSet() : null;
        var hidden = state.OthersBought ? styles.SelectMany(s => s).Except(shown).ToHashSet() : null;
        var placed = new Dictionary<FormKey, IPlacedObjectGetter>();
        foreach (var reference in References(cell).OfType<IPlacedObjectGetter>()) placed[reference.FormKey] = reference;
        return placed.Values.Where(p => IsShown(p) && !stocks.Contains(p.FormKey)).ToList();

        // The marker is often in another cell.
        bool IsShown(IPlacedObjectGetter reference)
        {
            if (themes.TryGetValue(reference.FormKey, out bool on)) return on;
            if (shown?.Contains(reference.FormKey) == true) return true;
            if (state is ThemeState.Found found && Progress.Contains(reference.FormKey)) return found.Only == null || found.Only == reference.FormKey;
            if (hidden?.Contains(reference.FormKey) == true || (reference.MajorRecordFlagsRaw & StartsDisabled) != 0) return false;
            if (reference.EnableParent is not { } parent || !links.TryResolve<IPlacedObjectGetter>(parent.Reference.FormKey, out var leader)) return true;
            return IsShown(leader) != parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);
        }
    }

    /// <param name="state">A new game when left out.</param>
    /// <param name="withBoxes">Activators that nothing shows are read too, as boxes.</param>
    /// <param name="everywhere">Outside, all that stands around the castle. By default, only what stands near a reference of ours is read, and the ground.</param>
    public IReadOnlyList<Piece> Read(string cell, ThemeState state = null, bool withBoxes = false, bool everywhere = false)
    {
        bool outside = cell == CastleScenery.Outside.World;
        var shown = Shown(cell, state).Where(r => !outside || everywhere || nearOurs.Value.Contains(r.FormKey));
        var pieces = shown.Select(r => read.GetOrAdd((r.FormKey, withBoxes), _ => Read(r, IsOurs(r), withBoxes))).Where(p => p != null);
        return (outside ? pieces.Prepend(ground.Value) : pieces).ToList();
    }

    readonly Lazy<Piece> ground;
    /// The references outside that stand near one of ours, whatever the state shows: every state is judged among the same neighbours.
    readonly Lazy<IReadOnlySet<FormKey>> nearOurs;

    IReadOnlySet<FormKey> ReadNearOurs() => CastleScenery.Outside.Around(Outside.References.OfType<IPlacedObjectGetter>().ToList(),
        r => new Vector3(r.Placement.Position.X, r.Placement.Position.Y, r.Placement.Position.Z), RadiusOf, IsOurs).Select(r => r.FormKey).ToHashSet();

    /// How far a reference reaches around its position, from the bounds of its base. Null when they are not known.
    float? RadiusOf(IPlacedObjectGetter reference)
    {
        if (BaseOf(reference) is not IObjectBoundedGetter { ObjectBounds: { } bounds }) return null;
        float reach = Math.Max(new Vector3(bounds.First.X, bounds.First.Y, bounds.First.Z).Length(), new Vector3(bounds.Second.X, bounds.Second.Y, bounds.Second.Z).Length());
        return reach == 0 ? null : reach * (reference.Scale ?? 1);
    }

    /// <summary>Every reference of the cell, shown or not.</summary>
    public IReadOnlySet<FormKey> Placed(string cell) => References(cell).Select(r => r.FormKey).ToHashSet();

    /// <summary>The references of our main plugin that a marker shows and hides directly, in every cell, those of the rooms of the hall that may close among them.</summary>
    public IReadOnlyList<IPlacedObjectGetter> Followers(FormKey marker) => followers.Value[marker].ToList();

    /// <summary>The base object of a reference, null when it is not found.</summary>
    public ISkyrimMajorRecordGetter BaseOf(IPlacedObjectGetter reference) => links.TryResolve<ISkyrimMajorRecordGetter>(reference.Base.FormKey, out var item) ? item : null;

    /// <summary>The colour textures that the base of a reference gives to its shapes, by the name of the shape.</summary>
    public IReadOnlyDictionary<string, string> SkinOf(IPlacedObjectGetter reference)
    {
        var skin = new Dictionary<string, string>();
        foreach (var change in (BaseOf(reference) as IModeledGetter)?.Model?.AlternateTextures ?? [])
            if (links.TryResolve<ITextureSetGetter>(change.NewTexture.FormKey, out var set) && set.Diffuse?.GivenPath is { } path) skin[change.Name] = TextureCheck.TexturePath(path);
        return skin;
    }

    IEnumerable<IPlacedGetter> References(string cell) => cell == CastleScenery.Outside.World ? Outside.References : Cell(cell).SelectMany(c => c.Persistent.Concat(c.Temporary));

    /// <summary>A record that another one names, null when it is not found.</summary>
    public T Find<T>(FormKey key) where T : class, ISkyrimMajorRecordGetter => links.TryResolve<T>(key, out var item) ? item : null;

    /// The cell in each plugin that has it, the last one winning.
    IEnumerable<ICellGetter> Cell(string name) => mods.SelectMany(m => m.Cells.Records).SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Where(c => c.EditorID == name);

    Piece Read(IPlacedObjectGetter reference, bool isOurs, bool withBoxes) => ReadModel(reference, isOurs, withBoxes) is { } piece
        ? piece with { Parent = Themes.Hall.Decides(reference.EnableParent)?.ToString() } : null;

    Piece ReadModel(IPlacedObjectGetter reference, bool isOurs, bool withBoxes)
    {
        if (reference.Placement == null || !links.TryResolve<ISkyrimMajorRecordGetter>(reference.Base.FormKey, out var item)) return null;
        if (item is IActivatorGetter activator && string.IsNullOrEmpty(activator.Model?.File.ToString()))
            return withBoxes ? Box(reference, activator, isOurs) ?? Unreadable(reference, activator, isOurs, "") : null;
        if (item is not IModeledGetter { Model: { } model } || item is ILightGetter) return null;
        if ((item.MajorRecordFlagsRaw & IsMarker) != 0) return null; // Only the Creation Kit shows them.
        string path = GameFiles.ModelPath(model.File.ToString());
        var mesh = meshes[path];
        var (at, turn) = (reference.Placement.Position, reference.Placement.Rotation);
        if (mesh.Parts.Count == 0)
            return !withBoxes || item is not IActivatorGetter invisible ? null
                : mesh.Collision.Count > 0
                    ? new(reference.FormKey.ToString(), invisible.EditorID ?? invisible.FormKey.ToString(), path, mesh, new(at.X, at.Y, at.Z), Piece.Rotation(turn.X, turn.Y, turn.Z),
                        reference.Scale ?? 1, isOurs, !string.IsNullOrEmpty(invisible.Name?.String), false, true)
                    : Unreadable(reference, invisible, isOurs, path);

        return new(reference.FormKey.ToString(), item.EditorID ?? item.FormKey.ToString(), path, mesh, new(at.X, at.Y, at.Z), Piece.Rotation(turn.X, turn.Y, turn.Z), reference.Scale ?? 1, isOurs, IsUsed(item), item is IDoorGetter, IsSeat: IsSeat(item));
    }

    /// The game keeps its sheets of water among the activators: nobody clicks them.
    internal static bool IsUsed(ISkyrimMajorRecordGetter item) => item is IContainerGetter or IDoorGetter or IActivatorGetter { WaterType.IsNull: true } or IFurnitureGetter or IBookGetter;

    static bool IsSeat(ISkyrimMajorRecordGetter item) => item is IFurnitureGetter { Markers: { } places } && places.Any(p => p.EntryPoints?.Type == Furniture.AnimationType.Sit);

    /// <summary>An activator of ours that the player should use, but that has nothing the crosshair could meet: no model and no box, a model
    /// that is missing, or an invisible one without collision. Read without any collision, so that the reach check reports it instead of
    /// leaving it out. Null for the others, which nobody uses.</summary>
    static Piece Unreadable(IPlacedObjectGetter reference, IActivatorGetter activator, bool isOurs, string model)
    {
        if (!isOurs || string.IsNullOrEmpty(activator.Name?.String)) return null;
        var (at, turn) = (reference.Placement.Position, reference.Placement.Rotation);
        return new(reference.FormKey.ToString(), activator.EditorID ?? activator.FormKey.ToString(), model, Mesh.Empty, new(at.X, at.Y, at.Z), Piece.Rotation(turn.X, turn.Y, turn.Z),
            reference.Scale ?? 1, isOurs, true, false, true);
    }

    /// <summary>The box of an activator without a model, on the collision layer of its reference. The player uses it when it has a name.
    /// Spheres and planes are left out.</summary>
    public static Piece Box(IPlacedObjectGetter reference, IActivatorGetter activator, bool isOurs)
    {
        if (reference.Primitive is not { Type: PlacedPrimitive.TypeEnum.Box } primitive) return null;
        var half = new Vector3(primitive.Bounds.X, primitive.Bounds.Y, primitive.Bounds.Z) / 2; // Mutagen gives the whole size.
        var corners = Solid.Box(-half, half).ToList();
        int layer = reference.CollisionLayer is { } index ? (int)index : CollisionLayers.Unset;
        var mesh = new Mesh(Array.Empty<MeshPart>(), corners, Enumerable.Repeat(layer, corners.Count / 3).ToList());
        var (at, turn) = (reference.Placement.Position, reference.Placement.Rotation);
        return new(reference.FormKey.ToString(), activator.EditorID ?? activator.FormKey.ToString(), "", mesh, new(at.X, at.Y, at.Z), Piece.Rotation(turn.X, turn.Y, turn.Z),
            reference.Scale ?? 1, isOurs, !string.IsNullOrEmpty(activator.Name?.String), false, true);
    }
}

/// <summary>Everything bought, in one of the styles of decoration of a plugin made before the themes, by its number: 0, the style it was built
/// with, is <see cref="ThemeState.Bare"/>. Goes once no plugin has the <c>Styles</c> of <c>BSC_DecorKind</c>.</summary>
sealed record LegacyStyle(int Number) : ThemeState
{
    protected override string Name => $"Style{Number}";
}
