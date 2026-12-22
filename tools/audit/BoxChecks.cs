using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Boxes without a model that our plugins place on an activator. The player walks into an enter trigger; nothing of ours is clicked
/// through such a box, since the pages of the Company Hall showed no prompt in game with one, but through the invisible model of a click
/// trigger. What a layer meets is read in the COLL records of the masters, never from a list of our own.</summary>
static class BoxChecks
{
    /// What the crosshair is: a box that it does not meet cannot be pointed at.
    static readonly FormKey ItemPicker = FormKey.Factory("088789:Skyrim.esm");

    /// What the player's body is: a trigger that it does not meet is never entered.
    static readonly FormKey CharController = FormKey.Factory("08877F:Skyrim.esm");

    public static void Run(PluginSet plugins, Report report)
    {
        CheckShapeless(plugins, report);
        var boxes = plugins.Ours
            .SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>().Where(r => r.FormKey.ModKey == m.ModKey && r.Primitive != null && !DisplayChecks.IsMannequinBox(r)))
            .Select(r => (Box: r, Base: plugins.Links.TryResolve<IActivatorGetter>(r.Base.FormKey, out var activator) ? activator : null))
            .Where(b => b.Base != null)
            .ToList();
        if (boxes.Count == 0) return;

        var layers = new Layers(plugins);
        int clicks = 0, triggers = 0;
        foreach (var (box, activator) in boxes)
        {
            var scripts = ScriptsOf(box, activator).ToList();
            bool click = !string.IsNullOrEmpty(activator.Name?.String) || scripts.Any(s => plugins.Sources.Handles(s, "OnActivate"));
            bool enter = scripts.Any(s => plugins.Sources.Handles(s, "OnTriggerEnter"));
            if (click)
            {
                clicks++;
                CheckClick(box, layers, report);
            }
            if (enter)
            {
                triggers++;
                CheckEnter(box, activator, layers, report);
            }
        }
        report.Note($"{boxes.Count} boxes on an activator: {clicks} to click, {triggers} to enter");
    }

    /// A named activator placed without a model nor a box has nothing for the crosshair to meet: tools/scenery could not judge its reach either.
    static void CheckShapeless(PluginSet plugins, Report report)
    {
        foreach (var reference in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>().Where(r => r.FormKey.ModKey == m.ModKey && r.Primitive == null)))
            if (plugins.Links.TryResolve<IActivatorGetter>(reference.Base.FormKey, out var activator) && !string.IsNullOrEmpty(activator.Name?.String)
                && string.IsNullOrEmpty(activator.Model?.File.ToString()))
                report.Problem($"{reference}: {activator.EditorID} has a name but neither a model nor a box: the crosshair cannot meet it");
    }

    static IEnumerable<string> ScriptsOf(IPlacedObjectGetter box, IActivatorGetter activator) =>
        new[] { box.VirtualMachineAdapter, activator.VirtualMachineAdapter }.Where(v => v != null).SelectMany(v => v.Scripts).Select(s => s.Name);

    static void CheckClick(IPlacedObjectGetter box, Layers layers, Report report)
    {
        report.Problem($"{box}: a click box without a model, that the game was not seen to let the crosshair pick: place the invisible click trigger (PluginBuilder.ClickTrigger) instead");
        if (box.Primitive.Type != PlacedPrimitive.TypeEnum.Box) report.Problem($"{box}: a click box of type {box.Primitive.Type}, not Box");
        if (box.CollisionLayer is not { } layer) report.Problem($"{box}: a click box without a collision layer is a trigger: the crosshair goes through it");
        else if (!layers.Meet(layer, ItemPicker)) report.Problem($"{box}: a click box on layer {layers.Name(layer)} cannot be pointed at: L_ITEMPICKER goes through it");
    }

    static void CheckEnter(IPlacedObjectGetter box, IActivatorGetter activator, Layers layers, Report report)
    {
        if (!string.IsNullOrEmpty(activator.Name?.String)) report.Problem($"{box}: an enter trigger whose base has a name: the crosshair offers to use it");
        if (box.CollisionLayer is not { } layer) return;
        if (!layers.Meet(layer, CharController)) report.Problem($"{box}: an enter trigger on layer {layers.Name(layer)}: the player never enters it");
        if (layers.Meet(layer, ItemPicker)) report.Problem($"{box}: an enter trigger on layer {layers.Name(layer)}: the crosshair stops on it and cannot reach what is inside");
    }

    /// <summary>COLL records of the masters, by their index: the number that XTRI holds.</summary>
    sealed class Layers
    {
        readonly Dictionary<uint, ICollisionLayerGetter> byIndex = new();
        readonly Dictionary<FormKey, ICollisionLayerGetter> byKey = new();

        public Layers(PluginSet plugins)
        {
            foreach (var layer in plugins.Masters.SelectMany(m => m.EnumerateMajorRecords<ICollisionLayerGetter>()))
            {
                byIndex[layer.Index] = layer;
                byKey[layer.FormKey] = layer;
            }
            foreach (var needed in new[] { ItemPicker, CharController })
                if (!byKey.ContainsKey(needed)) throw new InvalidOperationException($"the collision layer {needed} is missing from the masters");
        }

        /// The game lists the pair on either side.
        public bool Meet(uint index, FormKey other) =>
            byIndex.TryGetValue(index, out var layer)
            && (layer.CollidesWith.Any(l => l.FormKey == other) || byKey[other].CollidesWith.Any(l => l.FormKey == layer.FormKey));

        public string Name(uint index) => byIndex.TryGetValue(index, out var layer) ? $"{index} ({layer.EditorID})" : $"{index} (no such layer)";
    }
}
