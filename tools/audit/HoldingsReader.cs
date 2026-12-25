using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Reads the <see cref="Holdings"/> of a build. Every reference of ours, and each one of the castle that we change, is judged by its base and its scripts:
/// no list of rooms to keep up to date.</summary>
sealed class HoldingsReader
{
    /// <summary>Side of the squares that a floor is told in.</summary>
    public const int Square = 128;

    /// How far from where he walks the player takes something: across, up, and down to what lies lower than his feet.
    const float Arm = 200, Up = 260, Down = 100;

    const int Persistent = 0x400, StartsDisabled = 0x800;

    /// <summary>Scripts of the game and of the castle that remember what was put on a stand.</summary>
    static readonly string[] Stands =
    [
        "WeaponRackActivateSCRIPT", "WeaponRackTriggerSCRIPT", "PlayerBookShelfTriggerSCRIPT", "LA_ArmorHolderScript", "LA_WeaponHolderScript", "LA_GemHolderScript", "LA_DragonClawHolderScript",
        "LA_DBMaskHolderScript", "LA_BookHolderScript", "LA_ScrollScript", "LA_MaskBust", "dunLabyrinthianMaskBustSCRIPT", "dunLabyrinthianUltraMaskBustSCRIPT",
    ];

    const string Mannequin = "MannequinActivatorSCRIPT", Ours = "BSC_";

    /// <summary>Scripts that only show what others hold, or that the plugin alone decides: nothing is lost with one of them. A script that is not here is held to its place.</summary>
    static readonly HashSet<string> OnlyShow =
    [
        "BSC_CollectionPiece", "BSC_CollectionSpot", "BSC_GlassPiece", "BSC_LibraryBook", "BSC_LibraryPlace", "BSC_UniqueSpot", "BSC_UniqueSuit", "BSC_ReplicaPiece", "BSC_GardenSoil", "BSC_Crop",
        "BSC_ShardTravel", "BSC_MissingShard", "BSC_ThemeStand", "BSC_WorksOffer", "BSC_Air", "BSC_RoomAir", "BSC_Plate", "BSC_RegisterStand", "BSC_HiddenShapes", "BSC_Fixture", "BSC_ShowroomSign", "BSC_SkyZone",
    ];

    readonly PluginSet plugins;
    readonly Dictionary<FormKey, (IPlacedGetter Placed, ICellGetter Cell)> placed = new();
    readonly HashSet<FormKey> touched = new();
    readonly Dictionary<FormKey, List<Vector3[]>> floors = new();

    /// <param name="asCastle">Reads the castle alone, for what this build changes of it.</param>
    HoldingsReader(PluginSet plugins, bool asCastle = false)
    {
        this.plugins = plugins;
        var meshes = new Dictionary<FormKey, (FormKey Cell, INavigationMeshGetter Mesh)>();
        foreach (var mod in asCastle ? [plugins.Castle] : plugins.Ours.Prepend(plugins.Castle))
            foreach (var cell in mod.EnumerateMajorRecords<ICellGetter>())
            {
                foreach (var piece in cell.Persistent.Concat(cell.Temporary))
                {
                    placed[piece.FormKey] = (piece, cell);
                    if (mod != plugins.Castle) touched.Add(piece.FormKey);
                }
                foreach (var mesh in cell.NavigationMeshes) meshes[mesh.FormKey] = (cell.FormKey, mesh);
            }
        if (asCastle) touched.UnionWith(plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).SelectMany(c => c.Persistent.Concat(c.Temporary)).Select(p => p.FormKey).Where(placed.ContainsKey));
        foreach (var (cell, mesh) in meshes.Values.Where(m => m.Mesh.Data != null && !m.Mesh.IsDeleted))
        {
            if (!floors.TryGetValue(cell, out var floor)) floors[cell] = floor = [];
            var corners = mesh.Data.Vertices.Select(Placing.ToVector).ToList();
            floor.AddRange(mesh.Data.Triangles.Select(t => new[] { corners[t.Vertices.X], corners[t.Vertices.Y], corners[t.Vertices.Z] }));
        }
    }

    public static Holdings Read(PluginSet plugins) => Read(plugins, out _);

    /// <param name="reach">Whether this build lets the player take what lies at a point of one of its cells; null when nothing says where people walk on that storey: a mesh may leave one out.</param>
    public static Holdings Read(PluginSet plugins, out Func<FormKey, Vector3, bool?> reach)
    {
        var reader = new HoldingsReader(plugins);
        reach = reader.IsWithin;
        return new(
            Holdings.Sorted(reader.Holders()),
            Holdings.Sorted(reader.Chests()),
            Holdings.Sorted(reader.Scripts()),
            Holdings.Sorted(plugins.Ours.SelectMany(m => m.EnumerateMajorRecords().Where(r => r.FormKey.ModKey == m.ModKey && IsKept(r))).Select(r => KeyValuePair.Create(r.FormKey.ToString(), TypeOf(r)))),
            Holdings.Sorted(plugins.Ours.SelectMany(m => m.Quests).Where(q => q.Aliases.Count > 0).Select(q => KeyValuePair.Create(q.FormKey.ToString(), q.Aliases.Select(a => (int)a.ID).Order().ToArray()))),
            Holdings.Sorted(reader.Rooms()));
    }

    /// <summary>The holders of the castle that this build changes, as the castle has them.</summary>
    public static SortedDictionary<string, Holdings.Holder> OfCastle(PluginSet plugins) => Holdings.Sorted(new HoldingsReader(plugins, asCastle: true).Holders());

    /// What a bag, a chest or a save keeps by its own FormID.
    static bool IsKept(IMajorRecordGetter record) => record switch
    {
        IMiscItemGetter or IArmorGetter or IWeaponGetter or IBookGetter or IKeyGetter or IIngestibleGetter or IIngredientGetter or IAmmunitionGetter or ISoulGemGetter or IScrollGetter => true,
        ILightGetter light => light.Flags.HasFlag(Light.Flag.CanBeCarried),
        IGlobalGetter or IContainerGetter => true,
        _ => false,
    };

    static string TypeOf(IMajorRecordGetter record) => record.Registration.Name;

    // ---- Holders

    IEnumerable<KeyValuePair<string, Holdings.Holder>> Holders()
    {
        foreach (var key in touched)
        {
            if (!placed.TryGetValue(key, out var found) || found.Placed.IsDeleted) continue;
            var (piece, cell) = found;
            FormKey kind = piece switch { IPlacedObjectGetter o => o.Base.FormKey, IPlacedNpcGetter n => n.Base.FormKey, _ => FormKey.Null };
            plugins.Links.TryResolve<IContainerGetter>(kind, out var box);
            string name = box != null ? "container" : KindOf(piece, kind);
            if (name == null) continue;
            var at = Placing.ToVector(piece.Placement.Position);
            yield return new(key.ToString(), new(name, kind.ToString(), cell.FormKey.ToString(), [MathF.Round(at.X, 1), MathF.Round(at.Y, 1), MathF.Round(at.Z, 1)],
                Has(piece, Persistent), IsHidden(piece), FollowOf(piece), box?.Flags.HasFlag(Container.Flag.Respawns) == true, IsWithin(cell.FormKey, at),
                box?.Items is { Count: > 0 } items ? items.Select(i => $"{i.Item.Item.FormKey} {i.Item.Count}").Order(StringComparer.Ordinal).ToArray() : null));
        }
    }

    string KindOf(IPlacedGetter piece, FormKey kind)
    {
        var scripts = ScriptsOf(piece, kind).Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return scripts.Contains(Mannequin) ? Mannequin : Stands.FirstOrDefault(scripts.Contains);
    }

    IEnumerable<IScriptEntryGetter> ScriptsOf(IPlacedGetter piece, FormKey kind)
    {
        // The reference has the last word on a script that its base has too.
        var own = (piece as IHaveVirtualMachineAdapterGetter)?.VirtualMachineAdapter?.Scripts ?? [];
        var shared = plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(kind, out var found) && found is IHaveVirtualMachineAdapterGetter { VirtualMachineAdapter: { } adapter } ? adapter.Scripts : [];
        return own.Concat(shared.Where(s => own.All(o => !Same(o.Name, s.Name))));
    }

    static bool Same(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    static bool Has(IPlacedGetter piece, int flag) => (piece.MajorRecordFlagsRaw & flag) != 0;

    static string FollowOf(IPlacedGetter piece) =>
        piece.EnableParent is { } parent ? (IsOpposite(parent) ? "!" : "") + parent.Reference.FormKey : null;

    static bool IsOpposite(IEnableParentGetter parent) => parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);

    bool IsHidden(IPlacedGetter piece, int depth = 0)
    {
        if (Has(piece, StartsDisabled)) return true;
        if (piece.EnableParent is not { } parent || depth > 9 || !placed.TryGetValue(parent.Reference.FormKey, out var marker)) return false;
        return IsHidden(marker.Placed, depth + 1) != IsOpposite(parent);
    }

    // ---- Chests

    IEnumerable<KeyValuePair<string, string[]>> Chests() =>
        from script in Instances()
        from property in new[] { "Items", "Variants", "Titles" }
        where plugins.Sources.Extends(script.Entry.Name, "BSC_CollectionVault") || plugins.Sources.Extends(script.Entry.Name, "BSC_LibraryVault")
        let known = Expand(script.Entry.One(property)).ToList()
        where known.Count > 0
        group known by script.Record into chest
        select KeyValuePair.Create(chest.Key.ToString(), chest.SelectMany(k => k).Select(k => k.ToString()).Distinct().Order(StringComparer.Ordinal).ToArray());

    /// The records of a list, those of the lists inside it included, without the references that it names.
    IEnumerable<FormKey> Expand(FormKey list)
    {
        if (!plugins.Links.TryResolve<IFormListGetter>(list, out var found)) return [];
        return found.Items.Select(i => i.FormKey).Where(k => !placed.ContainsKey(k)).SelectMany(k => plugins.Links.TryResolve<IFormListGetter>(k, out _) ? Expand(k) : [k]);
    }

    // ---- Scripts

    IEnumerable<(FormKey Record, IScriptEntryGetter Entry)> Instances()
    {
        foreach (var key in touched)
            if (placed[key] is var (piece, _) && !piece.IsDeleted)
                foreach (var script in ScriptsOf(piece, (piece as IPlacedObjectGetter)?.Base.FormKey ?? (piece as IPlacedNpcGetter)?.Base.FormKey ?? FormKey.Null)) yield return (key, script);
        foreach (var quest in plugins.Ours.SelectMany(m => m.Quests))
            foreach (var script in quest.VirtualMachineAdapter?.Scripts ?? []) yield return (quest.FormKey, script);
    }

    IEnumerable<KeyValuePair<string, SortedDictionary<string, string[]>>> Scripts() =>
        from script in Instances()
        where script.Entry.Name.StartsWith(Ours, StringComparison.OrdinalIgnoreCase) && !OnlyShow.Contains(script.Entry.Name)
        select KeyValuePair.Create($"{script.Record} {script.Entry.Name}", Holdings.Sorted(script.Entry.Properties.Select(p => KeyValuePair.Create(p.Name, NamedBy(p))).Where(p => p.Value.Length > 0)));

    static string[] NamedBy(IScriptPropertyGetter property) => property switch
    {
        IScriptObjectPropertyGetter one when !one.Object.IsNull => [one.Object.FormKey.ToString()],
        IScriptObjectListPropertyGetter many => many.Objects.Select(o => o.Object.FormKey.ToString()).ToArray(),
        _ => [],
    };

    // ---- Rooms

    IEnumerable<KeyValuePair<string, Holdings.Room>> Rooms()
    {
        var doors = placed.Values.Where(p => !p.Placed.IsDeleted && p.Placed is IPlacedObjectGetter { TeleportDestination: not null })
            .Select(p => (From: p.Cell.FormKey, To: ((IPlacedObjectGetter)p.Placed).TeleportDestination.Door.FormKey)).ToList();
        foreach (var cell in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey.ModKey == m.ModKey)))
            yield return new(cell.FormKey.ToString(), new(cell.EditorID, !NeverResets(cell),
                doors.Count(d => d.From != cell.FormKey && placed.TryGetValue(d.To, out var door) && door.Cell.FormKey == cell.FormKey), FloorOf(cell.FormKey)));
    }

    bool NeverResets(ICellGetter cell) => plugins.Links.TryResolve<IEncounterZoneGetter>(cell.EncounterZone.FormKey, out var zone) && zone.Flags.HasFlag(EncounterZone.Flag.NeverResets);

    int[] FloorOf(FormKey cell)
    {
        var squares = new SortedSet<(int X, int Y, int Z)>();
        foreach (var triangle in floors.GetValueOrDefault(cell) ?? [])
        {
            var (low, high) = (triangle.Aggregate(Vector3.Min), triangle.Aggregate(Vector3.Max));
            for (int x = (int)MathF.Ceiling(low.X / Square); x * Square <= high.X; x++)
                for (int y = (int)MathF.Ceiling(low.Y / Square); y * Square <= high.Y; y++)
                    if (HeightAt(triangle, x * Square, y * Square) is { } z) squares.Add((x, y, (int)MathF.Round(z)));
        }
        return squares.SelectMany(s => new[] { s.X, s.Y, s.Z }).ToArray();
    }

    /// Null when nothing says where people walk on that storey.
    bool? IsWithin(FormKey cell, Vector3 at)
    {
        if (!floors.TryGetValue(cell, out var floor)) return null;
        var feet = floor.Select(t => Nearest(t, at)).Where(f => at.Z - f.Z is <= Up and >= -Down).ToList();
        return feet.Count == 0 ? null : feet.Any(f => Vector2.Distance(new(f.X, f.Y), new(at.X, at.Y)) <= Arm);
    }

    /// The point of a triangle that is nearest seen from above.
    static Vector3 Nearest(Vector3[] triangle, Vector3 at)
    {
        if (HeightAt(triangle, at.X, at.Y) is { } inside) return new(at.X, at.Y, inside);
        return Enumerable.Range(0, 3).Select(i => OnEdge(triangle[i], triangle[(i + 1) % 3])).MinBy(p => Vector2.DistanceSquared(new(p.X, p.Y), new(at.X, at.Y)));

        Vector3 OnEdge(Vector3 from, Vector3 to)
        {
            var (along, away) = (new Vector2(to.X - from.X, to.Y - from.Y), new Vector2(at.X - from.X, at.Y - from.Y));
            float length = along.LengthSquared();
            return Vector3.Lerp(from, to, length == 0 ? 0 : Math.Clamp(Vector2.Dot(along, away) / length, 0, 1));
        }
    }

    /// Height of a triangle above a point, null beside it.
    static float? HeightAt(Vector3[] t, float x, float y)
    {
        float area = (t[1].Y - t[2].Y) * (t[0].X - t[2].X) + (t[2].X - t[1].X) * (t[0].Y - t[2].Y);
        if (area == 0) return null;
        float a = ((t[1].Y - t[2].Y) * (x - t[2].X) + (t[2].X - t[1].X) * (y - t[2].Y)) / area, b = ((t[2].Y - t[0].Y) * (x - t[2].X) + (t[0].X - t[2].X) * (y - t[2].Y)) / area;
        return a < 0 || b < 0 || a + b > 1 ? null : a * t[0].Z + b * t[1].Z + (1 - a - b) * t[2].Z;
    }
}
