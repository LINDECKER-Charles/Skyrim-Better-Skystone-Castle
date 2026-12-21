using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleWorks;

/// <summary>What a box without a model stops.</summary>
enum BoxLayer : uint
{
    /// <summary>Nothing: the player can point at it.</summary>
    Trigger = 15,

    /// <summary>The way of the people of the castle, not the player.</summary>
    Path = 49,
}

/// <summary>Creates the records of the works in the main plugin. Knows nothing of what is for sale.</summary>
sealed class PluginBuilder
{
    const uint PersistentFlag = 0x400;
    const uint DisabledFlag = 0x800;

    public static readonly FormKey Marker = FormKey.Factory("00003B:Skyrim.esm");
    static readonly FormKey Gold = FormKey.Factory("00000F:Skyrim.esm");

    readonly SkyrimMod mod;
    readonly FormKeyStore keys;
    readonly ILinkCache<ISkyrimMod, ISkyrimModGetter> masters;
    readonly Dictionary<FormKey, Cell> cells;
    readonly FormKey allFree;
    readonly FormKey tooPoor;
    readonly Dictionary<FormKey, int> hidden = new();
    readonly HashSet<FormKey> taken = new();

    public PluginBuilder(SkyrimMod mod, FormKeyStore keys, ILinkCache<ISkyrimMod, ISkyrimModGetter> masters)
    {
        this.mod = mod;
        this.keys = keys;
        this.masters = masters;
        cells = mod.EnumerateMajorRecords<ICell>().ToDictionary(c => c.FormKey, c => (Cell)c);
        allFree = Global("glob:AllFree", "BSC_AllFree");
        tooPoor = Message("BSC_TooPoor", "I need %.0f gold.");
    }

    public FormKey AllFree => allFree;

    public Cell OwnCell(string editorId) => cells.Values.Single(c => c.EditorID == editorId);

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

    public FormKey Global(string name, string editorId)
    {
        var global = new GlobalShort(keys[name], SkyrimRelease.SkyrimSE) { EditorID = editorId, Data = 0 };
        mod.Globals.Add(global);
        return global.FormKey;
    }

    public FormKey Message(string editorId, string text, string title = null, params string[] buttons)
    {
        if (buttons.Length > 10) throw new InvalidOperationException($"{editorId}: a message box holds 10 buttons at most");
        var message = new Message(keys["msg:" + editorId], SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId, Description = text, Name = title, INAM = new byte[4],
        };
        if (buttons.Length == 0) message.DisplayTime = 2;
        else message.Flags |= Mutagen.Bethesda.Skyrim.Message.Flag.MessageBox;
        foreach (var button in buttons) message.MenuButtons.Add(new MessageButton { Text = button });
        mod.Messages.Add(message);
        return message.FormKey;
    }

    public FormKey Activator(string name, string editorId, string title, string verb, string mesh, ObjectBounds bounds)
    {
        var activator = new Activator(keys["acti:" + name], SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId, Name = title, ActivateTextOverride = verb, Model = new Model { File = mesh }, ObjectBounds = bounds,
        };
        mod.Activators.Add(activator);
        return activator.FormKey;
    }

    public static ObjectBounds Bounds(short x1, short y1, short z1, short x2, short y2, short z2) =>
        new() { First = new(x1, y1, z1), Second = new(x2, y2, z2) };

    /// <param name="persistent">Needed by what a script property or an enable parent points to, and by everything placed outside.</param>
    public PlacedObject Place(Cell cell, string name, FormKey piece, P3Float position, P3Float rotation, float scale = 1,
        string editorId = null, bool persistent = false, bool disabled = false)
    {
        var placed = new PlacedObject(keys[name], SkyrimRelease.SkyrimSE)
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

    /// <summary>Invisible reference that only carries a script or an enable state. They stand in rows, west of the rooms.</summary>
    public PlacedObject PlaceHidden(Cell cell, P3Float origin, string name, string editorId, bool disabled = false)
    {
        int index = hidden[cell.FormKey] = hidden.GetValueOrDefault(cell.FormKey, -1) + 1;
        var at = origin + new P3Float(-2400 - 64 * (index % 8), 64 * (index / 8), 0);
        return Place(cell, name, Marker, at, default, 1, editorId, true, disabled);
    }

    /// <summary>Box without a model: what the player points at on a board, or what keeps people from walking somewhere.</summary>
    /// <param name="at">Middle of the box.</param>
    public PlacedObject PlaceBox(Cell cell, string name, FormKey piece, P3Float at, P3Float size, float turn, BoxLayer layer)
    {
        var box = Place(cell, name, piece, at, new(0, 0, turn));
        box.Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = size, Color = System.Drawing.Color.FromArgb(0, 204, 76, 51), Unknown = .25f };
        box.CollisionLayer = (uint)layer;
        return box;
    }

    /// <summary>True when the works already decide of this reference of the castle.</summary>
    public bool IsTaken(FormKey reference) => taken.Contains(reference);

    /// <summary>Makes a reference of the castle follow a marker of the works. Nothing else of it may change: replaying the works,
    /// or removing the plugin, gives it back as its author placed it.</summary>
    public IPlaced Borrow(FormKey reference, FormKey parent, bool opposite = false)
    {
        var context = Take(reference);
        CheckUnchanged(CellOf(((ICellGetter)context.Parent.Record).FormKey), reference);
        var placed = context.GetOrAddAsOverride(mod);
        placed.EnableParent = Follow(parent, opposite);
        return placed;
    }

    /// <summary>Someone of the castle that scripts show, hide and send around, which only works on a persistent reference.</summary>
    /// <param name="parent">Marker to follow. Without one, they start hidden and a script decides.</param>
    public PlacedNpc Promote(FormKey person, string name, FormKey? parent = null)
    {
        var context = Take(person);
        var cell = (ICellGetter)context.Parent.Record;
        // Outside, persistent references live in the persistent cell of the world.
        var home = CellOf(cell.Flags.HasFlag(Cell.Flag.IsInteriorCell) ? cell.FormKey : WorldOf(context).TopCell.FormKey);
        CheckUnchanged(home, person);
        var placed = (PlacedNpc)context.Record.DeepCopy();
        placed.EditorID = CastleReferences.Person + name;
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

    PlacedObject Change(FormKey reference, string editorId)
    {
        var context = Take(reference);
        CheckUnchanged(CellOf(((ICellGetter)context.Parent.Record).FormKey), reference);
        var placed = (PlacedObject)context.GetOrAddAsOverride(mod);
        placed.EditorID = editorId;
        return placed;
    }

    IModContext<ISkyrimMod, ISkyrimModGetter, IPlaced, IPlacedGetter> Take(FormKey reference)
    {
        if (!taken.Add(reference)) throw new InvalidOperationException($"the works already decide of {reference}");
        return masters.ResolveContext<IPlaced, IPlacedGetter>(reference);
    }

    static void CheckUnchanged(Cell cell, FormKey reference)
    {
        if (cell.Persistent.Concat(cell.Temporary).Any(p => p.FormKey == reference)) throw new InvalidOperationException($"{reference} was already changed by the plugin");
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
        Scripts.Of("Owned", Global("glob:" + key, "BSC_Owns" + key)),
        Scripts.Of("AllFree", allFree),
        Scripts.Of("Gold", Gold),
        Scripts.Of("Offer", Message("BSC_Offer" + key, text + "\n\nPrice: %.0f gold.", title, buttons)),
        Scripts.Of("TooPoorMessage", tooPoor),
    };
}
