using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Scripts attached to the records: the properties exist in the sources and are given something of the right type.
/// The game says nothing about either: the property is just empty.</summary>
sealed class ScriptChecks
{
    readonly PluginSet plugins;
    readonly Report report;
    readonly SortedSet<string> defaults = new();

    ScriptChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
    }

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new ScriptChecks(plugins, report);
        foreach (var record in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords()))
        {
            if (record is IQuestGetter quest) checks.CheckQuest(quest);
            else if (record is IHaveVirtualMachineAdapterGetter { VirtualMachineAdapter: not null } scripted)
                foreach (var script in scripted.VirtualMachineAdapter.Scripts) checks.CheckScript(script, NativeOf(record), record.ToString(),
                    plugins.Masters.Any(m => m.ModKey == record.FormKey.ModKey));
        }
        foreach (var (script, record) in plugins.Sources.Lookups.Where(l => !plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(l.Record, out _)))
            report.Problem($"{script} looks up {record}, which does not exist");
        checks.CheckOptional();
        checks.CheckLists();
        report.Note($"properties left to their default: {string.Join(", ", checks.defaults)}");
    }

    /// <summary>The menu does without what these answer then, and nothing else reads them. To take out once they answer a list.</summary>
    static readonly HashSet<(string, string)> Excused = [("BSC_Library", "KnownSections"), ("BSC_Library", "KnownPapers")];

    void CheckLists()
    {
        foreach (var place in plugins.Sources.NoneLists)
            if (Excused.Contains((place.Script, place.Function))) report.Note($"{place} writes None for a list: the game logs an error");
            else report.Problem($"{place} writes None for a list: the game refuses it, and may refuse the next list too");
    }

    /// The mods that our scripts can do without, our own patches among them, when they are here to be read. A patch of ours that is absent is one we have.
    void CheckOptional()
    {
        var absent = new SortedSet<string>();
        foreach (var (script, record, type) in plugins.Sources.OptionalLookups.Where(l => l.Record.ModKey != plugins.Main.ModKey))
            if (plugins.Masters.Concat(plugins.Ours).All(m => m.ModKey != record.ModKey))
            {
                if (PluginSet.IsOurs(record.ModKey) && plugins.Sources.Patches?.Contains(record.ModKey.Name) == false) report.Problem($"{script} looks up {record}, and no plugin of ours has that name");
                else absent.Add(record.ModKey.ToString());
            }
            else if (!plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(record, out var target)) report.Problem($"{script} looks up {record}, which does not exist");
            else if (!Fits(target, type)) report.Problem($"{script} looks up {record} as {type}, but it is {target}");
        if (absent.Count > 0) report.Note($"records that scripts look up in {string.Join(", ", absent)}: not checked, the plugin is not here");
    }

    static string NativeOf(IMajorRecordGetter record) => record switch
    {
        INpcGetter or IPlacedNpcGetter => "Actor",
        IMagicEffectGetter => "ActiveMagicEffect",
        _ => "ObjectReference",
    };

    void CheckQuest(IQuestGetter quest)
    {
        if (quest.VirtualMachineAdapter is not { } adapter) return;
        foreach (var script in adapter.Scripts) CheckScript(script, "Quest", quest.ToString());
        foreach (var alias in adapter.Aliases)
        {
            if (alias.Property.Object.FormKey != quest.FormKey || quest.Aliases.All(a => a.ID != alias.Property.Alias)) report.Problem($"{quest}: scripts of an alias it does not have");
            foreach (var script in alias.Scripts) CheckScript(script, "ReferenceAlias", quest + " alias");
        }
    }

    /// <param name="borrowed">The record belongs to a master, which has its own scripts.</param>
    void CheckScript(IScriptEntryGetter script, string native, string where, bool borrowed = false)
    {
        var sources = plugins.Sources;
        if (!sources.Knows(script.Name))
        {
            if (!script.Name.StartsWith("SKI_") && !borrowed) report.Problem($"{where}: no source for {script.Name}");
            return;
        }
        if (!sources.Extends(script.Name, native) && !sources.Extends(script.Name, "SKI_ConfigBase")) report.Problem($"{where}: {script.Name} does not extend {native}");

        var expected = sources.PropertiesOf(script.Name);
        foreach (var property in script.Properties)
        {
            if (!expected.Remove(property.Name, out var type)) report.Problem($"{where}: {script.Name} has no property {property.Name}");
            else CheckProperty(property, type, $"{where}: {script.Name}.{property.Name}");
        }
        foreach (var name in expected.Keys) defaults.Add($"{script.Name}.{name}");
    }

    void CheckProperty(IScriptPropertyGetter property, string type, string where)
    {
        bool list = type.EndsWith("[]");
        string element = type.Replace("[]", "");
        string given = property switch
        {
            IScriptIntListPropertyGetter => "Int[]",
            IScriptStringListPropertyGetter => "String[]",
            IScriptIntPropertyGetter => "Int",
            IScriptFloatPropertyGetter => "Float",
            IScriptStringPropertyGetter => "String",
            IScriptBoolPropertyGetter => "Bool",
            IScriptObjectListPropertyGetter => "object[]",
            IScriptObjectPropertyGetter => "object",
            _ => property.GetType().Name,
        };
        string wanted = element is "Int" or "Float" or "String" or "Bool" ? type : list ? "object[]" : "object";
        if (given != wanted) report.Problem($"{where} is {type}, given {given}");

        var targets = property switch
        {
            IScriptObjectListPropertyGetter many => many.Objects.Select(o => o.Object.FormKey).ToList(),
            IScriptObjectPropertyGetter one => new List<FormKey> { one.Object.FormKey },
            _ => new List<FormKey>(),
        };
        if (given == "object[]" && targets.Count == 0) report.Problem($"{where} is empty");
        foreach (var key in targets.Where(k => !k.IsNull))
        {
            if (!plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(key, out var target)) report.Problem($"{where}: {key} does not exist");
            else if (!Fits(target, element)) report.Problem($"{where} wants {element}, given {target}");
            else if (target is IPlacedGetter && (target.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0) report.Problem($"{where} points to {target}, which is not persistent");
        }
    }

    bool Fits(ISkyrimMajorRecordGetter target, string type) => type.ToLowerInvariant() switch
    {
        "globalvariable" => target is IGlobalGetter,
        "message" => target is IMessageGetter,
        "miscobject" => target is IMiscItemGetter,
        "formlist" => target is IFormListGetter,
        "leveleditem" => target is ILeveledItemGetter,
        "potion" => target is IIngestibleGetter,
        "faction" => target is IFactionGetter,
        "keyword" => target is IKeywordGetter,
        "package" => target is IPackageGetter,
        "location" => target is ILocationGetter,
        "spell" => target is ISpellGetter,
        "magiceffect" => target is IMagicEffectGetter,
        "cell" => target is ICellGetter,
        "worldspace" => target is IWorldspaceGetter,
        "quest" => target is IQuestGetter,
        "sounddescriptor" => target is ISoundDescriptorGetter,
        "sound" => target is ISoundMarkerGetter,
        "actor" => target is IPlacedNpcGetter,
        "objectreference" => target is IPlacedGetter,
        "form" => true,
        _ => Carries(target, type) || (target is IPlacedObjectGetter placed && plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(placed.Base.FormKey, out var piece) && Carries(piece, type)),
    };

    /// A reference has the scripts of its base object too.
    bool Carries(ISkyrimMajorRecordGetter record, string script) =>
        record is IHaveVirtualMachineAdapterGetter scripted && scripted.VirtualMachineAdapter?.Scripts.Any(s => plugins.Sources.Extends(s.Name, script)) == true;
}
