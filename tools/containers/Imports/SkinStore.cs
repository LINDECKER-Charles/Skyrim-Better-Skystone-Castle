using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CastleContainers;

/// <summary>Textures of the materials kept from one build to the next: encoding a hundred of them takes minutes, and few change.</summary>
/// <param name="folder">Nothing else is kept there.</param>
sealed class SkinStore(string folder)
{
    /// What the shader takes from the pictures: written last, so that its presence says that the rest is whole.
    const string Shader = "shader.json";
    static readonly TimeSpan Kept = TimeSpan.FromDays(3);
    const int Tries = 20;
    static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

    /// <summary>Copies the textures into <paramref name="data"/>, made anew when the recipe, a picture or the tool has changed.</summary>
    /// <param name="hashes">SHA-256 of the pictures of the recipe.</param>
    /// <param name="make">Writes the textures into the folder that it is given, laid out like the game's data.</param>
    public GameSkin Get(string path, SkinRecipe recipe, IEnumerable<string> hashes, Func<string, GameSkin> make, string data)
    {
        string kept = Path.Combine(folder, Key(path, recipe, hashes)), shader = Path.Combine(kept, Shader);
        if (!File.Exists(shader))
        {
            // Two builds may run at once: each makes its own, and the first to finish keeps it.
            string draft = $"{kept}.{Environment.ProcessId}";
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(draft).FullName, Shader), JsonSerializer.Serialize(make(draft).ByPictures));
            try { Move(draft, kept, shader); }
            catch (IOException) when (File.Exists(shader)) { Directory.Delete(draft, true); }
        }
        Directory.SetLastWriteTimeUtc(kept, DateTime.UtcNow);
        foreach (string file in Directory.GetFiles(kept, "*.dds", SearchOption.AllDirectories))
        {
            string target = Path.Combine(data, Path.GetRelativePath(kept, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(file, target, true);
        }
        return GameSkin.Again(path, recipe, JsonSerializer.Deserialize<GameSkin.Shader>(File.ReadAllText(shader)));
    }

    /// <summary>What has just been written may still be open in the antivirus for a moment: Windows then refuses to rename its folder.</summary>
    static void Move(string draft, string kept, string shader)
    {
        for (int left = Tries; ; left--)
        {
            try { Directory.Move(draft, kept); return; }
            catch (IOException) when (left > 1 && !File.Exists(shader)) { Thread.Sleep(Pause); }
        }
    }

    /// <summary>Forgets what no build has used for days.</summary>
    public void Clean()
    {
        if (!Directory.Exists(folder)) return;
        foreach (string old in Directory.GetDirectories(folder).Where(d => DateTime.UtcNow - Directory.GetLastWriteTimeUtc(d) > Kept)) Directory.Delete(old, true);
    }

    static string Key(string path, SkinRecipe recipe, IEnumerable<string> hashes)
    {
        string made = string.Join('\n', hashes.Prepend(JsonSerializer.Serialize(recipe)).Prepend(path).Prepend(typeof(SkinStore).Assembly.ManifestModule.ModuleVersionId.ToString()));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(made)))[..32];
    }
}
