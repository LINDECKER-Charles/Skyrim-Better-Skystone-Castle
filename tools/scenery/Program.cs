using System.Numerics;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Called by tools/scenery.ps1. See the README for the commands.</summary>
static class SceneryProgram
{
    static int Main(string[] args)
    {
        try
        {
            return args[0] switch
            {
                "check" => Check(args[1], args[2], args[3], args[4..]),
                "sheet" => Sheet(args[1], args[2], args[3..]),
                "textures" => Textures(args[1..]),
                _ => throw new InvalidOperationException($"unknown command {args[0]}"),
            };
        }
        catch (InvalidOperationException problem)
        {
            Console.Error.WriteLine("scenery: " + problem.Message);
            return 1;
        }
    }

    /// check <folder of our built files> <one cell, or * for all> <cell to leave out, or -> <plugins in load order, ours last>
    /// [--versions <other copies of the masters>]
    static int Check(string ours, string only, string skipped, string[] args)
    {
        var (plugins, versions) = SplitVersions(args);
        var mods = plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var reader = new SceneReader(mods, new MeshReader(new GameFiles(plugins, ours, versions)));
        var layers = CollisionLayers.Read(mods);
        var reviews = Reviews.Load(Path.Combine(AppContext.BaseDirectory, "models.json"));
        int problems = 0;
        foreach (var cell in reader.Cells.Where(c => c != skipped && (only == "*" || c == only)))
        {
            // As a new game shows it, then with everything bought, in each style.
            var known = new HashSet<string>();
            var found = new HashSet<string>();
            var rooms = Enumerable.Range(0, reader.Styles).Select(s => (int?)s).Prepend(null).Select(s => reader.Read(cell, s, withBoxes: true)).ToList();
            var arrivals = reader.Arrivals(cell);
            found.UnionWith(ReachCheck.Problems(rooms[0], rooms[1], arrivals, layers));
            found.UnionWith(new SealCheck(rooms[1], new ReachCheck(rooms[1], layers: layers).Standing(arrivals)).Problems());
            var accepted = new PlacementCheck(rooms[1], reviews).Accepted(rooms.Skip(2).SelectMany(r => r).Where(p => p.IsOurs).Select(p => p.Position));
            foreach (var pieces in rooms) found.UnionWith(new PlacementCheck(pieces, reviews).Problems(known, accepted));
            foreach (var problem in found) Console.WriteLine($"PROBLEM {cell}: {problem}");
            Console.WriteLine($"{cell}: {known.Count} pieces of ours, {rooms[1].Count(p => p.IsOurs && p.IsBox)} boxes of ours, {found.Count} problem(s)");
            problems += found.Count;
        }
        Console.WriteLine($"scenery: {problems} problem(s)");
        return problems == 0 ? 0 : 1;
    }

    /// textures <plugins in load order, ours last> [--versions <other copies of the masters>]: the alternate textures of our records name the
    /// shapes their number stands for
    static int Textures(string[] args)
    {
        var (plugins, versions) = SplitVersions(args);
        var ours = plugins.Where(p => Path.GetFileName(p).StartsWith("BetterSkystoneCastle", StringComparison.OrdinalIgnoreCase))
            .Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var files = new GameFiles(plugins, fallbacks: versions);
        var known = new Dictionary<string, IReadOnlyList<string>>();
        var result = TextureCheck.Run(ours, path => known.TryGetValue(path, out var order) ? order
            : known[path] = files.Read(path) is { } bytes ? ShapeOrder.Number(bytes) : null);
        foreach (var skipped in result.Skipped) Console.WriteLine($"SKIPPED {skipped}");
        foreach (var problem in result.Problems) Console.WriteLine($"PROBLEM {problem}");
        Console.WriteLine($"textures: {result.Checked} model(s) checked, {result.Skipped.Count} skipped, {result.Problems.Count} problem(s)");
        return result.Problems.Count == 0 ? 0 : 1;
    }

    /// sheet <text file with one model per line> <picture> <plugins>: one row per model, seen from its -Y, +X, +Y, -X, +Z and -Z sides, then its collision seen from -Y
    static int Sheet(string list, string picture, string[] plugins)
    {
        var layers = CollisionLayers.Read(plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList());
        const int Size = 200;
        var views = new[] { ("-Y", new Vector3(0, 1, -0.3f)), ("+X", new(-1, 0, -0.3f)), ("+Y", new(0, -1, -0.3f)), ("-X", new(1, 0, -0.3f)), ("+Z", new(0, 0, -1)), ("-Z", new(0, 0, 1)) };
        var files = new GameFiles(plugins, Path.GetDirectoryName(Path.GetFullPath(plugins[^1])));
        var (meshes, textures) = (new MeshReader(files), new TextureReader(files));
        var models = File.ReadAllLines(list).Where(l => l.Trim() != "").Select(l => GameFiles.ModelPath(l.Trim())).ToList();
        var sheet = new Picture(Size * (views.Length + 1), Size * models.Count);
        for (int row = 0; row < models.Count; row++)
        {
            var mesh = meshes[models[row]];
            if (mesh.Parts.Count == 0 && mesh.Collision.Count == 0) throw new InvalidOperationException($"{models[row]} is missing or empty");
            // An invisible model, such as a click trigger, is drawn from its collision.
            bool invisible = mesh.Parts.Count == 0;
            var parts = invisible ? new[] { Shape(mesh.Collision) } : mesh.Parts;
            for (int i = 0; i < views.Length; i++) sheet.Draw(parts, textures, Matrix4x4.Identity, views[i].Item2, i * Size, row * Size, Size);
            if (mesh.Collision.Count > 0) sheet.Draw(new[] { Shape(mesh.Collision) }, textures, Matrix4x4.Identity, views[0].Item2, views.Length * Size, row * Size, Size);
            var (low, high) = Solid.Bounds(invisible ? mesh.Collision : mesh.Body);
            string collision = mesh.Collision.Count == 0 ? ", no collision" : $", collision on {string.Join(", ", mesh.UsedLayers.Order().Select(l => $"{layers.Name(l)}{(layers.IsPicked(l) ? "" : " (the crosshair goes through)")}"))}";
            Console.WriteLine($"row {row + 1}: {models[row]}{(invisible ? " (invisible, its collision drawn)" : "")}, {high.X - low.X:0} x {high.Y - low.Y:0} x {high.Z - low.Z:0}, x {low.X:0.#}..{high.X:0.#} y {low.Y:0.#}..{high.Y:0.#} z {low.Z:0.#}..{high.Z:0.#}{collision}");
        }
        sheet.Save(picture);
        Console.WriteLine($"columns: seen from {string.Join(", ", views.Select(v => v.Item1))}, then the collision from {views[0].Item1}");
        return 0;
    }

    /// The plugins, then the other copies of the masters after --versions, whose files are read last.
    static (string[] Plugins, string[] Versions) SplitVersions(string[] args)
    {
        int split = Array.IndexOf(args, "--versions");
        return split < 0 ? (args, []) : (args[..split], args[(split + 1)..]);
    }

    static MeshPart Shape(IReadOnlyList<Vector3> corners) => new("", corners.ToArray(), new Vector2[corners.Count], Enumerable.Repeat(Vector3.One, corners.Count).ToArray(), "", false, false);
}
