using System.IO;
using CastleContainers;

namespace CastleTests;

/// <summary>What comes from other authors: a licence, an author, a credit and a hash for each file, or nothing is built from it.</summary>
public sealed class SourcesTests : IDisposable
{
    readonly MiniAssets mini = new();

    public void Dispose() => mini.Dispose();

    static Sources Of(Source source, string name = "Work") => new(new Dictionary<string, Source> { [name] = source });

    static Source With(SourceFile file) => MiniAssets.Sample with { Files = [file] };

    static readonly string Hash = new('a', 64);

    public static TheoryData<string> Faults => new(Faulty.Keys);

    static readonly Dictionary<string, Func<Sources>> Faulty = new()
    {
        ["no licence"] = () => Of(MiniAssets.Sample with { Licence = null }),
        ["a licence that forbids selling"] = () => Of(MiniAssets.Sample with { Licence = "CC-BY-NC-4.0" }),
        ["no author"] = () => Of(MiniAssets.Sample with { Author = " " }),
        ["no title"] = () => Of(MiniAssets.Sample with { Title = null }),
        ["no credit"] = () => Of(MiniAssets.Sample with { Credit = "" }),
        ["no page"] = () => Of(MiniAssets.Sample with { Page = null }),
        ["a page that is not https"] = () => Of(MiniAssets.Sample with { Page = "http://example.org/" }),
        ["no file"] = () => Of(MiniAssets.Sample with { Files = [] }),
        ["no hash"] = () => Of(With(new("a.png", null))),
        ["a hash in upper case"] = () => Of(With(new("a.png", new string('A', 64)))),
        ["a path out of the folder"] = () => Of(With(new("../a.png", Hash))),
        ["a path from the root"] = () => Of(With(new("/a.png", Hash))),
        ["a path with a drive"] = () => Of(With(new("C:/a.png", Hash))),
        ["a path with \\"] = () => Of(With(new(@"..\a.png", Hash))),
        ["a name that is a path"] = () => Of(MiniAssets.Sample, "../Work"),
        ["a name that is the folder above"] = () => Of(MiniAssets.Sample, ".."),
        ["neither link nor reason"] = () => Of(MiniAssets.Sample with { Manual = null }),
        ["a direct link that is not https"] = () => Of(MiniAssets.Sample with { Manual = null, Archive = "file:///C:/a.zip" }),
    };

    [Theory, MemberData(nameof(Faults))]
    public void A_faulty_source_is_refused(string fault) => Assert.Contains("sources.json, ", Assert.Throws<InvalidOperationException>(() => Faulty[fault]()).Message);

    [Fact]
    public void A_file_that_the_manifest_does_not_list_is_an_error_not_a_missing_source()
    {
        mini.Know("Work/a.png");
        Assert.False(mini.Manifest.Has("Work/a.png"));
        Assert.Throws<InvalidOperationException>(() => mini.Manifest.Has("Work/b.png"));
        Assert.Throws<InvalidOperationException>(() => mini.Manifest.Has("Other/a.png"));
        Assert.Throws<InvalidOperationException>(() => mini.Manifest.Has("Work"));
    }

    [Fact]
    public void A_source_without_one_of_its_files_is_missing()
    {
        mini.Add("Work/a.gltf", "{}");
        Assert.True(mini.Manifest.Has("Work/a.gltf"));
        mini.Know("Work/a.bin");
        Assert.False(mini.Manifest.Has("Work/a.gltf"));
    }

    [Fact]
    public void A_picture_of_our_own_needs_no_source_and_no_credit()
    {
        string folder = Directory.CreateTempSubdirectory("bsc-pictures").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "Sky.png"), [1, 2, 3]);
            var sources = new Sources(new Dictionary<string, Source>(), null, folder);
            Assert.True(sources.Has("pictures/Sky.png"));
            Assert.Equal(new byte[] { 1, 2, 3 }, sources.Read("pictures/Sky.png"));
            Assert.Equal(64, sources.HashOf("pictures/Sky.png").Length);
            Assert.Empty(sources.UsedBy(["pictures/Sky.png"]));
            Assert.Throws<InvalidOperationException>(() => sources.Has("pictures/Night.png"));
            Assert.Throws<InvalidOperationException>(() => sources.Has("pictures/../Sky.png"));
            Assert.Throws<InvalidOperationException>(() => Of(MiniAssets.Sample, "pictures"));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Credits_name_the_work_its_author_its_licence_and_its_page()
    {
        string text = Sources.Credits([KeyValuePair.Create("Sky", MiniAssets.Sample with { Title = "Sky | Night", Licence = "CC-BY-4.0" })]);
        Assert.Contains(@"| [Sky \| Night](https://example.org/work) | Someone | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | Work by Someone |", text);
    }

    /// Reading the manifest refuses a source without a licence, an author or a credit; reading the recipes, a source that it does not have.
    [Fact]
    public void Every_source_in_use_is_credited()
    {
        string root = Path.Combine(Repository.Tools, "..");
        var used = Outputs.SourcesOf(Path.Combine(root, "assets"));
        Assert.NotEmpty(used);
        Assert.True(Sources.Credits(used) == File.ReadAllText(Path.Combine(root, "docs", "CREDITS.md")).ReplaceLineEndings("\n"), "docs/CREDITS.md is not up to date: run tools/containers.ps1 -Credits");
    }

    /// A source without a recipe is a licence and a link to look after for nothing.
    [Fact]
    public void Every_source_of_the_manifest_is_in_use()
    {
        string assets = Path.Combine(Repository.Tools, "..", "assets");
        var listed = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, Source>>(File.ReadAllText(Path.Combine(assets, "sources.json")), Recipe.Format);
        Assert.Empty(listed.Keys.Except(Outputs.SourcesOf(assets).Select(s => s.Key)));
    }

    /// The credit of a source that asks for one is a condition of its licence: a page of the mod has to carry it too.
    [Fact]
    public void A_source_that_asks_for_credit_says_so_in_its_note() =>
        Assert.All(Outputs.SourcesOf(Path.Combine(Repository.Tools, "..", "assets")).Where(s => s.Value.Licence.StartsWith("CC-BY")), s => Assert.False(string.IsNullOrEmpty(s.Value.Note), s.Key));
}
