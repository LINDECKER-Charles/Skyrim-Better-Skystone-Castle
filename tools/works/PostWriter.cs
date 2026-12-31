using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Keeps the merchants of the crafting wing and the fence at their stalls: a marker where the plugin places each of them, and a package that sends them to it.</summary>
/// <remarks>A save remembers where it first met someone, and <c>DefaultStayAtEditorLocation</c> means that place: in a save of 1.0.1 played on 2026-12-31 with the wing rebuilt, the
/// game walked five merchants of six back to where their stall used to be. A save keeps a marker too: a stall that moves once more needs a new number here and in the script.</remarks>
sealed class PostWriter(PluginBuilder plugin, Cell cell)
{
    /// <summary>Marker of the first of <see cref="WingMoveWriter.Keepers"/>, the others follow: <c>BSC_WingMove.Posts</c> looks them up by number.</summary>
    public const uint FirstId = 0x0F03C1;

    public void Write()
    {
        for (int i = 0; i < WingMoveWriter.Keepers.Count; i++)
        {
            string keeper = WingMoveWriter.Keepers[i], key = $"{WingWriter.Prefix}:post:{keeper}";
            var person = cell.Persistent.OfType<PlacedNpc>().SingleOrDefault(p => p.EditorID == keeper)
                ?? throw new InvalidOperationException($"no {keeper} in {cell.EditorID}: nobody to keep that stall");
            string name = keeper.EndsWith("Ref", StringComparison.Ordinal) ? keeper[..^3] : keeper;
            var post = plugin.Place(cell, plugin.Fixed(key, FirstId + (uint)i), PluginBuilder.Heading, person.Placement.Position, person.Placement.Rotation, 1, name + "Post", persistent: true);
            var package = plugin.Add(PackageFactory.Stay(plugin.Key(key + ":pack"), "BSC_PackStay" + name["BSC_".Length..], PackageArea.Near(post.FormKey, 0)));
            plugin.Occupy(person.Base.FormKey, package);
        }
    }
}
