using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleNavmesh;

/// <summary>Writes the meshes that the cells of our plugin lack, and links their load doors on both sides. Everything written before is taken out first and
/// written again from the rooms and from the castle, never from itself: a second run gives the same plugin.</summary>
sealed class NavmeshWriter
{
    /// Names of our meshes in the file of the FormIDs start with this.
    const string Prefix = "nav:";
    readonly SkyrimMod mod;
    readonly RoomReader rooms;
    readonly FormKeyStore keys;
    readonly IReadOnlySet<FormKey> known;
    readonly INavigationMeshInfoMapGetter castleMap;
    readonly Dictionary<FormKey, (ICellGetter Cell, INavigationMeshGetter Mesh)> castleMeshes;
    readonly HashSet<FormKey> made = new();
    readonly List<string> problems = new();

    /// <param name="mod">Our main plugin.</param>
    /// <param name="rooms">Reads the rooms of that same plugin.</param>
    public NavmeshWriter(SkyrimMod mod, ISkyrimModGetter castle, RoomReader rooms, string keyFile)
    {
        (this.mod, this.rooms, Castle) = (mod, rooms, castle);
        keys = new(keyFile, mod.ModKey);
        var names = new FormKeyStore(keyFile, mod.ModKey); // Asking for a name marks it as used.
        known = names.Unused.Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Select(n => names[n]).ToHashSet();
        castleMap = castle.NavigationMeshInfoMaps.Single();
        castleMeshes = castle.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).SelectMany(c => c.NavigationMeshes.Select(m => (c, m))).ToDictionary(m => m.m.FormKey);
    }

    public IReadOnlyList<string> Problems => problems;

    public FormKeyStore Keys => keys;

    /// <summary>The castle plugin, and the rooms of our plugin.</summary>
    public ISkyrimModGetter Castle { get; }

    public RoomReader Rooms => rooms;

    /// Always in the same order: a plugin rebuilt from its text has its cells in another one.
    IEnumerable<Cell> Cells => mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).OrderBy(c => c.FormKey.ModKey.FileName.String, StringComparer.Ordinal).ThenBy(c => c.FormKey.ID);

    public void Write()
    {
        foreach (var cell in Cells.Where(c => c.FormKey.ModKey == mod.ModKey && c.Flags.HasFlag(Cell.Flag.IsInteriorCell)))
        {
            for (int i = cell.NavigationMeshes.Count - 1; i >= 0; i--)
                if (known.Contains(cell.NavigationMeshes[i].FormKey)) cell.NavigationMeshes.RemoveAt(i);
            if (cell.NavigationMeshes.Count > 0) Console.WriteLine($"{cell.EditorID}: left alone, it has a navigation mesh that this tool did not write");
            else WriteMeshes(cell);
        }
        foreach (var cell in Cells.Where(c => c.FormKey.ModKey != mod.ModKey)) LinkDoors(cell);
        var linked = Cells.Select(c => c.FormKey).ToHashSet();
        foreach (var door in rooms.Doors.Values.Where(d => d.Door.ModKey == mod.ModKey && !linked.Contains(d.Cell)).OrderBy(d => d.Door.ID))
            problems.Add($"the door {door.Door} stands outside: this tool only links the ones of interiors");
        LinkBack();
        WriteMap();
        // A next FormID among the looked-up ones, as a plugin built from its text has, is not kept: the Creation Kit would make records there.
        uint next = mod.ModHeader.Stats.NextFormID;
        mod.ModHeader.Stats.NextFormID = Math.Max(next < FormKeyStore.LookedUp ? next : 0, keys.NextFormID);
    }

    void WriteMeshes(Cell cell)
    {
        var room = rooms.Read(cell.EditorID, cell.FormKey);
        var ground = new Ground(room.Solids);
        var floor = FloorMesh.Build(room);
        foreach (var door in room.Doors.Where(d => Patches.FaceNear(floor, d.Arrival) < 0))
            if (DoorBridge.Reach(floor, door.Arrival, ground) is { } reached) floor = reached;
            else problems.Add($"{cell.EditorID}: no floor where the door {door.Door} leads, nor a free way to it");

        var meshes = Patches.Keep(floor, room.Doors, room.Standers);
        for (int i = 0; i < meshes.Count; i++)
        {
            // An index is 16 bits wide in the records.
            if (meshes[i].Points.Count > short.MaxValue || meshes[i].Faces.Count > short.MaxValue) throw new InvalidOperationException($"{cell.EditorID} is too large for one navigation mesh");
            var key = keys[Prefix + cell.EditorID + (i == 0 ? "" : $":{i + 1}")];
            made.Add(key);
            cell.NavigationMeshes.Add(MeshRecords.New(key, cell.FormKey, meshes[i]));
        }
        Console.WriteLine($"{cell.EditorID}: {meshes.Count} mesh(es), {meshes.Sum(m => m.Points.Count)} points, {meshes.Sum(m => m.Faces.Count)} triangles, {meshes.Sum(m => m.Doors.Count)} door(s), {meshes.Count(m => m.Doors.Count == 0)} island(s)");
    }

    /// The other side of our doors, in the meshes of the castle.
    void LinkDoors(Cell cell)
    {
        var doors = rooms.Doors.Values.Where(d => d.Cell == cell.FormKey && d.Door.ModKey == mod.ModKey).OrderBy(d => d.Door.ID).ToList();
        for (int i = cell.NavigationMeshes.Count - 1; i >= 0; i--)
        {
            var mesh = cell.NavigationMeshes[i];
            if (!castleMeshes.TryGetValue(mesh.FormKey, out var master) || !MeshRecords.IsExtension(mesh.Data, master.Mesh.Data))
            {
                if (doors.Count > 0) problems.Add($"{cell.EditorID}: {mesh.FormKey} was changed by hand, its doors are left as they are");
                return;
            }
            cell.NavigationMeshes.RemoveAt(i);
        }

        var ground = new Lazy<Ground>(() => new(rooms.Read(cell.EditorID, cell.FormKey).Solids));
        foreach (var door in doors)
        {
            var choices = cell.NavigationMeshes.Select(m => (Mesh: m, IsCopied: true))
                .Concat(castleMeshes.Values.Where(m => m.Cell.FormKey == cell.FormKey && cell.NavigationMeshes.All(c => c.FormKey != m.Mesh.FormKey)).Select(m => (Mesh: m.Mesh.DeepCopy(), IsCopied: false)))
                // The islands of the castle only hold one person each.
                .Where(m => m.Mesh.Data.DoorTriangles.Count > 0).Select(m => (m.Mesh, m.IsCopied, Shape: Shape.Of(m.Mesh.Data))).ToList();
            var chosen = choices.FirstOrDefault(m => Patches.FaceNear(m.Shape, door.Arrival) >= 0);
            if (chosen.Mesh == null) chosen = choices.Select(m => (m.Mesh, m.IsCopied, Shape: DoorBridge.Reach(m.Shape, door.Arrival, ground.Value))).FirstOrDefault(m => m.Shape != null);
            if (chosen.Mesh == null)
            {
                problems.Add($"{cell.EditorID}: no mesh of the castle where the door {door.Door} leads, nor a free way from one");
                continue;
            }

            int added = chosen.Shape.Faces.Count - chosen.Mesh.Data.Triangles.Count;
            MeshRecords.Extend(chosen.Mesh.Data, chosen.Shape);
            DerivedFields.Link(chosen.Mesh.Data, new(Patches.FaceNear(chosen.Shape, door.Arrival), door.Door));
            if (!chosen.IsCopied) cell.NavigationMeshes.Add(chosen.Mesh);
            Console.WriteLine($"{cell.EditorID}: door {door.Door} linked to {chosen.Mesh.FormKey}{(added > 0 ? $", with {added} triangles to reach it" : "")}");
        }
    }

    /// Each door also names the triangle that leads to it.
    void LinkBack()
    {
        var links = Cells.SelectMany(c => c.NavigationMeshes).SelectMany(m => m.Data.DoorTriangles.Select(d => (Door: d.Door.FormKey, Mesh: m.FormKey, Face: d.TriangleBeforeDoor)))
            .GroupBy(l => l.Door).ToDictionary(g => g.Key, g => g.First());
        foreach (var door in Cells.SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObject>().Where(r => r.FormKey.ModKey == mod.ModKey && r.TeleportDestination != null))
            door.NavigationDoorLink = links.TryGetValue(door.FormKey, out var link) ? new() { NavMesh = { FormKey = link.Mesh }, TeleportMarkerTriangle = link.Face } : null;
    }

    /// Our part of the map of all the meshes. As every plugin saved by the Creation Kit, it also repeats the few meshes that the paths between
    /// regions go through, and those paths: here, the ones of the castle, which come just before ours.
    void WriteMap()
    {
        var previous = mod.NavigationMeshInfoMaps.SelectMany(m => m.MapInfos).GroupBy(i => i.NavigationMesh.FormKey).ToDictionary(g => g.Key, g => g.Last());
        var written = Cells.SelectMany(c => c.NavigationMeshes.Select(m => (Cell: c.FormKey, Mesh: m))).ToList();
        mod.NavigationMeshInfoMaps.Clear();
        if (written.Count == 0) return;

        var map = new NavigationMeshInfoMap(castleMap.FormKey, SkyrimRelease.SkyrimSE) { NavMeshVersion = DerivedFields.Version, PreferredPathing = castleMap.PreferredPathing.DeepCopy() };
        var crossed = castleMap.PreferredPathing.NavmeshTree.Select(n => n.NavMesh.FormKey).ToHashSet();
        map.MapInfos.AddRange(castleMap.MapInfos.Where(i => crossed.Contains(i.NavigationMesh.FormKey)).Select(i => i.DeepCopy()));
        map.MapInfos.AddRange(written.Select(w => Info(w.Cell, w.Mesh, previous)));
        mod.NavigationMeshInfoMaps.Add(map);
    }

    NavigationMapInfo Info(FormKey cell, INavigationMeshGetter mesh, IReadOnlyDictionary<FormKey, NavigationMapInfo> previous)
    {
        if (made.Contains(mesh.FormKey) || !castleMeshes.TryGetValue(mesh.FormKey, out var master))
            return !made.Contains(mesh.FormKey) && previous.TryGetValue(mesh.FormKey, out var byHand) ? byHand : DerivedFields.Info(mesh.FormKey, cell, mesh.Data);

        // As the castle has it, with the doors of the copy.
        var info = castleMap.MapInfos.Single(i => i.NavigationMesh.FormKey == mesh.FormKey).DeepCopy();
        info.LinkedDoors.SetTo(DerivedFields.Info(mesh.FormKey, cell, mesh.Data).LinkedDoors);
        if (mesh.Data.Vertices.Count > master.Mesh.Data.Vertices.Count) info.Point = DerivedFields.Centre(mesh.Data);
        return info;
    }
}
