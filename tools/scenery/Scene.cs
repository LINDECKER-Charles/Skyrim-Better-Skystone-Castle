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
sealed record Piece(string Id, string Name, string Model, Mesh Mesh, Vector3 Position, Matrix4x4 Turn, float Scale, bool IsOurs, bool IsUsed, bool IsDoor)
{
    IReadOnlyList<Vector3> body, collision;

    public IReadOnlyList<Vector3> Body => body ??= Mesh.Body.Select(ToRoom).ToList();
    public IReadOnlyList<Vector3> Collision => collision ??= Mesh.Collision.Select(ToRoom).ToList();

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
        bought = scripts.OfType<IScriptObjectPropertyGetter>().Where(p => p.Name == "Shown").Select(p => p.Object.FormKey).ToHashSet();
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
    public IReadOnlyList<Piece> Read(string cell, int? style = null)
    {
        var shown = style is { } number ? bought.Concat(styles.Select(s => s[number < s.Count ? number : 0])).ToHashSet() : null;
        var hidden = style == null ? null : styles.SelectMany(s => s).Except(shown).ToHashSet();
        var placed = new Dictionary<FormKey, (IPlacedObjectGetter Reference, bool IsOurs)>();
        foreach (var reference in Cell(cell).SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>())
            placed[reference.FormKey] = (reference, reference.FormKey.ModKey.Name.StartsWith(MainName, StringComparison.Ordinal));
        return placed.Values.Where(p => IsShown(p.Reference) && !stocks.Contains(p.Reference.FormKey)).Select(p => Read(p.Reference, p.IsOurs)).Where(p => p != null).ToList();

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

    Piece Read(IPlacedObjectGetter reference, bool isOurs)
    {
        if (reference.Placement == null || !links.TryResolve<ISkyrimMajorRecordGetter>(reference.Base.FormKey, out var item)) return null;
        if (item is not IModeledGetter { Model: { } model } || item is ILightGetter) return null;
        if ((item.MajorRecordFlagsRaw & IsMarker) != 0) return null; // Only the Creation Kit shows them.
        string path = GameFiles.ModelPath(model.File.ToString());
        var mesh = meshes[path];
        if (mesh.Parts.Count == 0) return null;

        var (at, turn) = (reference.Placement.Position, reference.Placement.Rotation);
        bool isUsed = item is IContainerGetter or IDoorGetter or IActivatorGetter or IFurnitureGetter or IBookGetter;
        return new(reference.FormKey.ToString(), item.EditorID ?? item.FormKey.ToString(), path, mesh, new(at.X, at.Y, at.Z), Piece.Rotation(turn.X, turn.Y, turn.Z), reference.Scale ?? 1, isOurs, isUsed, item is IDoorGetter);
    }
}
