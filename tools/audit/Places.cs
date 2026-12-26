using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Where the published versions had what a save can keep in place, one file each in <c>published/places/</c>, written once by <c>audit --places</c> and never changed: only the places
/// that no earlier version had. Beside them, <c>accepted.json</c>: what moved without a way back, and harms nothing.</summary>
/// <param name="Versions">By version, then by reference, as <c>ID:Plugin</c>.</param>
sealed record Places(IReadOnlyDictionary<string, IReadOnlyDictionary<string, Places.Place>> Versions, IReadOnlyList<Places.Accepted> Exceptions)
{
    /// <param name="Cell">As <c>ID:Plugin</c>.</param>
    /// <param name="At">In units.</param>
    /// <param name="Turn">In degrees, about each axis.</param>
    public sealed record Place(string Cell, float[] At, float[] Turn)
    {
        /// Rounded as the files are: a hundredth of a degree is lost in there.
        const float Same = 0.11f;

        public float Apart(Place other) => MathF.Sqrt(At.Zip(other.At, (a, b) => (a - b) * (a - b)).Sum());

        /// <summary>Degrees between two angles about one axis: a whole turn is none.</summary>
        public float Turned(Place other, int axis) => MathF.Abs(MathF.IEEERemainder(Turn[axis] - other.Turn[axis], 360));

        public bool Is(Place other) => Cell == other.Cell && Apart(other) < Same && Enumerable.Range(0, 3).All(axis => Turned(other, axis) < Same);
    }

    /// <param name="Why">Why a save that keeps it where it was is no harm.</param>
    /// <param name="What">References, as <c>ID:Plugin</c>.</param>
    public sealed record Accepted(string Why, string[] What);

    public static readonly Places None = new(new Dictionary<string, IReadOnlyDictionary<string, Place>>(), []);

    const string Prefix = "places/", Suffix = ".json", AcceptedName = "accepted";

    static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    public static Places Read()
    {
        var names = typeof(Places).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Select(n => n[Prefix.Length..^Suffix.Length]);
        return new(names.Where(n => n != AcceptedName).Order(StringComparer.Ordinal).ToDictionary(n => n, n => Parse(Text(n))), JsonSerializer.Deserialize<List<Accepted>>(Text(AcceptedName), Options));

        static string Text(string name)
        {
            using var file = new StreamReader(typeof(Places).Assembly.GetManifestResourceStream(Prefix + name + Suffix));
            return file.ReadToEnd();
        }
    }

    // ---- What a save can keep

    /// <summary>What a save can keep in place, read in five saves of one player (docs/WORKFLOW.md): whatever is persistent, and what Havok holds or a script froze. The rest is read from the plugin again
    /// each time that its cell loads.</summary>
    public static SortedDictionary<string, Place> Of(PluginSet plugins)
    {
        var kept = new SortedDictionary<string, Place>(StringComparer.Ordinal);
        foreach (var cell in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()))
            foreach (var piece in cell.Persistent.Concat(cell.Temporary))
                // A later plugin has the last word on what it changes.
                if (!piece.IsDeleted && piece.Placement is { } at && IsKept(plugins, piece))
                    kept[piece.FormKey.ToString()] = new(cell.FormKey.ToString(), Rounded(at.Position.X, at.Position.Y, at.Position.Z), Rounded(Degrees(at.Rotation.X), Degrees(at.Rotation.Y), Degrees(at.Rotation.Z)));
        return kept;

        static float Degrees(float radians) => MathF.IEEERemainder(radians * 180 / MathF.PI, 360);
        static float[] Rounded(params float[] values) => values.Select(v => MathF.Round(v, 1) + 0f).ToArray();
    }

    static bool IsKept(PluginSet plugins, IPlacedGetter piece)
    {
        // Someone who walks is where his day takes him.
        if (piece is IPlacedNpcGetter) return Holders.KindOf(plugins, piece) != null;
        if (piece is not IPlacedObjectGetter placed || placed.Base.FormKey == State) return false;
        return (piece.MajorRecordFlagsRaw & WayBack.Persistent) != 0 || WayBack.ScriptsOf(plugins, piece).Any(plugins.Sources.Freezes) || IsLoose(plugins, placed.Base.FormKey);
    }

    /// XMarker, by the custom of this plugin: it is on or off, and nothing goes to where it stands. A place is an XMarkerHeading.
    static readonly FormKey State = FormKey.Factory("00003B:Skyrim.esm");

    /// What the player could carry: it falls, and is pushed. A movable static can be too, but nothing in the plugin tells which ones.
    static bool IsLoose(PluginSet plugins, FormKey kind) => plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(kind, out var record)
        && record is IMiscItemGetter or IWeaponGetter or IArmorGetter or IBookGetter or IKeyGetter or IIngestibleGetter or IIngredientGetter or IAmmunitionGetter or ISoulGemGetter or IScrollGetter;

    // ---- The files

    /// <summary>What a version adds to the ones before it, by cell, then by plugin.</summary>
    public string ToJson(SortedDictionary<string, Place> now)
    {
        var added = now.Where(p => !Versions.Values.Any(v => v.TryGetValue(p.Key, out var place) && place.Is(p.Value)));
        var cells = added.GroupBy(p => p.Value.Cell).OrderBy(c => c.Key, StringComparer.Ordinal).Select(cell =>
            $"  \"{cell.Key}\": {{\n{string.Join(",\n", cell.GroupBy(p => p.Key[7..]).OrderBy(g => g.Key, StringComparer.Ordinal).Select(plugin => $"    \"{plugin.Key}\": {{\n{Lines(plugin)}\n    }}"))}\n  }}");
        return "{\n" + string.Join(",\n", cells) + "\n}\n";

        // Several on a line: these files are never edited.
        static string Lines(IEnumerable<KeyValuePair<string, Place>> places) =>
            string.Join(",\n", places.Select(p => $"\"{p.Key[..6]}\": {JsonSerializer.Serialize(p.Value.Turn.All(t => t == 0) ? p.Value.At : p.Value.At.Concat(p.Value.Turn))}").Chunk(6).Select(line => "      " + string.Join(", ", line)));
    }

    public static IReadOnlyDictionary<string, Place> Parse(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Dictionary<string, float[]>>>>(json)
            .SelectMany(cell => cell.Value.SelectMany(plugin => plugin.Value.Select(p => (Key: $"{p.Key}:{plugin.Key}", Place: new Place(cell.Key, p.Value[..3], p.Value.Length > 3 ? p.Value[3..] : new float[3])))))
            .ToDictionary(p => p.Key, p => p.Place);
}
