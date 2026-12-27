using CastleScenery;
using Xunit;

namespace CastleTests;

/// The rooms read with the models of a player, <c>scenery.ps1 -Played</c>.
public sealed class PlayedModelsTests : IDisposable
{
    // Other tests read the same list at the same time: no other one may ask for these models.
    const string Jar = @"meshes\played\jar.nif", Lid = @"meshes\played\lid.nif", Own = @"meshes\bsc\played\jar.nif";
    readonly string folder = Directory.CreateTempSubdirectory("played").FullName;
    readonly GameFiles files;

    public PlayedModelsTests()
    {
        foreach (string path in new[] { Jar, Lid, Own }) Write("game", path);
        foreach (string mod in new[] { "winner", "loser" }) Write(mod, Jar);
        Write("loser", Lid);
        Write("winner", Own);
        files = new([], Path.Combine(folder, "game"));
        GameFiles.Played = [Path.Combine(folder, "winner"), Path.Combine(folder, "loser")];
    }

    public void Dispose()
    {
        GameFiles.Played = [];
        Directory.Delete(folder, true);
    }

    [Theory]
    [InlineData(Jar, "winner")]
    [InlineData(Lid, "loser")]
    [InlineData(Own, "game")]
    public void A_model_is_the_one_of_the_mod_that_wins_but_ours_stay_ours(string path, string from) => Assert.Equal(from, System.Text.Encoding.ASCII.GetString(files.Read(path)));

    [Fact]
    public void A_model_of_no_mod_of_the_player_is_the_one_of_the_game()
    {
        Assert.Null(files.Read(@"meshes\played\cork.nif"));
        Assert.False(files.Has(@"meshes\played\cork.nif"));
        GameFiles.Played = [];
        Assert.Equal("game"u8.ToArray(), files.Read(Jar));
    }

    void Write(string mod, string path)
    {
        string file = Path.Combine(folder, mod, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, mod);
    }
}
