using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>What shows the arms and the armor of the player: plaques, glass cases, mannequins. Every record is the one of the game for a player's house, linked
/// and placed as in the Display Hall of the castle, where they are in use.</summary>
sealed class DisplayWriter
{
    /// <summary>The mannequin of a player's house, the box that the player activates to dress it, and what it stands on.</summary>
    public static readonly FormKey Mannequin = GoodsFactory.Vanilla("089A85"), MannequinTrigger = GoodsFactory.Vanilla("0D750D"), MannequinBase = FormKey.Factory("00B578:HearthFires.esm");

    static readonly FormKey Heading = GoodsFactory.Vanilla("000034");

    /// <summary>Shield in the middle, a weapon on each side.</summary>
    public static readonly (string Part, string Base)[] PlaqueParts = [("shield", "0E49CA:Skyrim.esm"), ("left", "0E49C8:Skyrim.esm"), ("right", "0E49CC:Skyrim.esm")];

    /// <summary>The only case of the game that holds no rack.</summary>
    public const string FlatCase = "0C5892:Skyrim.esm";

    /// The rack inside each kind of glass case, at the very same place.
    static readonly Dictionary<string, string> CaseRacks = new() { ["0C5891:Skyrim.esm"] = "0E946E:Skyrim.esm", ["0C5893:Skyrim.esm"] = "0D505B:Skyrim.esm" };

    /// Above its feet: the mannequin on its base, and the middle of the box, as high as 128 and a little wider than the body.
    const float OnBase = 15, BoxMiddle = 78;
    static readonly P3Float BoxSize = new(48.08f, 38.32f, 128);

    /// L_NONCOLLIDABLE, as on the 36 of the Display Hall: the crosshair meets it, the player does not.
    const uint Clicked = 15;

    readonly PluginBuilder plugin;
    readonly RoomWriter rooms;
    readonly Cell cell;
    readonly string room;
    readonly P3Float origin;

    /// <param name="origin">Where the room of the layout stands in the cell.</param>
    public DisplayWriter(PluginBuilder plugin, RoomWriter rooms, Cell cell, string room, P3Float origin) =>
        (this.plugin, this.rooms, this.cell, this.room, this.origin) = (plugin, rooms, cell, room, origin);

    /// <summary>A plaque for a shield and two weapons, on a wall.</summary>
    public void Plaque(Layout.Piece plaque)
    {
        foreach (var (part, support) in PlaqueParts) rooms.PlaceRack(cell, room, plaque with { Key = $"{plaque.Key}:{part}", Base = support }, origin);
    }

    /// <summary>A glass case that opens, with the rack inside when it is made for one weapon. A flat case takes whatever is laid in it.</summary>
    public void Case(Layout.Piece glass)
    {
        plugin.Place(cell, room, glass, origin);
        RackOf(glass);
    }

    /// <summary>What holds the weapon in a glass case, when it is made for one.</summary>
    public void RackOf(Layout.Piece glass)
    {
        if (CaseRacks.TryGetValue(glass.Base, out var rack)) rooms.PlaceRack(cell, room, glass with { Key = glass.Key + ":rack", Base = rack }, origin);
    }

    /// <summary>A mannequin on its base. Its script sends it to the marker on each arrival, and the box in front of it passes the hand of the player on.</summary>
    /// <param name="stand">The place of its base on the floor; it looks towards its own +Y.</param>
    /// <param name="onBase">False where the room has a plinth of its own under it, as high as the base.</param>
    /// <param name="moved">An earlier version had it elsewhere, and a save keeps the mannequin, its marker and its box there: BSC_Fixture brings the first and the last to markers that the save
    /// does not know. What it wears stays on it, for it is the same reference.</param>
    public void Stand(Layout.Piece stand, bool onBase = true, bool moved = false)
    {
        var (feet, turn) = (origin + stand.Position, stand.Rotation);
        if (onBase) plugin.Place(cell, $"{room}:base:{stand.Key}", MannequinBase, feet, default);
        var place = feet + new P3Float(0, 0, OnBase);
        var marker = plugin.Place(cell, $"{room}:marker:{stand.Key}", Heading, place, turn, persistent: true);
        var box = plugin.PlaceBox(cell, $"{room}:box:{stand.Key}", MannequinTrigger, feet + new P3Float(0, 0, BoxMiddle), BoxSize, turn.Z, (BoxLayer)Clicked, persistent: true);

        // On from the start: a mannequin that a script turns on later needs another setting, and one that is hidden loses its place.
        var body = plugin.PlacePerson(cell, $"{room}:{stand.Key}", null, stand.Object, place, turn.Z, disabled: false);
        if (moved)
        {
            // Its script and BSC_Fixture both read the one link without a keyword: it is the new marker that they need.
            plugin.Fix(cell, body, $"{room}:spot:{stand.Key}").LinkedReferences.Add(LinkTo(body));
            plugin.Fix(cell, box, $"{room}:boxspot:{stand.Key}");
        }
        else body.LinkedReferences.Add(LinkTo(marker));
        marker.LinkedReferences.Add(LinkTo(body));
        var parent = new ActivateParent();
        parent.Reference.SetTo(box);
        body.ActivateParents = new ActivateParents { Flags = ActivateParents.Flag.ParentActivateOnly };
        body.ActivateParents.Parents.Add(parent);
    }

    static LinkedReferences LinkTo(IPlacedGetter target)
    {
        var link = new LinkedReferences();
        link.Reference.SetTo(target.FormKey);
        return link;
    }
}
