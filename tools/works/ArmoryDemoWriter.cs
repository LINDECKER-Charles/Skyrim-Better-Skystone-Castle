using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Show pieces of the Deep Armory (<c>BSC_ArmoryDemo</c>): an option of the menu fills the room with them, to see it full. They are statics on
/// models of ours without collision: nothing to take, to sell or to count, and the player uses the racks and the shelves right through them.</summary>
/// <remarks>What stands in a place that shows what the player puts there, a rack or a mannequin, follows a marker of its own: the script hides the ones in
/// use. A piece that follows a marker cannot be hidden alone. Everything else follows one marker.</remarks>
sealed class ArmoryDemoWriter
{
    /// <summary>The quest, and its two lists: scripts look them up by number. <c>0F001B</c> was a list of the racks, in the first version of the option.</summary>
    public const uint QuestId = 0x0F0019, MarkersId = 0x0F001A, AreasId = 0x0F001C;

    /// <summary>The lists, among the records of the plugin: the marker of everything else then the one of each place, and a list for each part of the room, that
    /// holds each place followed by its marker.</summary>
    public const string MarkersName = "BSC_ArmoryDemoMarkers", AreasName = "BSC_ArmoryDemoAreas";

    /// How far from the first place of an area the others are, and how many it holds. The script looks at the areas around the player only.
    const float AreaReach = 450;
    const int MostInArea = 14;

    /// Parts of a plaque, the case that has no rack inside, and how high the feet of a mannequin are: as <see cref="DisplayWriter"/> places them.
    public static readonly string[] PlaqueParts = ["shield", "left", "right"];
    public const string FlatCase = "0C5892:Skyrim.esm";
    public const float OnBase = 15;

    /// Starts the key of a plaque that hangs over a mannequin: the rest is the key of the mannequin.
    const string Over = "plaque:over:", Stand = "stand:";

    /// <summary>What shows in the places of <c>deeparmory.json</c>, which gives their coordinates: nothing here has any of its own.</summary>
    /// <param name="RackSets">Kinds of weapons, one per group of racks, in the order of the groups. They start again when there are more groups.</param>
    /// <param name="RackWeapons">Weapons of a kind, by the number of the rack in its group.</param>
    /// <param name="Shelves">Fronts, by the model of the shelves they cover, in the order of the shelves.</param>
    /// <param name="Plaques">Kinds of arms, one per group of plaques. A plaque over a mannequin has the arms of its armor.</param>
    /// <param name="Suits">Kinds of armor, one per group of mannequins.</param>
    /// <param name="Cases">What lies in the glass cases, by the case, in the order of the cases.</param>
    /// <param name="Sets">What stands on the free floor.</param>
    public record Entries(string[] RackSets, string[] RackWeapons, Dictionary<string, string[]> Shelves, string[] Plaques, string[] Suits, Dictionary<string, string[]> Cases, Set[] Sets);

    /// <param name="On">Piece of <c>deeparmory.json</c> that the set is placed from, in its own axes.</param>
    public record Set(string Key, string On, string Base, float[] At = null, float[] Turn = null, float Scale = 1);

    /// <param name="Holder">Key of the record that the player fills there, the handle of a rack or a mannequin. Null for what stays whatever the player does.</param>
    public readonly record struct Show(Layout.Piece Piece, string Holder);

    readonly PluginBuilder plugin;
    readonly FormKeyStore keys;
    readonly Cell cell;

    public ArmoryDemoWriter(PluginBuilder plugin, FormKeyStore keys, Cell cell) => (this.plugin, this.keys, this.cell) = (plugin, keys, cell);

    public static string ModelOf(string name) => $@"BSC\Demo\{name}.nif";

    /// <summary>The key of the handle that <see cref="RoomWriter.PlaceRack"/> gives a rack.</summary>
    static string HandleOf(string rack) => "deep:handle:" + rack;

    /// The key without its last part: neighbours in the room share it.
    static string GroupOf(string key) => key[..key.LastIndexOf(':')];

    /// <summary>Every show piece, at its place in the room.</summary>
    public static IReadOnlyList<Show> Resolve(DeepArmoryWriter.Shaft shaft, Entries entries)
    {
        var shown = new List<Show>();
        int group = 0;
        foreach (var racks in shaft.Racks.GroupBy(r => GroupOf(r.Key)))
        {
            string set = entries.RackSets[group++ % entries.RackSets.Length];
            shown.AddRange(racks.Select((rack, i) => At(rack, rack.Key, $"Rack{set}{entries.RackWeapons[i % entries.RackWeapons.Length]}", HandleOf(rack.Key))));
        }

        var suits = shaft.Mannequins.GroupBy(m => GroupOf(m.Key)).SelectMany((g, i) => g.Select(m => (m.Key, Suit: entries.Suits[i % entries.Suits.Length]))).ToDictionary(m => m.Key, m => m.Suit);
        foreach (var body in shaft.Mannequins)
            shown.Add(new(On(body, new(body.Key, body.Key, ModelOf("Suit" + suits[body.Key]), [0, 0, OnBase])), "deep:" + body.Key));
        var arms = shaft.Plaques.Where(p => ArmorUnder(p) == null).GroupBy(p => GroupOf(p.Key)).SelectMany((g, i) => g.Select(p => (p.Key, Arms: entries.Plaques[i % entries.Plaques.Length]))).ToDictionary(p => p.Key, p => p.Arms);
        foreach (var plaque in shaft.Plaques)
            foreach (string part in PlaqueParts)
                shown.Add(At(plaque, $"{plaque.Key}:{part}", $"Plaque{char.ToUpperInvariant(part[0])}{part[1..]}{ArmorUnder(plaque) ?? arms[plaque.Key]}", HandleOf($"{plaque.Key}:{part}")));
        foreach (var alike in shaft.Cases.GroupBy(c => c.Base))
        {
            var inside = InOrder(entries.Cases, alike.Key);
            shown.AddRange(alike.Select((glass, i) => At(glass, glass.Key, inside[i % inside.Length], glass.Base == FlatCase ? null : HandleOf(glass.Key + ":rack"))));
        }

        foreach (var alike in shaft.Storage.GroupBy(s => s.Base))
        {
            var fronts = InOrder(entries.Shelves, alike.Key);
            shown.AddRange(alike.Select((shelf, i) => At(shelf, shelf.Key, fronts[i % fronts.Length], null)));
        }
        var pieces = shaft.Pieces.ToDictionary(p => p.Key);
        foreach (var set in entries.Sets)
        {
            if (!pieces.TryGetValue(set.On, out var anchor)) throw new InvalidOperationException($"the demo places {set.Key} on {set.On}, which the Deep Armory no longer has");
            shown.Add(new(On(anchor, set with { Base = ModelOf(set.Base) }), null));
        }
        return shown;

        string ArmorUnder(Layout.Piece plaque) => plaque.Key.StartsWith(Over) ? suits.GetValueOrDefault(Stand + plaque.Key[Over.Length..]) : null;
        static Show At(Layout.Piece place, string key, string model, string holder) => new(On(place, new(key, place.Key, ModelOf(model))), holder);
        static string[] InOrder(Dictionary<string, string[]> models, string place) =>
            models.TryGetValue(place, out var found) ? found : throw new InvalidOperationException($"the demo has nothing to show in {place}");
    }

    static Layout.Piece On(Layout.Piece anchor, Set set)
    {
        var at = anchor.Position + Geometry.Rotated(set.At is { } o ? new P3Float(o[0], o[1], o[2]) : default, anchor.Rotation);
        var turn = set.Turn ?? [0, 0, 0];
        return new(set.Key, set.Base, [at.X, at.Y, at.Z], [turn[0], turn[1], turn[2] + (anchor.Turn?[2] ?? 0)], set.Scale);
    }

    /// <param name="origin">Where the room of the layout stands in the cell.</param>
    public void Write(DeepArmoryWriter.Shaft shaft, P3Float origin) => Write(Resolve(shaft, Layout.Read<Entries>("deeparmory-demo")), origin);

    public void Write(IReadOnlyList<Show> shown, P3Float origin)
    {
        var all = plugin.PlaceHidden(cell, origin, "demo:marker", "BSC_ArmoryDemoMarker", true).FormKey;
        var places = new List<(FormKey Holder, FormKey Marker, P3Float At)>();
        foreach (var (piece, holder) in shown)
        {
            var follows = all;
            if (holder != null)
            {
                follows = plugin.PlaceHidden(cell, origin, "demo:marker:" + piece.Key, "BSC_ArmoryDemo_" + piece.Key.Replace(':', '_').Replace("-", "m"), true).FormKey;
                places.Add((keys.Find(holder) ?? throw new InvalidOperationException($"the place {piece.Key} has no {holder}"), follows, piece.Position));
            }
            plugin.Place(cell, "demo", piece, origin).EnableParent = PluginBuilder.Follow(follows);
        }
        plugin.FormList(keys.Fixed("flst:ArmoryDemoMarkers", MarkersId), MarkersName, places.Select(p => p.Marker).Prepend(all));
        var areas = AreasOf(places, p => p.At).Select((area, i) => plugin.FormList("ArmoryDemoArea:" + i, $"BSC_ArmoryDemoArea_{i}", area.SelectMany(p => new[] { p.Holder, p.Marker }))).ToList();
        plugin.FormList(keys.Fixed("flst:ArmoryDemoAreas", AreasId), AreasName, areas);

        var quest = new Quest(keys.Fixed("armorydemo", QuestId), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_ArmoryDemoQuest", Name = "Show pieces of the Deep Armory", Flags = HouseholdWriter.Running, QuestFormVersion = 0, NextAliasID = 0,
            VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        };
        quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_ArmoryDemo"));
        plugin.Add(quest);
        Console.WriteLine($"{shown.Count} show pieces for the Deep Armory, {places.Count} of them on racks and mannequins, in {areas.Count} areas");
    }

    /// <summary>Neighbours together, each in one area.</summary>
    static IReadOnlyList<List<T>> AreasOf<T>(IEnumerable<T> places, Func<T, P3Float> at)
    {
        var areas = new List<List<T>>();
        foreach (var place in places)
        {
            var area = areas.FirstOrDefault(a => a.Count < MostInArea && (at(a[0]) - at(place)).Magnitude < AreaReach);
            if (area == null) areas.Add(area = new());
            area.Add(place);
        }
        return areas;
    }
}
