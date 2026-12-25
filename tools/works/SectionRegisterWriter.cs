using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The register of each section of the Deep Armory: an open book on a lectern, for the pieces that this section shows, whatever chests hold them. Script: <c>BSC_SectionRegister</c>.</summary>
sealed class SectionRegisterWriter(PluginBuilder plugin, Cell cell, P3Float origin)
{
    /// <summary>The list of the registers, which a script looks up by number.</summary>
    public const uint SectionsId = 0x0F03B0;

    public const string Script = "BSC_SectionRegister", ListName = "BSC_UniqueSections";

    /// <summary>What the script does with the numbers 0 to 3.</summary>
    static readonly string[] Buttons = [MasterRegister.PlaceAll, "Take everything back", "How far this section is", "Leave"];

    /// <param name="like">The book of the other registers.</param>
    /// <param name="sections">In the order of the catalogue, with the items that each one shows.</param>
    /// <param name="chests">Chest of each people.</param>
    /// <param name="entries">What stands for each item in its chest.</param>
    /// <param name="returned">Said once everything came back.</param>
    public void Write(IActivatorGetter like, IReadOnlyList<(Uniques.Stratum Theme, DeepArmoryWriter.Desk Desk, IReadOnlyList<Uniques.Item> Items)> sections,
        IReadOnlyDictionary<string, FormKey> chests, IReadOnlyDictionary<string, FormKey> entries, FormKey returned)
    {
        var nothing = plugin.Message("BSC_SectionNothing", "I carry nothing that has a place in this part of the armory.");
        var busy = plugin.Message("BSC_SectionBusy", "One moment: the pieces are still finding their places.");
        var registers = new List<FormKey>();
        foreach (var (theme, desk, items) in sections)
        {
            string name = "BSC_Section_" + theme.Key, key = "section:" + theme.Key;
            var stand = new Layout.Piece("lectern:" + key, null, desk.At, desk.Turn, Lectern.SmallScale);
            var lectern = plugin.Place(cell, "unique", stand, origin, plugin.Activator(name + "_StandBase", name + "_StandBase", theme.Title, "Consult", Lectern.Model));
            var (position, rotation, scale) = Lectern.Book(lectern.Placement.Position, lectern.Placement.Rotation.Z, Lectern.SmallScale);
            var book = plugin.Activator(name + "_Base", name + "_Base", theme.Title, "Consult", like.Model.File.GivenPath, like.ObjectBounds.DeepCopy());
            var register = plugin.Place(cell, "unique:register:" + key, book, position, rotation, scale, name + "_Register", persistent: true);

            var holders = items.GroupBy(i => i.Stratum).ToList();
            register.VirtualMachineAdapter = Scripts.Attach(Script,
                Scripts.Of("Holders", plugin.FormList("SectionHolders:" + theme.Key, name + "_Holders", holders.Select(h => chests[h.Key]))),
                Scripts.Of("Parts", plugin.FormList("SectionParts:" + theme.Key, name + "_Parts",
                    holders.Select(h => plugin.FormList($"SectionPart:{theme.Key}:{h.Key}", $"{name}_{h.Key}", h.Select(i => entries[i.Key]))))),
                Scripts.Of("Records", plugin.FormList("SectionRecords:" + theme.Key, name + "_Records", items.SelectMany(i => i.Forms).Distinct())),
                Scripts.Of("Menu", plugin.Message(name + "_Menu", "What I carry for this part of the armory finds its place by itself, one of each piece.\n\nWhat I wear, my favorites and what a quest still needs stay with me.",
                    theme.Title, Buttons)),
                Scripts.Of("NothingMessage", nothing), Scripts.Of("BusyMessage", busy), Scripts.Of("ReturnedMessage", returned));
            lectern.EditorID = name + "_RegisterStand";
            lectern.VirtualMachineAdapter = Scripts.Attach("BSC_RegisterStand", Scripts.Of("Register", register.FormKey));
            registers.Add(register.FormKey);
        }
        plugin.FormList(plugin.Fixed("flst:UniqueSections", SectionsId), ListName, registers);
    }
}
