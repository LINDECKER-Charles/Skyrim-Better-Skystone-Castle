using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Reads what the plugins give to the properties of a script.</summary>
static class ScriptValues
{
    public static IScriptEntryGetter Script(this IHaveVirtualMachineAdapterGetter record, string name) =>
        record.VirtualMachineAdapter?.Scripts.FirstOrDefault(s => s.Name == name);

    /// <summary>The one script of a reference. BSC_Fixture, which only brings it back to its place, is left aside.</summary>
    public static IScriptEntryGetter OnlyScript(this PluginSet plugins, FormKey placed) =>
        ((IPlacedObjectGetter)plugins.Records[placed]).VirtualMachineAdapter.Scripts.Single(s => s.Name != "BSC_Fixture");

    public static FormKey One(this IScriptEntryGetter script, string property) =>
        Property<IScriptObjectPropertyGetter>(script, property)?.Object.FormKey ?? FormKey.Null;

    public static IReadOnlyList<FormKey> Many(this IScriptEntryGetter script, string property) =>
        Property<IScriptObjectListPropertyGetter>(script, property)?.Objects.Select(o => o.Object.FormKey).ToList() ?? new();

    public static IReadOnlyList<int> Numbers(this IScriptEntryGetter script, string property) =>
        Property<IScriptIntListPropertyGetter>(script, property)?.Data.ToList() ?? new();

    public static IReadOnlyList<string> Texts(this IScriptEntryGetter script, string property) =>
        Property<IScriptStringListPropertyGetter>(script, property)?.Data.ToList() ?? new();

    /// <summary>Number of either type. 0 when it is left to its default.</summary>
    public static float Number(this IScriptEntryGetter script, string property) =>
        Property<IScriptIntPropertyGetter>(script, property)?.Data ?? Property<IScriptFloatPropertyGetter>(script, property)?.Data ?? 0;

    public static string Title(this IScriptEntryGetter script) => Property<IScriptStringPropertyGetter>(script, "Title")?.Data;

    public static int Price(this IScriptEntryGetter script) => Property<IScriptIntPropertyGetter>(script, "Price")?.Data ?? 0;

    static T Property<T>(IScriptEntryGetter script, string name) where T : class, IScriptPropertyGetter =>
        script.Properties.OfType<T>().FirstOrDefault(p => p.Name == name);
}
