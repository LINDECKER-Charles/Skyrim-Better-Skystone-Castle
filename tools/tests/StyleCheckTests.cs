using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>What the themes, the Deep Armory and the showroom place looks like Skyrim, whoever made the model, and moves if it should.</summary>
public class StyleCheckTests
{
    const string Ours = @"meshes\bsc\deep\arm.nif", Theirs = @"meshes\clutter\urn.nif", Oak = @"textures\bsc\oak.dds", Iron = @"textures\clutter\iron.dds";

    readonly MiniCastle castle = new();
    readonly MiniThemes themes;
    readonly Cell room;
    readonly Dictionary<string, StyleCheck.Look> looks = new() { [Ours] = new([Iron], false), [Theirs] = new([@"textures\clutter\urn.dds"], false) };
    uint next = 0x030F00;

    public StyleCheckTests()
    {
        themes = castle.AddThemes();
        room = MiniCastle.AddCell(castle.Main, new Cell(Next(), SkyrimRelease.SkyrimSE) { EditorID = StyleCheck.DeepArmory, Flags = Cell.Flag.IsInteriorCell });
    }

    FormKey Next() => new(castle.Main.ModKey, next++);

    IReadOnlyList<StyleCheck.Finding> Findings => StyleCheck.Run(castle.Main, path => path.StartsWith(@"textures\clutter\"), looks.GetValueOrDefault).Findings
        .Where(f => f.Model is Ours or Theirs).ToList();

    Static Piece(string model, string name = "BSC_Test", Cell cell = null, FormKey? marker = null)
    {
        var piece = new Static(Next(), SkyrimRelease.SkyrimSE) { EditorID = name, Model = new Model { File = model[@"meshes\".Length..] } };
        castle.Main.Statics.Add(piece);
        var placed = new PlacedObject(Next(), SkyrimRelease.SkyrimSE) { Placement = new Placement() };
        placed.Base.SetTo(piece.FormKey);
        if (marker != null) placed.EnableParent = CastleWorks.PluginBuilder.Follow(marker.Value);
        (cell ?? room).Temporary.Add(placed);
        return piece;
    }

    void Dress(Static piece, string texture)
    {
        var set = new TextureSet(Next(), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Skin", Diffuse = texture[@"textures\".Length..] };
        castle.Main.TextureSets.Add(set);
        piece.Model.AlternateTextures = [new AlternateTexture { Name = "Shape", Index = 0, NewTexture = set.FormKey.ToLink<ITextureSetGetter>() }];
    }

    [Fact]
    public void A_model_of_ours_in_the_textures_of_the_game_has_no_problem()
    {
        Piece(Ours);
        Assert.Empty(Findings);
    }

    [Fact]
    public void A_model_of_ours_in_a_texture_of_ours()
    {
        looks[Ours] = new([Iron, Oak, @"textures\bsc\oak_n.dds"], false);
        Piece(Ours);
        var finding = Assert.Single(Findings);
        Assert.Equal([Oak], finding.Strange);
        Assert.Equal($"{Ours} (BSC_Test), placed by {StyleCheck.DeepArmory}: not of Skyrim: {Oak}", finding.ToString());
    }

    /// <summary>What a mod of the player or our build has is no texture of the game.</summary>
    [Fact]
    public void A_model_of_the_game_in_a_texture_set_of_ours()
    {
        Dress(Piece(Theirs), Oak);
        Assert.Equal([Oak], Assert.Single(Findings).Strange);
    }

    [Fact]
    public void A_model_of_the_game_in_another_of_its_textures_has_no_problem()
    {
        Dress(Piece(Theirs), Iron);
        Assert.Empty(Findings);
    }

    /// <summary>Its own file may be missing in the game: that is no doing of ours.</summary>
    [Fact]
    public void A_model_of_the_game_as_it_is_has_no_problem()
    {
        looks[Theirs] = new([@"textures\lost\urn.dds"], false);
        Piece(Theirs);
        Assert.Empty(Findings);
    }

    /// <summary>A theme is told by the marker, wherever it places the piece; the rooms that no theme makes are not judged.</summary>
    [Fact]
    public void The_piece_of_an_element_names_it()
    {
        looks[Ours] = new([Oak], false);
        Piece(Ours, cell: castle.Hall);
        Assert.Empty(Findings);
        var element = ThemeStates.Read(castle.Main).Themes[0].Elements[0];
        Piece(Ours, cell: castle.Hall, marker: element.Marker);
        Assert.Equal([$"Hunters.{element.Key}"], Assert.Single(Findings).Places);
    }

    [Fact]
    public void Textures_that_are_allowed()
    {
        looks[Ours] = new(StyleCheck.Allowed.Keys.Select(a => a + ".dds").ToList(), false);
        Piece(Ours);
        Assert.Empty(Findings);
    }

    /// <summary>A behaviour graph needs a movable static; the glass of the showroom only shows what is for sale.</summary>
    [Theory]
    [InlineData("BSC_Test", true)]
    [InlineData("BSC_Cast_Test", false)]
    public void A_static_that_should_move(string name, bool told)
    {
        looks[Ours] = new([Iron], true);
        Piece(Ours, name);
        if (told) Assert.True(Assert.Single(Findings).IsStill);
        else Assert.Empty(Findings);
    }

    [Fact]
    public void A_movable_static_with_a_behaviour_graph_has_no_problem()
    {
        looks[Ours] = new([Iron], true);
        var piece = new MoveableStatic(Next(), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Flag", Model = new Model { File = Ours[@"meshes\".Length..] } };
        castle.Main.MoveableStatics.Add(piece);
        var placed = new PlacedObject(Next(), SkyrimRelease.SkyrimSE) { Placement = new Placement() };
        placed.Base.SetTo(piece.FormKey);
        room.Temporary.Add(placed);
        Assert.Empty(Findings);
    }
}
