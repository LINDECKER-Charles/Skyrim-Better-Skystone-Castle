using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Fills the stands of the showroom once the themes are written: the pile of each element, from the pieces the element shows in the
/// castle, and the same pile in glass.</summary>
/// <remarks>
/// The pile follows the marker of the element, on while the castle follows its theme and the player owns it or tries it. The glass follows
/// a marker of its own, which <c>BSC_Showroom</c> turns on in the other case, for the active theme only: the marker of an element is off in
/// the two other themes too, so the glass cannot simply be its opposite.
/// </remarks>
sealed class PileWriter
{
    /// <summary>BSC_Showroom looks its reference up by this FormID.</summary>
    public const uint ControllerId = 0x0F0007;

    public const string ControllerKey = "showroom:controller", ControllerScript = "BSC_Showroom", GlassScript = "BSC_GlassPiece";

    /// <summary>Records of the glass of the Collection Hall, made by hand.</summary>
    const string Plain = Exhibits.PlainTemplate, Glass = Exhibits.GlassTemplate, Stone = Exhibits.Stone;

    /// <summary>The element that lights the great hall, in every theme.</summary>
    const string Lamps = "HallLight";

    /// <summary>Persistent, and held in place: what the glass is copied from must be loaded with the room.</summary>
    const int AlwaysThere = 0x20000400;

    static readonly FormKey Heading = FormKey.Factory("000034:Skyrim.esm");

    /// <summary>Where the sign of a trial stands, from the origin of a stand: beside whoever reads the ledger, before the pile.</summary>
    static readonly P3Float BesideDesk = new(-100, -172, 0), BesideTable = new(-128, -172, 0), BesideDais = new(-60, -286, 0);

    readonly PluginBuilder plugin;
    readonly ShowroomWriter showroom;
    readonly StandModels models;
    readonly Dictionary<FormKey, IMajorRecordGetter> own;
    readonly HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

    public PileWriter(PluginBuilder plugin, ShowroomWriter showroom)
    {
        (this.plugin, this.showroom) = (plugin, showroom);
        models = showroom.Layout.Models ?? throw new InvalidOperationException("the showroom needs the models of the game to fill its stands");
        own = plugin.Written.EnumerateMajorRecords().ToDictionary(r => r.FormKey);
        stone = new(() => Made(Stone));
        ledgerModel = new(() => ModelOf(Cell.Temporary.Concat(Cell.Persistent).OfType<IPlacedObjectGetter>()
            .First(p => p.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_ThemeStand") == true).Base.FormKey).File.GivenPath);
    }

    Cell Cell => showroom.Cell;

    /// <summary>The ledgers all look alike: any of them tells the model.</summary>
    readonly Lazy<string> ledgerModel;

    readonly Lazy<FormKey> stone;

    IReadOnlyList<Stand> Stands => showroom.Layout.Stands;

    public void Write()
    {
        var (plain, glass) = (Template(Plain, "BSC_ShowroomPlainRef", 0), Template(Glass, "BSC_ShowroomGlassRef", 160));
        var states = ThemeStates.Read(plugin.Written);
        var showing = own.Values.OfType<IPlacedObjectGetter>().Where(p => p.EnableParent is { } parent && !parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))
            .ToLookup(p => p.EnableParent.Reference.FormKey);
        var here = Cell.Persistent.Concat(Cell.Temporary).OfType<PlacedObject>().ToList();
        var fixedPieces = here.Where(p => p.EnableParent == null).Select(p => PieceOf(p)).Where(p => p != null).ToList();

        var casts = new List<FormKey>();
        var shownOn = Stands.Select(_ => new HashSet<string>(StringComparer.Ordinal)).ToList();
        foreach (var theme in states.Themes)
        {
            var scope = plugin.For(theme.Key, theme.Number);
            var markers = new List<FormKey>();
            var piled = new List<string>();
            var shown = new HashSet<string>(StringComparer.Ordinal);
            int lit = 0;
            var lamps = LampsOf(scope, theme);
            for (int i = 0; i < theme.Elements.Count && i < Stands.Count; i++)
            {
                var element = theme.Elements[i];
                var marker = scope.PlaceHidden(Cell, showroom.Origin, "marker:Glass:" + element.Key, $"BSC_Theme{theme.Key}{element.Key}GlassMarker", disabled: true).FormKey;
                markers.Add(marker);
                var pieces = PiecesOf(element);
                var (real, cast) = Write(scope, theme, element, Stands[i], fixedPieces, SourcesOf(pieces), lamps, shownOn[i], shown, Allowed(lit, Math.Min(theme.Elements.Count, Stands.Count) - i - 1), marker, plain, glass);
                piled.Add($"{element.Key} {real}");
                lit += cast;
            }
            casts.Add(scope.FormList("Casts", $"BSC_Theme{theme.Key}Casts", markers));
            Console.WriteLine($"showroom of {theme.Key}: {lit} pieces of glass before anything is bought; pieces on the stands: {string.Join(", ", piled)}");
        }
        WriteController(casts);

        List<IPlacedObjectGetter> PiecesOf(ThemeStates.Element element) =>
            element.Carries.Append(element.Marker).SelectMany(m => showing[m]).Where(p => !here.Any(h => h.FormKey == p.FormKey)).ToList();

        // Its samples, when the element only lights again the lamps of the castle.
        IReadOnlyList<PileSource> LampsOf(PluginBuilder scope, ThemeStates.Theme theme)
        {
            int rank = theme.Elements.ToList().FindIndex(e => e.Key == Lamps);
            if (rank < 0 || rank >= Stands.Count) return [];
            var own = SourcesOf(PiecesOf(theme.Elements[rank]));
            // And the chandeliers: what the stands with free posts sell.
            var hung = Enumerable.Range(0, Math.Min(theme.Elements.Count, Stands.Count)).Where(i => Stands[i].Rack > 0 && !Stands[i].IsOnWall)
                .SelectMany(i => SourcesOf([.. PiecesOf(theme.Elements[i]), .. SamplesOf(scope, theme.Key, theme.Elements[i].Key)])).Where(s => models.Reviews[s.Model] is { Mount: Mount.Ceiling });
            return (own.Count > 0 ? own : SourcesOf(SamplesOf(scope, theme.Key, Lamps))).Concat(hung).DistinctBy(s => s.Skin).ToList();
        }
    }

    /// <summary>Pieces of glass that a theme may have in the room: the player loads them all with it.</summary>
    public const int MostGlass = 200;

    /// <summary>What the stands that follow keep of it, each.</summary>
    const int Kept = 5;

    /// <summary>Pieces that a stand may take, so that a theme never goes over <see cref="MostGlass"/>.</summary>
    /// <param name="placed">On the stands before it.</param>
    /// <param name="left">Stands after it.</param>
    public static int Allowed(int placed, int left) => MostGlass - placed - Kept * left;

    FormKey Made(string editorId) => (own.Values.FirstOrDefault(r => r.EditorID == editorId) ?? throw new InvalidOperationException($"the showroom needs {editorId} of the plugin for its glass")).FormKey;

    FormKey Template(string name, string editorId, float x)
    {
        var template = plugin.Place(Cell, "ref:" + editorId, Made(name), showroom.Origin + new P3Float(-2400 + x, -640, 0), default, 1, editorId, persistent: true);
        template.MajorRecordFlagsRaw |= AlwaysThere;
        return template.FormKey;
    }

    /// <returns>Pieces of the pile and pieces of glass.</returns>
    (int Real, int Glass) Write(PluginBuilder scope, ThemeStates.Theme theme, ThemeStates.Element element, Stand stand, IReadOnlyList<Piece> fixedPieces, IReadOnlyList<PileSource> brings,
        IReadOnlyList<PileSource> lamps, HashSet<string> elsewhere, HashSet<string> before, int limit, FormKey glassMarker, FormKey plain, FormKey glass)
    {
        var samples = SamplesOf(scope, theme.Key, element.Key);
        var chosen = SourcesOf(samples).ToList();
        int Choice(PileSource source) => chosen.FindIndex(c => c.Skin == source.Skin) is >= 0 and var rank ? rank : int.MaxValue;
        List<PileSource> sources = [.. brings.Select(b => b with { Choice = Choice(b) }), .. chosen.Where(c => brings.All(b => b.Skin != c.Skin)).Select(c => c with { Choice = Choice(c), Scale = MathF.Max(1, c.Scale) })];
        var (from, to) = (PileMaker.From(stand.BoxIn(showroom.Origin).Min) - new System.Numerics.Vector3(40), PileMaker.From(stand.BoxIn(showroom.Origin).Max) + new System.Numerics.Vector3(40));
        var around = fixedPieces.Where(p => Solid.Bounds(p.Body) is var (low, high) && low.X < to.X && high.X > from.X && low.Y < to.Y && high.Y > from.Y).Append(Ledger(stand));
        var maker = new PileMaker(models, stand, showroom.Origin, around);
        var made = maker.Fill(sources, sources.Count > 0 ? lamps : null, elsewhere.Union(before).ToHashSet(), limit);
        foreach (string problem in SampleRules.Problems($"{theme.Key}.{element.Key}", Array.IndexOf(showroom.Layout.Stands, stand) + 1, stand, Named(theme.Key, element.Key, samples), models, Alone, made)) Console.WriteLine("SAMPLE " + problem);
        float? Alone(PileSource source) => new PileMaker(models, stand, showroom.Origin, around).Fill([source with { Choice = 0 }]).Select(p => (float?)p.Scale).Max();
        foreach (var skins in new[] { elsewhere, before }) skins.UnionWith(made.Select(p => p.Source.Skin));
        if (maker.HasBorrowed) Console.WriteLine($"showroom of {scope.Theme}: {element.Key} has nothing solid to show at the height of the eyes, its stand borrows the lamps of {Lamps}");
        if (sources.Count > 0 && made.Count < PileMaker.Poor)
        {
            var unused = sources.Select(s => (s.Model, Why: models.WhyNot(s.Model))).Where(s => s.Why != null).Distinct().Select(s => $"{s.Model} ({s.Why})").ToList();
            Console.WriteLine($"showroom of {scope.Theme}: the stand of {element.Key} is poor, with {made.Count} pieces of {sources.Count} models. Not used: {(unused.Count == 0 ? "none" : string.Join(", ", unused))}");
        }

        var counts = new Dictionary<string, int>();
        string Name(string kind, string model)
        {
            string file = $"{kind}:{Path.GetFileNameWithoutExtension(model)}";
            return $"showroom:{element.Key}:{file}:{counts[file] = counts.GetValueOrDefault(file) + 1}";
        }
        foreach (var piece in made)
        {
            var real = scope.Place(Cell, Name("pile", piece.Source.Model), RealBase(scope, piece.Source), At(piece.Position), At(piece.Turn), piece.Scale);
            real.EnableParent = PluginBuilder.Follow(element.Marker);
        }
        Light(scope, element, samples, made);
        int casts = 0;
        foreach (var solid in made)
        {
            if (models.CastOf(solid.Source.Model) is not { } cast) continue;
            var piece = scope.Place(Cell, Name("glass", solid.Source.Model), CastBase(scope, cast), At(solid.Position), At(solid.Turn), solid.Scale);
            piece.EnableParent = PluginBuilder.Follow(glassMarker);
            var properties = new List<ScriptProperty> { Scripts.Of("Plain", plain), Scripts.Of("Glass", glass) };
            if (cast.Hidden.Count > 0) properties.Add(Scripts.Of("HiddenShapes", cast.Hidden));
            piece.VirtualMachineAdapter = Scripts.Attach(GlassScript, properties.ToArray());
            casts++;
        }
        return (made.Count, casts);
    }

    /// <summary>The flame and the light that a sample of the theme file has over it go with each piece that looks like it; the light with the first
    /// one only. They have no shape that glass could show.</summary>
    void Light(PluginBuilder scope, ThemeStates.Element element, IReadOnlyList<PlacedObject> samples, IReadOnlyList<PiledPiece> made)
    {
        int count = 0;
        foreach (var bowl in samples.Where(s => !IsLoose(s)).DistinctBy(s => SourceOf(s).Skin))
        {
            string skin = SourceOf(bowl).Skin;
            var over = samples.Where(s => IsLoose(s) && Apart(s, bowl) is var apart && MathF.Abs(apart.X) < SampleRules.SameSpot && MathF.Abs(apart.Y) < SampleRules.SameSpot).ToList();
            foreach (var (piece, rank) in made.Where(p => p.Source.Skin == skin).Select((p, i) => (p, i)))
                foreach (var loose in over)
                {
                    bool isLight = ModelOf(loose.Base.FormKey) == null;
                    if (isLight && rank > 0) continue;
                    float grown = piece.Scale / (bowl.Scale ?? 1);
                    var placed = scope.Place(Cell, $"showroom:{element.Key}:over:{++count}", loose.Base.FormKey, At(piece.Position) + Apart(loose, bowl) * grown, loose.Placement.Rotation, isLight ? 1 : (loose.Scale ?? 1) * grown);
                    placed.Radius = loose.Radius;
                    placed.EnableParent = PluginBuilder.Follow(element.Marker);
                }
        }

        static P3Float Apart(PlacedObject one, PlacedObject from) => one.Placement.Position - from.Placement.Position;
    }

    /// <summary>The samples of an element, as <see cref="SampleRules"/> judges them.</summary>
    List<SampleRules.Sample> Named(string theme, string element, IReadOnlyList<PlacedObject> samples) =>
        samples.Zip(showroom.Layout.SamplesOf(theme, element), (laid, sample) => new SampleRules.Sample(sample.Key, PileMaker.From(laid.Placement.Position), SourceOf(laid),
            Record(laid.Base.FormKey) is ILightGetter light ? light.Radius + (laid.Radius ?? 0) : 0)).ToList();

    /// <summary>Held by nothing: a light, a flame, a smoke.</summary>
    bool IsLoose(PlacedObject sample) => SourceOf(sample) is not { } source || models.Reviews[source.Model] is { Mount: Mount.Free };

    /// <summary>What the theme file names as samples of an element, in no cell: it tells what to show, and what burns over it.</summary>
    IReadOnlyList<PlacedObject> SamplesOf(PluginBuilder scope, string theme, string element) => showroom.Layout.SamplesOf(theme, element).Select(sample =>
    {
        var piece = sample.ToLayout();
        var laid = new PlacedObject(FormKey.Null, SkyrimRelease.SkyrimSE) { Placement = new Placement { Position = piece.Position, Rotation = piece.Rotation }, Scale = sample.Scale, Radius = sample.Radius };
        laid.Base.SetTo(scope.BaseOf(ThemeWriter.Mesh(piece)));
        return laid;
    }).ToList();

    /// <summary>The controller of the glass, the sign that goes to the stand of the element on trial, and the place of that sign at each stand.</summary>
    void WriteController(IReadOnlyList<FormKey> casts)
    {
        var spots = Stands.Select(stand =>
        {
            var beside = stand.Display switch { Display.Dais => BesideDais, Display.Table => BesideTable, _ => BesideDesk };
            // A save keeps the place of a persistent marker: the ones of the former room are not used again.
            return plugin.Place(Cell, "place:" + stand.Key, Heading, showroom.Origin + stand.Position + Geometry.Rotated(beside, stand.Rotation), stand.Rotation, persistent: true).FormKey;
        }).ToList();
        var text = plugin.Message("BSC_ShowroomTrial", "On trial: for two hours from the moment you asked, the castle shows this element as if it were yours. Its ledger still sells it.", "On trial");
        var lectern = plugin.Activator("showroomTrial", "BSC_ShowroomTrialSign", "On trial", "Read", showroom.Layout.Selector.Object);
        var sign = plugin.Place(Cell, "ref:ShowroomTrial", lectern, showroom.Origin + new P3Float(-2400, -800, 0), default, 0.7f, "BSC_ShowroomTrialRef", persistent: true, disabled: true);
        sign.VirtualMachineAdapter = Scripts.Attach("BSC_ShowroomSign", Scripts.Of("Text", text));

        var controller = plugin.PlaceHidden(Cell, showroom.Origin, plugin.Fixed(ControllerKey, ControllerId), "BSC_ShowroomRef");
        controller.VirtualMachineAdapter = Scripts.Attach(ControllerScript,
            Scripts.Of("Casts", plugin.FormList("ShowroomCasts", "BSC_ShowroomCasts", casts)),
            Scripts.Of("Spots", plugin.FormList("ShowroomSpots", "BSC_ShowroomSpots", spots)),
            Scripts.Of("TrialSign", sign.FormKey));
    }

    // ---- What the element shows

    /// <summary>The models that the pieces of an element show, each one once.</summary>
    IReadOnlyList<PileSource> SourcesOf(IReadOnlyList<IPlacedObjectGetter> pieces) =>
        pieces.Select(p => (Piece: p, Source: SourceOf(p))).Where(p => p.Source != null).GroupBy(p => p.Source.Skin).Select(g => g.First().Source with
        {
            // A static, when one of them is: it needs no copy.
            Base = g.Select(p => p.Source.Base).OrderBy(b => CanStand(Record(b)) ? 0 : 1).ThenBy(b => b.ToString(), StringComparer.Ordinal).First(),
            Count = g.Count(), Lies = g.Count(p => p.Source.Lies) * 2 > g.Count(),
        }).ToList();

    /// <summary>Null for what has no model: a light, a sound, a marker.</summary>
    PileSource SourceOf(IPlacedObjectGetter piece)
    {
        if (ModelOf(piece.Base.FormKey) is not { } model) return null;
        string path = GameFiles.ModelPath(model.File.GivenPath);
        string skin = string.Join("|", (model.AlternateTextures ?? []).Select(a => $"{a.Index}:{a.NewTexture.FormKey}").Prepend(path));
        var turn = piece.Placement?.Rotation ?? default;
        bool lies = models.Reviews[path]?.FrontAxis is { } front && MathF.Abs(System.Numerics.Vector3.TransformNormal(front, Piece.Rotation(turn.X, turn.Y, turn.Z)).Z) > 0.9f;
        return new(piece.Base.FormKey, path, skin, 1, lies, piece.Scale ?? 1);
    }

    IModelGetter ModelOf(FormKey key) => Record(key) is IModeledGetter { Model: { } model } record && record is not ILightGetter && !string.IsNullOrEmpty(model.File.GivenPath) ? model : null;

    IMajorRecordGetter Record(FormKey key) => own.TryGetValue(key, out var record) ? record : plugin.RecordOf(key);

    /// <summary>What the player neither takes, uses nor searches.</summary>
    static bool CanStand(IMajorRecordGetter record) => record is IStaticGetter or IMoveableStaticGetter or ITreeGetter;

    Piece PieceOf(IPlacedObjectGetter reference, string parent = null)
    {
        if (reference.Placement == null || ModelOf(reference.Base.FormKey) is not { } model) return null;
        string path = GameFiles.ModelPath(model.File.GivenPath);
        var mesh = models.Meshes[path];
        var (at, turn) = (PileMaker.From(reference.Placement.Position), reference.Placement.Rotation);
        return mesh.Parts.Count == 0 ? null
            : new(reference.FormKey.ToString(), Path.GetFileNameWithoutExtension(path), path, mesh, at, Piece.Rotation(turn.X, turn.Y, turn.Z), reference.Scale ?? 1, true, false, false, Parent: parent);
    }

    /// <summary>The ledger of a stand: every theme lays its own there, all alike.</summary>
    Piece Ledger(Stand stand)
    {
        var (position, rotation) = stand.LedgerAt(showroom.Origin);
        string path = GameFiles.ModelPath(ledgerModel.Value);
        return new("ledger", "Ledger", path, models.Meshes[path], PileMaker.From(position), Piece.Rotation(0, 0, rotation.Z), stand.LedgerScale, true, true, false);
    }

    // ---- Bases

    /// <summary>The base of a piece of the pile: the one of the castle, or a static of ours that looks like it when the player could take it or use it.</summary>
    FormKey RealBase(PluginBuilder scope, PileSource source)
    {
        var record = Record(source.Base);
        if (CanStand(record)) return source.Base;
        string name = $"stat:pile:{source.Base}";
        if (statics.TryGetValue(scope.Theme + name, out var known)) return known;
        var model = ModelOf(source.Base).DeepCopy();
        model.Data = null;
        return statics[scope.Theme + name] = scope.Add(new Static(scope.Key(name), SkyrimRelease.SkyrimSE)
        {
            EditorID = EditorIdOf("Pile", scope, source.Model), Model = model, ObjectBounds = BoundsOf(source.Model), MaxAngle = 90,
        }).FormKey;
    }

    /// <summary>The same model in the pale stone of the casts: what the player sees without the extender that makes glass of it.</summary>
    FormKey CastBase(PluginBuilder scope, StandModels.Cast cast)
    {
        string path = cast.Model;
        string name = $"stat:glass:{path}";
        if (statics.TryGetValue(scope.Theme + name, out var known)) return known;
        var model = new Model { File = path[@"meshes\".Length..], AlternateTextures = new() };
        for (int i = 0; i < cast.Shapes.Count; i++)
        {
            var other = new AlternateTexture { Name = cast.Shapes[i], Index = i };
            other.NewTexture.SetTo(stone.Value);
            model.AlternateTextures.Add(other);
        }
        return statics[scope.Theme + name] = scope.Add(new Static(scope.Key(name), SkyrimRelease.SkyrimSE)
        {
            EditorID = EditorIdOf("Cast", scope, path), Model = model, ObjectBounds = BoundsOf(path), MaxAngle = 90,
        }).FormKey;
    }

    readonly Dictionary<string, FormKey> statics = new();

    /// <summary>Two folders may hold a file of the same name: the folder comes along the second time.</summary>
    string EditorIdOf(string kind, PluginBuilder scope, string path)
    {
        var parts = path.Split('\\');
        for (int taken = 1; ; taken++)
        {
            string name = $"BSC_{kind}_{scope.Theme}_" + string.Concat(string.Join("_", parts[^Math.Min(taken, parts.Length)..]).Replace(".nif", "").Select(c => char.IsAsciiLetterOrDigit(c) || c == '_' ? c : '_'));
            if (taken > parts.Length) name += "_" + taken;
            if (names.Add(name)) return name;
        }
    }

    ObjectBounds BoundsOf(string path)
    {
        var (low, high) = Solid.Bounds(models.Meshes[path].Body);
        return PluginBuilder.Bounds(Down(low.X), Down(low.Y), Down(low.Z), Up(high.X), Up(high.Y), Up(high.Z));

        static short Down(float v) => (short)Math.Clamp(MathF.Floor(v), short.MinValue, short.MaxValue);
        static short Up(float v) => (short)Math.Clamp(MathF.Ceiling(v), short.MinValue, short.MaxValue);
    }

    static P3Float At(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
}
