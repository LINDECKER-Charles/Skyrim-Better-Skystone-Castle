using System.Text.Json;
using System.Text.Json.Serialization;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>The rules of the levels of detail (<c>layouts/detail.json</c>), and what the scripts, the audit and the scenery know them by.</summary>
/// <remarks>Mutagen only, so that the audit can use it as it is.</remarks>
static class Detail
{
    /// <summary>FormIDs that <c>BSC_Detail</c> and <c>BSC_DecorThemes</c> look up. They never change.</summary>
    public const uint LevelId = 0x0F00B0, LayersId = 0x0F00B1, AlwaysId = 0x0F00B2, FirstId = 0x0F00B3, HalfId = 0x0F00B4, RestId = 0x0F00B5, NoExtenderId = 0x0F00B6;

    /// <summary>EditorIDs of the global and of the lists.</summary>
    public const string Level = "BSC_DetailLevel", Layers = "BSC_DetailLayers", Always = "BSC_DetailAlways", First = "BSC_DetailA", Half = "BSC_DetailB", Rest = "BSC_DetailC";

    public const string NoExtender = "BSC_DetailNoExtender";

    /// <summary>Starts of the EditorIDs of the markers: of the copies that take the place of a layer, and of what goes at a level.</summary>
    public const string SetStart = "BSC_DetailSet_", UntilStart = "BSC_DetailUntil";

    /// <summary>Starts of the FormID keys of the copies and of the lights without a shadow.</summary>
    public const string CopyStart = "detail:", LightStart = "detail:light:";

    /// <summary>The sets in the order in which the levels lose them: C, then B.</summary>
    public const string Sets = "ABC";

    public static uint[] Ids => [LevelId, LayersId, AlwaysId, FirstId, HalfId, RestId, NoExtenderId];

    /// <summary>FormID key of a copy. The set is a part of it: a copy that changes set is another record, that no save knows as hidden.</summary>
    public static string CopyKey(char set, FormKey original) => $"{CopyStart}{set}:{original}";

    /// <summary>What a FormID key says of a copy; null for any other key.</summary>
    public static (char Set, FormKey Original)? CopyOf(string key) =>
        key.StartsWith(CopyStart, StringComparison.Ordinal) && key.Length > CopyStart.Length + 2 && Sets.Contains(key[CopyStart.Length]) && key[CopyStart.Length + 1] == ':'
            && FormKey.TryFactory(key[(CopyStart.Length + 2)..], out var original) ? (key[CopyStart.Length], original) : null;

    /// <param name="Shares">Share of each layer that a level keeps, by level: 2 and 3.</param>
    /// <param name="Kinds">Kinds of decoration that are thinned (<see cref="CastleDecor"/>).</param>
    /// <param name="Least">Shapes from which a layer is worth its copies.</param>
    /// <param name="Largest">Size from which a piece stays whatever the level: it would be missed.</param>
    /// <param name="Whole">Rooms that keep all their things, apart from their air.</param>
    /// <param name="Stays">Parts of the paths of the models that stay whatever the level.</param>
    /// <param name="Holders">Parts of the paths of the shelves, crates and pots that are never left empty.</param>
    /// <param name="Air">Parts of the paths of dusts and mists, with the level at which they go.</param>
    /// <param name="Last">The last level that shows a layer (<c>Books.Common@Library</c>), a reference or a part of the path of a model: 1 to 3. Decides before
    /// the plan does; what touches the piece goes with it.</param>
    /// <param name="Lights">EditorIDs of the lights that cast shadows and get a twin that casts none.</param>
    /// <param name="Twins">By the end of the path of a model, the one that stands for it from level 1 on, and its scale beside it.</param>
    public sealed record Rules(Dictionary<int, double> Shares, string[] Kinds, int Least, float Largest, string[] Whole, string[] Stays, string[] Holders, Dictionary<string, int> Air, Dictionary<string, int> Last,
        string[] Lights, Dictionary<string, JsonElement[]> Twins)
    {
        static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

        public static Rules Read()
        {
            using var file = typeof(Detail).Assembly.GetManifestResourceStream("detail.json") ?? throw new InvalidOperationException("detail.json is missing from the tool");
            return Parse(new StreamReader(file).ReadToEnd());
        }

        public static Rules Parse(string json)
        {
            var rules = JsonSerializer.Deserialize<Rules>(json, Options);
            if (!rules.Shares.Keys.Order().SequenceEqual([2, 3]) || rules.Shares[3] is not (> 0 and <= 1) || rules.Shares[2] < rules.Shares[3] || rules.Shares[2] > 1)
                throw new InvalidOperationException("detail: a share for the level 2, and one for the level 3 that is no larger");
            if (rules.Air.Concat(rules.Last).FirstOrDefault(p => p.Value is < 1 or > 3) is { Key: { } wrong }) throw new InvalidOperationException($"detail: {wrong} is given a level that is not 1 to 3");
            foreach (var kind in rules.Kinds) CastleDecor.ByKey(kind);
            return rules;
        }

        /// <summary>The model that stands for another one, and its scale beside it; null when there is none.</summary>
        public (string Model, float Scale)? TwinOf(string model) => model != null && Twins.FirstOrDefault(t => Clean(model).EndsWith(t.Key, StringComparison.Ordinal)) is { Value: { } twin }
            ? (twin[0].GetString(), twin[1].GetSingle()) : null;

        public bool IsKept(string model) => Stays.Any(Clean(model).Contains);

        public bool IsHolder(string model) => Holders.Any(Clean(model).Contains);

        /// <summary>The level at which a dust or a mist goes; null for anything else.</summary>
        public int? AirOf(string model) => Air.FirstOrDefault(a => Clean(model).Contains(@"effects\") && Clean(model).Contains(a.Key)) is { Key: not null } air ? air.Value : null;

        /// <summary>What someone decided of a piece.</summary>
        public int? LastOf(string layer, FormKey reference, string model)
        {
            var found = Last.Where(l => l.Key == layer || l.Key == reference.ToString() || !l.Key.Contains('@') && !l.Key.Contains(':') && Clean(model).Contains(l.Key)).Select(l => l.Value).ToList();
            return found.Count == 0 ? null : found.Max();
        }

        static string Clean(string model) => (model ?? "").Replace('/', '\\').ToLowerInvariant();
    }

    /// <summary><c>layouts/delivereddetail.json</c>: what the versions that were published put behind the markers of <see cref="Always"/>, by reference, with the level at
    /// which each goes. A save made at a low level holds them as hidden: only their marker shows them again, and they keep that level in the next
    /// versions. <c>works detail</c> prints what to write there.</summary>
    public static IReadOnlyDictionary<FormKey, int> Delivered() => Layout.Read<Dictionary<string, int>>("delivereddetail").ToDictionary(d => FormKey.Factory(d.Key), d => d.Value);

    /// <summary>What a plugin puts behind the markers of <see cref="Always"/>, as <see cref="Delivered"/> keeps it. Not the lights that take the place of others.</summary>
    public static IReadOnlyDictionary<FormKey, int> Published(ISkyrimModGetter plugin)
    {
        var until = plugin.FormLists.Single(l => l.EditorID == Always).Items.Select(i => i.FormKey).ToList();
        var hall = CastleScenery.HallRooms.Read(plugin);
        return plugin.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => p.EnableParent is { } parent && !parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)
            && until.Contains(hall.StandsFor(parent.Reference.FormKey))).ToDictionary(p => p.FormKey, p => until.IndexOf(hall.StandsFor(p.EnableParent.Reference.FormKey)) + 1);
    }
}
