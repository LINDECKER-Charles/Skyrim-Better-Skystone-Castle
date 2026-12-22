using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Loading sign of the long works (<c>BSC_Progress</c>): a quest that holds nothing but its script, which tells how far the works are,
/// darkens the screen for the large ones and watches over itself.</summary>
/// <remarks>A quest of its own rather than a second script on the works: a save attaches no new script to a quest that it already runs.</remarks>
static class ProgressWriter
{
    /// <summary>BSC_Progress looks its quest up by this FormID.</summary>
    public const uint QuestId = 0x0F0002;

    public static Quest Write(SkyrimMod mod, FormKeyStore keys)
    {
        var quest = new Quest(keys.Fixed("progress", QuestId), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_ProgressQuest", Name = "Progress of the works of Skystone Castle", Flags = HouseholdWriter.Running, QuestFormVersion = 0, NextAliasID = 0,
            VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        };
        quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Progress"));
        mod.Quests.Add(quest);
        return quest;
    }
}
