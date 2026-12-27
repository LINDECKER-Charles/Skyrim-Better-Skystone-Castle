using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleWorks;

/// <summary>What the patch of the Skyshards adds to the arcanaeum: a crystal for each Skyshard on the map, dull until it is found, the lectern that counts them, and
/// what the bookcases of a hold show once it is known, then whole, with its crystals in gold on the map. Every record it writes has a FormID of its own block, given by
/// the place of its Skyshard in <c>BSC_SKY_Shards</c>: writing it again changes nothing.</summary>
/// <remarks>The records that a save or the scripts know stay as they are: the lists, the journeys, their landings, the messages.</remarks>
static class ShardMapWriter
{
    /// <summary>The patch, without its extension.</summary>
    public const string Patch = "BetterSkystoneCastle-Skyshards", PatchKey = "Skyshards";

    /// <summary>First FormID that belongs to this writer. Those below come from the first versions of the patch.</summary>
    public const uint First = 0xD30;

    /// The objects keep their numbers. Those of the references, D30 to D42, D50 to E2F and EA0 to EC7, stood in the arcanaeum of the Collection Hall:
    /// a save remembers them there, so the ones of the Great Library are new. A light patch has no number after FFF.
    const uint LargeId = First + 19, MissingId = 0xE30, StandId = 0xEC8, KnownId = StandId + 1, WholeId = KnownId + 9, LitId = 0xEE0, SpotId = 0xF50, CandleId = 0xFC0, StandingId = 0xFD8;

    /// The golden crystals came with 0.3.0, on numbers that nothing had ever used: the list of them, which BSC_SkyshardMap looks up, then a model and a reference for each hold.
    const uint GoldsId = 0xFE1, GoldModelId = GoldsId + 1, GoldId = GoldModelId + MostHolds, Next = GoldId + MostHolds;

    /// <summary>Numbers of the references that stood in the arcanaeum of the Collection Hall. They never serve again.</summary>
    public static bool WasInTheHall(uint id) => id is >= First and < LargeId or >= 0xD50 and < MissingId or >= 0xEA0 and < StandId;

    /// <summary>As many as fit in the blocks above; BSC_SkyshardMap takes 128.</summary>
    public const int Most = (int)(SpotId - LitId);
    const int MostHolds = (int)(WholeId - KnownId), MostCandles = (int)(StandingId - CandleId);

    const string Prefix = "BSC_SKY_", Lit = Prefix + "Lit";

    /// <summary>What every message of the map is called, and how the names of the places without a crystal start.</summary>
    public const string Title = "Skyshard Arcanaeum", Missing = Prefix + "Missing";

    /// <summary>The crystal of the Skyshards mod, read from the player's own copy: the patch requires that mod.</summary>
    const string Crystal = @"Deadmano\Skyshards\Skyshard.nif";

    /// <summary>The golden crystals: ours, made by tools/containers (<c>GoldShards</c>) from the same layout. One model holds all those of a hold, where they stand on the map, since
    /// the patch has no room for one record more for each; the other is the large one of the bookcases.</summary>
    public const string LargeGold = @"BSC\Arcanaeum\GoldShard.nif";

    /// <param name="hold">As in the names of the patch: <c>TheReach</c>.</param>
    public static string GoldModel(string hold) => $@"BSC\Arcanaeum\Gold{hold}.nif";

    /// <summary>Bounds of the large golden crystal. Its underside is that of the other, which stood there before.</summary>
    static readonly ObjectBounds GoldBounds = PluginBuilder.Bounds(-36, -30, -9, 33, 24, 75);

    /// <summary>Bounds of the golden crystals that stand at these places of the map. A crystal turns any way around: its furthest corner counts every way.</summary>
    public static ObjectBounds GoldBoundsAround(IEnumerable<P3Float> crystals)
    {
        const float Side = 40 * OnMap, Foot = 18 * OnMap, Top = 75 * OnMap;
        var places = crystals.ToList();
        if (places.Count == 0) return new ObjectBounds();
        return new ObjectBounds
        {
            First = new((short)MathF.Floor(places.Min(p => p.X) - Side), (short)MathF.Floor(places.Min(p => p.Y) - Side), (short)MathF.Floor(places.Min(p => p.Z) - Foot)),
            Second = new((short)MathF.Ceiling(places.Max(p => p.X) + Side), (short)MathF.Ceiling(places.Max(p => p.Y) + Side), (short)MathF.Ceiling(places.Max(p => p.Z) + Top)),
        };
    }

    /// <summary>Bounds of that crystal, as its own mod gives them.</summary>
    static readonly ObjectBounds CrystalBounds = PluginBuilder.Bounds(-30, -24, -9, 27, 18, 70);

    /// <summary>Size of a crystal on the map: 7 units wide, where neighbours stand 8 apart.</summary>
    public const float OnMap = .13f;

    const string Lectern = @"Furniture\Noble\NobleLectern01.nif", Splinter = @"BSC\Arcanaeum\ShardSpot.nif";

    /// <param name="Stand">The lectern.</param>
    /// <param name="Crystals">By hold and number, as in the names of the patch: <c>Whiterun01</c>.</param>
    /// <param name="Known">Shown from the first Skyshard of a hold on: <c>&lt;Hold&gt;:&lt;side&gt;</c>.</param>
    /// <param name="Whole">A large golden crystal, by hold, once all are found.</param>
    public record Map(Layout.Piece Stand, Layout.Piece[] Crystals, Layout.Piece[] Known, Layout.Piece[] Whole)
    {
        public static Map Read() => Layout.Read<Map>("skyshards");
    }

    /// <summary>Writes the crystals into the patch of the Skyshards.</summary>
    /// <param name="main">Our main plugin: the patch adds to its Great Library.</param>
    /// <returns>False for any other patch, which is left alone.</returns>
    public static bool Furnish(SkyrimMod patch, ISkyrimModGetter main, Map map = null)
    {
        if (patch.ModKey.Name != Patch) return false;
        map ??= Map.Read();
        var writer = new Room(patch, main, ArcanaeumWriter.Room.Read());
        writer.Write(map);
        return true;
    }

    sealed class Room
    {
        readonly SkyrimMod patch;
        readonly ICellGetter library;
        readonly P3Float origin;
        readonly FormList shards, lights, zones;
        Cell cell;

        public Room(SkyrimMod patch, ISkyrimModGetter main, ArcanaeumWriter.Room room)
        {
            this.patch = patch;
            library = main.EnumerateMajorRecords<ICellGetter>().Single(c => c.EditorID == LibraryWriter.CellName);
            // The map lies in the middle of the hall, whose places are measured from there.
            var map = library.Temporary.Concat(library.Persistent).OfType<IPlacedObjectGetter>().Single(r => r.FormKey.ID == ArcanaeumWriter.MapId);
            origin = map.Placement.Position - room.Map.Position;
            (shards, lights, zones) = (List("Shards"), List("Lights"), List("Zones"));
        }

        public void Write(Map map)
        {
            // Read before anything goes: the names of the lights, in the order of the Skyshards, are the thread of everything else.
            var placed = patch.EnumerateMajorRecords<IPlacedObjectGetter>().ToDictionary(r => r.FormKey);
            var names = lights.Items.Select(l => placed[l.FormKey].EditorID[Lit.Length..]).ToList();
            var members = zones.Items.Select(z => placed[z.FormKey]).ToDictionary(z => z.EditorID[(Prefix + "Known").Length..], Members);
            var stand = placed.Values.Single(r => r.EditorID == Prefix + "MapStand").DeepCopy().VirtualMachineAdapter;
            Check(map, names, members);

            Clear();
            cell = OpenLibrary();
            var lectern = patch.Activators.Single(a => a.EditorID == Prefix + "Map");
            (lectern.Model, lectern.ObjectBounds) = (new Model { File = Lectern }, PluginBuilder.Bounds(-41, -30, 0, 41, 13, 114));
            Place(StandId, lectern.FormKey, map.Stand, Prefix + "MapStand", true).VirtualMachineAdapter = stand;

            var spots = map.Crystals.ToDictionary(c => c.Key);
            for (int i = 0; i < names.Count; i++) PlaceCrystal(i, names[i], spots[names[i]]);
            Fill(lights, names.Select((_, i) => Key(LitId, i)));

            var large = new MoveableStatic(Key(LargeId, 0), SkyrimRelease.SkyrimSE) { EditorID = Prefix + "LargeShard", Model = new Model { File = LargeGold }, ObjectBounds = GoldBounds.DeepCopy() };
            patch.MoveableStatics.Add(large);
            PlaceHolds(map, members, large.FormKey);

            Rename();
            patch.ModHeader.Stats.NextFormID = Next;
            Console.WriteLine($"{patch.ModKey}: {names.Count} Skyshards on the map of the arcanaeum, {members.Count} holds");
        }

        static void Check(Map map, IReadOnlyList<string> names, IReadOnlyDictionary<string, int[]> holds)
        {
            Fits("Skyshards", names.Count, Most);
            Fits("holds", map.Whole.Length, MostHolds);
            Fits("candlesticks", map.Known.Length, MostCandles);
            Same("crystals", map.Crystals.Select(c => c.Key), names);
            Same("holds that are known", map.Known.Select(k => k.Key.Split(':')[0]).Distinct(), holds.Keys);
            Same("holds that are whole", map.Whole.Select(w => w.Key), holds.Keys);

            static void Fits(string what, int count, int most)
            {
                if (count > most) throw new InvalidOperationException($"skyshards: {count} {what}, {most} at most: the next ones would take the FormIDs of others");
            }

            static void Same(string what, IEnumerable<string> drawn, IEnumerable<string> known)
            {
                var (left, right) = (drawn.Order(StringComparer.Ordinal).ToList(), known.Order(StringComparer.Ordinal).ToList());
                if (!left.SequenceEqual(right)) throw new InvalidOperationException($"skyshards: the {what} of the layout are not those of the patch: {string.Join(", ", left.Except(right).Concat(right.Except(left)))}");
            }
        }

        /// A light, and what shows in its place until it is on. Both can be pointed at: the first takes the player there, the second tells where to look.
        void PlaceCrystal(int index, string name, Layout.Piece spot)
        {
            var journey = patch.Activators.Single(a => a.EditorID == Prefix + "Travel" + name);
            (journey.Model, journey.ObjectBounds) = (new Model { File = Crystal }, CrystalBounds.DeepCopy());
            var light = Place(LitId, journey.FormKey, spot, Lit + name, true, index, OnMap);
            light.MajorRecordFlagsRaw |= (int)Disabled;

            var missing = new Activator(Key(MissingId, index), SkyrimRelease.SkyrimSE)
            {
                EditorID = Missing + name, Name = journey.Name?.String, ActivateTextOverride = "Look for", Model = new Model { File = Splinter }, ObjectBounds = PluginBuilder.Bounds(-3, -3, -2, 3, 3, 12),
                VirtualMachineAdapter = Scripts.Attach("BSC_MissingShard", Scripts.Of("NotFoundMessage", Message("NotFound").FormKey)),
            };
            patch.Activators.Add(missing);
            Place(SpotId, missing.FormKey, spot, missing.EditorID + "Ref", false, index).EnableParent = PluginBuilder.Follow(light.FormKey, opposite: true);
        }

        void PlaceHolds(Map map, IReadOnlyDictionary<string, int[]> members, FormKey large)
        {
            var (known, golds) = (new List<FormKey>(), new List<FormKey>());
            for (int i = 0; i < map.Whole.Length; i++)
            {
                string hold = map.Whole[i].Key;
                var whole = Marker(WholeId, i, "Whole" + hold);
                var marker = Marker(KnownId, i, "Known" + hold);
                marker.VirtualMachineAdapter = Scripts.Attach("BSC_SkyZone", Scripts.Of("WholeMarker", whole.FormKey), Scripts.Of("Members", members[hold]));
                Place(StandingId, large, map.Whole[i], null, false, i).EnableParent = PluginBuilder.Follow(whole.FormKey);
                for (int k = 0; k < map.Known.Length; k++)
                    if (map.Known[k].Key.Split(':')[0] == hold) Place(CandleId, map.Known[k].Object, map.Known[k], null, false, k).EnableParent = PluginBuilder.Follow(marker.FormKey);
                known.Add(marker.FormKey);
                golds.Add(PlaceGold(i, hold, map.Crystals.Where(c => c.Key.TrimEnd(Digits) == hold).ToList()));
            }
            Fill(zones, known);
            var list = patch.FormLists.SingleOrDefault(l => l.FormKey == Key(GoldsId, 0));
            if (list == null) patch.FormLists.Add(list = new FormList(Key(GoldsId, 0), SkyrimRelease.SkyrimSE) { EditorID = Prefix + "Golds" });
            Fill(list, golds);

            PlacedObject Marker(uint first, int index, string name)
            {
                var marker = Place(first, PluginBuilder.Marker, map.Whole[index] with { Turn = null, Scale = 1 }, Prefix + name, true, index);
                marker.MajorRecordFlagsRaw |= (int)Disabled;
                return marker;
            }
        }

        /// <summary>The crystals of a hold in gold, around those that stand on the map: one piece, whose origin is the middle of the map. A script shows it, and no enable parent: a save
        /// where the hold was already whole has its marker on, and would never turn it on again.</summary>
        FormKey PlaceGold(int index, string hold, IReadOnlyList<Layout.Piece> crystals)
        {
            var gold = new Static(Key(GoldModelId, index), SkyrimRelease.SkyrimSE)
            {
                EditorID = Prefix + "GoldShards" + hold, Model = new Model { File = GoldModel(hold) },
                ObjectBounds = GoldBoundsAround(crystals.Select(c => c.Position)),
            };
            patch.Statics.Add(gold);
            var placed = Place(GoldId, gold.FormKey, new Layout.Piece(hold, null, [0, 0, 0]), Prefix + "Gold" + hold, true, index);
            placed.MajorRecordFlagsRaw |= (int)Disabled;
            return placed.FormKey;
        }

        /// <summary>The words of the room: its name, and a map that carries the player where the stars did.</summary>
        void Rename()
        {
            foreach (var message in patch.Messages.Where(m => m.Name != null)) message.Name = Title;
            foreach (var journey in patch.Activators.Where(a => a.EditorID?.StartsWith(Prefix + "Travel", StringComparison.Ordinal) == true))
                Message("Confirm" + journey.EditorID[(Prefix + "Travel").Length..]).Description = $"The map can carry me to the {journey.Name} at once. Shall I go?";
            Message("NotFound").Description = "I have not found this Skyshard yet: the map does not know the way.";
            Message("Guide").Description = "%.0f of %.0f Skyshards found.\n\n"
                + "On the map, a dull splinter marks a Skyshard still to be found, and a bright crystal one that I have. The bookcases stand for the nine holds: two candlesticks stand on top once one of "
                + "its Skyshards is found.\n\n"
                + "Once I have found every Skyshard of a hold, all its crystals turn to gold on the map, and a great golden one stands between its candlesticks.\n\n"
                + "The map also carries travelers, for free, unless they are in a fight or carry too much: choose the flag of a capital, or the crystal of a Skyshard I have found. A star then waits where I land, to bring me back here.";
        }

        // ---- The records

        const uint Disabled = 0x800;
        static readonly char[] Digits = "0123456789".ToCharArray();

        /// <summary>Takes out what this writer wrote before, and the lights of the former observatory.</summary>
        void Clear()
        {
            foreach (var other in patch.EnumerateMajorRecords<Cell>().Where(c => c.Flags.HasFlag(Cell.Flag.IsInteriorCell)).ToList())
            {
                if (other.Persistent.Concat(other.Temporary).FirstOrDefault(r => r.FormKey.ModKey != patch.ModKey) is { } stranger) throw new InvalidOperationException($"{patch.ModKey} changes {stranger}, which it did not place");
                other.Persistent.Clear();
                other.Temporary.Clear();
            }
            patch.Cells.Records.Clear();
            patch.Statics.Clear();
            patch.MoveableStatics.Clear();
            // Emptied whole, then filled: records taken out one by one would leave their places, and the next ones would come in another order.
            var journeys = patch.Activators.Where(a => a.FormKey.ID < First || a.FormKey.ModKey != patch.ModKey).ToList();
            patch.Activators.Clear();
            foreach (var journey in journeys) patch.Activators.Add(journey);
        }

        /// <summary>The room, as the main plugin describes it, without what stands in it.</summary>
        Cell OpenLibrary()
        {
            var copy = library.DeepCopy(new Cell.TranslationMask(true) { Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false });
            var block = new CellBlock { BlockNumber = (int)(copy.FormKey.ID % 10), GroupType = GroupTypeEnum.InteriorCellBlock };
            var sub = new CellSubBlock { BlockNumber = (int)(copy.FormKey.ID / 10 % 10), GroupType = GroupTypeEnum.InteriorCellSubBlock };
            sub.Cells.Add(copy);
            block.SubBlocks.Add(sub);
            patch.Cells.Records.Add(block);
            return copy;
        }

        PlacedObject Place(uint first, FormKey piece, Layout.Piece at, string editorId, bool persistent, int index = 0, float? scale = null)
        {
            var placed = new PlacedObject(Key(first, index), SkyrimRelease.SkyrimSE)
            {
                EditorID = editorId, Placement = new Placement { Position = origin + at.Position, Rotation = at.Rotation },
            };
            placed.Base.SetTo(piece);
            if ((scale ?? at.Scale) is var size and not 1) placed.Scale = size;
            if (persistent) placed.MajorRecordFlagsRaw |= (int)PluginBuilder.PersistentFlag;
            (persistent ? cell.Persistent : cell.Temporary).Add(placed);
            return placed;
        }

        FormKey Key(uint first, int index) => new(patch.ModKey, first + (uint)index);

        FormList List(string name) => patch.FormLists.Single(l => l.EditorID == Prefix + name);

        Message Message(string name) => patch.Messages.Single(m => m.EditorID == Prefix + name);

        static void Fill(FormList list, IEnumerable<FormKey> items)
        {
            list.Items.Clear();
            foreach (var item in items) list.Items.Add(item.ToLink<ISkyrimMajorRecordGetter>());
        }

        static int[] Members(IPlacedObjectGetter zone) =>
            zone.VirtualMachineAdapter.Scripts.Single(s => s.Name == "BSC_SkyZone").Properties.OfType<IScriptIntListPropertyGetter>().Single(p => p.Name == "Members").Data.ToArray();
    }
}
