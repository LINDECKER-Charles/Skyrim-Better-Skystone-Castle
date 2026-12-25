using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>What the player can put something in or on: what is in it does not lie in the room, and no script of ours that gathers what lies about finds it.</summary>
static class Holders
{
    const string Mannequin = "MannequinActivatorSCRIPT";

    /// <summary>Scripts of the game and of the castle that remember what was put on a stand.</summary>
    static readonly string[] Stands =
    [
        "WeaponRackActivateSCRIPT", "WeaponRackTriggerSCRIPT", "PlayerBookShelfTriggerSCRIPT", "LA_ArmorHolderScript", "LA_WeaponHolderScript", "LA_GemHolderScript", "LA_DragonClawHolderScript",
        "LA_DBMaskHolderScript", "LA_BookHolderScript", "LA_ScrollScript", "LA_MaskBust", "dunLabyrinthianMaskBustSCRIPT", "dunLabyrinthianUltraMaskBustSCRIPT",
    ];

    /// <summary>Container, mannequin, or the script that makes it a stand. Null for anything else.</summary>
    public static string KindOf(PluginSet plugins, IPlacedGetter piece)
    {
        var kind = piece switch { IPlacedObjectGetter o => o.Base.FormKey, IPlacedNpcGetter n => n.Base.FormKey, _ => FormKey.Null };
        if (plugins.Links.TryResolve<IContainerGetter>(kind, out _)) return "container";
        var scripts = ScriptsOf(piece).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(kind, out var shared)) scripts.UnionWith(ScriptsOf(shared));
        return Stands.Prepend(Mannequin).FirstOrDefault(scripts.Contains);
    }

    static IEnumerable<string> ScriptsOf(object record) => (record as IHaveVirtualMachineAdapterGetter)?.VirtualMachineAdapter?.Scripts.Select(s => s.Name) ?? [];
}
