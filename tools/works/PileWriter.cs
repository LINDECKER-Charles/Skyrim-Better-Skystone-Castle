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
    const string Plain = "BSC_PlainTemplate", Glass = "BSC_GlassTemplate", Stone = "BSC_CastStone";

    /// <summary>The element that lights the great hall, in every theme.</summary>
    const string Lamps = "HallLight";

    /// <summary>Persistent, and held in place: what the glass is copied from must be loaded with the room.</summary>
    const int AlwaysThere = 0x20000400;

    static readonly FormKey Heading = FormKey.Factory("000034:Skyrim.esm");

    /// <summary>Where the sign of a trial stands, from the origin of a stand: at the edge of the aisle.</summary>
    static readonly P3Float BesideDesk = new(-140, -262, 0), BesideStage = new(-130, -392, 0);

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
            int lit = 0;
            var lamps = LampsOf(theme);
            for (int i = 0; i < theme.Elements.Count && i < Stands.Count; i++)
            {
                var element = theme.Elements[i];
                var marker = scope.PlaceHidden(Cell, showroom.Origin, "marker:Glass:" + element.Key, $"BSC_Theme{theme.Key}{element.Key}GlassMarker", disabled: true).FormKey;
                markers.Add(marker);
                var samples = LayByHand(scope, theme, element, Stands[i], SamplesOf(theme, i));
                var pieces = PiecesOf(element);
                var backed = Back(scope, theme, Stands[i]) is { } back ? [.. fixedPieces, back] : fixedPieces;
                var (real, cast) = Write(scope, element, Stands[i], backed, samples, SourcesOf(pieces), lamps, shownOn[i], marker, plain, glass);
                piled.Add($"{element.Key} {real}");
                lit += cast;
            }
            casts.Add(scope.FormList("Casts", $"BSC_Theme{theme.Key}Casts", markers));
            Console.WriteLine($"showroom of {theme.Key}: {lit} pieces of glass before anything is bought; pieces on the stands: {string.Join(", ", piled)}");
        }
        WriteController(casts);

        List<IPlacedObjectGetter> PiecesOf(ThemeStates.Element element) =>
            element.Carries.Append(element.Marker).SelectMany(m => showing[m]).Where(p => !here.Any(h => h.FormKey == p.FormKey)).ToList();

        List<PlacedObject> SamplesOf(ThemeStates.Theme theme, int rank) =>
            here.Where(p => p.EnableParent?.Reference.FormKey == theme.Showroom && Stands[rank].Holds(new(p.Placement.Position, p.Placement.Position), showroom.Origin)
                && p.VirtualMachineAdapter == null).ToList();

        // Its samples, when the element only lights again the lamps of the castle.
        IReadOnlyList<PileSource> LampsOf(ThemeStates.Theme theme)
        {
            int rank = theme.Elements.ToList().FindIndex(e => e.Key == Lamps);
            if (rank < 0 || rank >= Stands.Count) return [];
            return SourcesOf(PiecesOf(theme.Elements[rank])) is { Count: > 0 } own ? own : SourcesOf(SamplesOf(theme, rank));
        }
    }

    FormKey Made(string editorId) => (own.Values.FirstOrDefault(r => r.EditorID == editorId) ?? throw new InvalidOperationException($"the showroom needs {editorId} of the plugin for its glass")).FormKey;

    FormKey Template(string name, string editorId, float x)
    {
        var template = plugin.Place(Cell, "ref:" + editorId, Made(name), showroom.Origin + new P3Float(-2400 + x, -640, 0), default, 1, editorId, persistent: true);
        template.MajorRecordFlagsRaw |= AlwaysThere;
        return template.FormKey;
    }

    /// <returns>Pieces of the pile and pieces of glass.</returns>
    (int Real, int Glass) Write(PluginBuilder scope, ThemeStates.Element element, Stand stand, IReadOnlyList<Piece> fixedPieces, IReadOnlyList<PlacedObject> samples,
        IReadOnlyList<PileSource> sources, IReadOnlyList<PileSource> lamps, HashSet<string> elsewhere, FormKey glassMarker, FormKey plain, FormKey glass)
    {
        var given = samples.Select(p => (Reference: p, Piece: PieceOf(p, element.Marker.ToString()))).ToList();
        var (from, to) = (PileMaker.From(stand.BoxIn(showroom.Origin).Min) - new System.Numerics.Vector3(40), PileMaker.From(stand.BoxIn(showroom.Origin).Max) + new System.Numerics.Vector3(40));
        var around = fixedPieces.Where(p => Solid.Bounds(p.Body) is var (low, high) && low.X < to.X && high.X > from.X && low.Y < to.Y && high.Y > from.Y).Append(Ledger(stand));
        var maker = new PileMaker(models, stand, showroom.Origin, around, given.Where(g => g.Piece != null).Select(g => (SourceOf(g.Reference), g.Piece)));
        var shown = sources.Count > 0 ? sources : given.Where(g => g.Piece != null).Select(g => SourceOf(g.Reference)).ToList();
        var made = maker.Fill(shown, shown.Count > 0 ? lamps : null, elsewhere);
        elsewhere.UnionWith(made.Select(p => p.Source.Skin));
        if (maker.HasBorrowed) Console.WriteLine($"showroom of {scope.Theme}: {element.Key} has nothing solid to show at the height of the eyes, its stand borrows the lamps of {Lamps}");
        foreach (var (left, problem) in maker.LeftOut)
        {
            var sample = given.First(g => g.Piece == left).Reference;
            Console.WriteLine($"showroom of {scope.Theme}: a sample of {element.Key} is left out of {stand.Key}: {problem}");
            Cell.Temporary.Remove(sample);
            Cell.Persistent.Remove(sample);
        }
        given.RemoveAll(g => maker.LeftOut.Any(l => l.Sample == g.Piece));
        // A light has no shape: it goes with the lamp that it lit.
        foreach (var (light, _) in given.Where(g => g.Piece == null && maker.LeftOut.Any(l => PileMaker.IsOver(l.Sample.Position, PileMaker.From(g.Reference.Placement.Position)))).ToList())
        {
            Cell.Temporary.Remove(light);
            given.RemoveAll(g => g.Reference == light);
        }
        foreach (var (sample, _) in given) sample.EnableParent = PluginBuilder.Follow(element.Marker);

        if (shown.Count > 0 && given.Count + made.Count < PileMaker.Poor)
        {
            var unused = sources.Select(s => (s.Model, Why: maker.WhyNot(s.Model))).Where(s => s.Why != null).Distinct().Select(s => $"{s.Model} ({s.Why})").ToList();
            Console.WriteLine($"showroom of {scope.Theme}: the stand of {element.Key} is poor, with {given.Count + made.Count} pieces of {sources.Count} models. Not used: {(unused.Count == 0 ? "none" : string.Join(", ", unused))}");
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
        int casts = 0;
        foreach (var (model, position, rotation, scale) in given.Where(g => g.Piece != null)
            .Select(g => (g.Piece.Model, g.Reference.Placement.Position, g.Reference.Placement.Rotation, g.Reference.Scale ?? 1))
            .Concat(made.Select(p => (p.Source.Model, At(p.Position), At(p.Turn), p.Scale))))
        {
            if (models.CastOf(model) is not { } cast) continue;
            var piece = scope.Place(Cell, Name("glass", model), CastBase(scope, cast), position, rotation, scale);
            piece.EnableParent = PluginBuilder.Follow(glassMarker);
            var properties = new List<ScriptProperty> { Scripts.Of("Plain", plain), Scripts.Of("Glass", glass) };
            if (cast.Hidden.Count > 0) properties.Add(Scripts.Of("HiddenShapes", cast.Hidden));
            piece.VirtualMachineAdapter = Scripts.Attach(GlassScript, properties.ToArray());
            casts++;
        }
        return (given.Count + made.Count, casts);
    }

    /// <summary>What <c>showroom.json</c> lays on a stand takes the place of the samples of the theme file.</summary>
    IReadOnlyList<PlacedObject> LayByHand(PluginBuilder scope, ThemeStates.Theme theme, ThemeStates.Element element, Stand stand, List<PlacedObject> samples)
    {
        if (showroom.Layout.SamplesOf(theme.Key, element.Key) is not { } own) return samples;
        foreach (var sample in samples)
        {
            Cell.Temporary.Remove(sample);
            Cell.Persistent.Remove(sample);
        }
        return own.Select(sample =>
        {
            var (position, rotation) = stand.Place(sample, showroom.Origin);
            var placed = scope.Place(Cell, $"showroom:{element.Key}:own:{sample.Key}", scope.BaseOf(sample.ToLayout()), position, rotation, sample.Scale);
            placed.Radius = sample.Radius;
            return placed;
        }).ToList();
    }

    /// <summary>The panel of a stand in the materials of the theme, on while the castle follows it.</summary>
    /// <returns>Null for a theme that has none.</returns>
    Piece Back(PluginBuilder scope, ThemeStates.Theme theme, Stand stand)
    {
        string model = $@"BSC\Showroom\{(stand.IsStage ? "Stage" : "Booth")}{theme.Key}.nif";
        if (models.Meshes[GameFiles.ModelPath(model)].Parts.Count == 0) return null;
        var back = scope.Place(Cell, "showroom:back:" + stand.Key, scope.BaseOf(new Layout.Piece("back", model, [0, 0, 0])), showroom.Origin + stand.Desk.Position, stand.Desk.Rotation);
        back.EnableParent = PluginBuilder.Follow(theme.Showroom);
        return PieceOf(back);
    }

    /// <summary>The controller of the glass, the sign that goes to the stand of the element on trial, and the place of that sign at each stand.</summary>
    void WriteController(IReadOnlyList<FormKey> casts)
    {
        var spots = Stands.Select(stand =>
        {
            var at = showroom.Origin + stand.Desk.Position + Geometry.Rotated(stand.IsStage ? BesideStage : BesideDesk, stand.Desk.Rotation);
            return plugin.Place(Cell, "spot:" + stand.Key, Heading, new P3Float(at.X, at.Y, showroom.Origin.Z), stand.Desk.Rotation, persistent: true).FormKey;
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

    IMajorRecordGetter Record(FormKey key) => own.TryGetValue(key, out var record) ? record : plugin.Written.Statics.TryGetValue(key) ?? plugin.OfMasters(key);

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
        return new("ledger", "Ledger", path, models.Meshes[path], PileMaker.From(position), Piece.Rotation(0, 0, rotation.Z), Stand.LedgerScale, true, true, false);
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
