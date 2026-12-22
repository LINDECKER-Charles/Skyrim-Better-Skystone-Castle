using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Show pieces of the Deep Armory (<c>BSC_ArmoryDemo</c>): an option of the menu fills the room with them, to see it full. They are statics on
/// models of ours without collision: nothing to take, to sell or to count, and the player uses the racks and the shelves right through them.</summary>
/// <remarks>Everything follows one marker, but the weapons: each follows the marker of its rack, so that the script hides the ones where the player hung
/// something. A piece that follows a marker cannot be hidden alone.</remarks>
sealed class ArmoryDemoWriter
{
    /// <summary>The quest, and its two lists: scripts look them up by number.</summary>
    public const uint QuestId = 0x0F0019, MarkersId = 0x0F001A, RacksId = 0x0F001B;

    /// <summary>The lists, among the records of the plugin.</summary>
    public const string MarkersName = "BSC_ArmoryDemoMarkers", RacksName = "BSC_ArmoryDemoRacks";

    /// <summary>What shows on the racks and the shelves of <c>deeparmory.json</c>, which gives the places: nothing here has coordinates of its own.</summary>
    /// <param name="RackSets">Kinds of weapons, one per group of racks, in the order of the groups. They start again when there are more groups.</param>
    /// <param name="RackWeapons">Weapons of a kind, by the number of the rack in its group.</param>
    /// <param name="Shelves">Fronts, by the model of the shelves they cover, in the order of the shelves.</param>
    /// <param name="Sets">What stands on the free floor.</param>
    public record Entries(string[] RackSets, string[] RackWeapons, Dictionary<string, string[]> Shelves, Set[] Sets);

    /// <param name="On">Piece of <c>deeparmory.json</c> that the set is placed from, in its own axes.</param>
    public record Set(string Key, string On, string Base, float[] At = null, float[] Turn = null, float Scale = 1);

    /// <param name="Rack">The rack it hangs on, null for the others.</param>
    public readonly record struct Show(Layout.Piece Piece, Layout.Piece Rack);

    readonly PluginBuilder plugin;
    readonly FormKeyStore keys;
    readonly Cell cell;

    public ArmoryDemoWriter(PluginBuilder plugin, FormKeyStore keys, Cell cell) => (this.plugin, this.keys, this.cell) = (plugin, keys, cell);

    public static string ModelOf(string name) => $@"BSC\Demo\{name}.nif";

    /// <summary>The key of the handle that <see cref="RoomWriter.PlaceRack"/> gives a rack.</summary>
    static string HandleOf(Layout.Piece rack) => "deep:handle:" + rack.Key;

    /// <summary>Every show piece, at its place in the room.</summary>
    public static IReadOnlyList<Show> Resolve(DeepArmoryWriter.Shaft shaft, Entries entries)
    {
        var shown = new List<Show>();
        int group = 0;
        foreach (var racks in shaft.Racks.GroupBy(r => r.Key[..r.Key.LastIndexOf(':')]))
        {
            string set = entries.RackSets[group++ % entries.RackSets.Length];
            shown.AddRange(racks.Select((rack, i) => new Show(On(rack, new(rack.Key, rack.Key, ModelOf($"Rack{set}{entries.RackWeapons[i % entries.RackWeapons.Length]}"))), rack)));
        }
        foreach (var alike in shaft.Storage.GroupBy(s => s.Base))
        {
            if (!entries.Shelves.TryGetValue(alike.Key, out var fronts)) throw new InvalidOperationException($"the demo has no front for {alike.Key}");
            shown.AddRange(alike.Select((shelf, i) => new Show(On(shelf, new(shelf.Key, shelf.Key, ModelOf(fronts[i % fronts.Length]))), null)));
        }
        var pieces = shaft.Pieces.ToDictionary(p => p.Key);
        foreach (var set in entries.Sets)
        {
            if (!pieces.TryGetValue(set.On, out var anchor)) throw new InvalidOperationException($"the demo places {set.Key} on {set.On}, which the Deep Armory no longer has");
            shown.Add(new(On(anchor, set with { Base = ModelOf(set.Base) }), null));
        }
        return shown;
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
        var markers = new List<FormKey> { all };
        var racks = new List<FormKey>();
        foreach (var (piece, rack) in shown)
        {
            var follows = all;
            if (rack != null)
            {
                follows = plugin.PlaceHidden(cell, origin, "demo:marker:" + rack.Key, "BSC_ArmoryDemo_" + rack.Key.Replace(':', '_'), true).FormKey;
                markers.Add(follows);
                racks.Add(keys.Find(HandleOf(rack)) ?? throw new InvalidOperationException($"the rack {rack.Key} has no handle"));
            }
            plugin.Place(cell, "demo", piece, origin).EnableParent = PluginBuilder.Follow(follows);
        }
        plugin.FormList(keys.Fixed("flst:ArmoryDemoMarkers", MarkersId), MarkersName, markers);
        plugin.FormList(keys.Fixed("flst:ArmoryDemoRacks", RacksId), RacksName, racks);

        var quest = new Quest(keys.Fixed("armorydemo", QuestId), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_ArmoryDemoQuest", Name = "Show pieces of the Deep Armory", Flags = HouseholdWriter.Running, QuestFormVersion = 0, NextAliasID = 0,
            VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        };
        quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_ArmoryDemo"));
        plugin.Add(quest);
        Console.WriteLine($"{shown.Count} show pieces for the Deep Armory, {racks.Count} of them on racks");
    }
}
