using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Pieces that a script turns to glass: every shape that shows and that BSC_Glass cannot change must be hidden by its name, or be
/// one that we accept. The names come from BSC_HiddenShapes for the empty places of the collections, from the reference itself for a
/// BSC_GlassPiece. The two templates of the script must hold what it copies. Models are read as the mod that ships them has them; a mesh replacer of the player is not looked at.</summary>
static class GlassCheck
{
    /// <summary>What an engine lookup by name leaves of a model: opaque shapes still showing, names that reach nothing, shapes that were glass and go with the others, and shapes that turn to
    /// glass and look odd in it (<see cref="GlassShapes.Shape.Odd"/>).</summary>
    public sealed record Leftover(IReadOnlyList<GlassShapes.Shape> Opaque, IReadOnlyList<string> Unknown, IReadOnlyList<string> AlsoHidden, IReadOnlyList<GlassShapes.Shape> Odd);

    /// <param name="Hidden">Opaque shapes that are hidden.</param>
    /// <param name="Accepted">Opaque shapes that stay, on purpose.</param>
    public sealed record Result(int Pieces, int Hidden, int Accepted, IReadOnlyList<string> Notes, IReadOnlyList<string> Skipped, IReadOnlyList<string> Problems);

    /// Scripts of the empty places: of the collections, and of the unique items.
    static readonly string[] Spots = ["BSC_CollectionSpot", "BSC_UniqueSpot"];

    /// Bases of the templates, with the shader type that BSC_Glass asks of each: the default one, then the one with a reflection.
    static readonly IReadOnlyDictionary<string, int> Templates = new Dictionary<string, int> { ["BSC_PlainTemplate"] = 0, ["BSC_GlassTemplate"] = 1 };

    /// <summary>Small lights that no name reaches alone: the engine finds the first object of a name, and these share theirs with a shape before them.</summary>
    public static readonly IReadOnlyDictionary<string, (string Shape, int Count, string Why)> Accepted = new Dictionary<string, (string, int, string)>
    {
        ["BSC_MCC_RLGBonsai01Spot"] = ("Glow1:0", 2, "pale blue glows, the first of the three is hidden"),
        ["BSC_MCC_RLGGiantJarQ01Spot"] = ("deathbell|bug", 5, "glows of the fireflies; 'bug' would reach the fifth, but take its firefly along"),
        ["BSC_BGC_1aBGfairyLantern02Spot"] = ("Jar04", 1, "a small light that shares its name with the wall of the jar"),
        ["BSC_BGC_1aBGfairyLantern06Spot"] = ("Jar04", 1, "a small light that shares its name with the wall of the jar"),
        ["BSC_ISG_ISG_GemboxLargeSpot"] = ("end|Open|start", 11, "gems of the large box: they share three names, and only the first of each is found"),
        ["BSC_MCC_RLGAmethystGlobeSpot"] = ("AmethystTop:0|AmethystBottom01", 18, "the amethysts of the globe share two names, and are all that it holds"),
        ["BSC_MCC_RLGGemstoneGlobeSpot"] = ("AmethystTop:0|AmethystBottom01|EmeraldTop:0|EmeraldBottom01|SapphireTop|SapphireBottom:1|GarnetTop:0|GarnetBottom01|RubyTop", 15, "the gems of the globe share their names, and are all that it holds"),
        ["BSC_SUT_aaahookapipeSpot"] = ("GlazedJugSmall01:5", 1, "embers in the bowl, of the name of the pipe itself"),
    };

    /// <param name="ours">Our plugins.</param>
    /// <param name="find">Any record of the game, of the mods and ours.</param>
    /// <param name="shapes">What a model holds, by its path under meshes\, or null when no plugin has it.</param>
    public static Result Run(IReadOnlyList<ISkyrimModGetter> ours, Func<FormKey, IMajorRecordGetter> find, Func<string, IReadOnlyList<GlassShapes.Node>> shapes,
        IReadOnlyDictionary<string, (string Shape, int Count, string Why)> accepted = null)
    {
        accepted ??= Accepted;
        int pieces = 0, hidden = 0, kept = 0;
        var (notes, skipped, problems) = (new List<string>(), new List<string>(), new List<string>());
        CheckTemplates(ours, shapes, problems);
        foreach (var (label, model, names, isCollected) in Pieces(ours, find))
        {
            string path = GameFiles.ModelPath(model);
            if (shapes(path) is not { } nodes)
            {
                if (GameFiles.IsOurs(path)) problems.Add($"glass of {label}: {path} is not built, tools/build.ps1 makes it");
                else skipped.Add($"glass of {label}: {path} is in no plugin it needs, the mod that ships it is not installed");
                continue;
            }
            pieces++;
            var left = GlassShapes.After(nodes, names);
            hidden += GlassShapes.After(nodes, []).Opaque.Count - left.Opaque.Count;
            foreach (var name in left.Unknown) problems.Add($"{label} hides '{name}', which {path} does not have");
            if (left.AlsoHidden.Count > 0) notes.Add($"{label}: {string.Join(", ", left.AlsoHidden)} could be glass, hidden with the rest");

            var opaque = left.Opaque.Concat(isCollected ? left.Odd : []).ToList();
            if (!isCollected && left.Odd.Count > 0) notes.Add($"{label}: {string.Join(", ", left.Odd.Select(s => $"'{s.Name}', {s.Odd}"))}");
            if (accepted.TryGetValue(label, out var stays))
            {
                var expected = opaque.Where(s => stays.Shape.Split('|').Contains(s.Name)).ToList();
                if (expected.Count != stays.Count) problems.Add($"{label}: {expected.Count} shapes named {stays.Shape} stay opaque, {stays.Count} were accepted ({stays.Why})");
                else opaque.RemoveAll(expected.Contains);
                kept += expected.Count;
            }
            foreach (var shape in opaque) problems.Add($"{label}: '{shape.Name}' of {path} {(shape.Opaque != null ? $"cannot turn to glass ({shape.Opaque})" : $"looks odd in glass ({shape.Odd})")}: hide it by name, or take another model");
        }
        return new(pieces, hidden, kept, notes, skipped, problems);
    }

    /// SetShaderType copies the first shape of the template that has the type it is asked: without it, nothing turns to glass.
    static void CheckTemplates(IReadOnlyList<ISkyrimModGetter> ours, Func<string, IReadOnlyList<GlassShapes.Node>> shapes, List<string> problems)
    {
        foreach (var template in ours.SelectMany(m => m.EnumerateMajorRecords<IStaticGetter>()).Where(s => s.EditorID != null && Templates.ContainsKey(s.EditorID)))
        {
            int type = Templates[template.EditorID];
            string path = GameFiles.ModelPath(template.Model?.File.GivenPath ?? "");
            if (shapes(path) is not { } nodes) problems.Add($"{template.EditorID}: {path} is missing, no piece would turn to glass");
            else if (GlassShapes.Copied(nodes, type) is not { } copied) problems.Add($"{template.EditorID}: {path} has no lit shape of type {type}, no piece would turn to glass");
            else if (type != 0 && copied.Opacity is not (> 0 and < 1)) problems.Add($"{template.EditorID}: '{copied.Name}' of {path} has an opacity of {copied.Opacity}, the glass would not be see-through");
        }
    }

    /// Bases of the empty places, with the names of the lists; then the references that glaze themselves. What looks odd is a fault in a collection only. It is told of the others: the unique items are
    /// their colours, claws and rings of gold, and the showroom has a label or a rug painted by its points.
    static IEnumerable<(string Label, string Model, IReadOnlyList<string> Names, bool IsCollected)> Pieces(IReadOnlyList<ISkyrimModGetter> ours, Func<FormKey, IMajorRecordGetter> find)
    {
        var placed = ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).ToList();
        var names = placed.Select(r => Script(r, "BSC_HiddenShapes")).Where(s => s != null)
            .SelectMany(s => Objects(s, "Casts").Zip(Texts(s, "Shapes"))).ToLookup(e => e.First, e => e.Second);
        foreach (var cast in ours.SelectMany(m => m.EnumerateMajorRecords<IActivatorGetter>()).Where(a => a.Model != null && Spots.Any(s => Script(a, s) != null)))
            yield return (cast.EditorID, cast.Model.File.GivenPath, names[cast.FormKey].ToList(), Script(cast, Spots[0]) != null);
        foreach (var piece in placed)
            if (Script(piece, "BSC_GlassPiece") is { } script && find(piece.Base.FormKey) is IModeledGetter { Model: { } model })
                yield return (piece.EditorID ?? piece.FormKey.ToString(), model.File.GivenPath, Texts(script, "HiddenShapes"), false);
    }

    /// <summary>Whether a script turns a piece to glass: an empty place of a collection, or a reference that glazes itself.</summary>
    /// <param name="item">Its base.</param>
    public static bool IsCast(IPlacedObjectGetter reference, IMajorRecordGetter item) =>
        Script(reference, "BSC_GlassPiece") != null || (item is IActivatorGetter activator && Spots.Any(s => Script(activator, s) != null));

    static IScriptEntryGetter Script(IHaveVirtualMachineAdapterGetter record, string name) => record.VirtualMachineAdapter?.Scripts.FirstOrDefault(s => s.Name == name);

    static IReadOnlyList<FormKey> Objects(IScriptEntryGetter script, string name) =>
        script.Properties.OfType<IScriptObjectListPropertyGetter>().FirstOrDefault(p => p.Name == name)?.Objects.Select(o => o.Object.FormKey).ToList() ?? [];

    static IReadOnlyList<string> Texts(IScriptEntryGetter script, string name) =>
        script.Properties.OfType<IScriptStringListPropertyGetter>().FirstOrDefault(p => p.Name == name)?.Data.ToList() ?? [];
}
