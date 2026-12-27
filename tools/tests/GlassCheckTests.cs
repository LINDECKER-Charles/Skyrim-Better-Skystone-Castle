using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Activator = Mutagen.Bethesda.Skyrim.Activator;
using Node = CastleScenery.GlassShapes.Node;

namespace CastleTests;

/// <summary>Shapes that BSC_Glass cannot change, and the names that hide them.</summary>
public class GlassCheckTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    static readonly ModKey Patch = ModKey.FromFileName("BetterSkystoneCastle-Jars.esp");
    readonly SkyrimMod patch = new(Patch, Release);

    /// A bowl of glass with a logo on a card behind it, and a red fish.
    static readonly Node[] Bowl =
    [
        Group("Bowl", 1, 2, 3), Lit("Glass"), new("Logo", true, new("Logo", null, IsCard: true), []), new("Fish", true, new("Fish", null, Colour: .8f), []),
    ];

    /// A jar: glass, soil without normals, two fireflies with the same names, and a marker that the model hides.
    static readonly Node[] Jar =
    [
        Group("Jar", 1, 2, 3, 6, 9), Lit("Glass"), Opaque("Soil", "no vertex normals"),
        Group("Bug", 4, 5), Lit("Wings"), Opaque("Light", "effect shader"),
        Group("Bug", 7, 8), Lit("Wings"), Opaque("Light", "effect shader"),
        new("EditorMarker", false, new("EditorMarker", "effect shader"), []),
    ];

    [Fact]
    public void A_shape_that_stays_opaque()
    {
        Cast("Soil", "Bug");
        Assert.Contains(Check().Problems, p => p.Contains("BSC_JAR_JarSpot: 'Light' of meshes\\jar.nif cannot turn to glass (effect shader)"));
    }

    [Fact]
    public void A_name_reaches_the_first_object_only()
    {
        Cast("Soil", "Light", "Light");
        Assert.Single(Check().Problems);
    }

    [Fact]
    public void A_node_hides_what_it_holds_and_what_was_glass_is_told()
    {
        Assert.Equal(new[] { "Soil", "Light" }, GlassShapes.After(Jar, ["bug"]).Opaque.Select(s => s.Name));
        Assert.Equal(new[] { "Wings" }, GlassShapes.After(Jar, ["bug"]).AlsoHidden);
    }

    [Fact]
    public void A_name_that_the_model_does_not_have()
    {
        Cast("Sand");
        Assert.Contains(Check().Problems, p => p.Contains("hides 'Sand', which meshes\\jar.nif does not have"));
    }

    [Fact]
    public void An_accepted_shape_is_counted_and_a_gone_one_is_told()
    {
        Cast("Soil", "Light");
        var result = Check(("BSC_JAR_JarSpot", ("Light", 1, "a firefly")));
        Assert.Empty(result.Problems);
        Assert.Equal((2, 1), (result.Hidden, result.Accepted));
        Assert.Contains(Check(("BSC_JAR_JarSpot", ("Light", 2, "fireflies"))).Problems, p => p.Contains("1 shapes named Light stay opaque, 2 were accepted"));
    }

    [Fact]
    public void A_piece_of_the_showroom_is_checked_with_its_own_names()
    {
        var stand = new Static(new(Patch, 0x810), Release) { EditorID = "Stand", Model = new Model { File = "jar.nif" } };
        patch.Statics.Add(stand);
        var piece = Place(0x811, stand.FormKey);
        piece.VirtualMachineAdapter = Scripts.Attach("BSC_GlassPiece", Scripts.Of("HiddenShapes", new[] { "Soil" }));
        Assert.Equal(2, Check().Problems.Count);
    }

    /// <summary>What the player saw in the fishbowls and in the crate of poisons: a pane at the back, and phials that kept their colours.</summary>
    [Theory]
    [InlineData("BSC_CollectionSpot", 2)]
    [InlineData("BSC_UniqueSpot", 0)] // only told: a claw is its gem
    public void A_shape_that_turns_to_glass_and_looks_odd_in_it(string script, int problems)
    {
        var cast = Cast();
        cast.Model.File = "bowl.nif";
        cast.VirtualMachineAdapter = Scripts.Attach(script);
        var result = Check();
        Assert.Equal(problems, result.Problems.Count);
        Assert.Contains(result.Problems.Concat(result.Notes), p => p.Contains("'Logo'") && p.Contains("a flat pane that only its texture cuts out"));
        Assert.Contains(result.Problems.Concat(result.Notes), p => p.Contains("'Fish'") && p.Contains("painted by its points"));
    }

    [Fact]
    public void What_would_look_odd_may_be_hidden_or_accepted()
    {
        Cast("Logo").Model.File = "bowl.nif";
        Assert.Contains("'Fish'", Assert.Single(Check().Problems));
        Assert.Empty(Check(("BSC_JAR_JarSpot", ("Fish", 1, "a gem"))).Problems);
    }

    [Theory]
    [InlineData(.45f, false)] // gilding
    [InlineData(.72f, true)]  // a phial
    public void Only_a_strong_colour_shows_on_the_glass(float colour, bool isOdd) => Assert.Equal(isOdd, new GlassShapes.Shape("Phial", null, Colour: colour).Odd != null);

    [Fact]
    public void A_model_that_no_installed_mod_ships_is_skipped_and_said_so()
    {
        Cast("Soil").Model.File = "elsewhere.nif";
        Assert.Contains(Check().Skipped, s => s.Contains(@"meshes\elsewhere.nif"));
    }

    [Fact]
    public void A_model_of_ours_that_was_not_built()
    {
        Cast("Soil").Model.File = @"BSC\elsewhere.nif";
        Assert.Contains(Check().Problems, p => p.Contains(@"meshes\bsc\elsewhere.nif is not built"));
    }

    [Fact]
    public void A_template_without_its_model()
    {
        Template("elsewhere.nif");
        Assert.Contains(Check().Problems, p => p.Contains(@"BSC_GlassTemplate: meshes\elsewhere.nif is missing"));
    }

    [Fact]
    public void A_template_that_holds_nothing_to_copy()
    {
        Template("jar.nif");
        Assert.Contains(Check().Problems, p => p.Contains("has no lit shape of type 1"));
    }

    [Fact]
    public void A_template_that_is_not_see_through()
    {
        Template("water.nif");
        Assert.Empty(Problems(0.42f));
        Assert.Contains(Problems(1), p => p.Contains("'Water' of meshes\\water.nif has an opacity of 1"));

        // The first shape of the type is the one that counts, not the bowl after it.
        IReadOnlyList<string> Problems(float opacity) => GlassCheck.Run([patch], _ => null,
            _ => [Group("Root", 1, 2), new("Water", true, new("Water", null, 1, opacity), []), new("Bowl", true, new("Bowl", null, 1, 1), [])]).Problems;
    }

    void Template(string model) => patch.Statics.Add(new Static(new(Patch, 0x820), Release) { EditorID = "BSC_GlassTemplate", Model = new Model { File = model } });

    GlassCheck.Result Check(params (string Cast, (string, int, string) Kept)[] accepted) =>
        GlassCheck.Run([patch], key => patch.Statics.FirstOrDefault(s => s.FormKey == key), path => path switch { @"meshes\jar.nif" => Jar, @"meshes\bowl.nif" => Bowl, _ => null }, accepted.ToDictionary(a => a.Cast, a => a.Kept));

    Activator Cast(params string[] hidden)
    {
        var cast = new Activator(new(Patch, 0x801), Release) { EditorID = "BSC_JAR_JarSpot", Model = new Model { File = "jar.nif" }, VirtualMachineAdapter = Scripts.Attach("BSC_CollectionSpot") };
        patch.Activators.Add(cast);
        Place(0x802, cast.FormKey).VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes", Scripts.Of("Casts", hidden.Select(_ => cast.FormKey)), Scripts.Of("Shapes", hidden));
        return cast;
    }

    PlacedObject Place(uint id, FormKey shown)
    {
        if (patch.Cells.Records.Count == 0)
        {
            var sub = new CellSubBlock { GroupType = GroupTypeEnum.InteriorCellSubBlock };
            sub.Cells.Add(new Cell(new(Patch, 0x800), Release) { EditorID = "Room" });
            var block = new CellBlock { GroupType = GroupTypeEnum.InteriorCellBlock };
            block.SubBlocks.Add(sub);
            patch.Cells.Records.Add(block);
        }
        var placed = new PlacedObject(new(Patch, id), Release);
        placed.Base.SetTo(shown);
        patch.Cells.Records[0].SubBlocks[0].Cells[0].Temporary.Add(placed);
        return placed;
    }

    static Node Group(string name, params int[] children) => new(name, true, null, children);

    static Node Lit(string name) => new(name, true, new(name, null), []);

    static Node Opaque(string name, string why) => new(name, true, new(name, why), []);
}
