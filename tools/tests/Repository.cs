namespace CastleTests;

static class Repository
{
    /// <summary>The real Papyrus sources: the made-up plugins use our real scripts.</summary>
    public static string Scripts { get; } = Path.Combine(Root(), "scripts", "Source");

    public static string Tools { get; } = Path.Combine(Root(), "tools");

    /// <summary>The text of the plugins, that Spriggit reads and writes.</summary>
    public static string Plugins { get; } = Path.Combine(Root(), "plugins");

    /// <summary>What our own models, textures and materials are made from.</summary>
    public static string Assets { get; } = Path.Combine(Root(), "assets");

    /// <summary>The recipes of our own models.</summary>
    public static string Meshes { get; } = Path.Combine(Root(), "assets", "meshes", "BSC");

    static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "scripts", "Source"))) folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("the tests must run from the repository");
    }
}
