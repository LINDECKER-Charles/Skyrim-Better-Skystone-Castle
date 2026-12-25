using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Papyrus scripts attached to records, and their properties.</summary>
static class Scripts
{
    const ScriptProperty.Flag Edited = ScriptProperty.Flag.Edited;

    public static ScriptProperty Of(string name, FormKey value)
    {
        var property = Item(value);
        property.Name = name;
        return property;
    }

    public static ScriptProperty Of(string name, IEnumerable<FormKey> values)
    {
        var property = new ScriptObjectListProperty { Name = name, Flags = Edited };
        property.Objects.AddRange(values.Select(Item));
        return property;
    }

    public static ScriptProperty Of(string name, int value) => new ScriptIntProperty { Name = name, Flags = Edited, Data = value };

    public static ScriptProperty Of(string name, float value) => new ScriptFloatProperty { Name = name, Flags = Edited, Data = value };

    public static ScriptProperty Of(string name, bool value) => new ScriptBoolProperty { Name = name, Flags = Edited, Data = value };

    public static ScriptProperty Of(string name, string value) => new ScriptStringProperty { Name = name, Flags = Edited, Data = value };

    public static ScriptProperty Of(string name, IEnumerable<int> values)
    {
        var property = new ScriptIntListProperty { Name = name, Flags = Edited };
        property.Data.AddRange(values);
        return property;
    }

    public static ScriptProperty Of(string name, IEnumerable<string> values)
    {
        var property = new ScriptStringListProperty { Name = name, Flags = Edited };
        property.Data.AddRange(values);
        return property;
    }

    public static VirtualMachineAdapter Attach(string script, params ScriptProperty[] properties)
    {
        var adapter = Empty();
        adapter.Scripts.Add(Entry(script, properties));
        return adapter;
    }

    /// <summary>For scripts that come one by one.</summary>
    public static VirtualMachineAdapter Empty() => new() { Version = 5, ObjectFormat = 2 };

    public static ScriptEntry Entry(string script, params ScriptProperty[] properties)
    {
        var entry = new ScriptEntry { Name = script, Flags = ScriptEntry.Flag.Local };
        entry.Properties.AddRange(properties.OrderBy(p => p.Name, StringComparer.Ordinal));
        return entry;
    }

    /// <summary>Gives a script to an alias of a quest that already has scripts of its own.</summary>
    public static void AttachToAlias(Quest quest, uint alias, string script, params ScriptProperty[] properties)
    {
        var scripted = new QuestFragmentAlias { Version = 5, ObjectFormat = 2, Property = new() { Object = quest.ToLink<ISkyrimMajorRecordGetter>(), Alias = (short)alias, Flags = Edited } };
        scripted.Scripts.Add(Entry(script, properties));
        quest.VirtualMachineAdapter.Aliases.Add(scripted);
    }

    static ScriptObjectProperty Item(FormKey value) => new() { Object = value.ToLink<ISkyrimMajorRecordGetter>(), Alias = -1, Flags = Edited };
}
