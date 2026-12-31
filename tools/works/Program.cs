using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

// Called by tools/works.ps1.
//   apply <game Data> <castle plugin> <plugin> <output> <FormKeys file> [--replace]
//     The FormKeys of the themes are read from and written to the folder formkeys next to that file.
//   patches <game Data> <castle plugin> <plugin> <output folder> <folder of the FormKeys of the patches> <patch>... [--replace]
//     Writes the patches there, with their rooms described as in the plugin. A collection that has a layout (layouts/collections) is written from it when it is not among
//     the patches yet, or with --replace.
//   supports <folder of the text of the plugins>
//     Called by tools/supports.ps1: one pedestal under each piece of the collection patches, the same in every theme.
//   regroup <folder of the text of the plugins>
//     Called by tools/regroup.ps1: the collections, group by group, in the gallery of the guests.
//   refit <folder of the text of the plugins>
//     Called by tools/refit.ps1: the crafting wing, as layouts/wing/refit.json says.
//   poses <game Data> <castle plugin> <folder of our built files> <output> [<kind or part of a key>...]
//     Every unique item as the Deep Armory shows it, hanging then lying, in rows of eight: a list of references to draw, and what each one measures.
//   bays <game Data> <castle plugin> <folder of our built files> <output> [<bays, as a file of layouts/deeparmory>]
//     What each bay of the Deep Armory holds and what has no place, without a replay. The list of references to draw shows every second piece as its cast.
//   armoryplan <game Data> <castle plugin> <folder of our built files> <output>
//     Whether the Deep Armory has a place of the right kind for every item, in its section (layouts/armoryplan.json). The output is what each place would show.
//   plan <folder>
//     Draws the rooms of the Collection Hall there, with every collection patch, with a single one and with none (layouts/hallrooms.json).
//   rooms [<patch>...]
//     Called by tools/scenery.ps1: the rooms of the hall that may close and that show with these patches, by commas, as a state of the scenery names them.
//   detail <plugin>
//     What a version that is published puts behind the markers of the levels of detail, to keep in layouts/delivereddetail.json.
//   collectibles <output> <plugin of a collection mod> <plugins whose models it uses, the game first>... [--versions <other copies of the plugin, whose files are read last>...] [--detail]
//     [--only <regular expression of the EditorIDs>]: misc items and food whose EditorID it matches, for a mod of food.
//     What the pieces of the mod are, to keep in layouts/collectibles: see docs/mods/collections.md.
//   whereabouts <output> <any file that names the items by FormKey> <plugins in load order>...
//     Where each item comes from, as the records say it: the evidence behind the hints of the empty places (docs/HINTS.md).
//   compare <game Data> <castle plugin> <plugin before> <plugin after>
const SkyrimRelease Release = SkyrimRelease.SkyrimSE;

try
{
    if (args[0] == "supports") return Supports.Run(args[1]);
    if (args[0] == "regroup") return Regroup.Run(args[1]);
    if (args[0] == "refit") return WingRefit.Run(args[1]);
    if (args[0] == "plan")
    {
        HallPlanDrawing.Write(HallPlan.Read(), args[1]);
        return 0;
    }
    if (args[0] == "rooms")
    {
        var plan = HallPlan.Read();
        if (args[1..].FirstOrDefault(p => !plan.Patches.Contains(p) && p != "Skyshards") is { } unknown) throw new InvalidOperationException($"no room of the hall is for the patch {unknown}");
        var shown = plan.Shown(args[1..].ToHashSet());
        var open = plan.Closable.Where(r => !r.New && shown.Contains(r.Key)).Select(r => r.Key).ToList();
        Console.WriteLine(open.Count == 0 ? "none" : string.Join(',', open));
        return 0;
    }
    if (args[0] == "collectibles") return Measure(args[1], args[2], args[3..]);
    if (args[0] == "whereabouts")
    {
        Whereabouts.Write(args[1], args[2], args[3..].Select(Open).ToList());
        return 0;
    }
    if (args[0] == "detail")
    {
        Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(Detail.Published(Open(args[1])).OrderBy(p => p.Key.ToString(), StringComparer.Ordinal).ToDictionary(p => p.Key.ToString(), p => p.Value),
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }
    var masters = new[] { "Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" }
        .Select(name => Path.Combine(args[1], name)).Append(args[2]).Select(Open).ToList();
    return args[0] switch
    {
        "apply" => Apply(masters, args[3], args[4], args[5], args.Contains("--replace"), MeshIndex.Lazily([args[1], .. new[] { args[2], args[3] }.Select(p => Path.GetDirectoryName(Path.GetFullPath(p)))]),
            StandModels.Of(masters.Select(m => m.ModKey == masters[^1].ModKey ? args[2] : Path.Combine(args[1], m.ModKey.FileName)), Path.GetDirectoryName(Path.GetFullPath(args[3])))),
        "patches" => Patches(masters, args[3], args[4], args[5], args[6..].Where(a => a != "--replace").ToArray(), args.Contains("--replace")),
        "poses" => Poses(masters, args[3], args[4], args[5..], StandModels.Of(masters.Select(m => m.ModKey == masters[^1].ModKey ? args[2] : Path.Combine(args[1], m.ModKey.FileName)), args[3])),
        "bays" => Bays(masters, args[4], args.ElementAtOrDefault(5), StandModels.Of(masters.Select(m => m.ModKey == masters[^1].ModKey ? args[2] : Path.Combine(args[1], m.ModKey.FileName)), args[3])),
        "armoryplan" => ArmoryRoom(masters, args[4], StandModels.Of(masters.Select(m => m.ModKey == masters[^1].ModKey ? args[2] : Path.Combine(args[1], m.ModKey.FileName)), args[3])),
        "compare" => Compare(masters, args[3], args[4]),
        _ => throw new ArgumentException($"unknown command {args[0]}"),
    };
}
catch (InvalidOperationException problem)
{
    Console.Error.WriteLine("works: " + problem.Message);
    return 1;
}

static ISkyrimModGetter Open(string file) => SkyrimMod.CreateFromBinaryOverlay(file, Release);

static int Measure(string output, string plugin, string[] rest)
{
    string only = rest.SkipWhile(a => a != "--only").Skip(1).FirstOrDefault();
    rest = [.. rest.Where((a, i) => a != "--only" && (i == 0 || rest[i - 1] != "--only"))];
    var others = rest.TakeWhile(a => a != "--versions" && a != "--detail");
    var files = new CastleScenery.GameFiles(others.Append(plugin), fallbacks: rest.SkipWhile(a => a != "--versions").Skip(1).Where(a => a != "--detail"));
    var mod = Open(plugin);
    var found = Collectibles.Measure(mod, files, only);
    if (rest.Contains("--detail"))
        foreach (var model in found.Items.GroupBy(i => i.Mesh, StringComparer.OrdinalIgnoreCase))
        {
            var first = model.First();
            Console.WriteLine($"{first.Id} {first.EditorId} \"{first.Name}\" {first.Mesh} {first.Size.X:0.#} x {first.Size.Y:0.#} x {first.Size.Z:0.#} from {first.Bottom.Z:0.##}{(first.Loose ? " NO COLLISION" : "")} [{string.Join(", ", first.Moves ?? [])}] {model.Count()} item(s)");
            foreach (string line in Collectibles.Detail(files.Read(CastleScenery.GameFiles.ModelPath(first.Mesh)))) Console.WriteLine("  " + line);
        }
    File.WriteAllText(output, found.Text());
    Console.WriteLine($"{mod.ModKey}: {found.Items.Length} pieces on {found.Items.Select(i => i.Mesh.ToLowerInvariant()).Distinct().Count()} models");
    return 0;
}

/// <param name="meshExists">The models a theme may name by path: those of the game's Data, of the castle's folder, and ours, built next to the plugin.</param>
/// <param name="models">The same models, with ours: they fill the stands of the showroom.</param>
static int Apply(List<ISkyrimModGetter> masters, string input, string output, string keyFile, bool replace, Func<string, bool> meshExists, StandModels models)
{
    var mod = SkyrimMod.CreateFromBinary(input, Release);
    var patches = Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(input)), Path.GetFileNameWithoutExtension(input) + "-*.esp").Select(Open).ToList();
    if (!replace && mod.EnumerateMajorRecords().Any(r => WorksRemover.IsWork(r.FormKey, mod.ModKey)))
        throw new InvalidOperationException("the plugin already holds the works. Writing them again loses what was changed on them in the Creation Kit: ask for it with -Replace.");

    int removed = WorksRemover.Remove(mod);
    if (removed > 0) Console.WriteLine($"{removed} records of the previous works removed");
    var keys = new FormKeyStore(keyFile, mod.ModKey);
    WorksWriter.Write(mod, keys, masters, patches, new WorksWriter.Inputs(MeshExists: meshExists, Showroom: Showroom.Read().For(Themes.Elements) with { Models = models }));
    ProgressWriter.Write(mod, keys);

    UseNamesOf(masters, mod);
    mod.ModHeader.Description = "Better Skystone Castle: Collection Hall, Crafting Wing and construction of the castle. Requires Skystone Castle SE and SKSE64.";
    mod.ModHeader.Stats.NextFormID = keys.NextFormID;
    mod.WriteToBinary(output, new BinaryWriteParameters
    {
        MastersListOrdering = new MastersListOrderingByLoadOrder(masters.Select(m => m.ModKey)),
        NextFormID = NextFormIDOption.NoCheck,
    });
    keys.Save();
    Console.WriteLine($"{mod.EnumerateMajorRecords().Count()} records, {patches.Count} patches looked at, {keys.Unused.Count} FormIDs no longer used, next {keys.NextFormID:X6}");
    return 0;
}

static int Poses(List<ISkyrimModGetter> masters, string ours, string output, string[] only, StandModels models)
{
    const float Step = 170;
    const int InRow = 8;
    var catalogue = Uniques.Read();
    var writer = UniqueWriter.ToLook(masters, catalogue, models);
    var entries = new List<object>();
    foreach (var item in catalogue.Items.Where(i => i.Set != null || i.Family is "cuirass" or "robe"))
        if (writer.WornModel(item)?.File.GivenPath is { } worn) Console.WriteLine($"WORN {item.Key} {worn} | {string.Join(", ", models.Shapes(CastleScenery.GameFiles.ModelPath(worn)) ?? [])}");
    foreach (var item in catalogue.Items.Where(i => only.Length == 0 || only.Any(o => i.Family == o || i.Key.Contains(o))))
        foreach (var hold in Enum.GetValues<Uniques.Hold>())
        {
            if (writer.ShownAs(item, hold) is not { } shown) continue;
            var (size, turn, n) = (shown.High - shown.Low, CastleWorks.Poses.Angles(shown.Turn), entries.Count);
            entries.Add(new
            {
                id = item.Key, model = shown.Model, scale = shown.Scale, rotation = new[] { turn.X, turn.Y, turn.Z },
                position = new[] { n % InRow * Step - (shown.Low.X + shown.High.X) / 2, -(shown.Low.Y + shown.High.Y) / 2, -(n / InRow) * Step - (shown.Low.Z + shown.High.Z) / 2 },
            });
            Console.WriteLine($"{n / InRow + 1}.{n % InRow + 1} {item.Key} {hold} {size.X:0} x {size.Y:0} x {size.Z:0} {shown.Model}{(models.Meshes[shown.Model].Collision.Count == 0 ? " NO COLLISION" : "")} | {string.Join(", ", models.Shapes(shown.Model))}{(models.CastOf(shown.Model) == null ? " | NO GLASS" : "")}");
        }
    File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(entries));
    return 0;
}

static int Bays(List<ISkyrimModGetter> masters, string output, string file, StandModels models)
{
    DeepArmoryWriter.Bay[] bays;
    if (file == null) bays = DeepArmoryWriter.Read().Bays;
    else using (var part = File.OpenRead(file)) bays = Layout.Parse<DeepArmoryWriter.Part>(part).Bays;
    var catalogue = Uniques.Read();
    var plan = UniqueWriter.ToLook(masters, catalogue, models).Plan(bays, catalogue.Items);
    File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(plan.Placed.Select((p, i) => new
    {
        id = p.Item.Key, bay = p.Bay, position = new[] { p.At.X, p.At.Y, p.At.Z }, rotation = Turned(CastleWorks.Poses.Angles(p.Turn)), scale = p.Scale, model = i % 2 == 0 ? p.Model : catalogue.CastOf(p.Model),
        skins = i % 2 == 0 ? null : models.Shapes(catalogue.CastOf(p.Model)).Select((_, shape) => new { shape, diffuse = @"effects\icespellbacklight.dds" }).ToArray(),
    })));
    foreach (var bay in bays)
        Console.WriteLine($"{bay.Key} ({bay.Section}, {bay.Kind}): {string.Join(", ", plan.Placed.Where(p => p.Bay == bay.Key).Select(p => p.Item.Key))}");
    Console.WriteLine(plan.Left.Count == 0 ? $"{plan.Placed.Count} items, all placed" : UniqueWriter.Missing(plan.Left));
    return 0;

    static float[] Turned(System.Numerics.Vector3 angles) => [angles.X, angles.Y, angles.Z];
}

static int ArmoryRoom(List<ISkyrimModGetter> masters, string output, StandModels models)
{
    var (plan, room, catalogue) = (ArmoryPlan.Read(), DeepArmoryWriter.Read(), Uniques.Read());
    var items = catalogue.Items;
    var filled = UniqueWriter.ToLook(masters, catalogue, models).Plan(room.Bays, items);
    var problems = ArmoryPlan.Problems(plan, room, catalogue).Concat(ArmoryPlan.Misplaced(plan, filled.Placed.Select(p => new ArmoryPlan.Shown(p.Item.Key, p.Item.Theme, p.At)))).ToList();
    if (filled.Left.Count > 0) problems.Add(UniqueWriter.Missing(filled.Left));

    var kinds = room.Bays.Select(b => b.Kind).Distinct().Order().ToList();
    foreach (var section in plan.Sections)
    {
        var bays = room.Bays.Where(b => b.Section == section.Key).ToDictionary(b => b.Key);
        var shown = filled.Placed.Where(p => bays.ContainsKey(p.Bay)).ToList();
        Console.WriteLine($"{section.Key}: {shown.Count} of {items.Count(i => i.Theme == section.Key)} items | {string.Join(", ", kinds.Select(k => (Kind: k, Of: bays.Values.Where(b => b.Kind == k).ToList())).Where(k => k.Of.Count > 0)
            .Select(k => $"{shown.Count(p => bays[p.Bay].Kind == k.Kind)} on {k.Of.Count} {k.Kind}"))}");
        foreach (var bay in bays.Values) Console.WriteLine($"    {bay.Key} ({bay.Kind}): {string.Join(", ", shown.Where(p => p.Bay == bay.Key).Select(p => p.Item.Key))}");
    }
    File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(filled.Placed.Select(p => (p, Turn: CastleWorks.Poses.Angles(p.Turn))).Select(p => new
    {
        key = p.p.Item.Key, theme = p.p.Item.Theme, bay = p.p.Bay, model = p.p.Model, at = new[] { p.p.At.X, p.p.At.Y, p.p.At.Z }, turn = new[] { p.Turn.X, p.Turn.Y, p.Turn.Z }, scale = p.p.Scale,
    })));
    foreach (string problem in problems) Console.WriteLine("PROBLEM " + problem);
    Console.WriteLine($"plan: {filled.Placed.Count} of {items.Length} items placed on {room.Bays.Length} places, {problems.Count} problem(s)");
    return problems.Count == 0 ? 0 : 1;
}

static int Patches(List<ISkyrimModGetter> masters, string plugin, string folder, string keys, string[] patches, bool replace)
{
    var main = Open(plugin);
    var written = CollectionLayout.ReadAll().Where(c => replace || !patches.Any(p => string.Equals(Path.GetFileName(p), c.Plugin, StringComparison.OrdinalIgnoreCase))).ToList();
    PatchCells.Write(patches.Where(p => !written.Any(c => string.Equals(Path.GetFileName(p), c.Plugin, StringComparison.OrdinalIgnoreCase))), masters[^1], main, masters.Select(m => m.ModKey).ToList(), folder);
    PatchCells.WriteCollections(written.Select(c => (c, Collectibles.Read(c.Patch))), [.. masters, main], keys, folder);
    return 0;
}

/// The castle does not write "HearthFires.esm" as the file is named. The game does not mind, but every link to it would change in the sources.
static void UseNamesOf(List<ISkyrimModGetter> masters, SkyrimMod mod)
{
    var names = masters.ToDictionary(m => m.ModKey, m => m.ModKey);
    var wrong = mod.EnumerateFormLinks().Where(l => !l.IsNull && names.TryGetValue(l.FormKey.ModKey, out var name) && name.Name != l.FormKey.ModKey.Name).Select(l => l.FormKey).Distinct();
    mod.RemapLinks(wrong.ToDictionary(k => k, k => new FormKey(names[k.ModKey], k.ID)));
}

static int Compare(List<ISkyrimModGetter> masters, string before, string after)
{
    var problems = WorksComparison.Run(masters, SkyrimMod.CreateFromBinary(before, Release), SkyrimMod.CreateFromBinary(after, Release));
    foreach (var problem in problems) Console.WriteLine("PROBLEM " + problem);
    Console.WriteLine($"compare: {problems.Count} problem(s)");
    return problems.Count == 0 ? 0 : 1;
}
