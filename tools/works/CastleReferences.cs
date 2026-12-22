using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>References of the castle that the works override. Most of them only follow another marker. The others carry a name that tells
/// what may change on them, so that the works can be taken back and checked.</summary>
static class CastleReferences
{
    public const string Person = "BSC_CastlePerson", Posted = "BSC_CastlePosted", Bed = "BSC_CastleBed", Moved = "BSC_CastleMoved";

    const int Persistent = 0x400, Disabled = 0x800;

    static readonly string[] Names = { Person, Posted, Bed, Moved };

    public static bool IsNamed(IPlacedGetter placed) => placed.EditorID is { } name && Names.Any(n => name.StartsWith(n, StringComparison.Ordinal));

    /// <summary>The reference without what the works may change on it: equal to the one of the castle when nothing else changed.</summary>
    /// <param name="named">The same reference as the works left it.</param>
    public static IPlaced WithoutChanges(IPlacedGetter placed, IPlacedGetter named)
    {
        var copy = (IPlaced)placed.DeepCopy();
        if (!IsNamed(named))
        {
            copy.EnableParent = null;
            return copy;
        }
        copy.EditorID = null;
        switch (copy)
        {
            case PlacedNpc person when named.EditorID.StartsWith(Person, StringComparison.Ordinal) || named.EditorID.StartsWith(Posted, StringComparison.Ordinal):
                person.EnableParent = null;
                person.MajorRecordFlagsRaw &= ~(Persistent | Disabled);
                if (named.EditorID.StartsWith(Posted, StringComparison.Ordinal)) person.Placement = null;
                break;
            case PlacedObject bed when named.EditorID.StartsWith(Bed, StringComparison.Ordinal):
                bed.Owner.Clear();
                break;
            case PlacedObject moved when named.EditorID.StartsWith(Moved, StringComparison.Ordinal):
                moved.Placement = null;
                break;
        }
        return copy;
    }
}
