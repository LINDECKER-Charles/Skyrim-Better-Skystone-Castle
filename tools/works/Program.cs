using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

// Called by tools/works.ps1.
//   apply <game Data> <castle plugin> <plugin> <output> <FormKeys file> [--replace]
//   compare <game Data> <castle plugin> <plugin before> <plugin after>
const SkyrimRelease Release = SkyrimRelease.SkyrimSE;

try
{
    var masters = new[] { "Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" }
        .Select(name => Path.Combine(args[1], name)).Append(args[2]).Select(Open).ToList();
    return args[0] switch
    {
        "apply" => Apply(masters, args[3], args[4], args[5], args.Contains("--replace")),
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

static int Apply(List<ISkyrimModGetter> masters, string input, string output, string keyFile, bool replace)
{
    var mod = SkyrimMod.CreateFromBinary(input, Release);
    var patches = Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(input)), Path.GetFileNameWithoutExtension(input) + "-*.esp").Select(Open).ToList();
    if (!replace && mod.EnumerateMajorRecords().Any(r => WorksRemover.IsWork(r.FormKey, mod.ModKey)))
        throw new InvalidOperationException("the plugin already holds the works. Writing them again loses what was changed on them in the Creation Kit: ask for it with -Replace.");

    int removed = WorksRemover.Remove(mod);
    if (removed > 0) Console.WriteLine($"{removed} records of the previous works removed");
    var keys = new FormKeyStore(keyFile, mod.ModKey);
    WorksWriter.Write(mod, keys, masters, patches);

    mod.ModHeader.Description = "Better Skystone Castle: Collection Hall, Crafting Wing and construction of the castle. Requires Skystone Castle SE and SKSE64.";
    mod.ModHeader.Stats.NextFormID = keys.Next;
    mod.WriteToBinary(output, new BinaryWriteParameters
    {
        MastersListOrdering = new MastersListOrderingByLoadOrder(masters.Select(m => m.ModKey)),
        NextFormID = NextFormIDOption.NoCheck,
    });
    keys.Save();
    Console.WriteLine($"{mod.EnumerateMajorRecords().Count()} records, {patches.Count} patches looked at, {keys.Unused.Count} FormIDs no longer used, next {keys.Next:X6}");
    return 0;
}

static int Compare(List<ISkyrimModGetter> masters, string before, string after)
{
    var problems = WorksComparison.Run(masters, SkyrimMod.CreateFromBinary(before, Release), SkyrimMod.CreateFromBinary(after, Release));
    foreach (var problem in problems) Console.WriteLine("PROBLEM " + problem);
    Console.WriteLine($"compare: {problems.Count} problem(s)");
    return problems.Count == 0 ? 0 : 1;
}
