using CastleScenery;
using CastleWorks;

namespace CastleTests;

/// <summary>The Papyrus sources that the audit of the themes reads: the repository's, and, for each script of the themes that the repository does
/// not hold yet, a stand-in with the properties that the plugin gives it. Once the real scripts are there, they are read instead.</summary>
static class MiniThemeScripts
{
    /// <summary>The page literals of the configuration menu, for the menu that does not have them yet.</summary>
    public static readonly string[] Pages = ["Hall of the Dragon Hunters", "Imperial Court", "Dwemer Arcanum"];

    static readonly Lazy<string> folder = new(Write);

    /// <summary>A folder of sources, written once per run of the tests.</summary>
    public static string Folder => folder.Value;

    static readonly Dictionary<string, string> StandIns = new()
    {
        [ThemeStates.ControllerScript] = $$"""
            ScriptName BSC_DecorThemes Extends ObjectReference
            GlobalVariable Property Theme Auto
            FormList Property Themes Auto
            FormList Property Markers Auto
            FormList Property Fixtures Auto
            FormList Property Idle Auto
            FormList Property StartsOn Auto
            Message Property TryingMessage Auto
            BSC_DecorThemes Function Get() Global
            	Return Game.GetFormFromFile(0x{{Themes.ControllerId:X6}}, BSC_Hall.PluginName()) as BSC_DecorThemes
            EndFunction
            """,
        [ThemeStates.ThemeScript] = """
            ScriptName BSC_Theme Extends ObjectReference
            Int Property Number Auto
            String Property Title Auto
            FormList Property Elements Auto
            ObjectReference Property Showroom Auto
            Message Property ChosenMessage Auto
            """,
        [ThemeStates.ElementScript] = """
            ScriptName BSC_ThemeElement Extends BSC_Purchase
            Int Property Theme Auto
            ObjectReference Property Marker Auto
            FormList Property Carries Auto
            FormList Property Replaces Auto
            FormList Property Needs Auto
            """,
        ["BSC_ThemeStand"] = """
            ScriptName BSC_ThemeStand Extends BSC_Usable
            BSC_ThemeElement Property Element Auto
            Message Property AlreadyOwned Auto
            Message Property ChangedMessage Auto
            """,
        ["BSC_ThemeSelector"] = """
            ScriptName BSC_ThemeSelector Extends BSC_Usable
            Message Property Menu Auto
            """,
    };

    static string Write()
    {
        string path = Directory.CreateTempSubdirectory("bsc-theme-scripts-").FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(path, true);
        foreach (var file in Directory.GetFiles(Repository.Scripts, "*.psc")) File.Copy(file, Path.Combine(path, Path.GetFileName(file)));
        foreach (var (script, source) in StandIns)
        {
            string file = Path.Combine(path, script + ".psc");
            if (!File.Exists(file)) File.WriteAllText(file, source.ReplaceLineEndings("\r\n") + "\r\n");
        }
        string menu = Path.Combine(path, "BSC_ConfigMenu.psc");
        if (!File.ReadAllText(menu).Contains("Theme1Page"))
            File.AppendAllLines(menu, Pages.Select((title, i) => $"String Property Theme{i + 1}Page = \"{title}\" AutoReadOnly Hidden"));
        return path;
    }
}
