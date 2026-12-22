using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Something placed in a room.</summary>
/// <param name="Name">EditorID of its base object.</param>
/// <param name="IsOurs">Placed by one of our plugins, not by the castle.</param>
/// <param name="IsUsed">The player activates it: container, door, activator, crafting station or book.</param>
/// <param name="IsBox">An activator that nothing shows, only its collision: without a model, that the Creation Kit draws as a box, or with an
/// invisible one, such as the click trigger of the weapon plaques. It has no front.</param>
sealed record Piece(string Id, string Name, string Model, Mesh Mesh, Vector3 Position, Matrix4x4 Turn, float Scale, bool IsOurs, bool IsUsed, bool IsDoor, bool IsBox = false)
{
    IReadOnlyList<Vector3> body, collision;

    public IReadOnlyList<Vector3> Body => body ??= Mesh.Body.Select(ToRoom).ToList();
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

/// <summary>Reads the rooms as a new game shows them, or once everything is bought.</summary>
sealed class SceneReader
{
    const int StartsDisabled = 0x800, IsMarker = 0x800000;
    const string MainName = "BetterSkystoneCastle";
    readonly IReadOnlyList<ISkyrimModGetter> mods;
    readonly ILinkCache links;
    readonly MeshReader meshes;
    readonly IReadOnlyList<ITeleportDestinationGetter> teleports;
    /// Chests that hold the goods of a merchant: out of sight on purpose.
    readonly IReadOnlySet<FormKey> stocks;
    /// Markers that a purchase shows, and the ones of its styles, of which a single one is shown.
    readonly IReadOnlySet<FormKey> bought;
    /// Script properties that name what a purchase shows, or what a meal lays on the table: the plates that the player clicks.
    static readonly string[] Showing = { "Shown", "Laid" };
    readonly IReadOnlyList<IReadOnlyList<FormKey>> styles;

    public SceneReader(IReadOnlyList<ISkyrimModGetter> mods, MeshReader meshes)
    {
        this.mods = mods;
        this.meshes = meshes;
        links = mods.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        teleports = mods.Where(m => m.ModKey.Name.Contains("SkystoneCastle")).SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>())
            .Select(r => r.TeleportDestination).Where(t => t != null).ToList();
        var scripts = mods.Where(m => m.ModKey.Name == MainName).SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>())
            .SelectMany(r => r.VirtualMachineAdapter?.Scripts ?? []).SelectMany(s => s.Properties).ToList();
        bought = scripts.OfType<IScriptObjectPropertyGetter>().Where(p => Showing.Contains(p.Name)).Select(p => p.Object.FormKey).ToHashSet();
        styles = scripts.OfType<IScriptObjectListPropertyGetter>().Where(p => p.Name == "Styles").Select(p => (IReadOnlyList<FormKey>)p.Objects.Select(o => o.Object.FormKey).ToList()).ToList();
        stocks = mods.SelectMany(m => m.Factions).Select(f => f.MerchantContainer.FormKey).ToHashSet();
    }

    /// <summary>Interior cells that our main plugin adds or changes.</summary>
    public IEnumerable<string> Cells => mods.Single(m => m.ModKey.Name == MainName).Cells.Records
        .SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Select(c => c.EditorID);

    /// <summary>Where each door that leads to the cell drops the player.</summary>
    public IReadOnlyList<Vector3> Arrivals(string cell)
    {
        var doors = Cell(cell).SelectMany(c => c.Persistent.Concat(c.Temporary)).Select(r => r.FormKey).ToHashSet();
        return teleports.Where(t => doors.Contains(t.Door.FormKey)).Select(t => new Vector3(t.Position.X, t.Position.Y, t.Position.Z)).ToList();
    }

    /// <summary>Most styles that something can be bought in, the one it was built with included.</summary>
    public int Styles => styles.Max(s => (int?)s.Count) ?? 1;

    /// <param name="style">Everything is bought, and shown in this style if it has it, or as it was built. Null for a new game.</param>
    /// <param name="withBoxes">Activators that nothing shows are read too, as boxes.</param>
    public IReadOnlyList<Piece> Read(string cell, int? style = null, bool withBoxes = false)
    {
        var shown = style is { } number ? bought.Concat(styles.Select(s => s[number < s.Count ? number : 0])).ToHashSet() : null;
        var hidden = style == null ? null : styles.SelectMany(s => s).Except(shown).ToHashSet();
        var placed = new Dictionary<FormKey, (IPlacedObjectGetter Reference, bool IsOurs)>();
        foreach (var reference in Cell(cell).SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>())
            placed[reference.FormKey] = (reference, reference.FormKey.ModKey.Name.StartsWith(MainName, StringComparison.Ordinal));
        return placed.Values.Where(p => IsShown(p.Reference) && !stocks.Contains(p.Reference.FormKey)).Select(p => Read(p.Reference, p.IsOurs, withBoxes)).Where(p => p != null).ToList();

        // The marker is often in another cell.
        bool IsShown(IPlacedObjectGetter reference)
        {
            if (shown?.Contains(reference.FormKey) == true) return true;
            if (hidden?.Contains(reference.FormKey) == true || (reference.MajorRecordFlagsRaw & StartsDisabled) != 0) return false;
            if (reference.EnableParent is not { } parent || !links.TryResolve<IPlacedObjectGetter>(parent.Reference.FormKey, out var leader)) return true;
            return IsShown(leader) != parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);
        }
    }

    /// The cell in each plugin that has it, the last one winning.
    IEnumerable<ICellGetter> Cell(string name) => mods.SelectMany(m => m.Cells.Records).SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Where(c => c.EditorID == name);

    Piece Read(IPlacedObjectGetter reference, bool isOurs, bool withBoxes)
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

        bool isUsed = item is IContainerGetter or IDoorGetter or IActivatorGetter or IFurnitureGetter or IBookGetter;
        return new(reference.FormKey.ToString(), item.EditorID ?? item.FormKey.ToString(), path, mesh, new(at.X, at.Y, at.Z), Piece.Rotation(turn.X, turn.Y, turn.Z), reference.Scale ?? 1, isOurs, isUsed, item is IDoorGetter);
    }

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
