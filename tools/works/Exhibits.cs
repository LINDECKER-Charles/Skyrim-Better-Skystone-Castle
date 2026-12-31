using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>What every collection is made of, that of the Deep Armory and those of the patches: a piece and its glass cast that show in turn, the shapes that no glass can be made
/// of, the marker that says where the chest stands.</summary>
static class Exhibits
{
    /// <summary>Don't Havok Settle: a piece stays where it stands or hangs, whatever its model weighs.</summary>
    public const int HeldInPlace = 0x20000000;

    /// <summary>What the casts wear, by the names of the main plugin (docs/mods/collections.md).</summary>
    public const string Stone = "BSC_CastStone", Clear = "BSC_CastClear";

    /// <summary>The book of a collection.</summary>
    public const string Register = "BSC_CollectionRegister";

    /// <summary>What BSC_Glass copies onto a cast: the plain look, then the glass.</summary>
    public const string PlainTemplate = "BSC_PlainTemplate", GlassTemplate = "BSC_GlassTemplate";

    /// <summary>A template of <see cref="PlainTemplate"/> or <see cref="GlassTemplate"/> for the casts of one room, out of their sight: BSC_Glass copies
    /// only a loaded one. Always there and held in place.</summary>
    public static PlacedObject Template(PluginBuilder plugin, Cell cell, string template, string editorId, P3Float at)
    {
        var shown = plugin.Records.FirstOrDefault(r => r.EditorID == template) ?? throw new InvalidOperationException($"the glass needs {template} of the plugin");
        var placed = plugin.Place(cell, "ref:" + editorId, shown.FormKey, at, default, 1, editorId, persistent: true);
        placed.MajorRecordFlagsRaw |= HeldInPlace;
        return placed;
    }

    /// <summary>Most casts and shapes that one marker can hide: a Papyrus array.</summary>
    public const int MostHidden = 128;

    /// <summary>The same model in the pale stone of the casts: what the player sees without the extender that makes glass of it.</summary>
    /// <param name="file">As a record writes it, under meshes\.</param>
    /// <param name="shapes">Every shape, in the order of the Creation Kit, and what it wears: <see cref="Stone"/>, <see cref="Clear"/> when it goes, nothing when it keeps its own look.</param>
    public static Model Cast(string file, IReadOnlyList<(string Name, FormKey? Worn)> shapes)
    {
        var model = new Model { File = file, AlternateTextures = new() };
        for (int i = 0; i < shapes.Count; i++) if (shapes[i].Worn is { } worn) model.AlternateTextures.Add(Skin(shapes[i].Name, i, worn));
        return model;
    }

    /// <param name="index">Number of the shape in the Creation Kit.</param>
    public static AlternateTexture Skin(string shape, int index, FormKey texture)
    {
        var skin = new AlternateTexture { Name = shape, Index = index };
        skin.NewTexture.SetTo(texture);
        return skin;
    }

    /// <summary>The bounds of a record, from those of its model.</summary>
    public static ObjectBounds Around(Vector3 low, Vector3 high) =>
        PluginBuilder.Bounds((short)MathF.Floor(low.X), (short)MathF.Floor(low.Y), (short)MathF.Floor(low.Z), (short)MathF.Ceiling(high.X), (short)MathF.Ceiling(high.Y), (short)MathF.Ceiling(high.Z));

    /// <summary>The piece, hidden until the chest holds it.</summary>
    public static PlacedObject ShowPiece(PluginBuilder plugin, Cell cell, string key, FormKey piece, P3Float at, P3Float turn, float scale)
    {
        var placed = plugin.Place(cell, key, piece, at, turn, scale, persistent: true, disabled: true);
        placed.MajorRecordFlagsRaw |= HeldInPlace;
        return placed;
    }

    /// <summary>Its cast, in the same place as long as the piece is not there: the game itself shows one or the other.</summary>
    public static PlacedObject ShowCast(PluginBuilder plugin, Cell cell, string key, FormKey cast, PlacedObject piece)
    {
        var placed = plugin.Place(cell, key, cast, piece.Placement.Position, piece.Placement.Rotation, piece.Scale ?? 1);
        placed.MajorRecordFlagsRaw |= HeldInPlace;
        placed.EnableParent = PluginBuilder.Follow(piece.FormKey, opposite: true);
        Lead(placed, piece);
        return placed;
    }

    /// <summary>A piece that moved since a version was published has a marker, that <c>BSC_Fixture</c> brings it to. Its cast goes there too, by <c>BSC_CollectionSpot</c>: a save keeps the
    /// place of whatever a script froze.</summary>
    /// <param name="piece">With its marker, if it needs one.</param>
    /// <returns>Whether the cast had to be told.</returns>
    public static bool Lead(PlacedObject cast, PlacedObject piece)
    {
        if (MarkerOf(piece) is not { } marker || MarkerOf(cast) == marker) return false;
        cast.LinkedReferences.RemoveAll(l => l.KeywordOrReference.IsNull);
        Link(cast, marker);
        return true;
    }

    /// <summary>The same for a patch that no layout writes.</summary>
    /// <returns>How many of its casts had to be told.</returns>
    public static int LeadAll(ISkyrimMod patch)
    {
        var placed = patch.EnumerateMajorRecords<PlacedObject>().ToDictionary(p => p.FormKey);
        var casts = patch.Activators.Where(a => a.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_CollectionSpot") == true).Select(a => a.FormKey).ToHashSet();
        return placed.Values.Count(p => casts.Contains(p.Base.FormKey) && p.EnableParent != null && placed.TryGetValue(p.EnableParent.Reference.FormKey, out var piece) && Lead(p, piece));
    }

    static FormKey? MarkerOf(PlacedObject placed) => placed.LinkedReferences.FirstOrDefault(l => l.KeywordOrReference.IsNull)?.Reference.FormKey;

    /// <summary>Name of a marker of <see cref="Hide"/>: a save keeps the lists of the marker that it first met, so new lists come on a new marker.</summary>
    /// <param name="key">What comes before the sum of the lists.</param>
    public static string HidingKey(string key, IReadOnlyList<(FormKey Cast, string Shape)> hidden) =>
        $"{key}:{hidden.SelectMany(h => $"{h.Cast}{h.Shape}").Aggregate(2166136261u, (sum, letter) => (sum ^ letter) * 16777619):x8}";

    /// <summary>What stays opaque on some casts is hidden by name: the marker of the chest leads to these lists.</summary>
    /// <param name="spot">Marker of the chest, from <see cref="ChestSpot"/>.</param>
    public static void Hide(PlacedObject marker, PlacedObject spot, IReadOnlyList<(FormKey Cast, string Shape)> hidden)
    {
        if (hidden.Count > MostHidden) throw new InvalidOperationException($"{marker.EditorID} has {hidden.Count} shapes to hide: a Papyrus array holds {MostHidden}");
        marker.VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes", Scripts.Of("Casts", hidden.Select(h => h.Cast)), Scripts.Of("Shapes", hidden.Select(h => h.Shape)));
        Link(spot, marker);
    }

    /// <summary>A save keeps a chest where it first met it: the marker linked to it says where it stands now.</summary>
    public static PlacedObject ChestSpot(PluginBuilder plugin, Cell cell, string key, string editorId, PlacedObject chest)
    {
        var spot = plugin.Place(cell, key, PluginBuilder.Heading, chest.Placement.Position, chest.Placement.Rotation, editorId: editorId, persistent: true);
        Link(chest, spot);
        return spot;
    }

    /// <summary>What GetLinkedRef answers: a link without a keyword.</summary>
    public static void Link(PlacedObject from, PlacedObject to) => Link(from, to.FormKey);

    static void Link(PlacedObject from, FormKey to)
    {
        var link = new LinkedReferences();
        link.Reference.SetTo(to);
        from.LinkedReferences.Add(link);
    }
}
