using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Skyrim.Assets;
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
        new("CollectionHall", CollectionHallId, "BSC_HallRegisterRef", new(0, 0, 14), new(0, 0, 14), 36, 90, ["JewelBox", "SoulGem", "Jug", "Circlet", "Ingot", "Ruby"]),
        new("DeepArmory", DeepArmoryId, "BSC_ArmoryRegisterRef", new(0, 0, 14), new(0, 0, 14), 36, 90, ["Sword", "Circlet", "Shield", "Staff", "JewelBox", "SoulGem"]),
    ];

    static readonly FormKey Any = Game(0x014115), Weapon = Game(0x014116), Armour = Game(0x032876), Cloth = Game(0x0334A8), Bottle = Game(0x035227), Coins = Game(0x0334AA), Small = Game(0x035225),
        Book = Game(0x036C0F), Pages = Game(0x07EA3F);

    /// <summary>From the number of a place to the number of the sound that ends its show, which the script looks up.</summary>
    public const uint ToClosing = 0x10;

    /// <summary>What closes once everything is put away. The files are those of the game; its own descriptors slam a crate ten decibels above the goods, and play the book in the head of
    /// the player rather than on the desk.</summary>
    /// <param name="Like">Descriptor of the game it is copied from.</param>
    /// <param name="Files">In <c>Data\Sound\FX</c>: the game picks one.</param>
    /// <param name="Quieter">Decibels taken off the files. Both come out about as loud as the loudest of the goods.</param>
    sealed record Closing(string Key, FormKey Like, string[] Files, float Quieter);

    static readonly Closing Lid = new("Lid", Game(0x03C876), [@"DRSc\Crate\Close\DRSc_Crate_Close_01.wav", @"DRSc\Crate\Close\DRSc_Crate_Close_02.wav"], 12);
    static readonly Closing Cover = new("Cover", Game(0x07EA3B), [@"ITM\Book\Close\ITM_Book_Close_01.wav", @"ITM\Book\Close\ITM_Book_Close_02.wav"], 0);

    /// <summary>SOMMono01400_verb: heard from where it is, up to twenty steps away, with the echo of the room.</summary>
    public static readonly FormKey Around = Game(0x0D78B4);

    static Closing Ends(Place place) => place.Id == CartId ? Lid : Cover;

    public static uint ClosingId(Place place) => place.Id + ToClosing;

    /// <summary>HealCircleFXS: a few golden sparks, the lightest of the healing spells, without a sound of its own.</summary>
    public static readonly FormKey Gleam = Game(0x10CDC9);

    /// <summary>The noise of each of the goods, as when the player takes one.</summary>
    static readonly Dictionary<string, FormKey> Noises = new()
    {
        ["Sack"] = Any, ["Sword"] = Weapon, ["Shield"] = Armour, ["Ingot"] = Coins, ["Hide"] = Cloth, ["Potion"] = Bottle, ["Staff"] = Weapon, ["Circlet"] = Small, ["Ruby"] = Small, ["SoulGem"] = Any,
        ["JewelBox"] = Coins, ["Jug"] = Bottle, ["Scroll"] = Pages, ["Book01"] = Book, ["Book03"] = Book, ["Book05"] = Pages, ["Book06"] = Pages, ["Book07"] = Book,
    };

    /// <summary>What the shows take from the game: the noises of the goods, and the descriptors that what closes is copied from.</summary>
    public static IEnumerable<FormKey> Taken => Noises.Values.Distinct();

    /// <inheritdoc cref="Taken"/>
    public static IEnumerable<FormKey> Copied => [Lid.Like, Cover.Like];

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
            marker.VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Goods", goods), Scripts.Of("Noises", place.Goods.Select(g => Noises[g])), Scripts.Of("Gleam", Gleam),
                Scripts.Of("Source", source.FormKey), Scripts.Of("Reach", place.Reach), Scripts.Of("Rise", place.Rise));
            plugin.Add(new SoundMarker(plugin.Fixed("show:closing:" + place.Key, ClosingId(place)), SkyrimRelease.SkyrimSE) { EditorID = $"BSC_Show{place.Key}_Closing", SoundDescriptor = new FormLinkNullable<ISoundDescriptorGetter>(HeardAs(plugin, Ends(place))) });
        }
    }

    static FormKey HeardAs(PluginBuilder plugin, Closing closing)
    {
        string name = "BSC_Closing" + closing.Key;
        if (plugin.Written.SoundDescriptors.FirstOrDefault(s => s.EditorID == name) is { } written) return written.FormKey;
        var sound = plugin.Find<ISoundDescriptorGetter>(closing.Like).Duplicate(plugin.Key("sndr:closing:" + closing.Key));
        sound.EditorID = name;
        sound.OutputModel.SetTo(Around);
        sound.StaticAttenuation = closing.Quieter;
        sound.SoundFiles.SetTo(closing.Files.Select(f => new AssetLink<SkyrimSoundAssetType>(@"Sound\FX\" + f)));
        return plugin.Add(sound).FormKey;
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
