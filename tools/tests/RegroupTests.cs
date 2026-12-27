using CastleWorks;
using Noggog;

namespace CastleTests;

/// <summary>Carrying the collections to the gallery: a group moves as one block, what a save knows changes number, and a second run changes nothing.</summary>
public class RegroupTests
{
    const string Collection = "Ducks", Plugin = "BetterSkystoneCastle-Ducks.esp";
    const string Room = @"p\Cells\8\4\BSC_CollectionHall - 000800_BetterSkystoneCastle.esp\RecordData.yaml", List = @"p\FormLists\Pieces.yaml";
    static readonly P3Float Gallery = new(24576, 8192, 8192);

    /// A duck and its cast on a pedestal, a quarter turn from the wall they go to.
    static readonly Regroup.Table Table = new(new() { [Collection] = "000900" },
        [new("shelf", [100, 200, 0, 0], [1000, -500, 96, 90], new() { [Collection] = new("000801-000802", "000803") })]);

    static Dictionary<string, string> Files() => new()
    {
        [Room] = string.Join("\r\n", "Persistent:", Record(801, "8292, 8392, 8272", "0, 0, 0.5"), Record(802, "8302, 8392, 8272", "0.3, 0.2, 0.5"), "Temporary:", Record(803, "8292, 8392, 8192", null), ""),
        [List] = $"Items:\r\n- 000801:{Plugin}\r\n- 000802:{Plugin}\r\n- 000803:{Plugin}\r\n- 000801:BetterSkystoneCastle.esp\r\n",
    };

    static string Record(int number, string at, string turned) => string.Join("\r\n", new[]
    {
        "- MutagenObjectType: PlacedObject", $"  FormKey: 000{number}:{Plugin}", "  Placement:", $"    Position: {at}", turned == null ? null : $"    Rotation: {turned}",
    }.Where(l => l != null));

    static Regroup.Result Move(IReadOnlyDictionary<string, string> files) => Regroup.Move(Table, files, Collection, Gallery);

    [Fact]
    public void What_a_save_knows_gets_a_new_number_wherever_it_is_named()
    {
        var result = Move(Files());
        Assert.Equal(3, result.Moved);
        Assert.Equal(new Dictionary<uint, uint> { [0x801] = 0x900, [0x802] = 0x901 }, result.Numbers);
        Assert.Contains($"FormKey: 000900:{Plugin}", result.Files[Room]);
        Assert.Contains($"FormKey: 000803:{Plugin}", result.Files[Room]);
        Assert.Equal($"Items:\n- 000900:{Plugin}\n- 000901:{Plugin}\n- 000803:{Plugin}\n- 000801:BetterSkystoneCastle.esp\n", result.Files[List]);
    }

    [Fact]
    public void The_group_goes_to_its_new_wall()
    {
        string room = Move(Files()).Files[Room];
        // 100, 200 of the former hall is 1000, -500, 96 of the gallery; what stood 10 to the east of it now stands 10 to the south.
        Assert.Contains("Position: 25576, 7692, 8368", room);
        Assert.Contains("Position: 25576, 7682, 8368", room);
        Assert.Contains("Position: 25576, 7692, 8288", room);
    }

    [Fact]
    public void A_second_run_changes_nothing()
    {
        var files = Files();
        foreach (var (name, text) in Move(files).Files) files[name] = text;
        var again = Move(files);
        Assert.Empty(again.Files);
        Assert.Equal(0, again.Moved);
    }

    [Fact]
    public void A_reference_that_no_group_takes_stops_the_run()
    {
        var files = Files();
        files[Room] = files[Room].Replace("Temporary:", $"{Record(804, "0, 0, 0", null)}\r\nTemporary:");
        Assert.Contains("000804", Assert.Throws<InvalidOperationException>(() => Move(files)).Message);
    }

    [Fact]
    public void A_light_plugin_has_no_number_past_FFF()
    {
        var table = Table with { First = new() { [Collection] = "000FFF" } };
        Assert.Contains("ends at FFF", Assert.Throws<InvalidOperationException>(() => Regroup.Move(table, Files(), Collection, Gallery)).Message);
    }

    /// <summary>How two pieces of a group stand towards each other is what was tuned by hand: distances and angles between them stay, whatever the turn and the lean.</summary>
    [Theory]
    [InlineData(0, 0, 1, 90)]
    [InlineData(.4f, 0, 1, 45)]
    [InlineData(0, .7f, -2, 225)]
    [InlineData(-.3f, 1.1f, 2.5f, 112.5f)]
    [InlineData(1.57079633f, 0, .8f, 270)]
    [InlineData(0, 1.57079633f, .8f, 90)]
    [InlineData(3.14159265f, 0, .8f, 45)]
    public void The_pose_turns_with_its_group(float x, float y, float z, float degrees)
    {
        float turn = degrees * Geometry.Degree;
        var (from, to, pose) = (new P3Float(10, 20, 30), new P3Float(-500, 700, 96), new P3Float(x, y, z));
        var (at, rotation) = Regroup.Carry(new(60, 20, 45), pose, from, to, turn);
        foreach (var axis in new P3Float[] { new(1, 0, 0), new(0, 1, 0), new(0, 0, 1) })
        {
            var before = Geometry.Rotated(axis, pose);
            Near(Geometry.Turned(before.X, before.Y, turn) + new P3Float(0, 0, before.Z), Geometry.Rotated(axis, rotation));
        }
        Assert.Equal(50, new P2Float(at.X - to.X, at.Y - to.Y).Magnitude, 2);
        Assert.Equal(15, at.Z - to.Z, 3);

        static void Near(P3Float expected, P3Float actual) => Assert.True((expected - actual).Magnitude < 1e-3f, $"{expected} is not {actual}");
    }

    /// <summary>The table of the delivered patches, against their text: run again, it has nothing to do, and every number it replaced is retired.</summary>
    [Fact]
    public void The_delivered_patches_are_already_carried()
    {
        var table = Regroup.Read();
        var retired = Retired.Read();
        foreach (string collection in table.First.Keys)
        {
            string folder = Path.Combine(Repository.Plugins, "BetterSkystoneCastle-" + collection);
            var files = Directory.GetFiles(folder, "*.yaml", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllText);
            var spent = retired.Single(r => r.Key.Name == "BetterSkystoneCastle-" + collection).Value;
            var result = Regroup.Move(table, files, collection, GalleryWriter.Room.Read().OriginInCell, spent);
            Assert.Empty(result.Files);
            Assert.All(result.Numbers.Keys, n => Assert.Contains(n, spent));
            // The marker of its chest had to be given another one since.
            Assert.Equal(Convert.ToUInt32(table.First[collection], 16), Assert.Single(result.Numbers.Values, spent.Contains));
        }
    }
}
