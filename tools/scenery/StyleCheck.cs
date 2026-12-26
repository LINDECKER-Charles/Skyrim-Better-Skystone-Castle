using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using nifly;

namespace CastleScenery;

/// <summary>What keeps the castle in Skyrim: a piece that a theme, the Deep Armory or the showroom places wears the textures of the game, its add-ons or
/// Skystone Castle, whoever made its model. Read in their archives alone: neither our build nor a texture mod of the player counts. And a piece of ours that
/// moves by a behaviour graph is no static, which would keep it still.</summary>
/// <remarks>A record of the game that is placed as it is wears what the game gave it, and moves as it does there. A static plays an animation that its model
/// holds by itself: the candles and the pipe gears of the game are such statics.</remarks>
static class StyleCheck
{
    public const string DeepArmory = "BSC_DeepArmory", Showroom = "BSC_Showroom";

    /// <summary>Plugins whose archives give the look of the castle.</summary>
    public static readonly string[] Sources = ["Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm", "SkystoneCastle.esp"];

    /// <summary>Textures of ours that may show, by the start of their path, and why.</summary>
    public static readonly IReadOnlyDictionary<string, string> Allowed = new Dictionary<string, string>
    {
        [@"textures\bsc\clear"] = "glass: it shows nothing of its own",
        [@"textures\bsc\sky"] = "the sky, the charts and the map of the Skyshard room",
        [@"textures\bsc\milkyway"] = "the sky of the Skyshard room",
        [@"textures\bsc\nebula"] = "the sky of the Skyshard room",
        [@"textures\dlc02\armor\stalhrimshield\stalhrim_shield_m"] = "the shield of the game names this file, which the game does not have",
    };

    /// <summary>Models with a behaviour graph that are meant to stay still, by the start of their path, and why.</summary>
    public static readonly IReadOnlyDictionary<string, string> Still = new Dictionary<string, string>
    {
        [@"meshes\clutter\books\"] = "a closed book",
        [@"meshes\dungeons\dwemer\animated\dwecenturionambush\"] = "the berth of a centurion, whose gate stays as it is",
        [@"meshes\dlc02\dungeons\dwemer\animated\dwekagrumezpanel01\"] = "a panel that only moves for the puzzle it belongs to",
        [@"meshes\clutter\dragonpriestmaskaltar\bust\"] = "a bust that only moves on its own altar",
        [@"meshes\dlc01\clutter\vampirecoffin\"] = "a closed coffin",
        [@"meshes\dlc01\dungeons\castle\animated\cascoffinpuzzlespike\"] = "a post that only moves for the puzzle it belongs to",
        [@"meshes\dlc01\dungeons\castle\animated\maingate\"] = "a gate that stays shut: arms hang on it",
        [@"meshes\dungeons\nordic\doors\animated\portcullis\"] = "a gate that stays shut: arms hang on it",
        [@"meshes\dungeons\nordic\doors\animated\puzzledoor\"] = "a door that stays shut behind the claws",
        [@"meshes\clutter\ruins\pillar\"] = "a pillar whose puzzle was solved long ago",
    };

    /// <summary>The glass of what the showroom still sells: never more than a look at the piece.</summary>
    const string Cast = "BSC_Cast_";

    /// <summary>What a model shows: every texture that its shapes name, as <see cref="TextureCheck.TexturePath"/> writes them.</summary>
    /// <param name="Graph">It moves by a behaviour graph.</param>
    public sealed record Look(IReadOnlyList<string> Textures, bool Graph);

    /// <param name="Records">The records of ours that show the model so.</param>
    /// <param name="Strange">Textures that none of <see cref="Sources"/> has. A map that goes with one of them is left out.</param>
    /// <param name="IsStill">A static keeps still what should move.</param>
    /// <param name="Places">Who places it: a theme and its element, or a room.</param>
    public sealed record Finding(string Model, IReadOnlyList<string> Records, IReadOnlyList<string> Strange, bool IsStill, IReadOnlyList<string> Places)
    {
        public override string ToString() => $"{Model} ({Some(Records)}), placed by {Some(Places)}: " + string.Join("; ", new[]
        {
            Strange.Count == 0 ? null : $"not of Skyrim: {string.Join(", ", Strange)}",
            IsStill ? "it moves by a behaviour graph and a static keeps it still: give the piece \"moves\", or the model a line in StyleCheck.Still" : null,
        }.Where(p => p != null));

        static string Some(IReadOnlyList<string> names) => string.Join(", ", names.Take(4)) + (names.Count > 4 ? $" and {names.Count - 4} more" : "");
    }

    /// <param name="main">The main plugin.</param>
    /// <param name="known">True for a texture that the archives of <see cref="Sources"/> hold.</param>
    /// <param name="look">What a model shows, by its path under meshes\; null when no file gives it.</param>
    public static (int Checked, IReadOnlyList<Finding> Findings) Run(ISkyrimModGetter main, Func<string, bool> known, Func<string, Look> look)
    {
        var found = new List<(string Record, string Model, IReadOnlyList<string> Strange, bool IsStill, FormKey Key)>();
        var placed = Placed(main).Where(p => p.Piece.ModKey == main.ModKey).ToLookup(p => p.Piece, p => p.Place);
        var sets = main.TextureSets.ToDictionary(t => t.FormKey);
        int count = 0;
        foreach (var record in main.EnumerateMajorRecords().Where(r => placed.Contains(r.FormKey)))
        {
            if (record is not IModeledGetter { Model: { } model }) continue;
            count++;
            string name = record.EditorID ?? record.FormKey.ToString(), path = GameFiles.ModelPath(model.File.GivenPath);
            var shows = look(path);
            var textures = (model.AlternateTextures ?? []).Where(t => sets.ContainsKey(t.NewTexture.FormKey)).SelectMany(t => TextureCheck.FilesOf(sets[t.NewTexture.FormKey]))
                .Concat(GameFiles.IsOurs(path) ? shows?.Textures ?? [] : []);
            var strange = Main(textures.Where(t => !known(t) && !StartsWithOne(t, Allowed)).ToHashSet());
            bool still = record is IStaticGetter && shows?.Graph == true && !name.StartsWith(Cast, StringComparison.Ordinal) && !StartsWithOne(path, Still);
            if (strange.Count > 0 || still) found.Add((name, path, strange, still, record.FormKey));
        }
        return (count, found.GroupBy(f => (f.Model, Strange: string.Join("|", f.Strange), f.IsStill)).Select(g => new Finding(g.Key.Model, g.Select(f => f.Record).Order(StringComparer.Ordinal).ToList(),
            g.First().Strange, g.Key.IsStill, g.SelectMany(f => placed[f.Key]).Distinct().Order(StringComparer.Ordinal).ToList())).OrderBy(f => f.Model, StringComparer.Ordinal).ThenBy(f => f.Records[0], StringComparer.Ordinal).ToList());
    }

    static bool StartsWithOne(string path, IReadOnlyDictionary<string, string> starts) => starts.Keys.Any(s => path.StartsWith(s, StringComparison.Ordinal));

    /// <summary>Without the normal, glow and reflection maps of a texture that is there itself: <c>brass_n.dds</c> beside <c>brass.dds</c>.</summary>
    static IReadOnlyList<string> Main(IReadOnlySet<string> textures) =>
        textures.Where(t => t.LastIndexOf('_') is var at && (at < 0 || !textures.Contains(t[..at] + Path.GetExtension(t)))).Order(StringComparer.Ordinal).ToList();

    /// <summary>What a theme shows anywhere, then everything in the two rooms.</summary>
    static IEnumerable<(FormKey Piece, string Place)> Placed(ISkyrimModGetter main)
    {
        var states = ThemeStates.Read(main);
        var owners = states.Themes.SelectMany(t => t.Elements.Select(e => (e.Marker, Name: $"{t.Key}.{e.Key}")).Append((Marker: t.Showroom, Name: $"{t.Key} showroom"))).ToDictionary(o => o.Marker, o => o.Name);
        foreach (var cell in main.EnumerateMajorRecords<ICellGetter>())
            foreach (var piece in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>())
                if (piece.EnableParent is { } parent && owners.TryGetValue(states.Hall.StandsFor(parent.Reference.FormKey), out var owner)) yield return (piece.Base.FormKey, owner);
                else if (cell.EditorID is DeepArmory or Showroom) yield return (piece.Base.FormKey, cell.EditorID);
    }

    public static Look Read(byte[] model)
    {
        using var nif = new NifFile(new vectoruchar(model));
        var textures = nif.GetShapes().SelectMany(shape => Enumerable.Range(0, 9).Select(slot => nif.GetTexturePathByIndex(shape, (uint)slot))).Where(t => !string.IsNullOrEmpty(t)).Select(TextureCheck.TexturePath).Distinct().ToList();
        return new(textures, HasGraph(nif));
    }

    static bool HasGraph(NifFile nif)
    {
        var header = nif.GetHeader();
        for (uint id = 0; id < header.GetNumBlocks(); id++)
            if (header.GetBlockById(id)?.GetBlockName() == "BSBehaviorGraphExtraData") return true;
        return false;
    }
}
