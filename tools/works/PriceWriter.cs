using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The level of the prices, which the player chooses in the configuration menu (<c>BSC_PriceLevel</c>), and what the castle itself needs to follow it. It is sold by
/// a sign of Skystone Castle, whose question has its price written in full: each other level brings a question of its own, which <c>BSC_Castle</c> gives to the sign in
/// the game. Nothing of that plugin is taken nor changed here.</summary>
static class PriceWriter
{
    /// <summary>The scripts look these up. The questions follow each other in the order of the levels, from 1 on.</summary>
    public const uint LevelId = 0x0F0360, FirstQuestionId = 0x0F0361;

    /// <summary>The sign that sells the castle, and what it asks for.</summary>
    public static readonly FormKey Sign = FormKey.Factory("7992C1:SkystoneCastle.esp");
    public const int CastlePrice = 60000;

    /// <summary>Percentage of each level, by its number: as made, very high, low, medium.</summary>
    public static readonly IReadOnlyList<int> Percents = [100, 200, 25, 50];

    /// <summary>What <c>BSC_PriceLevel.PriceAt</c> answers; the tests compare them over every price.</summary>
    public static int PriceAt(int level, int price)
    {
        if (Percents[level] == 100 || price <= 0) return price;
        int hundredths = price * Percents[level], step = hundredths < 10000 ? 5 : hundredths < 100000 ? 25 : 50;
        return Math.Max(1, (hundredths + step * 50) / (step * 100) * step);
    }

    /// <param name="cell">The one of the sign, which loads with it.</param>
    /// <param name="sign">Where it stands.</param>
    public static void Write(PluginBuilder plugin, Cell cell, P3Float sign)
    {
        plugin.Global(plugin.Fixed("pricelevel", LevelId), "BSC_PriceLevel");
        // The sign pays on its first button, whatever the question.
        for (int level = 1; level < Percents.Count; level++)
            plugin.Message(plugin.Fixed($"msg:CastlePrice{level}", FirstQuestionId + (uint)level - 1), $"BSC_CastlePrice{level}",
                FormattableString.Invariant($"This castle is for sale, with its key and its deed.\n\nPrice: {PriceAt(level, CastlePrice):N0} gold."), "Skystone Castle", "Buy the castle", "Not now");
        plugin.Place(cell, plugin.Key("ref:SignPrice"), PluginBuilder.Marker, sign, default, editorId: "BSC_SignPrice").VirtualMachineAdapter = Scripts.Attach("BSC_SignPrice");
    }
}
