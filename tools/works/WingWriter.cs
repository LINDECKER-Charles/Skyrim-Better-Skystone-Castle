using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The rooms of the crafting wing, from <c>layouts/wing</c>: the walls of every room (<c>shell.json</c>), then what dresses each one
/// (<c>rooms/&lt;room&gt;.json</c>). Coordinates are those of the cell. The containers, registers, stations, merchants and door are references of the
/// plugin itself: <see cref="WingRefit"/> puts them where these rooms want them. See docs/CRAFTING-WING.md.</summary>
sealed class WingWriter(PluginBuilder plugin, Cell cell)
{
    /// <summary>Start of the names among the FormIDs, then the room, then the piece.</summary>
    public const string Prefix = "craft";

    /// <summary>Folder of the dressing of the rooms among the layouts.</summary>
    public const string RoomsFolder = "wing/rooms";

    /// <summary>Between the two glass templates.</summary>
    const float Apart = 160;

    /// <summary>The walls.</summary>
    /// <param name="Rooms">Tiles of 512 units that each room covers: <c>[col, row]</c>, the middle of a round tower, or <c>[col0, row0, col1, row1]</c>.
    /// A tile spans <c>col * 512 ± 256</c>.</param>
    /// <param name="Pieces">Keys start with the room.</param>
    /// <param name="Move">Where what lay about in the wing before its walls changed is taken to.</param>
    /// <param name="Glass">Where the plain glass template of the wing stands, out of sight, the glass one <see cref="Apart"/> units east: the empty places
    /// of a collection shown in the wing copy them (<see cref="CollectionWriter"/>).</param>
    public sealed record Shell(Dictionary<string, int[]> Rooms, Layout.Piece[] Pieces, Move Move = null, float[] Glass = null)
    {
        public static Shell Read() => Layout.Read<Shell>("wing/shell");
    }

    /// <summary>Where <see cref="WingMoveWriter"/> lays what the player left lying about in the wing of 1.0.</summary>
    /// <param name="Arrival">Where the player arrives, just inside the entrance, facing north: the script stands there.</param>
    /// <param name="Laid">The south-west corner of the free floor, <see cref="WingMoveWriter.Box"/> units a side, where things are laid.</param>
    public sealed record Move(float[] Arrival, float[] Laid);

    /// <summary>What dresses one room.</summary>
    /// <param name="Key">One of <see cref="Shell.Rooms"/>.</param>
    /// <param name="Pieces">Keys unique in the room.</param>
    public sealed record Room(string Key, Layout.Piece[] Pieces);

    public static IReadOnlyList<Room> ReadRooms() => Layout.ReadAll(RoomsFolder, Layout.Parse<Room>);

    public void Write(Shell shell, IReadOnlyList<Room> rooms)
    {
        if (rooms.FirstOrDefault(r => !shell.Rooms.ContainsKey(r.Key)) is { } stray) throw new InvalidOperationException($"{RoomsFolder}/{stray.Key}.json: the wing has no room {stray.Key}");
        if (shell.Pieces.FirstOrDefault(p => !shell.Rooms.ContainsKey(RoomOf(p.Key)) && !RoomOf(p.Key).Contains('-')) is { } loose)
            throw new InvalidOperationException($"wing/shell.json: {loose.Key} belongs to no room");
        foreach (var piece in shell.Pieces) plugin.Place(cell, Prefix, ThemeWriter.Mesh(piece), default);
        foreach (var room in rooms)
            foreach (var piece in room.Pieces) plugin.Place(cell, $"{Prefix}:{room.Key}", ThemeWriter.Mesh(piece), default);
        new WingMoveWriter(plugin, cell).Write(shell.Move ?? throw new InvalidOperationException("wing/shell.json: no move, so what lay about in the wing of 1.0 stays under its walls"));
        new FenceWriter(plugin, cell).Write(FenceWriter.Post.Read());
        new PostWriter(plugin, cell).Write();
        var glass = shell.Glass is [var x, var y, var z] ? new P3Float(x, y, z) : throw new InvalidOperationException("wing/shell.json: no glass, so the empty places of a collection in the wing stay opaque");
        Exhibits.Template(plugin, cell, Exhibits.PlainTemplate, "BSC_WingPlainTemplateRef", glass);
        Exhibits.Template(plugin, cell, Exhibits.GlassTemplate, "BSC_WingGlassTemplateRef", glass + new P3Float(Apart, 0, 0));
        Console.WriteLine($"{shell.Pieces.Length} walls and {rooms.Sum(r => r.Pieces.Length)} pieces of dressing in the crafting wing ({rooms.Count} rooms dressed)");
    }

    /// <summary>Halls between rooms are named <c>w-link</c>, <c>n-cross</c>: they belong to no room.</summary>
    static string RoomOf(string key) => key[..key.IndexOf(':')];
}
