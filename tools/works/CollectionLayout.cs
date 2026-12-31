using System.Text.Json;
using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>Where a collection patch puts its pieces, from <c>layouts/collections/&lt;Patch&gt;.json</c>: drawn and checked with a renderer, not by hand. What the pieces are comes from
/// <see cref="Collectibles"/>. See docs/mods/collections.md for an example.</summary>
/// <param name="Patch">End of the name of the plugin: BetterSkystoneCastle-<c>Patch</c>.esp, and name of the file of its FormIDs.</param>
/// <param name="Tag">Three letters: the EditorIDs start with BSC_<c>Tag</c>_.</param>
/// <param name="Title">The mod, as the player knows it.</param>
/// <param name="Room">EditorID of the cell, a room of the main plugin.</param>
/// <param name="Origin">Of the places below, in the cell: that of the rooms of <c>gallery.json</c>.</param>
/// <param name="Where">The room, as the description of the patch names it.</param>
/// <param name="Chest">Its foot.</param>
/// <param name="Lectern">Foot of the lectern that the register lies on.</param>
/// <param name="Supports">What the patch places under the pieces: pedestals, and whatever else is a record of the main plugin or of the game.</param>
/// <param name="Pieces">Every item of the mod, once, in the order of the lists. The order may change from one version to the next, never the FormID of a piece.</param>
sealed record CollectionLayout(string Patch, string Tag, string Title, CollectionLayout.Foot Chest, CollectionLayout.Foot Lectern, CollectionLayout.Stand[] Pieces, Layout.Piece[] Supports = null,
    float[] Origin = null, string Room = CollectionLayout.Hall, string Where = "the Skystone Collection Hall")
{
    /// <summary>The room of the collections, whose glass templates the empty places take unless they are given those of theirs.</summary>
    public const string Hall = "BSC_CollectionHall";

    /// <summary>The cell coordinates of the middle of the court.</summary>
    static readonly float[] Court = [24576, 8192, 8192];

    /// <param name="At">From the origin of the layout.</param>
    /// <param name="Turn">In degrees, clockwise.</param>
    /// <param name="Moved">An earlier version had what stands there elsewhere: a save keeps it there without this.</param>
    public sealed record Foot(float[] At, float Turn = 0, bool Moved = false);

    /// <param name="Item">FormID of the item in its mod, six digits.</param>
    /// <param name="At">Where the middle of its foot rests: the top of the pedestal. The writer works out the place of its origin from what the model measures.</param>
    /// <param name="Turn">In degrees, clockwise.</param>
    /// <param name="Hangs">Its top hangs from there instead.</param>
    /// <param name="Moved">An earlier version had it elsewhere: a save keeps it there without this.</param>
    /// <param name="Cast">Stands for the item while it is not there, for one whose own model would not make a good glass.</param>
    public sealed record Stand(string Item, float[] At, float Turn = 0, float Scale = 1, bool Hangs = false, bool Moved = false, Plain Cast = null);

    /// <param name="Mesh">A model of ours, under meshes\, of the size of the item.</param>
    /// <param name="Shapes">The names of its shapes, in their order.</param>
    public sealed record Plain(string Mesh, string[] Shapes);

    public string Plugin => $"BetterSkystoneCastle-{Patch}.esp";

    public Noggog.P3Float From => Origin is null ? new(Court[0], Court[1], Court[2]) : new(Origin[0], Origin[1], Origin[2]);

    public FormKey Item(Stand piece, string mod) => new(ModKey.FromFileName(mod), Convert.ToUInt32(piece.Item, 16));

    /// <summary>Every collection that has a layout, in the order of their names.</summary>
    public static IReadOnlyList<CollectionLayout> ReadAll() => Layout.ReadAll("collections", Parse);

    public static CollectionLayout Parse(Stream file)
    {
        var layout = Layout.Parse<CollectionLayout>(file);
        if (string.IsNullOrEmpty(layout.Patch) || layout.Tag is not { Length: 3 } || string.IsNullOrEmpty(layout.Title) || layout.Chest == null || layout.Lectern == null || layout.Pieces is not { Length: > 0 })
            throw new JsonException($"{layout.Patch ?? "a collection"} lacks its patch, tag, title, chest, lectern or pieces");
        return layout;
    }
}
