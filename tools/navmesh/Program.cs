using CastleWorks;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleNavmesh;

/// <summary>Called by tools/navmesh.ps1. See the README for the commands.</summary>
static class NavmeshProgram
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    static readonly string[] GameMasters = { "Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" };

    /// Arguments that each command cannot do without, itself included.
    static readonly IReadOnlyDictionary<string, int> Needed = new Dictionary<string, int> { ["apply"] = 7, ["check"] = 6, ["verify"] = 2, ["picture"] = 6, ["prove"] = 3 };

    static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0 && Needed.TryGetValue(args[0], out int needed) && args.Length < needed) throw new InvalidOperationException($"{args[0]} needs {needed - 1} argument(s), see tools/navmesh/README.md");
            return args.ElementAtOrDefault(0) switch
            {
                "apply" => Apply(args[1], args[2], args[3], args[4], args[5], args[6], args[7..]),
                "check" => Check(args[1], args[2], args[3], args[4], args[5], args[6..]),
                "verify" => Verify(args[1]),
                "picture" => Draw(args[1], args[2], args[3], args[4], args[5], args[6..]),
                "prove" => Prove(args[1], args[2]),
                _ => throw new InvalidOperationException($"unknown command {args.ElementAtOrDefault(0)}"),
            };
        }
        catch (InvalidOperationException problem)
        {
            Console.Error.WriteLine("navmesh: " + problem.Message);
            return 1;
        }
    }

    /// apply <game Data> <castle plugin> <folder of our built plugins> <plugin in> <plugin out> <key file> [other masters of our plugins]
    static int Apply(string gameData, string castleFile, string ours, string input, string output, string keyFile, string[] others)
    {
        var (mod, writer, order) = Generate(gameData, castleFile, ours, input, keyFile, others);
        if (Report([.. writer.Problems, .. StoreyCheck.Run(mod, writer.Rooms)]) > 0) return 1;
        mod.WriteToBinary(output, new BinaryWriteParameters { MastersListOrdering = new MastersListOrderingByLoadOrder(order), NextFormID = NextFormIDOption.NoCheck });
        writer.Keys.Save();
        Console.WriteLine("navmesh: written");
        return 0;
    }

    /// check <game Data> <castle plugin> <folder of our built plugins> <plugin> <key file> [other masters of our plugins]: writes nothing
    static int Check(string gameData, string castleFile, string ours, string plugin, string keyFile, string[] others)
    {
        var (mod, writer, _) = Generate(gameData, castleFile, ours, plugin, keyFile, others);
        var problems = writer.Problems.ToList();
        problems.AddRange(Clearance(mod, writer.Castle, writer.Rooms, writer.Keys));
        problems.AddRange(VisitCheck.Run(mod, writer.Castle, writer.Rooms));
        problems.AddRange(StoreyCheck.Run(mod, writer.Rooms));
        var (was, now) = (Records(SkyrimMod.CreateFromBinary(plugin, Release)), Records(mod));
        problems.AddRange(now.Keys.Except(was.Keys).Select(k => $"{k} is missing"));
        problems.AddRange(was.Keys.Except(now.Keys).Select(k => $"{k} should no longer be there"));
        problems.AddRange(was.Keys.Intersect(now.Keys).Where(k => !was[k].Equals(now[k])).Select(k => $"{k} is out of date"));
        if (Report(problems) > 0) return 1;
        Console.WriteLine("navmesh: up to date");
        return 0;

        static Dictionary<FormKey, IMajorRecordGetter> Records(ISkyrimModGetter mod) => mod.NavigationMeshInfoMaps.Cast<IMajorRecordGetter>()
            .Concat(mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).SelectMany(c => c.NavigationMeshes)).ToDictionary(r => r.FormKey);
    }

    /// verify <plugin>
    static int Verify(string plugin)
    {
        var mod = SkyrimMod.CreateFromBinaryOverlay(plugin, Release);
        int problems = Report(Verifier.Problems(mod));
        Console.WriteLine($"navmesh: {mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Sum(c => c.NavigationMeshes.Count)} mesh(es) checked, {problems} problem(s)");
        return problems == 0 ? 0 : 1;
    }

    /// picture <game Data> <castle plugin> <folder of our built plugins> <plugin> <folder of the pictures> [other masters of our plugins]: the meshes as the plugin has them
    static int Draw(string gameData, string castleFile, string ours, string plugin, string folder, string[] others)
    {
        var (mod, _, rooms, _) = Load(gameData, castleFile, ours, plugin, others);
        Directory.CreateDirectory(folder);
        foreach (var cell in mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Where(c => c.NavigationMeshes.Count > 0))
        {
            string file = Path.Combine(folder, cell.EditorID + ".png");
            TopView.Save(file, rooms.Read(cell.EditorID, cell.FormKey), cell.NavigationMeshes.Select(m => Shape.Of(m.Data)).ToList());
            Console.WriteLine(file);
        }
        return 0;
    }

    /// prove <game Data> <castle plugin>
    static int Prove(string gameData, string castleFile)
    {
        var mods = new[] { Path.Combine(gameData, GameMasters[0]), castleFile }.Select(Open).ToList();
        var arrivals = Doorways.Read(mods).ToDictionary(d => d.Key, d => d.Value.Arrival);
        foreach (var line in mods.SelectMany(m => Proof.Run(m, arrivals))) Console.WriteLine(line);
        return 0;
    }

    static (SkyrimMod Mod, NavmeshWriter Writer, IEnumerable<ModKey> Order) Generate(string gameData, string castleFile, string ours, string plugin, string keyFile, string[] others)
    {
        var (mod, castle, rooms, order) = Load(gameData, castleFile, ours, plugin, others);
        var writer = new NavmeshWriter(mod, castle, rooms, keyFile);
        writer.Write();
        return (mod, writer, order);
    }

    /// Our plugin is read whole, so that it can be written over itself. The others are only looked at.
    static (SkyrimMod Mod, ISkyrimModGetter Castle, RoomReader Rooms, IReadOnlyList<ModKey> Order) Load(string gameData, string castleFile, string ours, string plugin, string[] others)
    {
        var masterFiles = GameMasters.Select(m => Path.Combine(gameData, m)).Append(castleFile).Concat(others.Where(o => Path.GetFullPath(o) != Path.GetFullPath(castleFile))).ToList();
        var patchFiles = Directory.GetFiles(ours, Path.GetFileNameWithoutExtension(plugin) + "-*.esp").Order(StringComparer.OrdinalIgnoreCase).ToList();
        var mod = SkyrimMod.CreateFromBinary(plugin, Release);
        var masters = masterFiles.Select(Open).ToList();
        IReadOnlyList<ISkyrimModGetter> all = [.. masters, mod, .. patchFiles.Select(Open)];
        var read = all.Select(m => m.ModKey).ToHashSet();
        foreach (var missing in all.Skip(masters.Count).SelectMany(m => m.ModHeader.MasterReferences).Select(m => m.Master).Where(m => !read.Contains(m)).Distinct().OrderBy(m => m.FileName.String))
            Console.WriteLine($"{missing}: not given, the floor goes through its pieces");
        var meshes = new MeshReader(new GameFiles([.. masterFiles, plugin, .. patchFiles], ours));
        return (mod, masters[GameMasters.Length], new RoomReader(all, meshes), masters.Select(m => m.ModKey).ToList());
    }

    /// <summary>The pieces that the elements of the themes bring into the cells of the castle, against the castle's own meshes.</summary>
    static IEnumerable<string> Clearance(ISkyrimModGetter mod, ISkyrimModGetter castle, RoomReader rooms, FormKeyStore keys)
    {
        var scenes = rooms.Scenes;
        if (!scenes.Themes.HasThemes) return [];
        // theme:<T>:restyle:<E>:<FormKey of the original>: the copy stands for that piece of Lazz.
        var restyled = keys.ThemeIds.Values.SelectMany(ids => ids).Where(k => k.Key.Split(':', 5) is [_, _, "restyle", _, _])
            .ToDictionary(k => new FormKey(mod.ModKey, k.Value).ToString(), k => k.Key.Split(':', 5)[4]);
        var problems = new List<string>();
        var markers = SceneReader.Parents(scenes.ElementMarkers.Keys);
        var castleCells = castle.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).ToDictionary(c => c.FormKey);
        foreach (var cell in mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Where(c => castleCells.ContainsKey(c.FormKey)).OrderBy(c => c.EditorID, StringComparer.Ordinal))
        {
            var ourMeshes = cell.NavigationMeshes.ToDictionary(m => m.FormKey);
            var floors = castleCells[cell.FormKey].NavigationMeshes.Select(m => ourMeshes.GetValueOrDefault(m.FormKey) ?? m).Concat(ourMeshes.Values.Where(m => m.FormKey.ModKey == mod.ModKey))
                .Select(m => Shape.Of(m.Data)).ToList();
            var judged = scenes.Judged.SelectMany(s => scenes.Read(cell.EditorID, s)).Where(p => p.IsOurs && p.Parent != null && markers.Contains(p.Parent)).DistinctBy(p => p.Id).ToList();
            if (judged.Count == 0) continue;
            var states = scenes.Judged.Where(s => s is ThemeState.Theme).Select(s => (State: s, Cuts: Cut.Among(scenes.Shown(cell.EditorID, s)).Where(c => c.Parent != null && markers.Contains(c.Parent)).ToList())).ToList();
            var result = ClearanceCheck.Run(floors, judged, scenes.Read(cell.EditorID, new ThemeState.AsBuilt()), restyled, states.SelectMany(s => s.Cuts).Distinct().ToList());
            foreach (var line in result.Exempted) Console.WriteLine($"{cell.EditorID}: {line}");
            problems.AddRange(result.Problems.Select(p => $"{cell.EditorID}: {p}"));
            var doors = scenes.Arrivals(cell.EditorID).Select(a => new WayMap.Place("the door", a)).ToList();
            var posts = rooms.Posts(cell.FormKey);
            problems.AddRange(states.SelectMany(s => ClearanceCheck.Closed(floors, s.Cuts, doors, posts).Select(p => $"{cell.EditorID}, {s.State}: {p}")));
            Console.WriteLine($"{cell.EditorID}: {judged.Count} piece(s) of the themes kept clear of the castle's floor, {result.Exempted.Count} at the place of the castle's own, {states.Sum(s => s.Cuts.Count)} to walk around");
        }
        return problems;
    }

    static ISkyrimModGetter Open(string file) => SkyrimMod.CreateFromBinaryOverlay(file, Release);

    static int Report(IReadOnlyCollection<string> problems)
    {
        foreach (var problem in problems) Console.WriteLine("PROBLEM " + problem);
        return problems.Count;
    }
}
