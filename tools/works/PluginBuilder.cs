using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleWorks;

/// <summary>Collision layer of a box without a model: what meets it. What the player clicks is never such a box, but a <see cref="PluginBuilder.ClickTrigger"/>.</summary>
enum BoxLayer : uint
{
    /// <summary>L_TRIGGER: the player (L_CHARCONTROLLER) walks into it, the crosshair goes through it.</summary>
    Enter = 12,

    /// <summary>L_NAVCUT: the way of the people of the castle, not the player.</summary>
    Path = 49,

    /// <summary>L_INVISIBLE_WALL: people, the player and what they throw. The camera and the light go through it.</summary>
    Wall = 27,
}

/// <summary>Creates the records of the works in the main plugin. Knows nothing of what is for sale.</summary>
sealed class PluginBuilder
{
    public const uint PersistentFlag = 0x400;
    public const uint DisabledFlag = 0x800;

    public static readonly FormKey Marker = FormKey.Factory("00003B:Skyrim.esm");

    /// <summary>WeaponRackCOAMidACTIVATORPlayerHouse, the click target of the plaques of the player homes: an invisible model with a fixed
    /// L_STATIC collision of 29 x 16 x 40 that the crosshair meets, its origin on its back face, its local +Y out of the wall.</summary>
    public static readonly FormKey ClickTrigger = FormKey.Factory("0E49CB:Skyrim.esm");

    /// <summary>XMarkerHeading: a place and a heading, that only the Creation Kit shows.</summary>
    public static readonly FormKey Heading = FormKey.Factory("000034:Skyrim.esm");

    /// <summary>Base of the boxes that keep people away.</summary>
    static readonly FormKey CollisionMarker = FormKey.Factory("000021:Skyrim.esm");

    /// <summary>Colour of the boxes in the Creation Kit, the one of the base game.</summary>
    static readonly System.Drawing.Color BoxColor = System.Drawing.Color.FromArgb(0, 204, 76, 51);

    readonly SkyrimMod mod;
    readonly FormKeyStore keys;
    readonly ILinkCache<ISkyrimMod, ISkyrimModGetter> masters;
    readonly Dictionary<FormKey, Cell> cells;
    readonly FormKey allFree;
    readonly FormKey tooPoor;
    readonly Dictionary<FormKey, int> hidden;
    readonly Dictionary<string, FormKey> owned;
    readonly Dictionary<string, FormKey> statics;
    readonly Dictionary<string, string> named;
    readonly HashSet<FormKey> taken;
    readonly Lazy<Exterior> outside;
    readonly Ways ways;
    readonly Lazy<Sizes> sizes;

    /// <param name="zones">Tell what stands outside from what is seen from afar. The ones of <c>zones.json</c> by default.</param>
    /// <param name="solids">The room that the pieces of the themes take. The ones of <c>solids.json</c> by default.</param>
    /// <param name="sizes">The bounds of the models that no record gives. The ones of <c>sizes.json</c> by default.</param>
    public PluginBuilder(SkyrimMod mod, FormKeyStore keys, ILinkCache<ISkyrimMod, ISkyrimModGetter> masters, Zones zones = null, Solids solids = null, Sizes sizes = null) : this(mod, keys, masters, true, zones, solids, sizes) { }

    /// <summary>The builder of a patch: it sells nothing, so it has none of the records that the prices of the main plugin need.</summary>
    /// <param name="masters">The main plugin is one of them.</param>
    public static PluginBuilder OfPatch(SkyrimMod patch, FormKeyStore keys, ILinkCache<ISkyrimMod, ISkyrimModGetter> masters) => new(patch, keys, masters, false, null, null, null);

    PluginBuilder(SkyrimMod mod, FormKeyStore keys, ILinkCache<ISkyrimMod, ISkyrimModGetter> masters, bool sells, Zones zones, Solids solids, Sizes sizes)
    {
        this.mod = mod;
        this.keys = keys;
        this.masters = masters;
        cells = mod.EnumerateMajorRecords<ICell>().ToDictionary(c => c.FormKey, c => (Cell)c);
        taken = cells.Values.SelectMany(c => c.Persistent.Concat(c.Temporary)).Select(p => p.FormKey).Where(k => k.ModKey != mod.ModKey).ToHashSet();
        hidden = new();
        owned = new();
        statics = new(StringComparer.OrdinalIgnoreCase);
        named = new(StringComparer.OrdinalIgnoreCase);
        this.sizes = new(() => sizes ?? Sizes.Read());
        outside = new(() => new Exterior(zones ?? Layout.Zones(), RecordOf));
        ways = new(masters, RecordOf, solids == null ? null : () => solids);
        if (!sells) return;
        allFree = Global("glob:AllFree", "BSC_AllFree");
        tooPoor = Message("BSC_TooPoor", "I need %.0f gold.");
    }

    /// <summary>A record of the masters, or a static of this plugin, movable or not, even one written after the link caches were made.</summary>
    public IMajorRecordGetter RecordOf(FormKey key) => masters.TryResolve<ISkyrimMajorRecordGetter>(key, out var known) ? known : mod.Statics.TryGetValue(key) ?? (IMajorRecordGetter)mod.MoveableStatics.TryGetValue(key);

    /// Same plugin, same cells and same purchases: only the FormIDs come from another scope.
    PluginBuilder(PluginBuilder main, FormKeyStore scope)
    {
        (mod, masters, cells, taken, hidden, owned, statics, named, outside, ways, sizes, allFree, tooPoor) =
            (main.mod, main.masters, main.cells, main.taken, main.hidden, main.owned, main.statics, main.named, main.outside, main.ways, main.sizes, main.allFree, main.tooPoor);
        keys = scope;
    }

    /// <summary>The builder of a decoration theme: every record it makes gets its FormID in the block of the theme, under the prefix
    /// <c>theme:&lt;Key&gt;:</c> (<see cref="FormKeyStore.For"/>). Everything else is shared with this builder.</summary>
    public PluginBuilder For(string theme, int number) => new(this, keys.For(theme, number));

    /// <summary>Theme of this builder's scope, or null for the main one.</summary>
    public string Theme => keys.Theme;

    public FormKey AllFree => allFree;

    public ModKey ModKey => mod.ModKey;

    /// <summary>Every record written so far.</summary>
    public IEnumerable<IMajorRecordGetter> Records => mod.EnumerateMajorRecords();

    /// <summary>The plugin as written so far.</summary>
    public ISkyrimModGetter Written => mod;

    /// <summary>A record of the masters, null when there is none.</summary>
    public IMajorRecordGetter OfMasters(FormKey key) => masters.TryResolve<IMajorRecordGetter>(key, out var record) ? record : null;

    /// <summary>A cell that the plugin holds, or the persistent cell of the world under the name of <see cref="Exterior.World"/>.</summary>
    public Cell OwnCell(string editorId) => editorId == Exterior.World ? CellOf(Exterior.PersistentCell) : cells.Values.Single(c => c.EditorID == editorId);

    /// <summary>True when the plugin holds a cell of that EditorID: its own, or its version of one of the castle.</summary>
    public bool Holds(string editorId) => cells.Values.Any(c => c.EditorID == editorId);

    /// <summary>New room, lit and heard like another one of this mod.</summary>
    public Cell AddCell(string name, string editorId, string title, Cell like)
    {
        var bare = like.DeepCopy(new Cell.TranslationMask(true) { Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false });
        var cell = (Cell)bare.Duplicate(keys["cell:" + name]);
        cell.EditorID = editorId;
        cell.Name = title;

        int block = (int)(cell.FormKey.ID % 10), subBlock = (int)(cell.FormKey.ID / 10 % 10);
        var home = mod.Cells.Records.FirstOrDefault(b => b.BlockNumber == block);
        if (home == null) mod.Cells.Records.Add(home = new CellBlock { BlockNumber = block, GroupType = GroupTypeEnum.InteriorCellBlock });
        var sub = home.SubBlocks.FirstOrDefault(b => b.BlockNumber == subBlock);
        if (sub == null) home.SubBlocks.Add(sub = new CellSubBlock { BlockNumber = subBlock, GroupType = GroupTypeEnum.InteriorCellSubBlock });
        sub.Cells.Add(cell);
        return cells[cell.FormKey] = cell;
    }

    /// <summary>Cell of the castle or of the world, copied into the plugin the first time something is added to it.</summary>
    public Cell CellOf(FormKey key)
    {
        if (cells.TryGetValue(key, out var known)) return known;
        var cell = (Cell)masters.ResolveContext<ICell, ICellGetter>(key).GetOrAddAsOverride(mod);
        if (cell.NavigationMeshes.Count > 0 || cell.Landscape != null || cell.Persistent.Count + cell.Temporary.Count > 0)
            throw new InvalidOperationException($"the override of {cell} carries more than the cell itself");
        return cells[key] = cell;
    }

    public FormKey Key(string name) => keys[name];

    /// <inheritdoc cref="FormKeyStore.Find"/>
    public FormKey? Known(string fullName) => keys.Find(fullName);

    /// <inheritdoc cref="FormKeyStore.Fixed"/>
    public FormKey Fixed(string name, uint id) => keys.Fixed(name, id);

    /// <summary>Record of the masters.</summary>
    public T Find<T>(FormKey key) where T : class, IMajorRecordQueryableGetter => masters.Resolve<T>(key);

    /// <inheritdoc cref="Find{T}(FormKey)"/>
    public T Find<T>(string editorId) where T : class, IMajorRecordQueryableGetter =>
        masters.TryResolve<T>(editorId, out var record) ? record : throw new InvalidOperationException($"no {typeof(T).Name} named {editorId} in the masters");

    /// <summary>Record that is not placed anywhere: item, package, quest...</summary>
    public T Add<T>(T record) where T : class, ISkyrimMajorRecordInternal
    {
        mod.GetTopLevelGroup<T>().Add(record);
        return record;
    }

    public FormKey Global(string name, string editorId, short value = 0) => Global(keys[name], editorId, value);

    /// <param name="key">A FormID already asked for: one that a script looks up (<see cref="Fixed"/>).</param>
    public FormKey Global(FormKey key, string editorId, short value = 0)
    {
        var global = new GlobalShort(key, SkyrimRelease.SkyrimSE) { EditorID = editorId, Data = value };
        mod.Globals.Add(global);
        return global.FormKey;
    }

    /// <summary>A list that a script reads: what may grow from one version to the next goes into one, never into an array property, which a
    /// save keeps as it was.</summary>
    public FormKey FormList(string name, string editorId, IEnumerable<FormKey> items) => FormList(keys["flst:" + name], editorId, items);

    /// <inheritdoc cref="FormList(string, string, IEnumerable{FormKey})"/>
    /// <param name="key">A FormID already asked for: one that a script looks up (<see cref="FormKeyStore.Fixed"/>).</param>
    public FormKey FormList(FormKey key, string editorId, IEnumerable<FormKey> items)
    {
        var list = new FormList(key, SkyrimRelease.SkyrimSE) { EditorID = editorId };
        foreach (var item in items) list.Items.Add(item.ToLink<ISkyrimMajorRecordGetter>());
        mod.FormLists.Add(list);
        return list.FormKey;
    }

    public FormKey Message(string editorId, string text, string title = null, params string[] buttons) => Message(keys["msg:" + editorId], editorId, text, title, buttons);

    /// <param name="key">A FormID already asked for: one that a script looks up (<see cref="Fixed"/>).</param>
    public FormKey Message(FormKey key, string editorId, string text, string title = null, params string[] buttons)
    {
        if (buttons.Length > 10) throw new InvalidOperationException($"{editorId}: a message box holds 10 buttons at most");
        var message = new Message(key, SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId, Description = text, Name = title, INAM = new byte[4],
        };
        if (buttons.Length == 0) message.DisplayTime = 2;
        else message.Flags |= Mutagen.Bethesda.Skyrim.Message.Flag.MessageBox;
        foreach (var button in buttons) message.MenuButtons.Add(new MessageButton { Text = button });
        mod.Messages.Add(message);
        return message.FormKey;
    }

    /// <summary>Shows a button of a message only while the conditions hold. The others keep their number: the game counts the hidden ones too.</summary>
    public void OnlyWhen(FormKey message, int button, params Condition[] conditions) => mod.Messages[message].MenuButtons[button].Conditions.AddRange(conditions);

    /// <summary>A message of this run, to complete it.</summary>
    public Message MessageOf(FormKey key) => mod.Messages[key];

    /// <summary>Message whose text names an alias of a quest.</summary>
    public FormKey MessageAbout(FormKey quest, string alias, string editorId, string text, string title = null, params string[] buttons) =>
        MessageAbout(keys["msg:" + editorId], quest, alias, editorId, text, title, buttons);

    /// <inheritdoc cref="MessageAbout(FormKey, string, string, string, string, string[])"/>
    /// <param name="key">A FormID already asked for: one that a script looks up (<see cref="Fixed"/>).</param>
    public FormKey MessageAbout(FormKey key, FormKey quest, string alias, string editorId, string text, string title = null, params string[] buttons)
    {
        if (!text.Contains($"<Alias={alias}>")) throw new InvalidOperationException($"{editorId} does not name {alias}");
        Message(key, editorId, text, title, buttons);
        mod.Messages[key].Quest.SetTo(quest);
        return key;
    }

    public FormKey Activator(string name, string editorId, string title, string verb, string mesh, ObjectBounds bounds)
    {
        return Activator(name, editorId, title, verb, new Model { File = mesh }, bounds);
    }

    /// <summary>Activator that looks like another object.</summary>
    public FormKey Activator(string name, string editorId, string title, string verb, FormKey like) =>
        Activator(name, editorId, title, verb, ModelOf(like), Find<IObjectBoundedGetter>(like).ObjectBounds.DeepCopy());

    /// <summary>Activator without a model, written like the boxes of the base game, placed with <see cref="PlaceBox"/>: a volume to walk into.
    /// What the player points at uses the model of <see cref="ClickTrigger"/> instead: the audit refuses a click box without a model.</summary>
    /// <param name="title">Null for a volume that nobody points at, with <paramref name="verb"/>.</param>
    /// <param name="size">Size of the boxes placed with it.</param>
    public FormKey BoxActivator(string name, string editorId, string title, string verb, P3Float size)
    {
        short x = Half(size.X), y = Half(size.Y), z = Half(size.Z);
        var key = Activator(name, editorId, title, verb, (Model)null, Bounds((short)-x, (short)-y, (short)-z, x, y, z));
        var box = mod.Activators[key];
        box.MarkerColor = BoxColor;
        box.Flags = 0;
        return key;

        static short Half(float extent) => (short)Math.Ceiling(extent / 2);
    }

    /// Without the list of its textures: its format is the one of the version that the record was saved with.
    Model ModelOf(FormKey key)
    {
        var model = Find<IModeledGetter>(key).Model.DeepCopy();
        model.Data = null;
        return model;
    }

    FormKey Activator(string name, string editorId, string title, string verb, Model model, ObjectBounds bounds) =>
        Add(new Activator(keys["acti:" + name], SkyrimRelease.SkyrimSE) { EditorID = editorId, Name = title, ActivateTextOverride = verb, Model = model, ObjectBounds = bounds }).FormKey;

    public static ObjectBounds Bounds(short x1, short y1, short z1, short x2, short y2, short z2) =>
        new() { First = new(x1, y1, z1), Second = new(x2, y2, z2) };

    /// <param name="persistent">Needed by what a script property or an enable parent points to, and by everything placed outside.</param>
    public PlacedObject Place(Cell cell, string name, FormKey piece, P3Float position, P3Float rotation, float scale = 1,
        string editorId = null, bool persistent = false, bool disabled = false) =>
        cell.FormKey == Exterior.PersistentCell && !persistent ? PlaceOutside(name, piece, position, rotation, scale, editorId, disabled)
            : Place(cell, keys[name], piece, position, rotation, scale, editorId, persistent, disabled);

    /// <summary>Outside, where the piece stands decides of its cell and of how far it is seen (<see cref="Exterior.KeepingOf"/>).</summary>
    PlacedObject PlaceOutside(string name, FormKey piece, P3Float position, P3Float rotation, float scale, string editorId, bool disabled)
    {
        var keeping = outside.Value.KeepingOf(piece, position, rotation, scale);
        var home = CellOf(keeping == Exterior.Keeping.Temporary ? Exterior.CastleCells[Exterior.GridOf(position)] : Exterior.PersistentCell);
        var placed = Place(home, keys[name], piece, position, rotation, scale, editorId, keeping != Exterior.Keeping.Temporary, disabled);
        if (keeping == Exterior.Keeping.Far) placed.MajorRecordFlagsRaw |= Exterior.FullLod;
        ways.AddOutside(this, name, placed);
        return placed;
    }

    /// <summary>A copy of something the castle placed outside, on the very same spot, in the same kind of cell and seen from as far. Nothing walks around
    /// it: the navigation meshes were made for the original.</summary>
    /// <param name="piece">Its base: the one of the original, or the same with other textures.</param>
    /// <param name="persistent">Persistent even if the original is not.</param>
    public PlacedObject PlaceTwin(string name, FormKey piece, IPlacedObjectGetter original, bool persistent)
    {
        const int Kept = (int)PersistentFlag | Exterior.FullLod | Exterior.VisibleWhenDistant;
        var at = original.Placement;
        persistent |= (original.MajorRecordFlagsRaw & (int)PersistentFlag) != 0 || !Exterior.CastleCells.ContainsKey(Exterior.GridOf(at.Position));
        var twin = Place(CellOf(persistent ? Exterior.PersistentCell : Exterior.CastleCells[Exterior.GridOf(at.Position)]), keys[name], piece, at.Position, at.Rotation, original.Scale ?? 1, persistent: persistent);
        twin.MajorRecordFlagsRaw |= original.MajorRecordFlagsRaw & Kept;
        return twin;
    }

    /// <summary>A piece of a theme that people walk around while it shows, when it stands on a floor of the castle (<see cref="Ways"/>). Those
    /// placed outside are known already.</summary>
    public void Bypass(Cell room, string name, PlacedObject piece)
    {
        if (room.FormKey != Exterior.PersistentCell && room.FormKey.ModKey != mod.ModKey) ways.Add(this, name, room, piece);
    }

    /// <summary>To call once everything is placed and follows its marker (<see cref="Ways.Cut"/>).</summary>
    public (int Inside, int Outside) CutWays() => ways.Cut();

    /// <inheritdoc cref="Ways.Unmeasured"/>
    public IReadOnlyCollection<string> Unmeasured => ways.Unmeasured;

    /// <param name="key">A FormID already asked for: one that a script looks up (<see cref="FormKeyStore.Fixed"/>).</param>
    public PlacedObject Place(Cell cell, FormKey key, FormKey piece, P3Float position, P3Float rotation, float scale = 1,
        string editorId = null, bool persistent = false, bool disabled = false)
    {
        if (cell.FormKey == Exterior.PersistentCell && !persistent) throw new InvalidOperationException($"{key}: only persistent references live in the persistent cell of the world");
        var placed = new PlacedObject(key, SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId, Placement = new Placement { Position = position, Rotation = rotation },
        };
        placed.Base.SetTo(piece);
        if (scale != 1) placed.Scale = scale;
        if (disabled) placed.MajorRecordFlagsRaw |= (int)DisabledFlag;
        if (persistent) placed.MajorRecordFlagsRaw |= (int)PersistentFlag;
        (persistent ? cell.Persistent : cell.Temporary).Add(placed);
        return placed;
    }

    /// <param name="origin">Where the room of the layout stands in the cell.</param>
    /// <param name="piece">Takes the place of the object of the layout, to give it a use.</param>
    public PlacedObject Place(Cell cell, string room, Layout.Piece layout, P3Float origin, FormKey? piece = null, bool persistent = false)
    {
        var placed = Place(cell, $"{room}:{layout.Key}", piece ?? BaseOf(layout), origin + layout.Position, layout.Rotation, layout.Scale, persistent: persistent);
        placed.Radius = layout.Radius;
        if (layout.Fade is { } fade) placed.LightData = new LightData { FadeOffset = fade };
        return placed;
    }

    /// <summary>Object of the masters, or a mesh that none of them uses as mere scenery. A mesh becomes one static per scope: a theme never
    /// leans on a record of another one, so each can change alone. It gets the bounds of its mesh (<see cref="Sizes"/>). One that moves becomes a movable
    /// static, beside the static that other pieces may use.</summary>
    public FormKey BaseOf(Layout.Piece piece)
    {
        if (!IsMesh(piece.Base)) return piece.Object;
        string scoped = $"{keys.Prefix}{(piece.Moves ? "mstt" : "stat")}:{piece.Base}";
        if (statics.TryGetValue(scoped, out var known)) return known;
        string kind = piece.Moves ? "mstt:" : "stat:";
        string name = keys.Spelling(kind + NameOf(piece.Base, scoped[..^piece.Base.Length]))[kind.Length..];
        string owner = keys.Theme is { } theme ? theme + "_" : "";
        var model = new Model { File = piece.Base };
        var bounds = sizes.Value.Of(piece.Base) ?? new();
        return statics[scoped] = piece.Moves
            ? Add(new MoveableStatic(Key(kind + name), SkyrimRelease.SkyrimSE) { EditorID = $"BSC_Moving_{owner}{name}", Model = model, ObjectBounds = bounds, Flags = MoveableStatic.Flag.OnLocalMap }).FormKey
            : Add(new Static(Key(kind + name), SkyrimRelease.SkyrimSE) { EditorID = $"BSC_Static_{owner}{name}", Model = model, ObjectBounds = bounds }).FormKey;
    }

    /// <summary>The file name of the model, or, when another model of the scope already bears it, that name behind as many of its folders
    /// as it takes to be alone: <c>armor\ebony\m\helmetgnd.nif</c> becomes <c>m_helmetgnd</c> once <c>armor\iron\male\helmetgnd.nif</c> has the plain name.</summary>
    string NameOf(string model, string scope)
    {
        string[] parts = Path.ChangeExtension(model, null).Split('\\', '/');
        for (int length = 1; length <= parts.Length; length++)
        {
            string name = string.Join("_", parts[^length..]);
            if (named.TryAdd(scope + name, model) || string.Equals(named[scope + name], model, StringComparison.OrdinalIgnoreCase)) return name;
        }
        throw new InvalidOperationException($"no name is left for the static of {model}");
    }

    /// <summary>True for the path of a model rather than a FormKey.</summary>
    public static bool IsMesh(string piece) => piece.EndsWith(".nif", StringComparison.OrdinalIgnoreCase);

    /// <summary>Two doors that lead to one another, each with the point where the player arrives in front of it.</summary>
    public static void Connect(PlacedObject one, (P3Float At, float Turn) inFrontOfOne, PlacedObject other, (P3Float At, float Turn) inFrontOfOther)
    {
        one.TeleportDestination = Towards(other, inFrontOfOther);
        other.TeleportDestination = Towards(one, inFrontOfOne);

        static TeleportDestination Towards(PlacedObject door, (P3Float At, float Turn) arrival)
        {
            var destination = new TeleportDestination { Position = arrival.At, Rotation = new(0, 0, arrival.Turn) };
            destination.Door.SetTo(door);
            return destination;
        }
    }

    /// <summary>Invisible reference that only carries a script or an enable state. They stand in rows, west of the rooms.</summary>
    public PlacedObject PlaceHidden(Cell cell, P3Float origin, string name, string editorId, bool disabled = false) =>
        PlaceHidden(cell, origin, keys[name], editorId, disabled);

    /// <inheritdoc cref="PlaceHidden(Cell, P3Float, string, string, bool)"/>
    /// <param name="key">A FormID already asked for: one that a script looks up (<see cref="FormKeyStore.Fixed"/>).</param>
    public PlacedObject PlaceHidden(Cell cell, P3Float origin, FormKey key, string editorId, bool disabled = false)
    {
        int index = hidden[cell.FormKey] = hidden.GetValueOrDefault(cell.FormKey, -1) + 1;
        var at = origin + new P3Float(-2400 - 64 * (index % 8), 64 * (index / 8), 0);
        return Place(cell, key, Marker, at, default, 1, editorId, true, disabled);
    }

    /// <summary>Someone new, hidden until a script shows them.</summary>
    /// <param name="disabled">False for who is there from the start: a mannequin.</param>
    public PlacedNpc PlacePerson(Cell cell, string name, string editorId, FormKey npc, P3Float at, float turn, bool disabled = true)
    {
        var person = new PlacedNpc(keys[name], SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId, Placement = new Placement { Position = at, Rotation = new(0, 0, turn) }, MajorRecordFlagsRaw = (int)(disabled ? PersistentFlag | DisabledFlag : PersistentFlag),
        };
        person.Base.SetTo(npc);
        cell.Persistent.Add(person);
        return person;
    }

    /// <summary>Keeps people from walking somewhere, not the player.</summary>
    /// <param name="at">Middle of the box.</param>
    public PlacedObject Block(Cell cell, string name, P3Float at, P3Float size, float turn = 0) =>
        PlaceBox(cell, name, CollisionMarker, at, size, turn, BoxLayer.Path);

    /// <summary>Stops people and the player where nothing shows it: along a drop. The base game has such boxes.</summary>
    /// <param name="at">Middle of the box.</param>
    public PlacedObject Wall(Cell cell, string name, P3Float at, P3Float size) =>
        PlaceBox(cell, name, CollisionMarker, at, size, 0, BoxLayer.Wall);

    /// <summary>Box without a model: what the player walks into, or what stops someone.</summary>
    /// <param name="at">Middle of the box.</param>
    /// <param name="size">Whole size: the file keeps half of it.</param>
    public PlacedObject PlaceBox(Cell cell, string name, FormKey piece, P3Float at, P3Float size, float turn, BoxLayer layer, bool persistent = false)
    {
        var box = Place(cell, name, piece, at, new(0, 0, turn), persistent: persistent);
        // Unknown: 0.15 on every box of the base game.
        box.Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = size, Color = BoxColor, Unknown = .15f };
        box.CollisionLayer = (uint)layer;
        return box;
    }

    /// <summary>A persistent reference that an earlier version placed elsewhere: a save keeps it where it first met it. A marker linked to it
    /// keeps the placement of this version, and BSC_Fixture brings it back there when it loads.</summary>
    /// <param name="name">Name of the marker in tools/works/formkeys.json.</param>
    public PlacedObject Fix(Cell cell, PlacedObject placed, string name)
    {
        placed.VirtualMachineAdapter ??= Scripts.Empty();
        return Fix(cell, placed.Placement, placed.LinkedReferences, placed.VirtualMachineAdapter, "BSC_Fixture", name);
    }

    /// <summary>The same for someone who never walks: a mannequin.</summary>
    public PlacedObject Fix(Cell cell, PlacedNpc placed, string name)
    {
        placed.VirtualMachineAdapter ??= Scripts.Empty();
        return Fix(cell, placed.Placement, placed.LinkedReferences, placed.VirtualMachineAdapter, "BSC_FixtureBody", name);
    }

    PlacedObject Fix(Cell cell, Placement at, IList<LinkedReferences> links, VirtualMachineAdapter scripts, string script, string name)
    {
        var spot = Place(cell, name, Heading, at.Position, at.Rotation, persistent: true);
        var link = new LinkedReferences();
        link.Reference.SetTo(spot);
        links.Add(link);
        scripts.Scripts.Add(Scripts.Entry(script));
        return spot;
    }

    /// <summary>True when the plugin or the works already decide of this reference of the castle.</summary>
    public bool IsTaken(FormKey reference) => taken.Contains(reference);

    /// <summary>Makes a reference of the castle follow a marker of the works. Nothing else of it may change: replaying the works,
    /// or removing the plugin, gives it back as its author placed it.</summary>
    public IPlaced Borrow(FormKey reference, FormKey parent, bool opposite = false)
    {
        var context = Take(reference);
        CellOf(((ICellGetter)context.Parent.Record).FormKey);
        var placed = context.GetOrAddAsOverride(mod);
        placed.EnableParent = Follow(parent, opposite);
        return placed;
    }

    /// <summary>Someone of the castle that scripts show, hide and send around, which only works on a persistent reference.</summary>
    /// <param name="parent">Marker to follow. Without one, they start hidden and a script decides.</param>
    /// <param name="stand">Where they stand from now on, when it is not where the castle puts them.</param>
    public PlacedNpc Promote(FormKey person, string name, FormKey? parent = null, P3Float? stand = null)
    {
        var context = Take(person);
        var cell = (ICellGetter)context.Parent.Record;
        // Outside, persistent references live in the persistent cell of the world.
        var home = CellOf(cell.Flags.HasFlag(Cell.Flag.IsInteriorCell) ? cell.FormKey : WorldOf(context).TopCell.FormKey);
        var placed = (PlacedNpc)context.Record.DeepCopy();
        placed.EditorID = (stand == null ? CastleReferences.Person : CastleReferences.Posted) + name;
        if (stand is { } at) placed.Placement = new Placement { Position = at, Rotation = placed.Placement?.Rotation ?? default };
        placed.MajorRecordFlagsRaw |= (int)(parent == null ? PersistentFlag | DisabledFlag : PersistentFlag);
        placed.EnableParent = parent is { } marker ? Follow(marker) : null;
        home.Persistent.Add(placed);
        return placed;
    }

    /// <summary>Keeps a bed of the castle for the people of a faction.</summary>
    public void Reserve(FormKey bed, string name, FormKey faction) => Change(bed, CastleReferences.Bed + name).Owner.SetTo(faction);

    /// <summary>Puts a marker of the castle somewhere else in its cell.</summary>
    public void Move(FormKey reference, string name, P3Float position, P3Float rotation) =>
        Change(reference, CastleReferences.Moved + name).Placement = new Placement { Position = position, Rotation = rotation };

    /// <summary>Adds a condition to what the people of the castle do: they no longer walk into a room that is not built.</summary>
    public void Restrict(FormKey package, Condition condition) =>
        masters.ResolveContext<IPackage, IPackageGetter>(package).GetOrAddAsOverride(mod).Conditions.Add(condition);

    /// <summary>Someone of this plugin does this and nothing else, whatever they did before.</summary>
    public void Occupy(FormKey npc, Package package)
    {
        var who = mod.Npcs[npc];
        who.Packages.Clear();
        who.Packages.Add(package.ToLink<IPackageGetter>());
    }

    PlacedObject Change(FormKey reference, string editorId)
    {
        var context = Take(reference);
        CellOf(((ICellGetter)context.Parent.Record).FormKey);
        var placed = (PlacedObject)context.GetOrAddAsOverride(mod);
        placed.EditorID = editorId;
        return placed;
    }

    IModContext<ISkyrimMod, ISkyrimModGetter, IPlaced, IPlacedGetter> Take(FormKey reference)
    {
        if (!taken.Add(reference)) throw new InvalidOperationException($"the plugin already decides of {reference}");
        return masters.ResolveContext<IPlaced, IPlacedGetter>(reference);
    }

    IWorldspaceGetter WorldOf(IModContext context)
    {
        for (var up = context.Parent; up != null; up = up.Parent)
            if (up.Record is IWorldspaceGetter world) return masters.ResolveAll<IWorldspaceGetter>(world.FormKey).First(w => w.TopCell != null);
        throw new InvalidOperationException($"{context.Record} is in no world");
    }

    /// <param name="opposite">Shown while the parent is not.</param>
    public static EnableParent Follow(FormKey parent, bool opposite = false)
    {
        var link = new EnableParent
        {
            Flags = opposite ? EnableParent.Flag.SetEnableStateToOppositeOfParent : 0, Unknown = new byte[3],
        };
        link.Reference.SetTo(parent);
        return link;
    }

    /// <summary>Properties of BSC_Purchase for something with a price.</summary>
    public ScriptProperty[] Priced(string key, string title, int price, string text, params string[] buttons) => new[]
    {
        Scripts.Of("Title", title),
        Scripts.Of("Price", price),
        Scripts.Of("Owned", owned[key] = Global("glob:" + key, "BSC_Owns" + key)),
        Scripts.Of("AllFree", allFree),
        Scripts.Of("Offer", Message("BSC_Offer" + key, text + "\n\nPrice: %.0f gold.", title, buttons)),
        Scripts.Of("TooPoorMessage", tooPoor),
    };

    /// <summary>Holds once this purchase is paid for, or as long as it is not.</summary>
    public Condition WhenOwned(string key, bool isOwned = true) => PackageCondition.GlobalIs(owned[key], isOwned ? 1 : 0);
}
