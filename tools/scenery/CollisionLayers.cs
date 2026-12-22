using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Which collision layers the crosshair meets, as the COLL records of the game say: the crosshair is a ray on L_ITEMPICKER, and it only
/// meets the layers that this record lists.</summary>
sealed class CollisionLayers
{
    /// <summary>Layer of a primitive whose reference has no XTRI: the game makes it a trigger, that the crosshair goes through.</summary>
    public const int Unset = -1;
    const string Picker = "L_ITEMPICKER";
    /// Null when every layer is met.
    readonly IReadOnlySet<int> picked;
    readonly IReadOnlyDictionary<int, string> names;

    public CollisionLayers(IReadOnlySet<int> picked, IReadOnlyDictionary<int, string> names)
    {
        this.picked = picked;
        this.names = names;
    }

    /// <summary>For made-up rooms: the crosshair meets every layer.</summary>
    public static CollisionLayers Everything { get; } = new(null, new Dictionary<int, string>());

    /// <param name="mods">In load order: the last one that has a record wins.</param>
    public static CollisionLayers Read(IEnumerable<ISkyrimModGetter> mods)
    {
        var records = new Dictionary<FormKey, ICollisionLayerGetter>();
        foreach (var layer in mods.SelectMany(m => m.CollisionLayers)) records[layer.FormKey] = layer;
        var picker = records.Values.SingleOrDefault(l => l.EditorID == Picker) ?? throw new InvalidOperationException($"no plugin has the collision layer {Picker}");
        var picked = (picker.CollidesWith ?? []).Select(l => records.TryGetValue(l.FormKey, out var met) ? (int)met.Index : throw new InvalidOperationException($"{Picker} meets the unknown layer {l.FormKey}")).ToHashSet();
        return new(picked, records.Values.ToDictionary(l => (int)l.Index, l => l.EditorID));
    }

    public bool IsPicked(int layer) => layer != Unset && picked?.Contains(layer) != false;

    public string Name(int layer) => layer == Unset ? "no layer (a trigger)" : names.GetValueOrDefault(layer) ?? $"layer {layer}";
}
