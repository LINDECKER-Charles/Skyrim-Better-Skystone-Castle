using CastleWorks;

namespace CastleTests;

/// <summary>The plan of the Collection Hall: what it says of the gallery as it is built, what each set of patches shows, and what its checks find when the data is wrong.</summary>
public class HallPlanTests
{
    static readonly HallPlan Plan = HallPlan.Read();
    static readonly GalleryWriter.Room Gallery = GalleryWriter.Room.Read();

    /// <summary>With the pieces of the wing.</summary>
    static readonly IReadOnlyList<CastleWorks.Layout.Piece> Built = [.. Gallery.Pieces, .. HallWingWriter.Plan.Read().Pieces];

    static bool IsOfTheWing(HallPlan.Room room) => room.Key == "connecting" || room.Parent == "connecting";

    /// <summary>Every collection patch of version 0.4.0. The Skyshards have no room here: their map is in the Great Library.</summary>
    static readonly string[] Patches = ["UniqueTreasures", "MoreColorfulCollectibles", "LovecraftBooks", "GoldenEggs", "WorldOfDucky", "HearthfireDolls", "Skyshards", "BadGremlins", "StolenGoods", "DemonSkulls"];

    static IEnumerable<IReadOnlySet<string>> EverySet() => Enumerable.Range(0, 1 << Patches.Length).Select(set => (IReadOnlySet<string>)Patches.Where((_, i) => (set >> i & 1) == 1).ToHashSet());

    static IReadOnlyList<string> Defects(HallPlan plan) => HallPlanChecks.Defects(plan, Gallery.Arrival.At);

    static HallPlan With(string room, Func<HallPlan.Room, HallPlan.Room> change) => Plan with { Rooms = Plan.Rooms.Select(r => r.Key == room ? change(r) : r).ToList() };

    static void Finds(string expected, HallPlan plan) => Assert.Contains(Defects(plan), d => d.Contains(expected));

    // ---- The plan as it is

    [Fact]
    public void Nothing_is_wrong_in_the_plan() => Assert.Empty(Defects(Plan));

    [Fact]
    public void Every_patch_with_pieces_in_the_hall_has_a_room() => Assert.Equal(Patches.Where(p => p != "Skyshards").Order(), Plan.Patches.Order());

    /// <summary>But for the tower, whose walls are those of Volkihar. What is narrower than a column is a model of our own.</summary>
    [Fact]
    public void The_rooms_that_are_built_have_the_walls_of_the_kit()
    {
        var walls = Built.Where(p => p.Base is HallPlan.Panel or HallPlan.WindowPanel).ToList();
        foreach (var room in Plan.Rooms.Where(r => !r.New && r.Wall == null && r.Levels == null))
            for (int side = 0; side < room.Outline.Length; side++)
                foreach (var panel in room.Panels(side).Where(p => p.Width > HallPlan.Column))
                {
                    if (Plan.Doorways.Any(d => HallPlan.SideOf(d, room) is { } at && at.Side == side && at.Panel == panel)) continue;
                    var (x, y) = room.Inside.Outward(side);
                    float half = HallPlan.PanelThickness / 2 * panel.Scale;
                    Assert.True(walls.Any(w => Math.Abs(w.At[0] - panel.X - x * half) < 1.5 && Math.Abs(w.At[1] - panel.Y - y * half) < 1.5 && Math.Abs(w.Scale - panel.Scale) < 0.002
                        && Math.Abs(w.At[2] - room.Floor - HallPlan.PanelFoot * w.Scale) < 1.5), $"{room.Key}, side {side}: no wall at {panel.X + x * half:0}, {panel.Y + y * half:0}");
                }
    }

    [Fact]
    public void Every_arch_is_a_doorway_or_a_part_of_the_exhibition()
    {
        var arches = Built.Where(p => p.Base == HallPlan.Arch && !p.Key.StartsWith("exhibition:arcade", StringComparison.Ordinal)).Select(p => p.Key).Order();
        Assert.Equal(arches, Plan.Doorways.SelectMany(d => d.Pieces ?? []).Order());
        foreach (var doorway in Plan.Doorways.Where(d => d.Pieces != null))
        {
            var pieces = doorway.Pieces.Select(k => Built.First(p => p.Key == k)).ToList();
            // The arch of the treasury is not quite in the middle: its steps start behind it.
            Assert.Equal(doorway.At[0], pieces.Average(p => p.At[0]), 20f);
            Assert.Equal(doorway.At[1], pieces.Average(p => p.At[1]), 20f);
        }
    }

    /// <summary>The arch of the kit is splayed: its vault only covers the middle of its depth. Between two of them one saw the void, above and through the slit beside their jambs.</summary>
    [Fact]
    public void Nothing_is_open_between_two_arches_of_one_doorway()
    {
        const string Ceiling = "0056EA:Dawnguard.esm";
        const float Vault = 64, Jamb = 104, HalfPanel = HallPlan.PanelWidth / 2, HalfNarrow = 117, HalfTile = 256;
        int passages = 0;
        foreach (var doorway in Plan.Doorways.Where(d => d.Pieces?.Count > 1))
        {
            var (sin, cos) = MathF.SinCos(doorway.Turn * MathF.PI / 180);
            float Along(CastleWorks.Layout.Piece p) => (p.At[0] - doorway.At[0]) * sin + (p.At[1] - doorway.At[1]) * cos;
            float Across(CastleWorks.Layout.Piece p) => (p.At[0] - doorway.At[0]) * cos - (p.At[1] - doorway.At[1]) * sin;
            bool Covers(CastleWorks.Layout.Piece p, float half, float from, float to) => Along(p) - half * p.Scale <= from && Along(p) + half * p.Scale >= to;
            var arches = doorway.Pieces.Select(k => Built.Single(p => p.Key == k)).OrderBy(Along).ToList();
            var around = Built.Where(p => p.Base != HallPlan.Arch && doorway.Has(p.Key)).ToList();
            foreach (var (one, next) in arches.Zip(arches.Skip(1)))
            {
                // A tile of a ceiling, never a panel on its edge: its foot has no face.
                var lids = around.Where(p => p.Key.Contains(":lid") && p.Base == Ceiling && Covers(p, HalfTile, Along(one) + Vault * one.Scale, Along(next) - Vault * next.Scale)).OrderBy(Across).ToList();
                float reached = -doorway.Width / 2;
                foreach (var lid in lids.Where(l => Across(l) - HalfTile * l.Scale <= reached + 1)) reached = Across(lid) + HalfTile * lid.Scale;
                Assert.True(reached >= doorway.Width / 2, $"{doorway.Key}: the void above, between {one.Key} and {next.Key}");
                foreach (int side in new[] { -1, 1 })
                    Assert.True(around.Any(p => p.Key.Contains(":side") && Across(p) * side > doorway.Width / 2 && Covers(p, p.Base == HallPlan.Panel ? HalfPanel : HalfNarrow, Along(one) + Jamb * one.Scale, Along(next) - Jamb * next.Scale)),
                        $"{doorway.Key}: the void beside, between {one.Key} and {next.Key}");
            }
            passages++;
        }
        Assert.Equal(4, passages);
    }

    [Fact]
    public void The_rooms_of_the_wing_only_ask_for_sizes_that_the_gallery_already_uses()
    {
        (float, float) Range(params string[] models) => (Gallery.Pieces.Where(p => models.Contains(p.Base)).Min(p => p.Scale), Gallery.Pieces.Where(p => models.Contains(p.Base)).Max(p => p.Scale));
        var (panels, arches) = (Range(HallPlan.Panel, HallPlan.WindowPanel), Range(HallPlan.Arch));
        Assert.InRange(HallPlanChecks.PanelScales.From, panels.Item1 - 0.01f, panels.Item1);
        Assert.Equal(HallPlanChecks.PanelScales.To, panels.Item2);
        Assert.Equal(HallPlanChecks.ArchScales, arches);
    }

    /// <summary>But for the floor, whose tiles go on under the walls, and the two axes of the wall of honour: they stay with the wall that closes the doorway.</summary>
    [Fact]
    public void Nothing_of_the_gallery_stands_where_the_wing_is() => Assert.Equal(["dressA:axe-1:10", "dressA:axe1:10"], Gallery.Pieces
        .Where(p => !p.Key.StartsWith("floor:", StringComparison.Ordinal) && Plan.Rooms.Any(r => IsOfTheWing(r) && r.Outside.Depth(p.At[0], p.At[1]) > 0)).Select(p => p.Key).Order(StringComparer.Ordinal));

    [Fact]
    public void Five_numbers_tell_a_script_which_room_a_thing_lies_in()
    {
        foreach (var room in Plan.Rooms)
        {
            var (inside, place) = (room.Inside, room.Inside.Where);
            for (float x = place.X - place.HalfX - 50; x < place.X + place.HalfX + 50; x += 13)
                for (float y = place.Y - place.HalfY - 50; y < place.Y + place.HalfY + 50; y += 13)
                    if (MathF.Abs(inside.Depth(x, y)) > 1) Assert.Equal(inside.Depth(x, y) > 0, place.Holds(x, y));
        }
    }

    // ---- What a set of patches shows

    [Theory]
    [InlineData("stairs")]
    [InlineData("armory")]
    public void Whatever_is_installed_one_reaches_the_rooms_that_show_and_no_other(string entrance)
    {
        int count = 0;
        foreach (var patches in EverySet())
        {
            var shown = Plan.Shown(patches);
            Assert.True(shown.SetEquals(Plan.Reached(entrance, shown)), string.Join(", ", patches));
            Assert.All(Plan.Rooms.Where(r => r.Patch != null && patches.Contains(r.Patch)), r => Assert.Contains(r.Key, shown));
            count++;
        }
        Assert.Equal(1024, count);
    }

    /// <summary>With its own patch, or because a room behind it shows that nothing else leads to.</summary>
    [Fact]
    public void A_room_only_shows_when_something_needs_it()
    {
        foreach (var patches in EverySet())
        {
            var shown = Plan.Shown(patches);
            foreach (string key in shown.Except(HallPlan.AlwaysShown))
                Assert.True(patches.Contains(Plan[key].Patch ?? "") || Plan.Rooms.Any(r => r.Parent == key && shown.Contains(r.Key) && !(r.SecondWay != null && shown.Contains(r.SecondWay))),
                    $"{key} for {string.Join(", ", patches)}");
        }
    }

    [Theory]
    [InlineData("LovecraftBooks", "northwest west", "westNorth courtWest")]
    [InlineData("LovecraftBooks UniqueTreasures", "banquet northwest treasury", "banquetWest courtBanquet banquetTreasury")]
    [InlineData("LovecraftBooks UniqueTreasures HearthfireDolls", "banquet northwest treasury west", "banquetWest courtBanquet banquetTreasury westNorth courtWest")]
    [InlineData("LovecraftBooks UniqueTreasures WorldOfDucky", "banquet northwest southwest treasury west", "banquetWest courtBanquet banquetTreasury westNorth courtWest westSouth")]
    public void Lovecraft_is_reached_through_the_banquet_when_it_shows_and_through_the_dolls_otherwise(string patches, string rooms, string doorways)
    {
        var shown = Plan.Shown(patches.Split(' ').ToHashSet());
        Assert.Equal(rooms.Split(' ').Order(), shown.Except(HallPlan.AlwaysShown).Order());
        Assert.Equal(doorways.Split(' ').Order(), Plan.Doorways.Where(d => HallPlan.IsOpen(d, shown) && !d.Rooms.All(HallPlan.AlwaysShown.Contains)).Select(d => d.Key).Order());
    }

    [Fact]
    public void Every_doorway_that_closes_has_a_wall_on_the_side_that_one_sees()
    {
        var seen = new HashSet<(string, string)>();
        foreach (var patches in EverySet())
        {
            var shown = Plan.Shown(patches);
            foreach (var doorway in Plan.Doorways.Where(d => !HallPlan.IsOpen(d, shown)))
                foreach (string room in doorway.Rooms.Where(shown.Contains))
                {
                    seen.Add((doorway.Key, room));
                    Assert.Contains(room, Plan.Faces(doorway));
                    Assert.InRange(Plan.Closing(doorway, room).Scale, HallPlanChecks.PanelScales.From, HallPlanChecks.PanelScales.To);
                }
        }
        Assert.Equal(seen.Order(), Plan.Doorways.SelectMany(d => Plan.Faces(d).Select(r => (d.Key, r))).Order()); // no wall that nobody could see
    }

    [Fact]
    public void Without_any_patch_only_the_way_to_the_court_shows() => Assert.Equal(HallPlan.AlwaysShown.Order(), Plan.Shown(new HashSet<string>()).Order());

    [Fact]
    public void The_Skyshards_change_nothing_here() =>
        Assert.All(EverySet().Where(p => p.Contains("Skyshards")), p => Assert.True(Plan.Shown(p).SetEquals(Plan.Shown(p.Where(k => k != "Skyshards").ToHashSet()))));

    [Fact]
    public void The_ducks_alone_open_the_room_of_the_dolls_on_the_way() =>
        Assert.Equal(["court", "exhibition", "passage", "southwest", "west"], Plan.Shown(new HashSet<string> { "WorldOfDucky" }).Order());

    [Fact]
    public void The_skulls_alone_open_the_connecting_room_and_the_tower() =>
        Assert.Equal(["connecting", "court", "exhibition", "passage", "skullTower"], Plan.Shown(new HashSet<string> { "DemonSkulls" }).Order());

    [Fact]
    public void A_wall_that_closes_a_doorway_is_the_one_that_the_side_would_have_had()
    {
        // The wall of honour of the exhibition: the doorway of the new rooms takes its place.
        var (wall, closing) = (Gallery.Pieces.First(p => p.Key == "exhibition:wall10"), Plan.Closing(Plan.Doorways.First(d => d.Key == "exhibitionWest"), "exhibition"));
        for (int axis = 0; axis < 3; axis++) Assert.Equal(wall.At[axis], closing.At[axis], 1f);
        Assert.Equal(wall.Turn[2], closing.Turn[2]);
        Assert.Equal(wall.Scale, closing.Scale, 0.002f);
        Assert.Equal(wall.Key, closing.Key); // the same record: a version that is published never loses one
    }

    /// <summary>The east wall of the court is at 768, and this tile starts at 782: its edge shows under the foot of the wall.</summary>
    [Fact]
    public void A_tile_under_the_wall_of_the_court_never_goes()
    {
        Assert.Null(Plan.RoomOfTile(1038, 285, 256));
        Assert.Equal("east", Plan.RoomOfTile(1550, 285, 256));
    }

    /// <summary>The floor is one grid, and a tile reaches into two rooms at times: it must not go with the wrong one.</summary>
    [Fact]
    public void No_room_that_shows_misses_a_tile()
    {
        var tiles = Gallery.Pieces.Where(p => p.Base is "0056EB:Dawnguard.esm" or "0056EA:Dawnguard.esm" or "00F3EF:Dawnguard.esm").ToList();
        Assert.True(tiles.Count > 200);
        foreach (var tile in tiles)
        {
            float half = 256 * tile.Scale;
            string owner = Plan.RoomOfTile(tile.At[0], tile.At[1], half);
            var square = new Outline([[tile.At[0] - half, tile.At[1] + half], [tile.At[0] + half, tile.At[1] + half], [tile.At[0] + half, tile.At[1] - half], [tile.At[0] - half, tile.At[1] - half]]);
            var under = Plan.Rooms.Where(r => square.Overlap(r.Outside) > 1).Select(r => r.Key).ToList();
            foreach (var shown in EverySet().Select(Plan.Shown).Where(s => under.Any(s.Contains))) Assert.True(owner == null || shown.Contains(owner), $"{tile.Key} goes with {owner}");
        }
    }

    // ---- What the checks find

    [Fact]
    public void A_room_of_the_wing_behind_a_collection_is_found() => Finds("stands behind gremlinsFish", With("skullTower", r => r with { Parent = "gremlinsFish" }));

    [Fact]
    public void A_room_without_a_doorway_from_its_parent_is_found() => Finds("southwest: no doorway from west", Plan with { Doorways = Plan.Doorways.Where(d => d.Key != "westSouth").ToList() });

    [Fact]
    public void A_second_way_without_a_doorway_is_found() => Finds("no doorway from its second way treasury", With("northwest", r => r with { SecondWay = "treasury" }));

    [Fact]
    public void Two_rooms_that_count_on_each_other_are_found() => Finds("its second way banquet hangs on a room that has one", With("banquet", r => r with { SecondWay = "northwest" }));

    [Fact]
    public void A_room_before_its_parent_is_found() => Finds("does not come before it", Plan with { Rooms = Plan.Rooms.Reverse().ToList() });

    [Fact]
    public void A_doorway_without_a_wall_is_found() =>
        Finds("so none can close it", Plan with { Doorways = Plan.Doorways.Select(d => d.Key == "connectingStolen" ? d with { At = [d.At[0] + 100, d.At[1]] } : d).ToList() });

    [Fact]
    public void A_wall_that_looks_like_nothing_is_found() =>
        Finds("westSouth: nothing says what its wall looks like in west", Plan with { Doorways = Plan.Doorways.Select(d => d.Key == "westSouth" ? d with { Walls = null } : d).ToList() });

    /// The numbers of the script are places in these lists.
    [Fact]
    public void A_built_room_after_one_to_come_is_found()
    {
        var late = With("banquet", r => r with { New = true });
        Finds("a room that is built comes after one that is not", late);
        Finds("a doorway that is built comes after one that is not", late);
    }

    [Fact]
    public void A_narrow_doorway_is_found() => Finds("two people need", Plan with { Doorways = Plan.Doorways.Select(d => d with { Width = 120 }).ToList() });

    [Fact]
    public void Two_rooms_in_one_place_are_found() => Finds("southwest and connecting", With("connecting", r => r with { Outline = r.Outline.Select(c => new[] { c[0], c[1] + 40 }).ToArray() }));

    [Fact]
    public void A_room_over_another_is_only_wrong_when_their_heights_meet()
    {
        HallPlan At(float floor) => With("stolenGoods", r => r with { Outline = Plan["gremlinsFish"].Outline, Floor = floor });
        Finds("gremlinsFish and stolenGoods", At(700));
        Assert.DoesNotContain(Defects(At(900)), d => d.Contains("gremlinsFish and stolenGoods"));
    }

    [Fact]
    public void A_room_out_of_reach_of_the_scripts_is_found() => Finds("the scripts look", With("skullTower", r => r with { Outline = r.Outline.Select(c => new[] { c[0] - 4000, c[1] }).ToArray() }));

    [Fact]
    public void A_panel_out_of_the_sizes_of_the_kit_is_found() => Finds("a panel at", With("treasury", r => r with { Bays = null, Wall = 1.3f }));

    [Fact]
    public void Too_many_pieces_are_found() => Finds("100 pieces for 96 places", With("skullTower", r => r with { Supports = r.Supports.Select(s => s with { Count = 24 }).ToList() }));

    [Fact]
    public void Pieces_that_touch_are_found() => Finds("do not fit on one support", With("gremlinsJars", r => r with { Supports = r.Supports.Select(s => s with { Holds = 4 }).ToList() }));

    [Fact]
    public void Shelves_that_leave_no_way_are_found() => Finds("to walk on its upper floors", With("skullTower", r => r with { Shelf = 120 }));

    [Fact]
    public void A_floor_without_stairs_is_found() => Finds("no stairs to floor 2", With("skullTower", r => r with { Flights = r.Flights.Where(f => f.To != 2).ToList() }));

    [Fact]
    public void Stairs_that_one_bumps_into_are_found() =>
        Finds("bumps into the stairs", With("skullTower", r => r with { Levels = r.Levels with { Heights = [0, 165, 330, 495] } }));

    // ---- The drawing

    [Fact]
    public void The_drawing_shows_a_wall_for_each_doorway_that_closes()
    {
        foreach (var (_, title, patches) in HallPlanDrawing.Scenes(Plan))
        {
            var shown = Plan.Shown(patches);
            var picture = System.Xml.Linq.XDocument.Parse(HallPlanDrawing.Draw(Plan, title, patches));
            int walls = picture.Descendants().Count(e => (string)e.Attribute("fill") == "#c0392b") - 1; // the legend has one
            Assert.Equal(Plan.Doorways.Count(d => !HallPlan.IsOpen(d, shown) && d.Rooms.Any(shown.Contains)), walls);
        }
    }
}
