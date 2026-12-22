using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Writes the architecture that an element dresses again: for a zone, the marker of its copies, and for each wall that some theme changes
/// there, a copy of the same model at the same place, whose static has the textures of the palettes. The original and its copy never show
/// together for long: the controller turns the copies on, waits until the game has built them, then turns the originals off.</summary>
sealed class ShellWriter
{
    /// <summary>The reference that <c>BSC_ThemeShells.Get()</c> looks up by number.</summary>
    public const uint ReferenceId = 0x0F0013;

    public const string Script = "BSC_ThemeShells";

    /// <summary>Walls of each zone whose presence tells that the whole of it is there: the controller waits for their models.</summary>
    public const int Witnesses = 3;

    /// <summary>Outside, the walls that are drawn from afar are persistent and all of them tell. The others come and go with their cell: this many
    /// in each cell tell for them.</summary>
    public const int CellWitnesses = 2;

    readonly PluginBuilder plugin;
    readonly CastleDecorWriter decor;
    readonly ShowroomWriter showroom;
    readonly ThemePlanner planner;

    /// <summary>Every shell marker, those of the castle first, each with the persistent references that follow it.</summary>
    readonly List<(FormKey Marker, FormKey Witnesses, FormKey Bare)> written = new();
    readonly List<FormKey> outside = new();
    readonly HashSet<string> zones = new(StringComparer.Ordinal);
    readonly Dictionary<(string Theme, string Palettes, FormKey Base), FormKey> statics = new();
    readonly Dictionary<(string Theme, string Skin), FormKey> skins = new();

    public ShellWriter(PluginBuilder plugin, CastleDecorWriter decor, ShowroomWriter showroom, ThemePlanner planner) =>
        (this.plugin, this.decor, this.showroom, this.planner) = (plugin, decor, showroom, planner);

    /// <summary>Copies written, for the summary.</summary>
    public int Count { get; private set; }

    /// <returns>The marker of the copies of a zone, for one theme.</returns>
    public FormKey Write(PluginBuilder scope, Themes.Theme theme, Themes.Element element, ThemePlanner.Reshelled shell)
    {
        var walls = planner.Walls[shell.Zone];
        var witnesses = WitnessesOf(walls);
        if (zones.Add(shell.Zone))
        {
            var bare = decor.Shell(shell.Zone, walls);
            // Most originals are not persistent, and making them so would lose them in a save: copies of a few, on the very same spot, answer for all.
            int twins = 0;
            var stand = witnesses.Select(w =>
            {
                if (w.IsOutside && w.IsPersistent) return w.FormKey;
                var twin = Copy(plugin, CastleDecorWriter.WitnessKey(shell.Zone, ++twins), w, w.Reference.Base.FormKey, persistent: true);
                twin.EnableParent = PluginBuilder.Follow(bare);
                return twin.FormKey;
            }).ToList();
            written.Add((bare, plugin.FormList("ShellWitnesses" + shell.Zone, "BSC_ShellWitnesses_" + shell.Zone, stand), bare));
            if (walls[0].IsOutside) outside.Add(bare);
        }

        // In the room itself: what a theme keeps in the showroom follows its showroom set.
        var marker = scope.Place(decor.CellOf(witnesses[0].Cell), "marker:Shell:" + shell.Zone, PluginBuilder.Marker, witnesses[0].Reference.Placement.Position, default, 1,
            $"BSC_ThemeShell_{theme.Key}_{shell.Zone}", persistent: true, disabled: true).FormKey;
        var answering = new Dictionary<FormKey, FormKey>();
        foreach (var wall in walls)
        {
            bool answers = witnesses.Contains(wall);
            var copy = Copy(scope, $"reshell:{element.Key}:{wall.FormKey}", wall, Dressed(scope, theme, shell, wall), answers);
            copy.EnableParent = PluginBuilder.Follow(marker);
            if (answers) answering[wall.FormKey] = copy.FormKey;
        }
        Count += walls.Count;
        // In the order of the castle's own list: outside, the script compares them one by one.
        written.Add((marker, scope.FormList("ShellWitnesses" + shell.Zone, $"BSC_Theme{theme.Key}ShellWitnesses_{shell.Zone}", witnesses.Select(w => answering[w.FormKey])), decor.Shell(shell.Zone, walls)));
        return marker;
    }

    /// <summary>The reference that tells the controller of the shells. Written even when no theme dresses anything: the script looks it up. Its
    /// first three lists go together, entry by entry.</summary>
    public void WriteReference()
    {
        var reference = plugin.PlaceHidden(showroom.Cell, showroom.Origin, decor.Fixed("ref:ThemeShells", ReferenceId), "BSC_ThemeShellsRef");
        reference.VirtualMachineAdapter = Scripts.Attach(Script,
            Scripts.Of("Markers", plugin.FormList("ShellMarkers", "BSC_ShellMarkers", written.Select(w => w.Marker))),
            Scripts.Of("Witnesses", plugin.FormList("ShellWitnesses", "BSC_ShellWitnesses", written.Select(w => w.Witnesses))),
            Scripts.Of("Zones", plugin.FormList("ShellZones", "BSC_ShellZones", written.Select(w => w.Bare))),
            Scripts.Of("Outside", plugin.FormList("ShellsOutside", "BSC_ShellsOutside", outside)),
            Scripts.Of("World", Exterior.WorldKey),
            Scripts.Of("WhenAway", plugin.Global("glob:ShellWhenAway", "BSC_ShellWhenAway")));
    }

    /// <summary>The same model at the same place. What the original has besides, that decides how it looks, goes with it.</summary>
    PlacedObject Copy(PluginBuilder scope, string name, CastleDecorWriter.Wall wall, FormKey piece, bool persistent)
    {
        var original = wall.Reference;
        var copy = wall.IsOutside ? scope.PlaceTwin(name, piece, original, persistent)
            : scope.Place(decor.CellOf(wall.Cell), name, piece, original.Placement.Position, original.Placement.Rotation, original.Scale ?? 1, persistent: persistent);
        copy.Emittance.SetTo(original.Emittance.FormKeyNullable);
        copy.MultiBoundReference.SetTo(original.MultiBoundReference.FormKeyNullable);
        return copy;
    }

    /// <summary>The static of a wall under the palettes: its own when nothing changes.</summary>
    FormKey Dressed(PluginBuilder scope, Themes.Theme theme, ThemePlanner.Reshelled shell, CastleDecorWriter.Wall wall)
    {
        var original = wall.Base;
        var coat = shell.PalettesOf(wall);
        string palettes = string.Join("+", coat);
        if (statics.TryGetValue((theme.Key, palettes, original.FormKey), out var known)) return known;
        var changes = planner.SkinsOf(theme, coat, original);
        if (changes.All(c => c == null)) return statics[(theme.Key, palettes, original.FormKey)] = original.FormKey;

        var dressed = original.Duplicate(scope.Key($"stat:shell:{palettes}:{original.FormKey}"));
        dressed.EditorID = $"BSC_Wall_{theme.Key}_{palettes.Replace("+", "")}_{original.EditorID}";
        // Without the list of its textures: its format is the one of the version that the record was saved with.
        dressed.Model.Data = null;
        var shapes = planner.Shells.Of(original.Model.File.GivenPath);
        var kept = (original.Model.AlternateTextures ?? []).Where(t => t.Index < 0 || t.Index >= changes.Count || changes[t.Index] == null).Select(t => t.DeepCopy()).ToList();
        dressed.Model.AlternateTextures = new(kept.Concat(changes.Select((skin, index) => (skin, index)).Where(c => c.skin != null).Select(c =>
        {
            var texture = new AlternateTexture { Name = shapes[c.index].Name, Index = c.index };
            texture.NewTexture.SetTo(SkinOf(scope, theme, c.skin, shapes[c.index]));
            return texture;
        })).OrderBy(t => t.Index));
        scope.Add(dressed);
        return statics[(theme.Key, palettes, original.FormKey)] = dressed.FormKey;
    }

    /// <summary>One texture set for all the shapes that wear the same.</summary>
    FormKey SkinOf(PluginBuilder scope, Themes.Theme theme, Themes.Skin skin, Shells.Shape shape)
    {
        string normal = skin.Normal ?? Beside(skin.Diffuse, "_n");
        // A shape whose shader reflects nothing ignores a cube map, and one that reflects would shine wrong without it.
        string cube = shape.Reflects == null ? null : skin.Environment ?? shape.Reflects;
        string mask = cube == null ? null : skin.Mask ?? (planner.Exists(Beside(skin.Diffuse, "_m")) ? Beside(skin.Diffuse, "_m") : null);
        string glow = shape.Glows ? skin.Glow : null;
        string all = string.Join("|", new[] { skin.Diffuse, normal, cube, mask, glow }.Select(t => t?.Replace('\\', '/').ToLowerInvariant()));
        if (skins.TryGetValue((theme.Key, all), out var known)) return known;
        var set = new TextureSet(scope.Key("txst:shell:" + all), SkyrimRelease.SkyrimSE)
        {
            EditorID = $"BSC_Skin_{theme.Key}_{Path.GetFileNameWithoutExtension(skin.Diffuse)}_{skins.Keys.Count(k => k.Theme == theme.Key) + 1}",
            Diffuse = skin.Diffuse, NormalOrGloss = normal, Environment = cube, EnvironmentMaskOrSubsurfaceTint = mask, GlowOrDetailMap = glow,
            Flags = 0,
        };
        return skins[(theme.Key, all)] = scope.Add(set).FormKey;
    }

    /// <summary>The file of the same material: <c>stone.dds</c> gives <c>stone_n.dds</c>.</summary>
    public static string Beside(string diffuse, string suffix) => diffuse[..^".dds".Length] + suffix + ".dds";

    static IReadOnlyList<CastleDecorWriter.Wall> WitnessesOf(IReadOnlyList<CastleDecorWriter.Wall> walls)
    {
        if (!walls[0].IsOutside) return Spread(walls, Witnesses);
        return walls.Where(w => w.IsPersistent).Concat(walls.Where(w => !w.IsPersistent).GroupBy(w => Exterior.GridOf(w.Reference.Placement.Position)).OrderBy(g => g.Key.X).ThenBy(g => g.Key.Y)
            .SelectMany(g => Spread(g.ToList(), CellWitnesses))).ToList();
    }

    /// <summary>A few walls as far as possible from one another, the most central first: when they stand, so do those between them.</summary>
    static IReadOnlyList<CastleDecorWriter.Wall> Spread(IReadOnlyList<CastleDecorWriter.Wall> walls, int count)
    {
        var middle = walls.Aggregate(default(P3Float), (sum, w) => sum + w.Reference.Placement.Position) / walls.Count;
        var chosen = new List<CastleDecorWriter.Wall> { walls.MinBy(w => ((w.Reference.Placement.Position - middle).Magnitude, w.FormKey.ID)) };
        while (chosen.Count < Math.Min(count, walls.Count))
            chosen.Add(walls.Except(chosen).MaxBy(w => (chosen.Min(c => (w.Reference.Placement.Position - c.Reference.Placement.Position).Magnitude), w.FormKey.ID)));
        return chosen;
    }
}
