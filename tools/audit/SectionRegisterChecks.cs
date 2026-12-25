using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The registers of the sections of the Deep Armory divide what the chests hold: each thing that a chest takes belongs to one section, and the register of that section reaches it.</summary>
static class SectionRegisterChecks
{
    public static void Run(PluginSet plugins, Report report)
    {
        var placed = plugins.Main.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => !p.IsDeleted).ToList();
        var chests = placed.Where(p => p.Script(UniqueChecks.VaultScript) != null).ToDictionary(p => p.FormKey);
        var registers = placed.Where(p => p.Script(SectionRegisterWriter.Script) != null).ToList();
        if (chests.Count == 0 && registers.Count == 0) return;

        var list = plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == SectionRegisterWriter.ListName);
        if (list == null || !plugins.Sources.LookedUpBy("BSC_Uniques").Contains(list.FormKey.ID)) report.Problem($"{SectionRegisterWriter.ListName} is not where BSC_Uniques looks for it");
        if (!Listed(list?.FormKey ?? FormKey.Null).ToHashSet().SetEquals(registers.Select(r => r.FormKey))) report.Problem($"{SectionRegisterWriter.ListName} does not list exactly the {registers.Count} registers of the sections");

        var told = new Dictionary<(FormKey Chest, FormKey Entry), IPlacedObjectGetter>();
        foreach (var register in registers)
        {
            var script = register.Script(SectionRegisterWriter.Script);
            var (holders, parts) = (Listed(script.One("Holders")), Listed(script.One("Parts")));
            if (holders.Count == 0 || holders.Count != parts.Count) report.Problem($"{register} knows {holders.Count} chests and {parts.Count} parts of them, not one part for each");
            foreach (var (holder, part) in holders.Zip(parts))
            {
                if (!chests.ContainsKey(holder)) report.Problem($"{register} names {holder}, which is no chest of unique items");
                foreach (var entry in Listed(part))
                    if (!told.TryAdd((holder, entry), register)) report.Problem($"{entry} belongs to {told[(holder, entry)]} and to {register}");
            }
            var records = Listed(script.One("Records")).ToHashSet();
            foreach (var missing in parts.SelectMany(Listed).SelectMany(e => Listed(e) is { Count: > 0 } versions ? versions : [e]).Where(r => !records.Contains(r))) report.Problem($"{register} never takes {missing} out of the bag: its Records do not hold it");
        }

        int entries = 0;
        foreach (var chest in chests.Values)
        {
            var held = Listed(chest.Script(UniqueChecks.VaultScript).One("Items"));
            entries += held.Count;
            foreach (var entry in held.Where(e => !told.ContainsKey((chest.FormKey, e)))) report.Problem($"{entry} of {chest} belongs to no section: only the register of the entrance reaches it");
            foreach (var (_, entry) in told.Keys.Where(t => t.Chest == chest.FormKey && !held.Contains(t.Entry))) report.Problem($"{entry} is told to {chest}, which does not take it");
        }
        report.Note($"  {registers.Count} registers of sections share the {entries} places of {chests.Count} chests");

        IReadOnlyList<FormKey> Listed(FormKey key) => plugins.Links.TryResolve<IFormListGetter>(key, out var found) ? found.Items.Select(i => i.FormKey).ToList() : [];
    }
}
