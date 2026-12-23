using Mutagen.Bethesda.Plugins;
using static CastleWorks.CastleDecor;

namespace CastleWorks;

/// <summary>What the plugins of 2026-12-22 put behind the markers that a theme turns on and off: the castle's decoration, its walls, the lights, single
/// things, the pedestals of the collections. A reference whose marker was off keeps a disabled state of its own in a save: only its marker, turned on
/// again, shows it. So a reference that is still there keeps its marker for ever. The list never changes: it says what that version did, whatever the
/// themes do now.</summary>
static class Delivered
{
    const string ShellStart = "BSC_Shell_", LightsStart = "BSC_Lights_", HiddenStart = "BSC_Hidden_", MarkerEntry = "marker";

    /// <param name="Marker">EditorID of the marker.</param>
    /// <param name="Id">Its FormID in the main plugin.</param>
    /// <param name="References">What followed it, in any plugin of ours.</param>
    public sealed record Group(string Marker, uint Id, IReadOnlyList<FormKey> References)
    {
        /// <summary>The fixture that a theme turned off on purpose, with its walls, its lights or one thing; null for a layer and for chandeliers, which every
        /// run of the works puts behind their markers anyway.</summary>
        public Fixture? Fixture
        {
            get
            {
                if (Marker.StartsWith(ShellStart, StringComparison.Ordinal)) return new Fixture(FixturePart.Shell, Marker[ShellStart.Length..]);
                if (Marker.StartsWith(LightsStart, StringComparison.Ordinal)) return new Fixture(FixturePart.Lights, Marker[LightsStart.Length..]);
                return Marker.StartsWith(HiddenStart, StringComparison.Ordinal) ? new Fixture(FixturePart.Hidden, Marker[HiddenStart.Length..].Split('_')[0], References.Single()) : null;
            }
        }
    }

    /// <summary><c>layouts/delivered.json</c>: by EditorID of the marker, its FormID, then by plugin the FormIDs of what followed it.</summary>
    public static IReadOnlyList<Group> Read() => Layout.Read<Dictionary<string, Dictionary<string, string>>>("delivered").Select(d => new Group(d.Key, Convert.ToUInt32(d.Value[MarkerEntry], 16),
        d.Value.Where(p => p.Key != MarkerEntry).SelectMany(p => p.Value.Split(' ').Select(id => new FormKey(ModKey.FromFileName(p.Key), Convert.ToUInt32(id, 16)))).ToList())).ToList();
}
