using System.Numerics;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>A made-up room of our main plugin, with the records of the decoration themes: a controller, themes, elements and their markers,
/// layers and fixtures, named as <see cref="ThemeStates"/> reads them. Its models are given as meshes, without files.</summary>
sealed class ThemedRoom
{
    public const string Cell = "Room";
    /// Inner half size of the room and height of its ceiling.
    public const float Half = 400, Ceiling = 300;
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Disabled = 0x800, Persistent = 0x400;

    public readonly SkyrimMod Mod = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    readonly Cell cell;

    public FormKey CellKey => cell.FormKey;
    readonly Dictionary<string, Mesh> models = new();
    readonly List<FormKey> themes = new();
    uint next = 0x020100;

    public ThemedRoom(string cellName = Cell)
    {
        cell = new(new FormKey(Mod.ModKey, 0x020001), Release) { EditorID = cellName, Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
        var block = new CellBlock { BlockNumber = 1, GroupType = GroupTypeEnum.InteriorCellBlock };
        block.SubBlocks.Add(new CellSubBlock { BlockNumber = 0, GroupType = GroupTypeEnum.InteriorCellSubBlock, Cells = { cell } });
        Mod.Cells.Records.Add(block);
        const float Thick = 20;
        var shell = new[]
        {
            (new Vector3(-Half, -Half, -Thick), new Vector3(Half, Half, 0)), (new(-Half, -Half, Ceiling), new(Half, Half, Ceiling + Thick)),
            (new(-Half - Thick, -Half, 0), new(-Half, Half, Ceiling)), (new(Half, -Half, 0), new(Half + Thick, Half, Ceiling)),
            (new(-Half, -Half - Thick, 0), new(Half, -Half, Ceiling)), (new(-Half, Half, 0), new(Half, Half + Thick, Ceiling)),
        }.SelectMany(b => Solid.Box(b.Item1, b.Item2)).ToArray();
        Place(Static("shell", Mesh(shell)), Vector3.Zero);
    }

    /// <summary>The reviews of the models of <see cref="Block"/> that the tests use, and of the shell.</summary>
    public static Reviews Seen => new(new Dictionary<string, Review>
    {
        [Path("shell")] = new(Mount.Room),
        [Path("shelf")] = new(Mount.Stands, "-Y"),
        [Path("table")] = new(Mount.Stands),
        [Path("vase")] = new(Mount.Stands),
        [Path("chandelier")] = new(Mount.Ceiling),
        [Path("bone")] = new(Mount.Hung, Up: null),
    });

    public static string Path(string name) => $@"meshes\test\{name}.nif";

    /// <summary>A static whose model is a block, by the name of its model.</summary>
    public FormKey Block(string name, Vector3 low, Vector3 high) => Static(name, Mesh(Solid.Box(low, high).ToArray()));

    public FormKey Static(string name, Mesh mesh)
    {
        models[Path(name)] = mesh;
        var item = new Static(new FormKey(Mod.ModKey, next++), Release) { EditorID = name, Model = new Model { File = $@"test\{name}.nif" } };
        Mod.Statics.Add(item);
        return item.FormKey;
    }

    public FormKey Light(string name, uint radius, Light.Flag flags = 0)
    {
        var light = new Light(new FormKey(Mod.ModKey, next++), Release) { EditorID = name, Radius = radius, Flags = flags, Color = System.Drawing.Color.FromArgb(255, 200, 100) };
        Mod.Lights.Add(light);
        return light.FormKey;
    }

    public FormKey Place(FormKey item, Vector3 at, FormKey? parent = null, string editorId = null, VirtualMachineAdapter scripts = null, bool disabled = false, float? radius = null, bool opposite = false)
    {
        var placed = new PlacedObject(new FormKey(Mod.ModKey, next++), Release)
        {
            EditorID = editorId, VirtualMachineAdapter = scripts, Placement = new Placement { Position = new(at.X, at.Y, at.Z) }, Radius = radius,
        };
        placed.Base.SetTo(item);
        if (parent is { } leader) placed.EnableParent = new EnableParent { Reference = leader.ToLink<IPlacedGetter>() };
        if (opposite) placed.EnableParent.Flags = EnableParent.Flag.SetEnableStateToOppositeOfParent;
        if (disabled) placed.MajorRecordFlagsRaw |= Disabled;
        if (editorId != null) placed.MajorRecordFlagsRaw |= Persistent;
        (editorId != null ? cell.Persistent : cell.Temporary).Add(placed);
        return placed.FormKey;
    }

    /// <summary>Someone who stands in the room.</summary>
    public void Stand(FormKey who, Vector3 at)
    {
        var person = new PlacedNpc(new FormKey(Mod.ModKey, next++), Release) { Placement = new Placement { Position = new(at.X, at.Y, at.Z) } };
        person.Base.SetTo(who);
        cell.Persistent.Add(person);
    }

    /// <summary>An XMarker that shows and hides what follows it.</summary>
    public FormKey Marker(string editorId, bool startsOn) => Place(PluginBuilder.Marker, Vector3.Zero, editorId: editorId, disabled: !startsOn);

    public FormKey Layer(string kind, string style, string zone) => Marker(new CastleDecor.Group(kind, style, zone).EditorId, false);

    public FormKey Fixture(CastleDecor.FixturePart part, string zone) => Marker(new CastleDecor.Fixture(part, zone).EditorId, true);

    /// <returns>The reference of the element, and its marker.</returns>
    public (FormKey Reference, FormKey Marker) Element(string theme, int number, string key, FormKey[] carries = null, FormKey[] replaces = null, string script = ThemeStates.ElementScript)
    {
        string name = $"BSC_Theme{theme}{key}";
        var marker = Marker(name + "Marker", false);
        var reference = Place(PluginBuilder.Marker, Vector3.Zero, editorId: name + "Ref", scripts: Scripts.Attach(script, Scripts.Of("Theme", number), Scripts.Of("Marker", marker),
            Scripts.Of("Carries", List(name + "Carries", carries ?? [])), Scripts.Of("Replaces", List(name + "Replaces", replaces ?? [])), Scripts.Of("Needs", List(name + "Needs", []))));
        return (reference, marker);
    }

    /// <returns>The marker of its showroom set.</returns>
    public FormKey Theme(string key, int number, params FormKey[] elements)
    {
        var set = Marker($"BSC_Theme{key}ShowroomMarker", number == 1);
        themes.Add(Place(PluginBuilder.Marker, Vector3.Zero, editorId: $"BSC_Theme{key}Ref", scripts: Scripts.Attach(ThemeStates.ThemeScript, Scripts.Of("Number", number),
            Scripts.Of("Title", key), Scripts.Of("Elements", List($"BSC_Theme{key}Elements", elements)), Scripts.Of("Showroom", set))));
        return set;
    }

    public void Controller(string script = ThemeStates.ControllerScript) => Place(PluginBuilder.Marker, Vector3.Zero, editorId: "BSC_DecorThemesRef", scripts: Scripts.Attach(script));

    public FormKey List(string editorId, IEnumerable<FormKey> items)
    {
        var list = new FormList(new FormKey(Mod.ModKey, next++), Release) { EditorID = editorId };
        list.Items.AddRange(items.Select(i => i.ToLink<ISkyrimMajorRecordGetter>()));
        Mod.FormLists.Add(list);
        return list.FormKey;
    }

    /// <param name="masters">Read before the main plugin.</param>
    public SceneReader Reader(params ISkyrimModGetter[] masters) => new([.. masters, Mod], new MeshReader(models));

    public static Mesh Mesh(Vector3[] corners) =>
        new([new MeshPart("block", corners, new Vector2[corners.Length], Enumerable.Repeat(Vector3.One, corners.Length).ToArray(), "", false, false)], corners);
}
