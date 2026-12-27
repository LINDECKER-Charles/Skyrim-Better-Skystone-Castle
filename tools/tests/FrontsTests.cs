using CastleContainers;

namespace CastleTests;

/// <summary>The breastplates, helmets and skulls on the containers: the player found some upside down, and others with their back to him. The lines of 0.4.2 are the ones that must not come back.</summary>
public sealed class FrontsTests
{
    static readonly Fronts Known = Fronts.Load(Repository.Assets);

    public static TheoryData<string> Recipes => new(Outputs.Of(Repository.Assets).Where(o => !Outputs.IsTexture(o.Built)).Select(o => Path.GetRelativePath(Repository.Assets, o.Recipe)));

    [Theory, MemberData(nameof(Recipes))]
    public void Every_recipe_shows_its_pieces_from_the_front(string recipe) => Known.Check(Recipe.Load(Path.Combine(Repository.Assets, recipe)));

    [Theory]
    [InlineData(@"armor\glass\m\cuirassglassgo", 84, 0, 0, "does not stand up")]
    [InlineData(@"armor\elven\m\cuirassgnd", 0, 0, 90, "does not stand up")]
    [InlineData(@"armor\elven\m\helmetgnd", 0, 0, 12, "does not face the visitor")]
    [InlineData(@"armor\hide\m\helmetheavygnd", 0, 0, -12, "does not face the visitor")]
    [InlineData(@"armor\steel\helmetsteelgo", 0, 0, 12, "does not face the visitor")]
    [InlineData(@"armor\dwarven\dwarvenhelmetgo", 0, 0, -12, "does not face the visitor")]
    [InlineData(@"armor\steel\bootssteelgo", 0, 0, 6, "does not face the visitor")]
    [InlineData("armor/elven/elvenshield", 90, 0, 0, "does not face the visitor")]
    [InlineData(@"clutter\weaponrack\wrplaque01", 0, 0, 0, "does not face the visitor")]
    [InlineData(@"clutter\bones\humanskull", 0, 0, 15, "does not face the visitor")]
    [InlineData(@"armor\circlets\circlet2_go", 0, 0, 20, "does not face the visitor")]
    public void What_the_player_saw_is_refused(string mesh, float x, float y, float z, string reason) => Assert.Contains(reason, Refused(Of(mesh, x, y, z)));

    [Theory]
    [InlineData(@"armor\steel\cuirasssteelgo", 84, 0, 0)]
    [InlineData(@"armor\elven\elvenshield", 72, 0, 180)]
    [InlineData(@"clutter\bones\humanskull", -8, 0, 165)]
    [InlineData(@"armor\steel\gauntletssteelgo", 0, 0, 0)] // Its front does not matter.
    public void What_the_player_found_right_passes(string mesh, float x, float y, float z) => Known.Check(Of(mesh, x, y, z));

    [Theory, InlineData(@"armor\daedric\daedriccuirassgo"), InlineData(@"dlc02\clothes\skaal\m\go_skaalboots"), InlineData(@"clutter\bones\trollskull")]
    public void A_piece_that_nobody_has_looked_at_is_refused(string mesh) => Assert.Contains("has no line in fronts.json", Refused(Of(mesh, 0, 0, 0)));

    [Theory, InlineData(@"armor\amuletsandrings\goldringsapphirego"), InlineData(@"clutter\basket06")]
    public void What_has_no_face_needs_no_line(string mesh) => Known.Check(Of(mesh, 0, 0, 0));

    [Fact]
    public void A_loose_piece_and_one_that_follows_a_body_lie_as_they_are() =>
        Known.Check(new([new(@"armor\steel\shield", [0, 0, 0], [8, 0, 20], Loose: true), new(@"armor\daedric\daedrichelmetgo", [0, 0, 0], Own: true)]));

    static Recipe Of(string mesh, float x, float y, float z) => new([new(mesh, [0, 0, 0], [x, y, z])]);

    static string Refused(Recipe recipe) => Assert.Throws<InvalidOperationException>(() => Known.Check(recipe)).Message;
}
