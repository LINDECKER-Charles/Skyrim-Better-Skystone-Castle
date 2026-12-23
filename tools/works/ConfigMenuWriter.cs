namespace CastleWorks;

/// <summary>The switch that shows the pages of the developer in the configuration menu: <c>set BSC_DevMenu to 1</c> in the console. 0 for everyone.</summary>
/// <remarks>A record that <c>BSC_Additions</c> looks up: the quest of the menu, which saves hold, would never receive a new property.</remarks>
static class ConfigMenuWriter
{
    public const uint SwitchId = 0x0F00A0;

    public static void Write(PluginBuilder plugin) => plugin.Global(plugin.Fixed("devmenu", SwitchId), "BSC_DevMenu");
}
