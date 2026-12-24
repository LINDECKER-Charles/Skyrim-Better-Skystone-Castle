using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleWorks;

/// <summary>What shows while the castle sorts: at each place, a marker that runs the show and a few goods that rise out of the heap. Script: <c>BSC_SortShow</c>. The goods are activators
/// without a name, whose models (<c>assets/meshes/BSC/Show</c>) collide with nothing: the game moves an activator, not a static, and nobody can point at these.</summary>
static class SortShowWriter
{
    /// <summary>Scripts look the markers up by number.</summary>
    public const uint CartId = 0x0F0340, BookReturnId = 0x0F0341, CollectionHallId = 0x0F0342, DeepArmoryId = 0x0F0343;

    public const string Script = "BSC_SortShow";

    /// <summary>Start of the EditorIDs of the goods.</summary>
    const string Piece = "BSC_ShowPiece";

    /// <param name="Source">EditorID of what the goods come out of. Without it in the plugin, there is no show.</param>
    /// <param name="From">Where they appear, in the axes of the source, seen from above: hidden in the heap.</param>
    /// <param name="Around">What they turn around as they rise, in the same axes.</param>
    /// <param name="Reach">How far they swing. Their own size comes on top.</param>
    public sealed record Place(string Key, uint Id, string Source, P3Float From, P3Float Around, float Reach, float Rise, string[] Goods);

    public static readonly Place[] Places =
    [
        new("Cart", CartId, "BSC_SortChestRef", new(0, 0, 96), new(0, 0, 96), 36, 110, ["Sack", "Sword", "Ingot", "Potion", "Hide", "Shield"]),
        // Under the banner, whose foot hangs 203 high against the wall.
        new("BookReturn", BookReturnId, "BSC_Library_DropChest", new(0, -8, 88), new(0, -40, 92), 26, 80, ["Book07", "Scroll", "Book03", "Book05", "Book01", "Book06"]),
        // Out of the pages of an open book.
        new("CollectionHall", CollectionHallId, "BSC_HallRegisterRef", new(0, 0, 14), new(0, 0, 14), 28, 85, ["JewelBox", "SoulGem", "Jug", "Circlet", "Ingot", "Ruby"]),
        new("DeepArmory", DeepArmoryId, "BSC_ArmoryRegisterRef", new(0, 0, 14), new(0, 0, 14), 28, 85, ["Sword", "Circlet", "Shield", "Staff", "JewelBox", "SoulGem"]),
    ];

    static readonly FormKey Any = Game(0x014115), Weapon = Game(0x014116), Armour = Game(0x032876), Cloth = Game(0x0334A8), Bottle = Game(0x035227), Coins = Game(0x0334AA), Small = Game(0x035225),
        Book = Game(0x036C0F), Pages = Game(0x07EA3F);

    /// <summary>QSTYngolLightMotesSD, the small lights of the barrow of Yngol: soft, heard around the place only, and without the rumble of the spells.</summary>
    static readonly FormKey Chime = Game(0x1098A6);

    /// <summary>HealCircleFXS: a few golden sparks, the lightest of the healing spells, without a sound of its own.</summary>
    public static readonly FormKey Gleam = Game(0x10CDC9);

    /// <summary>The noise of each of the goods, as when the player takes one.</summary>
    static readonly Dictionary<string, FormKey> Noises = new()
    {
        ["Sack"] = Any, ["Sword"] = Weapon, ["Shield"] = Armour, ["Ingot"] = Coins, ["Hide"] = Cloth, ["Potion"] = Bottle, ["Staff"] = Weapon, ["Circlet"] = Small, ["Ruby"] = Small, ["SoulGem"] = Any,
        ["JewelBox"] = Coins, ["Jug"] = Bottle, ["Scroll"] = Pages, ["Book01"] = Book, ["Book03"] = Book, ["Book05"] = Pages, ["Book06"] = Pages, ["Book07"] = Book,
    };

    /// <summary>What the shows take from the game.</summary>
    public static IEnumerable<FormKey> Borrowed => Noises.Values.Append(Chime).Append(Gleam).Distinct();

    static FormKey Game(uint id) => new(ModKey.FromFileName("Skyrim.esm"), id);

    public static string ModelOf(string good) => $@"BSC\Show\{good}.nif";

    /// <summary>To call once everything that sorts is placed.</summary>
    /// <param name="models">The built models: their size goes into the records, and one that collides is refused.</param>
    /// <param name="places">All of them by default.</param>
    public static void Write(PluginBuilder plugin, Func<string, Mesh> models, IEnumerable<Place> places = null)
    {
        var bases = plugin.Written.Activators.Where(a => a.EditorID?.StartsWith(Piece) == true).ToDictionary(a => a.EditorID[Piece.Length..], a => a.FormKey);
        foreach (var place in places ?? Places)
        {
            var found = plugin.Written.EnumerateMajorRecords<ICellGetter>()
                .SelectMany(c => c.Persistent.Concat(c.Temporary).OfType<IPlacedObjectGetter>().Where(p => p.EditorID == place.Source).Select(p => (Cell: c, Source: p))).ToList();
            if (found.Count == 0)
            {
                Console.WriteLine($"NOTE no {place.Source}: nothing shows while that place sorts");
                continue;
            }
            var (room, source) = found.Single();
            var cell = plugin.OwnCell(room.EditorID);
            // A register leans on its lectern: only the way it faces counts.
            var turn = new P3Float(0, 0, source.Placement.Rotation.Z);
            P3Float At(P3Float local) => source.Placement.Position + Geometry.Rotated(local, turn);

            var goods = place.Goods.Select(good =>
            {
                if (!bases.TryGetValue(good, out var piece)) bases[good] = piece = BaseOf(plugin, good, models(ModelOf(good)));
                return plugin.Place(cell, $"ref:show:{place.Key}:{good}", piece, At(place.From), default, editorId: $"BSC_Show{place.Key}_{good}", persistent: true, disabled: true).FormKey;
            }).ToList();
            var marker = plugin.Place(cell, plugin.Fixed("show:" + place.Key, place.Id), PluginBuilder.Heading, At(place.Around), default, editorId: "BSC_Show" + place.Key, persistent: true);
            marker.VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Goods", goods), Scripts.Of("Noises", place.Goods.Select(g => Noises[g])), Scripts.Of("Chime", Chime), Scripts.Of("Gleam", Gleam),
                Scripts.Of("Source", source.FormKey), Scripts.Of("Reach", place.Reach), Scripts.Of("Rise", place.Rise));
        }
    }

    static FormKey BaseOf(PluginBuilder plugin, string good, Mesh model)
    {
        if (model.Collision.Count > 0) throw new InvalidOperationException($"{ModelOf(good)} collides: it would push the player, and could be pointed at");
        var (low, high) = Solid.Bounds(model.Body);
        return plugin.Add(new Activator(plugin.Key("acti:show:" + good), SkyrimRelease.SkyrimSE)
        {
            EditorID = Piece + good, Model = new() { File = ModelOf(good) },
            ObjectBounds = PluginBuilder.Bounds(Down(low.X), Down(low.Y), Down(low.Z), Up(high.X), Up(high.Y), Up(high.Z)),
            MajorFlags = Activator.MajorFlag.HiddenFromLocalMap | Activator.MajorFlag.IgnoreObjectInteraction,
        }).FormKey;

        static short Down(float value) => (short)MathF.Floor(value);
        static short Up(float value) => (short)MathF.Ceiling(value);
    }
}
