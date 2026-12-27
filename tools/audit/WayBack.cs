using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>What brings a reference to the place of this version in a save that keeps it elsewhere: a marker that it is linked to without a keyword, and a script that goes there.</summary>
static class WayBack
{
    public const int Persistent = 0x400;

    /// <summary>Scripts that bring a reference to its marker as it loads.</summary>
    static readonly string[] ComeBack = ["BSC_Fixture", "BSC_FixtureBody", "BSC_CollectionSpot", "BSC_LibraryChest", "BSC_CollectionVault", "MannequinActivatorSCRIPT"];

    /// <summary>Those that also see that it is turned another way, about the vertical. The others only look at the distance.</summary>
    static readonly string[] SeeTurns = ["BSC_Fixture", "BSC_FixtureBody", "BSC_CollectionSpot", "BSC_CollectionVault"];

    /// <summary>The marker, null when there is none or when no script goes to it.</summary>
    /// <param name="turned">It is where it was, turned another way.</param>
    public static IPlacedObjectGetter Of(PluginSet plugins, IPlacedGetter piece, bool turned = false)
    {
        var links = piece switch { IPlacedObjectGetter o => o.LinkedReferences, IPlacedNpcGetter n => n.LinkedReferences, _ => [] };
        if (links.FirstOrDefault(l => l.KeywordOrReference.IsNull) is not { } link || !plugins.Links.TryResolve<IPlacedObjectGetter>(link.Reference.FormKey, out var marker) || marker.Placement == null) return null;
        return ScriptsOf(plugins, piece).Any(s => (turned ? SeeTurns : ComeBack).Any(b => plugins.Sources.Extends(s, b))) ? marker : null;
    }

    /// <summary>The scripts of a reference, and those of its base.</summary>
    public static IEnumerable<string> ScriptsOf(PluginSet plugins, IPlacedGetter piece)
    {
        var kind = piece switch { IPlacedObjectGetter o => o.Base.FormKey, IPlacedNpcGetter n => n.Base.FormKey, _ => FormKey.Null };
        var shared = plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(kind, out var found) ? found : null;
        return new object[] { piece, shared }.OfType<IHaveVirtualMachineAdapterGetter>().SelectMany(r => r.VirtualMachineAdapter?.Scripts ?? []).Select(s => s.Name);
    }
}
