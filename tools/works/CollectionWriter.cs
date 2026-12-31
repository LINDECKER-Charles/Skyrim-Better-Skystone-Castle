using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleWorks;

/// <summary>Writes a collection patch as a whole, from its layout and from what its mod holds: the chest and its register, a piece and a glass cast for each item, what they stand on.
/// The records are those of the patches made before it (docs/mods/collections.md), so the scripts and the audit see no difference.</summary>
static class CollectionWriter
{
    /// <summary>The chest of every patch: the scripts look it up by this number.</summary>
    public const uint ChestId = 0x800;

    /// That of our other plugins. The library writes 1.71 by default, which a game older than 1.6.1130 does not load.
    const float HeaderVersion = 1.7f;

    const string Chest = "BSC_CollectionChest";
    const float ChestScale = .8f;

    /// <param name="before">The game, the castle, then our main plugin.</param>
    /// <param name="keys">Those of the patch: <see cref="FormKeyStore.OfPatch"/>.</param>
    public static SkyrimMod Write(CollectionLayout layout, Collectibles mod, IReadOnlyList<ISkyrimModGetter> before, FormKeyStore keys)
    {
        Check(layout, mod);
        var patch = new SkyrimMod(ModKey.FromFileName(layout.Plugin), SkyrimRelease.SkyrimSE) { IsSmallMaster = true };
        patch.ModHeader.Stats.Version = HeaderVersion;
        patch.ModHeader.Author = "LINDECKER Charles";
        patch.ModHeader.Description = $"{layout.Title} on display in {layout.Where}. Requires Better Skystone Castle and the original mod.";
        var plugin = PluginBuilder.OfPatch(patch, keys, before.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>());
        new Room(layout, mod, plugin, plugin.CellOf(plugin.Find<ICellGetter>(layout.Room).FormKey)).Furnish();
        patch.ModHeader.Stats.NextFormID = keys.NextFormID;
        return patch;
    }

    /// The scripts go by the two lists: an item without a place would never leave the player, and one with two places would show once.
    static void Check(CollectionLayout layout, Collectibles mod)
    {
        var known = mod.Items.Select(i => i.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Refuse("does not know", layout.Pieces.Select(p => p.Item).Where(i => !known.Contains(i)));
        Refuse("has two places for", layout.Pieces.GroupBy(p => p.Item, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key));
        Refuse("has no place for", known.Except(layout.Pieces.Select(p => p.Item), StringComparer.OrdinalIgnoreCase));

        void Refuse(string what, IEnumerable<string> items)
        {
            if (items.ToList() is { Count: > 0 } wrong) throw new InvalidOperationException($"{layout.Patch} {what} {string.Join(", ", wrong)} of {mod.Plugin}");
        }
    }

    /// <summary>Where the origin of a piece goes for the middle of its foot to rest there, or the middle of its top to hang from there.</summary>
    public static P3Float Seat(CollectionLayout.Stand piece, Collectibles.Item item)
    {
        var middle = (item.Bottom + item.Top) / 2 * piece.Scale;
        var held = new P3Float(middle.X, middle.Y, (piece.Hangs ? item.Top.Z : item.Foot ?? item.Bottom.Z) * piece.Scale);
        return new P3Float(piece.At[0], piece.At[1], piece.At[2]) - Geometry.Rotated(held, new(0, 0, piece.Turn * Geometry.Degree));
    }

    sealed class Room(CollectionLayout layout, Collectibles mod, PluginBuilder plugin, Cell cell)
    {
        readonly string name = $"BSC_{layout.Tag}_";
        readonly Dictionary<string, FormKey> named = new();
        readonly ScriptProperty[] glazing = Glazing(plugin, layout.Room);

        /// The glass templates of a room other than the hall, given to its empty places: BSC_Glass copies only a loaded one, and those of the hall
        /// are not loaded there. None in the hall, where BSC_CollectionSpot takes its own.
        static ScriptProperty[] Glazing(PluginBuilder plugin, string room)
        {
            if (room == CollectionLayout.Hall) return [];
            var placed = plugin.Find<ICellGetter>(room).Persistent.OfType<IPlacedObjectGetter>().ToList();
            FormKey In(string template)
            {
                var shown = plugin.Find<IStaticGetter>(template).FormKey;
                return placed.SingleOrDefault(p => p.Base.FormKey == shown)?.FormKey ?? throw new InvalidOperationException($"{room} has no {template} of its own: its empty places would stay opaque");
            }
            return [Scripts.Of("PlainTemplate", In(Exhibits.PlainTemplate)), Scripts.Of("GlassTemplate", In(Exhibits.GlassTemplate))];
        }

        public void Furnish()
        {
            var chestAt = layout.From + new P3Float(layout.Chest.At[0], layout.Chest.At[1], layout.Chest.At[2]);
            var chest = plugin.Place(cell, plugin.Fixed("chest", ChestId), Named<IContainerGetter>(Chest), chestAt, new(0, 0, layout.Chest.Turn * Geometry.Degree), ChestScale, name + "Chest", persistent: true);

            var items = mod.Items.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);
            var hidden = new List<(FormKey Cast, string Shape)>();
            var pieces = layout.Pieces.Select(p => Show(p, items[p.Item], chest.FormKey, hidden)).ToList();
            chest.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionVault",
                Scripts.Of("Items", plugin.FormList("Items", name + "Items", layout.Pieces.Select(p => layout.Item(p, mod.Plugin)))), Scripts.Of("Pieces", plugin.FormList("Pieces", name + "Pieces", pieces)));

            var spot = Exhibits.ChestSpot(plugin, cell, DeepArmoryWriter.MarkerOf("chestspot", layout.Chest.Moved ? 2 : 1), name + "ChestSpot", chest);
            spot.Scale = ChestScale;
            if (hidden.Count > 0)
                Exhibits.Hide(plugin.Place(cell, Exhibits.HidingKey("hidden", hidden), PluginBuilder.Marker, chestAt, default, editorId: name + "HiddenShapes", persistent: true), spot, hidden);

            WriteRegister(chest.FormKey);
            foreach (var support in layout.Supports ?? []) WriteSupport(support);
        }

        void WriteRegister(FormKey vault)
        {
            var lectern = plugin.Place(cell, "stand", new Layout.Piece("lectern", null, layout.Lectern.At, [0, 0, layout.Lectern.Turn]), layout.From, Lectern.Model);
            var (position, rotation, scale) = Lectern.Book(lectern.Placement.Position, lectern.Placement.Rotation.Z, 1);
            var register = plugin.Place(cell, "register", Named<IActivatorGetter>(Exhibits.Register), position, rotation, scale, name + "Register", persistent: true);
            register.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionLedger", Scripts.Of("Vault", vault), Scripts.Of("Menu", Say("Menu")), Scripts.Of("StoredMessage", Say("Stored")),
                Scripts.Of("NothingToStoreMessage", Say("Nothing")), Scripts.Of("ReturnedMessage", Say("Returned")));
            if (layout.Lectern.Moved) plugin.Fix(cell, register, "fixture:register");
        }

        /// The pedestals follow the walls of the hall: see Supports.
        void WriteSupport(Layout.Piece support)
        {
            var placed = plugin.Place(cell, "support", support, layout.From);
            if (Pedestals.Contains(placed.Base.FormKey)) placed.EnableParent = PluginBuilder.Follow(FormKey.Factory(Supports.Marker));
        }

        /// <returns>The piece itself, hidden until the chest holds it.</returns>
        FormKey Show(CollectionLayout.Stand place, Collectibles.Item item, FormKey vault, List<(FormKey, string)> hidden)
        {
            string id = item.Id.ToUpperInvariant();
            var entry = layout.Item(place, mod.Plugin);
            var piece = Record($"piece:{id}", name + item.EditorId, item, "Take", Dressed(item));
            piece.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionPiece", Scripts.Of("Item", entry), Scripts.Of("Vault", vault), Scripts.Of("NotOwnedMessage", Say("NotOwned")));
            var cast = Record($"cast:{id}", name + item.EditorId + "Spot", item, "Place",
                place.Cast is { } plain ? Exhibits.Cast(plain.Mesh, plain.Shapes.Select(s => (s, (FormKey?)Named<ITextureSetGetter>(Exhibits.Stone))).ToList()) : Exhibits.Cast(item.Mesh, item.Shapes.Select(s => (s.Name, s.Kind == Collectibles.Kind.Wall ? (FormKey?)null : Named<ITextureSetGetter>(s.Goes ? Exhibits.Clear : Exhibits.Stone))).ToList()));
            cast.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionSpot", [Scripts.Of("Item", entry), Scripts.Of("Vault", vault), Scripts.Of("NotCarriedMessage", Say("NotCarried")), .. glazing]);
            if (place.Cast == null) hidden.AddRange((item.Hide ?? []).Select(shape => (cast.FormKey, shape)));

            var real = Exhibits.ShowPiece(plugin, cell, $"ref:{id}", piece.FormKey, layout.From + Seat(place, item), new(0, 0, place.Turn * Geometry.Degree), place.Scale);
            if (place.Moved) plugin.Fix(cell, real, $"fixture:{id}");
            Exhibits.ShowCast(plugin, cell, $"spot:{id}", cast.FormKey, real);
            return real.FormKey;
        }

        Activator Record(string key, string editorId, Collectibles.Item item, string verb, Model model) => plugin.Add(new Activator(plugin.Key("acti:" + key), SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId, Name = item.Name, ActivateTextOverride = verb, Model = model, ObjectBounds = Exhibits.Around(item.Bottom, item.Top),
        });

        /// <summary>The model of the item in the textures of the item: a hundred skulls are one model.</summary>
        static Model Dressed(Collectibles.Item item)
        {
            var model = new Model { File = item.Mesh };
            if (item.Skins != null) model.AlternateTextures = new(item.Skins.Select(s => Exhibits.Skin(s.Shape, s.Index, FormKey.Factory(s.Texture))));
            return model;
        }

        FormKey Say(string message) => Named<IMessageGetter>("BSC_Collection" + message);

        /// <summary>A record of the main plugin.</summary>
        FormKey Named<T>(string editorId) where T : class, IMajorRecordQueryableGetter, IMajorRecordGetter => named.TryGetValue(editorId, out var known) ? known : named[editorId] = plugin.Find<T>(editorId).FormKey;
    }

    static readonly FormKey[] Pedestals = [FormKey.Factory(Supports.Long), FormKey.Factory(Supports.Square)];
}
