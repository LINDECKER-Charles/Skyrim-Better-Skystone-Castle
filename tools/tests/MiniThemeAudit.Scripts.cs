namespace CastleTests;

/// <summary>The Papyrus sources that the audit of the themes reads, and the titles of the menu pages they hold.</summary>
static class MiniThemeScripts
{
    /// <summary>The page literals of the configuration menu, in theme order.</summary>
    public static readonly string[] Pages = ["Hall of the Dragon Hunters", "Imperial Court", "Dwemer Arcanum"];

    /// <summary>The repository's sources.</summary>
    public static string Folder => Repository.Scripts;
}
