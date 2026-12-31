using System.Text.Json;
using CastleWorks;
using Mutagen.Bethesda.Plugins;

namespace CastleTests;

/// <summary>FormIDs of the works: a save knows a record by its number, so a number never moves and is never given twice.</summary>
public sealed class FormKeyStoreTests : IDisposable
{
    static readonly ModKey Mod = ModKey.FromFileName("BetterSkystoneCastle.esp");
    readonly string folder = Directory.CreateTempSubdirectory("formkeys-").FullName;
    readonly string file;

    public FormKeyStoreTests() => file = Path.Combine(folder, "formkeys.json");
    public void Dispose() => Directory.Delete(folder, true);

    string ThemeFile(string theme) => Path.Combine(folder, FormKeyStore.Folder, theme + ".json");

    void WriteTheme(string theme, Dictionary<string, uint> ids)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile(theme)));
        File.WriteAllText(ThemeFile(theme), JsonSerializer.Serialize(ids));
    }

    [Fact]
    public void Numbers_follow_one_another_from_the_first()
    {
        var keys = new FormKeyStore(file, Mod);
        Assert.Equal(FormKeyStore.First, keys["quest"].ID);
        Assert.Equal(FormKeyStore.First + 1, keys["other"].ID);
        Assert.Equal(FormKeyStore.First + 2, keys.Next);
    }

    [Fact]
    public void A_name_keeps_its_number_whatever_the_order()
    {
        var first = new FormKeyStore(file, Mod);
        var (a, b) = (first["a"], first["b"]);
        first.Save();

        var next = new FormKeyStore(file, Mod);
        Assert.Equal(b, next["b"]);
        Assert.Equal(a, next["a"]);
    }

    /// <summary>The walls in the textures of a theme are gone since 2026-12-22, and a save holds many of them as disabled: their keys stay in the files, so that no
    /// run gives their numbers to anything new.</summary>
    [Fact]
    public void The_files_of_the_project_keep_the_numbers_that_are_gone()
    {
        var keys = new FormKeyStore(Path.Combine(Repository.Tools, "works", "formkeys.json"), Mod);
        var known = keys.MainIds.Values.Concat(keys.ThemeIds.Values.SelectMany(t => t.Values)).ToHashSet();
        // Below the works, the numbers come from the Creation Kit, as the references of the first crafting wing: no run gives them, they cannot have a key,
        // and the audit keeps the next FormID of the plugin past them.
        Assert.Empty(Retired.Read()[Mod].Where(id => id >= FormKeyStore.First).Except(known));
        Assert.Equal(1829, Retired.Read().Where(p => p.Key != Mod).Sum(p => p.Value.Count));
    }

    [Fact]
    public void The_number_of_a_removed_record_is_not_given_again()
    {
        var first = new FormKeyStore(file, Mod);
        var gone = first["gone"];
        first.Save();

        var next = new FormKeyStore(file, Mod);
        Assert.NotEqual(gone, next["new"]);
        Assert.Equal(new[] { "gone" }, next.Unused);
        next.Save();
        Assert.Equal(gone, new FormKeyStore(file, Mod)["gone"]);
    }

    [Fact]
    public void Two_records_cannot_share_a_name()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys["a"];
        Assert.Throws<InvalidOperationException>(() => keys["a"]);
    }

    [Fact]
    public void A_number_that_scripts_look_up_does_not_move_the_others()
    {
        var keys = new FormKeyStore(file, Mod);
        var first = keys["first"];
        Assert.Equal(FormKeyStore.LookedUp, keys.Fixed("looked up", FormKeyStore.LookedUp).ID);
        Assert.Equal(first.ID + 1, keys["next"].ID);
        Assert.InRange(keys.Next, FormKeyStore.First, FormKeyStore.LookedUp - 1);
    }

    [Fact]
    public void A_number_that_scripts_look_up_is_kept_from_one_run_to_the_next()
    {
        var first = new FormKeyStore(file, Mod);
        _ = first.Fixed("looked up", FormKeyStore.LookedUp);
        first.Save();

        var next = new FormKeyStore(file, Mod);
        Assert.Equal(FormKeyStore.LookedUp, next.Fixed("looked up", FormKeyStore.LookedUp).ID);
        Assert.Equal(FormKeyStore.First, next["new"].ID);
    }

    [Fact]
    public void A_number_that_scripts_look_up_is_never_below_their_range() =>
        Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod).Fixed("looked up", FormKeyStore.LookedUp - 1));

    [Fact]
    public void A_number_that_scripts_look_up_belongs_to_one_record()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys.Fixed("one", FormKeyStore.LookedUp);
        Assert.Contains("belongs to one", Assert.Throws<InvalidOperationException>(() => keys.Fixed("other", FormKeyStore.LookedUp)).Message);
    }

    [Fact]
    public void A_record_that_scripts_look_up_keeps_its_number()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys.Fixed("one", FormKeyStore.LookedUp);
        Assert.Contains("already has", Assert.Throws<InvalidOperationException>(() => keys.Fixed("one", FormKeyStore.LookedUp + 1)).Message);
    }

    [Fact]
    public void A_theme_scope_never_holds_a_number_that_scripts_look_up() =>
        Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod).For("Hunters", 1).Fixed("one", FormKeyStore.LookedUp));

    [Fact]
    public void The_blocks_of_the_themes_follow_the_main_one()
    {
        Assert.Equal((0x030000u, 0x037FFFu), FormKeyStore.BlockOf(1));
        Assert.Equal((0x038000u, 0x03FFFFu), FormKeyStore.BlockOf(2));
        Assert.Equal((0x040000u, 0x047FFFu), FormKeyStore.BlockOf(3));
        Assert.Equal(0x048000u, FormKeyStore.ThemesEnd);
        Assert.True(FormKeyStore.MainLast < FormKeyStore.ThemesFirst);
        Assert.Throws<InvalidOperationException>(() => FormKeyStore.BlockOf(4));
        Assert.Equal(new[] { 0, 1, 1, 2, 3, 0 }, new[] { 0x02FFFFu, 0x030000u, 0x037FFFu, 0x038000u, 0x047FFFu, 0x048000u }.Select(FormKeyStore.ThemeOf));
    }

    [Fact]
    public void A_theme_scope_prefixes_its_names_and_allocates_in_its_block()
    {
        var keys = new FormKeyStore(file, Mod);
        var imperial = keys.For("Imperial", 2);
        Assert.Equal("theme:Imperial:", imperial.Prefix);
        Assert.Equal(0x038000u, imperial["ref:Court"].ID);
        Assert.Equal(0x038001u, imperial["marker:Court"].ID);
        Assert.Equal(FormKeyStore.First, keys["main"].ID);
        keys.Save();

        var saved = JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(ThemeFile("Imperial")));
        Assert.Equal(new Dictionary<string, uint> { ["theme:Imperial:marker:Court"] = 0x038001, ["theme:Imperial:ref:Court"] = 0x038000 }, saved);
        Assert.DoesNotContain("theme:", File.ReadAllText(file));
    }

    [Fact]
    public void A_theme_keeps_its_numbers_from_one_run_to_the_next()
    {
        var first = new FormKeyStore(file, Mod);
        var court = first.For("Imperial", 2)["ref:Court"];
        first.Save();

        var next = new FormKeyStore(file, Mod);
        var scope = next.For("Imperial", 2);
        Assert.Equal(0x038001u, scope["new"].ID);
        Assert.Equal(court, scope["ref:Court"]);
    }

    [Fact]
    public void Lookups_reach_every_file()
    {
        var first = new FormKeyStore(file, Mod);
        var gear = first.For("Dwemer", 3)["piece:Gear:gear"];
        var layer = first["marker:Layer:Carpets.Built@ThroneRoom"];
        first.Save();

        var next = new FormKeyStore(file, Mod);
        Assert.Equal(gear, next.Find("theme:Dwemer:piece:Gear:gear"));
        Assert.Equal(layer, next.Find("marker:Layer:Carpets.Built@ThroneRoom"));
        Assert.Null(next.Find("theme:Dwemer:piece:Gear:none"));
        Assert.Null(next.Find("theme:Hunters:anything"));
        Assert.Equal(gear, next["theme:Dwemer:piece:Gear:gear"]);
        Assert.Equal(new[] { "marker:Layer:Carpets.Built@ThroneRoom" }, next.Unused);
    }

    [Fact]
    public void A_scope_never_creates_a_key_of_another_file()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys.For("Hunters", 1);
        Assert.Contains("scope of its file", Assert.Throws<InvalidOperationException>(() => keys["theme:Hunters:new"]).Message);
        Assert.Contains("no block", Assert.Throws<InvalidOperationException>(() => keys["theme:Dwemer:new"]).Message);
    }

    [Fact]
    public void A_full_block_stops_the_run()
    {
        var (first, last) = FormKeyStore.BlockOf(1);
        WriteTheme("Hunters", new() { ["theme:Hunters:last"] = last });
        var scope = new FormKeyStore(file, Mod).For("Hunters", 1);
        Assert.Contains("full", Assert.Throws<InvalidOperationException>(() => scope["one more"]).Message);
        Assert.True(first < last);
    }

    [Fact]
    public void A_full_main_block_stops_the_run()
    {
        File.WriteAllText(file, JsonSerializer.Serialize(new Dictionary<string, uint> { ["last"] = FormKeyStore.MainLast, ["looked up"] = FormKeyStore.LookedUp }));
        Assert.Contains("full", Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod)["one more"]).Message);
    }

    [Fact]
    public void A_theme_keeps_its_number()
    {
        WriteTheme("Hunters", new() { ["theme:Hunters:ref"] = 0x030004 });
        var keys = new FormKeyStore(file, Mod);
        Assert.Throws<InvalidOperationException>(() => keys.For("Hunters", 2));
        Assert.Equal(0x030005u, keys.For("Hunters", 1)["next"].ID);
        Assert.Contains("both have number 1", Assert.Throws<InvalidOperationException>(() => keys.For("Dwemer", 1)).Message);
    }

    [Theory]
    [InlineData("Hunters", "theme:Hunters:a", 0x02FFFFu, "one theme block")]
    [InlineData("Hunters", "theme:Hunters:a", 0x048000u, "one theme block")]
    [InlineData("Hunters", "theme:Imperial:a", 0x030000u, "does not start with")]
    [InlineData("hunters", "theme:hunters:a", 0x030000u, "not a theme key")]
    public void A_theme_file_is_refused_when_it_breaks_its_rules(string theme, string key, uint id, string problem)
    {
        WriteTheme(theme, new() { [key] = id });
        Assert.Contains(problem, Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod)).Message);
    }

    [Fact]
    public void A_theme_file_with_numbers_of_two_blocks_is_refused()
    {
        WriteTheme("Hunters", new() { ["theme:Hunters:a"] = 0x030000, ["theme:Hunters:b"] = 0x038000 });
        Assert.Contains("one theme block", Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod)).Message);
    }

    [Fact]
    public void The_main_file_holds_no_key_of_a_theme_nor_of_its_blocks()
    {
        File.WriteAllText(file, JsonSerializer.Serialize(new Dictionary<string, uint> { ["theme:Hunters:a"] = 0x020000 }));
        Assert.Contains("file of its theme", Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod)).Message);
        File.WriteAllText(file, JsonSerializer.Serialize(new Dictionary<string, uint> { ["a"] = 0x030000 }));
        Assert.Contains("outside", Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod)).Message);
    }

    [Fact]
    public void A_number_is_given_once_across_the_files()
    {
        File.WriteAllText(file, JsonSerializer.Serialize(new Dictionary<string, uint> { ["looked up"] = FormKeyStore.LookedUp }));
        WriteTheme("Hunters", new() { ["theme:Hunters:a"] = 0x030000 });
        WriteTheme("Imperial", new() { ["theme:Imperial:a"] = 0x030000 });
        Assert.Contains("is given to", Assert.Throws<InvalidOperationException>(() => new FormKeyStore(file, Mod)).Message);
    }

    [Fact]
    public void A_reserved_key_keeps_its_number_and_may_still_get_its_record()
    {
        var keys = new FormKeyStore(file, Mod);
        var reserved = keys.Reserve("marker:Layer:Carpets.Red@Library");
        var other = keys["other"];
        Assert.Equal(reserved, keys.Reserve("marker:Layer:Carpets.Red@Library"));
        Assert.Equal(reserved, keys["marker:Layer:Carpets.Red@Library"]);
        Assert.Equal(reserved.ID + 1, other.ID);
        keys.Save();

        var next = new FormKeyStore(file, Mod);
        _ = next.Reserve("marker:Layer:Carpets.Red@Library");
        Assert.Equal(new[] { "other" }, next.Unused);
    }

    [Fact]
    public void A_theme_without_keys_gets_no_file()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys.For("Hunters", 1);
        keys.Save();
        Assert.False(Directory.Exists(Path.Combine(folder, FormKeyStore.Folder)));
    }

    [Fact]
    public void The_next_FormID_of_the_plugin_lies_past_the_blocks_and_every_key()
    {
        var keys = new FormKeyStore(file, Mod);
        _ = keys["main"];
        _ = keys.Fixed("looked up", FormKeyStore.LookedUp);
        Assert.Equal(0x048000u, keys.NextFormID);
        _ = keys.For("Dwemer", 3)["piece"];
        Assert.Equal(0x048000u, keys.NextFormID);

        WriteTheme("Dwemer", new() { ["theme:Dwemer:last"] = 0x047FFF });
        Assert.Equal(0x048000u, new FormKeyStore(file, Mod).NextFormID);
    }

    // ---- The patches that the works write

    static readonly ModKey Patch = ModKey.FromFileName("BetterSkystoneCastle-Skulls.esp");
    string PatchFile => Path.Combine(folder, FormKeyStore.Folder, FormKeyStore.Patches, "Skulls.json");

    [Fact]
    public void A_patch_counts_from_the_first_number_of_a_light_plugin()
    {
        var keys = FormKeyStore.OfPatch(PatchFile, Patch);
        Assert.Equal(new FormKey(Patch, 0x800), keys.Fixed("chest", 0x800));
        Assert.Equal(new FormKey(Patch, 0x801), keys["piece"]);
        Assert.Equal(0x802u, keys.NextFormID);
        keys.Save();
        var next = FormKeyStore.OfPatch(PatchFile, Patch);
        Assert.Equal((0x802u, 0x801u), (next["other"].ID, next["piece"].ID));
        Assert.Equal(["chest"], next.Unused);
    }

    [Fact]
    public void A_patch_stops_at_the_last_number_of_a_light_plugin()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PatchFile));
        File.WriteAllText(PatchFile, """{"last": 4095}""");
        Assert.Throws<InvalidOperationException>(() => FormKeyStore.OfPatch(PatchFile, Patch)["one more"]);
        File.WriteAllText(PatchFile, """{"beyond": 4096}""");
        Assert.Throws<InvalidOperationException>(() => FormKeyStore.OfPatch(PatchFile, Patch));
        File.WriteAllText(PatchFile, """{"one": 2049, "two": 2049}""");
        Assert.Throws<InvalidOperationException>(() => FormKeyStore.OfPatch(PatchFile, Patch));
    }

    /// <summary>Their folder lies among the files of the themes, and is none of them.</summary>
    [Fact]
    public void The_main_store_leaves_the_patches_alone()
    {
        var patch = FormKeyStore.OfPatch(PatchFile, Patch);
        _ = patch["piece"];
        patch.Save();
        Assert.Empty(new FormKeyStore(file, Mod).Unused);
    }

    [Fact]
    public void The_versioned_files_give_each_number_once_and_keep_to_their_blocks()
    {
        string main = Path.Combine(Repository.Tools, "works", "formkeys.json");
        var keys = new FormKeyStore(main, Mod); // Refuses a stray key, a number outside its block or given twice.
        var ids = JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(main));
        Assert.Equal(FormKeyStore.First, ids["quest"]);
        Assert.All(ids.Values, id => Assert.True(id is >= FormKeyStore.First and <= FormKeyStore.MainLast or >= FormKeyStore.LookedUp, $"{id:X6}"));
        Assert.True(keys.NextFormID >= FormKeyStore.ThemesEnd);
    }
}
