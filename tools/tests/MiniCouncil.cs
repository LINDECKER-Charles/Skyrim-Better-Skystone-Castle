using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The smallest war room that passes every check: a war table, the flag of the council, and a package that waits for its global.</summary>
sealed class MiniCouncil
{
    public PlacedObject WarTable { get; }
    public PlacedObject Council { get; }
    public Package Gathering { get; }

    public MiniCouncil(PluginBuilder plugin, Cell hall, P3Float here, MiniHousehold household)
    {
        // The cook goes on expeditions too: the smallest company there is.
        household.CookHired.VirtualMachineAdapter.Scripts.Single().Name = "BSC_Adventurer";
        WarTable = Place(plugin, hall, here, "war", "BSC_WarTable", Company(household), Scripts.Of("Menu", plugin.Message("BSC_MenuExpeditions", "Where to?", "War Table", "Leave")));
        var called = plugin.Global("glob:Council", "BSC_CouncilCalled");
        Council = Place(plugin, hall, here, "council", "BSC_Council", Company(household), Scripts.Of("Called", called), Scripts.Of("Arrival", household.Table.FormKey),
            Scripts.Of("Menu", plugin.Message("BSC_MenuCouncil", "Hours left: %.0f.", "War Council", "Send them back", "Let them stay")));
        Gathering = plugin.Add(PackageFactory.Sandbox(plugin.Key("pack:Council"), "BSC_PackCouncil", PackageArea.Near(household.Table.FormKey, 400),
            conditions: PackageCondition.GlobalIs(called, 1)));
        household.Quest.Aliases[0].PackageData.Insert(0, Gathering.ToLink<IPackageGetter>());
    }

    static ScriptProperty Company(MiniHousehold household) => Scripts.Of("Company", new[] { household.CookHired.FormKey });

    static PlacedObject Place(PluginBuilder plugin, Cell hall, P3Float here, string name, string script, params ScriptProperty[] properties)
    {
        var activator = plugin.Activator("council:" + name, "BSC_Council" + name, name, null, "thing.nif", PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1));
        var placed = plugin.Place(hall, "ref:council:" + name, activator, here, default, persistent: true);
        placed.VirtualMachineAdapter = Scripts.Attach(script, properties);
        return placed;
    }
}
