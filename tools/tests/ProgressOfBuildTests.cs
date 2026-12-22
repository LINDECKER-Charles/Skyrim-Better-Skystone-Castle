using System.IO;
using CastleContainers;

namespace CastleTests;

/// <summary>A build that goes wrong says where, and one with stand-ins of the base game is marked.</summary>
public sealed class ProgressOfBuildTests : IDisposable
{
    readonly string data = Directory.CreateTempSubdirectory("built").FullName;
    readonly List<string> fallbacks = [];

    string Marker => Path.Combine(data, Progress.Marker);

    public void Dispose() => Directory.Delete(data, true);

    Progress Build() => new(data, data, fallbacks);

    [Fact]
    public void A_recipe_that_fails_in_any_way_does_not_stop_the_others()
    {
        var progress = Build();
        bool isNextBuilt = false;
        progress.Try("a.json", () => throw new NullReferenceException());
        progress.Try("b.json", () => throw new InvalidOperationException("a reason"));
        progress.Try("c.json", () => isNextBuilt = true);
        Assert.True(isNextBuilt);
        Assert.False(progress.Finish());
    }

    [Fact]
    public void Stand_ins_mark_the_build_at_once_even_when_the_recipe_then_fails()
    {
        Build().Try("a.json", () =>
        {
            fallbacks.Add("material Oak: stone");
            throw new InvalidOperationException("a reason");
        });
        Assert.Contains("material Oak: stone", File.ReadAllText(Marker));
    }

    [Fact]
    public void Only_a_whole_build_from_the_real_sources_takes_the_marker_away()
    {
        File.WriteAllText(Marker, "an earlier build");
        var broken = Build();
        broken.Try("a.json", () => throw new InvalidOperationException("a reason"));
        Assert.False(broken.Finish());
        Assert.True(File.Exists(Marker));

        var whole = Build();
        whole.Try("a.json", () => { });
        Assert.True(whole.Finish());
        Assert.False(File.Exists(Marker));
    }
}
