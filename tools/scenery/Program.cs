using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Called by tools/scenery.ps1. See the README for the commands.</summary>
static class SceneryProgram
{
    /// <summary>The rooms of the Collection Hall that show, from the option <c>--rooms</c> of any command: <c>none</c>, or their keys by commas. All of them without it.</summary>
    static string rooms;

    /// <summary>From the option <c>--neighbours</c>: the cells given to <c>check</c> and <c>levels</c> bring the cells that a load door joins them to.</summary>
    static bool neighbours;

    /// <summary>From the option <c>--themes-only-in</c>: the cell whose pieces <c>check</c> judges as with <c>--themes-only</c>, among the others.</summary>
    static string themesOnlyIn;

    static int Main(string[] args)
    {
        if (Array.IndexOf(args, "--rooms") is > 0 and var option)
        {
            rooms = args[option + 1] == "none" ? "" : args[option + 1];
            args = [.. args[..option], .. args[(option + 2)..]];
        }
        if (Array.IndexOf(args, "--played") is > 0 and var list)
        {
            GameFiles.Played = File.ReadAllLines(args[list + 1]).Where(l => l.Length > 0).ToList();
            args = [.. args[..list], .. args[(list + 2)..]];
        }
        if (Array.IndexOf(args, "--neighbours") is > 0 and var near)
        {
            neighbours = true;
            args = [.. args[..near], .. args[(near + 1)..]];
        }
        if (Array.IndexOf(args, "--themes-only-in") is > 0 and var themed)
        {
            themesOnlyIn = args[themed + 1];
            args = [.. args[..themed], .. args[(themed + 2)..]];
        }
        try
        {
            return args[0] switch
            {
                "check" => Check(args[1], args[2], args[3], args[4..]),
                "levels" => Levels(args[1], args[2], args[3], args[4], args[5..]),
                "dump" => DumpState(args[1], args[2], args[3], args[4], args[5], args[6..]),
                "view" => DrawOutside(args[1], args[2], args[3], args[4..]),
                "sheet" => Sheet(args[1], args[2], args[3..]),
                "textures" => Textures(args[1..]),
                "defects" => Defects(args[1], args[2], args[3], args[4], args[5..]),
                "solids" => Solids(args[1], args[2], args[3], args[4..]),
                _ => throw new InvalidOperationException($"unknown command {args[0]}"),
            };
        }
        catch (InvalidOperationException problem)
        {
            Console.Error.WriteLine("scenery: " + problem.Message);
            return 1;
        }
    }

    /// check <folder of our built files> <one cell, or * for all> <cell to leave out, or -> [--themes-only] <plugins in load order, ours last>
    /// [--versions <other copies of the masters>]
    static int Check(string ours, string only, string skipped, string[] args)
    {
        bool themesOnly = args.FirstOrDefault() == "--themes-only";
        var (plugins, versions) = SplitVersions(themesOnly ? args[1..] : args);
        var mods = plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var reader = new SceneReader(mods, new MeshReader(new GameFiles(plugins, ours, versions))) { Rooms = rooms };
        var layers = CollisionLayers.Read(mods);
        var reviews = Reviews.Load(Path.Combine(AppContext.BaseDirectory, "models.json"));
        var accepted = Accepted.Load(Path.Combine(AppContext.BaseDirectory, "accepted.json"));
        var budget = new Budget();
        var found = ThemeCoverage.Problems(reader, mods.Single(m => m.ModKey.Name == SceneReader.MainName)).ToList();
        foreach (var problem in found) Console.WriteLine($"PROBLEM themes: {problem}");
        int problems = found.Count;
        var wanted = Wanted(reader, only);
        foreach (var cell in reader.Cells.Where(c => c != skipped && (wanted == null || wanted.Contains(c))))
        {
            bool themed = themesOnly || string.Equals(cell, themesOnlyIn, StringComparison.OrdinalIgnoreCase);
            var judge = new CellJudge(reader, cell, reviews, layers, themed ? reader.IsThemePiece : null, accepted);
            var cellProblems = judge.Problems().ToList();
            if (cell != Outside.World)
            {
                var lamps = judge.Lamps();
                Console.WriteLine(lamps.Line);
                cellProblems.AddRange(lamps.Problems);
            }
            foreach (var problem in cellProblems) Console.WriteLine($"PROBLEM {cell}: {problem}");
            foreach (string left in judge.LeftAsIs) Console.WriteLine($"ACCEPTED {cell}: {left}");
            Console.WriteLine($"{cell}: {judge.Known.Count} pieces of ours, {judge.Boxes} boxes of ours, theme pieces judged: {judge.ThemePieces}, pieces found by the player: {judge.ProgressPieces}, cloths that sway: {judge.Cloths.Count}, {cellProblems.Count} problem(s)");
            problems += cellProblems.Count;
            if (!themed) judge.Count(budget);
        }
        if (reader.Themes.HasThemes && !themesOnly)
        {
            foreach (var theme in reader.Themes.Themes) budget.Set(theme.Number, reader.Followers(theme.Showroom).Count, reader.Followers(theme.Showroom).Count(r => reader.BaseOf(r) is ILightGetter));
            foreach (var line in budget.Lines) Console.WriteLine(line);
            foreach (var problem in budget.Problems) Console.WriteLine($"PROBLEM {problem}");
            problems += budget.Problems.Count;
        }
        Console.WriteLine($"scenery: {problems} problem(s)");
        return problems == 0 ? 0 : 1;
    }

    /// levels <folder of our built files> <one cell, or * for all> <cell to leave out, or -> <state with its level, or * for all> <plugins in load order, ours last>
    /// [--versions <other copies of the masters>]: what a level of detail leaves in each room, and what it costs
    static int Levels(string ours, string only, string skipped, string state, string[] args)
    {
        var (plugins, versions) = SplitVersions(args);
        var mods = plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var reader = new SceneReader(mods, new MeshReader(new GameFiles(plugins, ours, versions))) { Rooms = rooms };
        var reviews = Reviews.Load(Path.Combine(AppContext.BaseDirectory, "models.json"));
        var layers = CollisionLayers.Read(mods);
        var states = state == "*" ? reader.Themes.Thinned.ToList() : [ThemeState.Parse(state)];
        if (states.Count == 0) throw new InvalidOperationException("the plugin has no level of detail");
        var budget = new LevelBudget();
        int problems = 0;
        var wanted = Wanted(reader, only);
        foreach (string cell in reader.Cells.Where(c => c != skipped && (wanted == null || wanted.Contains(c))))
        {
            var found = new LevelJudge(reader, cell, reviews, layers).Problems(states, budget);
            foreach (string problem in found) Console.WriteLine($"PROBLEM {cell}: {problem}");
            Console.WriteLine($"{cell}: {found.Count} problem(s)");
            problems += found.Count;
        }
        foreach (string line in budget.Lines) Console.WriteLine(line);
        foreach (string problem in budget.Problems) Console.WriteLine($"PROBLEM {problem}");
        problems += budget.Problems.Count;
        Console.WriteLine($"levels: {problems} problem(s)");
        return problems == 0 ? 0 : 1;
    }

    /// dump <folder of our built files> <one cell, or * for all> <cell to leave out, or -> <folder to write> <state> <plugins in load order, ours last>
    /// [--versions <other copies of the masters>]: what the state shows, one file per cell
    static int DumpState(string ours, string only, string skipped, string folder, string state, string[] args)
    {
        var (plugins, versions) = SplitVersions(args);
        var mods = plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var reader = new SceneReader(mods, new MeshReader(new GameFiles(plugins, ours, versions))) { Rooms = rooms };
        var shown = ThemeState.Parse(state);
        if (!reader.Themes.HasThemes && shown is not (ThemeState.NewGame or ThemeState.Bare or ThemeState.AsBuilt or ThemeState.Found))
            throw new InvalidOperationException($"the plugin has no decoration themes: {shown} cannot be shown");
        _ = reader.Themes.Of(shown); // An unknown theme or element fails here, before anything is written.
        foreach (var cell in reader.Cells.Where(c => c != skipped && (only == "*" || c == only)))
            Console.WriteLine($"{cell}: {Dump.Write(reader, cell, shown, folder)}");
        return 0;
    }

    /// view <folder of our built files> <picture> <state> <plugins in load order, ours last> [--versions <other copies of the masters>]: the outside,
    /// from the places where people see it
    static int DrawOutside(string ours, string picture, string state, string[] args)
    {
        var (plugins, versions) = SplitVersions(args);
        var mods = plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var files = new GameFiles(plugins, ours, versions);
        var reader = new SceneReader(mods, new MeshReader(files)) { Rooms = rooms };
        var shown = ThemeState.Parse(state);
        _ = reader.Themes.Of(shown); // An unknown theme or element fails here.
        foreach (string frame in View.Draw(reader, shown, new TextureReader(files), picture)) Console.WriteLine($"from {frame}");
        return 0;
    }

    /// textures <plugins in load order, ours last> [--versions <other copies of the masters>]: the alternate textures of our records name the
    /// shapes their number stands for, the files of our texture sets are there, and every shape of a glass piece can turn to glass, or is hidden
    static int Textures(string[] args)
    {
        var (plugins, versions) = SplitVersions(args);
        var ours = plugins.Where(p => Path.GetFileName(p).StartsWith("BetterSkystoneCastle", StringComparison.OrdinalIgnoreCase))
            .Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var files = new GameFiles(plugins, fallbacks: versions);
        var known = new Dictionary<string, IReadOnlyList<string>>();
        var result = TextureCheck.Run(ours, path => known.TryGetValue(path, out var order) ? order
            : known[path] = files.Read(path) is { } bytes ? ShapeOrder.Number(bytes) : null);
        // Those of a patch are the ones of its mod, which may not be installed.
        var sets = ours.Where(m => m.ModKey.Name == "BetterSkystoneCastle").Select(m => TextureCheck.Files(m, files.Has)).ToList();
        var problems = result.Problems.Concat(sets.SelectMany(s => s.Problems)).ToList();
        foreach (var skipped in result.Skipped) Console.WriteLine($"SKIPPED {skipped}");
        foreach (var problem in problems) Console.WriteLine($"PROBLEM {problem}");
        Console.WriteLine($"textures: {result.Checked} model(s) and {sets.Sum(s => s.Checked)} texture set(s) checked, {result.Skipped.Count} skipped, {problems.Count} problem(s)");
        return Glass(ours, plugins, files) + problems.Count + Style(ours, plugins, files) == 0 ? 0 : 1;
    }

    /// <returns>Number of pieces of the themes, the Deep Armory and the showroom that do not look like Skyrim, or that should move.</returns>
    static int Style(IReadOnlyList<ISkyrimModGetter> ours, string[] plugins, GameFiles files)
    {
        var sources = new GameFiles(plugins.Where(p => StyleCheck.Sources.Contains(Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)));
        var known = new Dictionary<string, StyleCheck.Look>();
        var (count, findings) = StyleCheck.Run(ours.Single(m => m.ModKey.Name == "BetterSkystoneCastle"), sources.IsArchived,
            path => known.TryGetValue(path, out var look) ? look : known[path] = files.Read(path) is { } bytes ? StyleCheck.Read(bytes) : null);
        foreach (var finding in findings) Console.WriteLine($"PROBLEM {finding}");
        Console.WriteLine($"style: {count} record(s) of ours placed by the themes, the Deep Armory and the showroom, {findings.Count} problem(s)");
        return findings.Count;
    }

    /// defects <folder of our built files> <cells, by commas, or * for ours> <state, or * for each one that the rooms are judged in> <file that keeps the scale of
    /// the textures of the game> [--all] <plugins in load order, ours last> [--versions <other copies of the masters>]: what a player sees wrong in
    /// the textures. Of the cells of the castle, only what our pieces take part in; everything with --all, or in a cell of another plugin.
    static int Defects(string ours, string cells, string state, string cache, string[] args)
    {
        bool everything = args.FirstOrDefault() == "--all";
        var (plugins, versions) = SplitVersions(everything ? args[1..] : args);
        var mods = plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var files = new GameFiles(plugins, ours, versions);
        var reader = new SceneReader(mods, new MeshReader(files)) { Rooms = rooms };
        var known = reader.Cells.ToHashSet();
        var states = state switch { "*" => reader.Judged, "Levels" => reader.Themes.Thinned.ToList(), _ => [ThemeState.Parse(state)] };
        var check = new DefectCheck(reader, files, TextureScale.Read(files, cache), Reviews.Load(Path.Combine(AppContext.BaseDirectory, "models.json")));
        var accepted = Accepted.Load(Path.Combine(AppContext.BaseDirectory, "accepted.json"));
        int total = 0;
        foreach (string cell in cells == "*" ? known : cells.Split(',').AsEnumerable())
        {
            bool foreign = !known.Contains(cell);
            var found = new Dictionary<string, (Defect Defect, List<string> States)>();
            foreach (var shown in foreign ? states.Take(1) : states)
            {
                var result = check.Run(cell, shown);
                if (result.Shapes == 0) throw new InvalidOperationException($"{cell} shows nothing in {shown}: is it the EditorID of a cell?");
                Console.WriteLine($"{cell} in {(foreign ? "the game" : shown)}: {result.Pieces} pieces, {result.Shapes} shapes, seen from {result.Places} places{(result.LeftOut > 0 ? $", {result.LeftOut} of them outside the walls and left out" : "")}");
                foreach (var defect in result.Defects.Where(d => d.IsOurs || everything || foreign))
                    if (found.TryGetValue(defect.ToString(), out var same)) same.States.Add(shown.ToString());
                    else found[defect.ToString()] = (defect, [shown.ToString()]);
            }
            foreach (var (text, (defect, _)) in found.ToList())
                if (accepted.For(cell, defect) is { } line)
                {
                    Console.WriteLine($"ACCEPTED {cell} {text} ({line.Why})");
                    found.Remove(text);
                }
            foreach (var (text, (defect, where)) in found) Console.WriteLine($"DEFECT {cell}{(foreign ? "" : $" [{string.Join(' ', where)}]")}{(defect.IsOurs || foreign ? "" : " castle")} {text}");
            Console.WriteLine($"{cell}: {found.Count} defect(s){(found.Count == 0 ? "" : ": " + string.Join(", ", found.Values.CountBy(f => f.Defect.Rule).Select(r => $"{r.Value} {r.Key}")))}");
            total += found.Count;
        }
        if (cells == "*" && state == "*")
            foreach (var line in accepted.Unused.Where(l => !PlacementCheck.Accepting.Contains(l.Rule))) Console.WriteLine($"NOT NEEDED any more in accepted.json: {line.Rule} of {string.Join(", ", line.Pieces)}");
        Console.WriteLine($"defects: {total}");
        return total == 0 ? 0 : 1;
    }

    /// <returns>Number of problems: shapes of the glass pieces that would stay opaque.</returns>
    static int Glass(IReadOnlyList<ISkyrimModGetter> ours, string[] plugins, GameFiles files)
    {
        var mods = plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var known = new Dictionary<string, IReadOnlyList<GlassShapes.Node>>();
        var result = GlassCheck.Run(ours, key => mods.TryResolve<ISkyrimMajorRecordGetter>(key, out var record) ? record : null,
            path => known.TryGetValue(path, out var nodes) ? nodes : known[path] = files.Read(path) is { } bytes ? GlassShapes.Read(bytes) : null);
        foreach (var note in result.Notes) Console.WriteLine($"  {note}");
        foreach (var skipped in result.Skipped) Console.WriteLine($"SKIPPED {skipped}");
        foreach (var problem in result.Problems) Console.WriteLine($"PROBLEM {problem}");
        Console.WriteLine($"glass: {result.Pieces} piece(s) checked, {result.Hidden} shape(s) hidden, {result.Accepted} left opaque on purpose, {result.Problems.Count} problem(s)");
        return result.Problems.Count;
    }

    /// solids <layouts/solids.json> <folder of the theme files> <folder of our built files> <plugins in load order, ours last> [--versions <other copies
    /// of the masters>]: writes again how much room the pieces of the themes take
    static int Solids(string file, string themes, string ours, string[] args)
    {
        var (plugins, versions) = SplitVersions(args);
        var mods = plugins.Select(p => (ISkyrimModGetter)SkyrimMod.CreateFromBinaryOverlay(p, SkyrimRelease.SkyrimSE)).ToList();
        var meshes = new MeshReader(new GameFiles(plugins, ours, versions));
        var lost = SolidFile.Update(file, Directory.GetFiles(themes, "*.json").Order(StringComparer.Ordinal), mods, path => meshes[path]);
        foreach (string model in lost) Console.WriteLine($"PROBLEM {model} is missing or empty");
        return lost.Count == 0 ? 0 : 1;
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
            Console.WriteLine($"row {row + 1}: {models[row]}{(invisible ? " (invisible, its collision drawn)" : "")}, {high.X - low.X:0} x {high.Y - low.Y:0} x {high.Z - low.Z:0}, x {low.X:0.#}..{high.X:0.#} y {low.Y:0.#}..{high.Y:0.#} z {low.Z:0.#}..{high.Z:0.#}{Swept(mesh)}{collision}");
        }
        sheet.Save(picture);
        Console.WriteLine($"columns: seen from {string.Join(", ", views.Select(v => v.Item1))}, then the collision from {views[0].Item1}");
        return 0;
    }

    /// The room that a cloth takes as it sways.
    static string Swept(Mesh mesh) => mesh.Sway.Count == 0 ? ""
        : Solid.Bounds(mesh.Sway.SelectMany(m => m)) is var (low, high) ? $", sways in x {low.X:0.#}..{high.X:0.#} y {low.Y:0.#}..{high.Y:0.#} z {low.Z:0.#}..{high.Z:0.#}" : "";

    /// The plugins, then the other copies of the masters after --versions, whose files are read last.
    /// <returns>The cells to judge, from <c>*</c> (all of them: <see langword="null"/>) or names by commas; with <c>--neighbours</c>, the cells that a load
    /// door, an enable parent, a linked reference or a script property joins to one of them too (<see cref="SceneReader.Neighbours"/>). A name that
    /// the main plugin does not have is said; with <c>--neighbours</c> it widens the scope to every cell, since a scope must never judge less than it says.</returns>
    static HashSet<string> Wanted(SceneReader reader, string only)
    {
        if (only == "*") return null;
        var known = reader.Cells.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wanted = only.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = wanted.Where(c => !known.Contains(c)).ToList();
        if (unknown.Count > 0 && neighbours)
        {
            Console.WriteLine($"not a cell of the main plugin: {string.Join(", ", unknown)}; every cell is judged");
            return null;
        }
        if (unknown.Count > 0 && wanted.Count > 1) Console.WriteLine($"not a cell of the main plugin, not judged: {string.Join(", ", unknown)}");
        if (neighbours) wanted.UnionWith(wanted.SelectMany(reader.Neighbours).ToList());
        if (wanted.Count > 1) Console.WriteLine($"cells judged: {string.Join(", ", reader.Cells.Where(wanted.Contains))}");
        return wanted;
    }

    static (string[] Plugins, string[] Versions) SplitVersions(string[] args)
    {
        int split = Array.IndexOf(args, "--versions");
        return split < 0 ? (args, []) : (args[..split], args[(split + 1)..]);
    }

    static MeshPart Shape(IReadOnlyList<Vector3> corners) => new("", corners.ToArray(), new Vector2[corners.Count], Enumerable.Repeat(Vector3.One, corners.Count).ToArray(), "", false, false);
}
