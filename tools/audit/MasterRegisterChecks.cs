using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The register that serves a whole room: one in the Collection Hall and one in the Deep Armory, each opened from its lectern too. The register of the armory asks one list whether the
/// player carries anything for its chests: what is missing there would never be placed. And no record has a place in both rooms, so that neither takes what the other waits for.
/// The registers of the six parts of the armory have a lectern too, a smaller one: 0.2.0 had them on the floor.</summary>
static class MasterRegisterChecks
{
    const string Hall = "BSC_CollectionMaster", Armory = "BSC_UniqueMaster", Stand = "BSC_RegisterStand", Part = "BSC_UniqueLedger", Fixture = "BSC_Fixture";

    /// Of the menu, in the order that the script knows.
    const int Buttons = 4;

    public static void Run(PluginSet plugins, Report report)
    {
        var placed = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).ToList();
        if (placed.Any(p => p.EditorID == GalleryWriter.Script)) CheckOne(plugins, placed, Hall, report);

        foreach (var part in placed.Where(p => p.Script(Part) != null))
        {
            CheckStand(placed, part, report);
            if (part.Script(Fixture) == null) report.Problem($"{part.EditorID} stays where a save of 0.2.0 has it, on the floor: it needs {Fixture}");
        }

        var unique = placed.Select(p => p.Script(UniqueChecks.VaultScript)).Where(s => s != null).SelectMany(s => ListOf(plugins, s.One("Items")))
            .SelectMany(i => plugins.Links.TryResolve<IFormListGetter>(i, out var versions) ? versions.Items.Select(v => v.FormKey) : [i]).ToHashSet();
        if (unique.Count == 0) return;
        if (CheckOne(plugins, placed, Armory, report) is { } register)
        {
            var records = ListOf(plugins, register.Script(Armory).One("Records"));
            foreach (var lost in unique.Except(records)) report.Problem($"{register.EditorID} does not know {lost}: it would leave it with the player");
            foreach (var stranger in records.Except(unique)) report.Problem($"{register.EditorID} looks for {stranger}, which has no place in the room");
        }
        foreach (var chest in placed.Where(p => p.Script("BSC_CollectionVault") != null))
            foreach (var both in ListOf(plugins, chest.Script("BSC_CollectionVault").One("Items")).Where(unique.Contains))
                report.Problem($"{both} has a place in the Deep Armory and in {chest.EditorID ?? chest.FormKey.ToString()}: the first register that the player opens would take it");
    }

    static IPlacedObjectGetter CheckOne(PluginSet plugins, IReadOnlyList<IPlacedObjectGetter> placed, string script, Report report)
    {
        var registers = placed.Where(p => p.Script(script) != null).ToList();
        if (registers.Count != 1)
        {
            report.Problem($"{registers.Count} registers of a whole room carry {script}, not one");
            return null;
        }
        var register = registers[0];
        CheckStand(placed, register, report);
        if (!plugins.Links.TryResolve<IMessageGetter>(register.Script(script).One("Menu"), out var menu) || menu.MenuButtons.Count != Buttons) report.Problem($"the menu of {register.EditorID} does not have the {Buttons} buttons that {script} knows");
        return register;
    }

    static void CheckStand(IReadOnlyList<IPlacedObjectGetter> placed, IPlacedObjectGetter register, Report report)
    {
        var stands = placed.Where(p => p.Script(Stand)?.One("Register") == register.FormKey).ToList();
        if (stands.Count != 1)
        {
            report.Problem($"{register.EditorID} has {stands.Count} lecterns that open it");
            return;
        }
        var away = register.Placement.Position - stands[0].Placement.Position;
        float scale = stands[0].Scale ?? 1;
        if (MathF.Abs(away.X) > 10 || MathF.Abs(away.Y) > 10 || away.Z < 95 * scale || away.Z > 103 * scale) report.Problem($"{register.EditorID} does not lie on its lectern: it is {away} from its foot");
    }

    static IReadOnlyList<FormKey> ListOf(PluginSet plugins, FormKey key) => plugins.Links.TryResolve<IFormListGetter>(key, out var list) ? list.Items.Select(i => i.FormKey).ToList() : [];
}
