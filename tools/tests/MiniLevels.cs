using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary><see cref="MiniThemeAudit"/> with the levels of detail that the real writer gives it: eight big books apart on the floor of the throne room, that <c>Dragon</c>
/// carries, eight cups that nothing decides, a beam of dust and a fire that casts shadows.</summary>
sealed class MiniLevels
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const string BigBook = @"Clutter\Books\Big\Book.nif", SmallBook = @"Clutter\Small.nif", CupModel = @"Clutter\Dining Set\Cup.nif", Beam = @"Effects\FXAmbBeam01.nif";

    /// <summary>Half of the clutter at level 2, a quarter at level 3.</summary>
    static readonly Detail.Rules Rules = Detail.Rules.Parse("""
        { "shares": { "2": 0.5, "3": 0.25 }, "kinds": ["Books", "Tableware"], "least": 10, "largest": 90, "whole": [], "stays": ["candle"], "holders": [], "air": { "fxambbeam": 1 }, "last": {},
          "lights": ["FireShadow"], "twins": { "big\\book.nif": ["Clutter\\Small.nif", 0.5] } }
        """);

    public MiniThemeAudit Themes { get; } = new();
    public IReadOnlyList<PlacedObject> Books { get; }
    public IReadOnlyList<PlacedObject> Cups { get; }
    public PlacedObject Dust { get; }
    public PlacedObject Fire { get; }

    /// <param name="delivered">What a published version put behind the marker of a level, among the cups.</param>
    public MiniLevels(Func<IReadOnlyList<PlacedObject>, IReadOnlyDictionary<FormKey, int>> delivered = null)
    {
        var (book, cup, beam) = (Still(0x0F8B01, BigBook), Still(0x0F8B02, CupModel), Still(0x0F8B03, Beam));
        var fire = new FormKey(Themes.Game.ModKey, 0x0F8B04);
        Themes.Game.Lights.Set(new Light(fire, Release) { EditorID = "FireShadow", Radius = 512, Flags = Light.Flag.ShadowOmnidirectional });
        // The pile that the layer has already becomes the first of the eight.
        foreach (var pile in new[] { Themes.Books, Themes.Ours(Themes.Books) }) pile.Base.SetTo(book);
        Books = Enumerable.Range(0, 7).Select(i => Themes.Lazz(book, MiniThemeAudit.Throne + new P3Float(-1000 + 40 * i, -600, 0), Themes.BooksIdle)).Prepend(Themes.Books).ToList();
        Cups = Enumerable.Range(0, 8).Select(i => Themes.MainPiece($"cup:{i}", cup, MiniThemeAudit.Throne + new P3Float(-1000 + 40 * i, -700, 0))).ToList();
        Dust = Themes.MainPiece("dust", beam, MiniThemeAudit.Throne + new P3Float(-1000, -800, 0));
        Fire = Themes.MainPiece("fire", fire, MiniThemeAudit.Throne + new P3Float(-1000, -900, 0));
        Fire.MajorRecordFlagsRaw |= (int)PlacedObject.LightMajorFlag.NeverFades;
        Add(Themes.Dragon.Carries, Themes.BooksIdle.FormKey);
        Add(Themes.Markers, Themes.BooksIdle.FormKey);
        Themes.Idle.Items.Clear();
        (Themes.Detail, Themes.DeliveredDetail) = (Rules, delivered?.Invoke(Cups) ?? new Dictionary<FormKey, int>());

        Themes.KeepOverride.Flags |= Cell.Flag.IsInteriorCell;
        var cache = Themes.Castle.Plugins.Take(2).Append(Themes.Main).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var writer = new DetailWriter(Themes.Castle.Builder, cache, Themes.Castle.Plugins[1], [], (Themes.Showroom, MiniCastle.Here), LookOf, Rules, Themes.DeliveredDetail);
        var written = writer.Write([new(new CastleDecor.Group("Books", "Common", "ThroneRoom"), Themes.BooksIdle.FormKey)]);
        foreach (var marker in written.Until.Concat(written.Sets)) Add(Themes.Markers, marker);
        foreach (var marker in written.Until) Add(Themes.StartsOn, marker);
        foreach (var (key, id) in Themes.Castle.Keys.MainIds.Where(k => k.Key.Contains("etail:", StringComparison.Ordinal))) Themes.AddMainKey(key, id);
    }

    /// <summary>Five shapes for a big book, one for the rest, all of ten units.</summary>
    static DetailWriter.Look LookOf(string model) => new(model?.Contains("Big") == true ? 5 : 1, new(-5, -5, 0), new(5, 5, 10));

    FormKey Still(uint id, string model)
    {
        var key = new FormKey(Themes.Game.ModKey, id);
        if (Themes.Game.EnumerateMajorRecords().Any(r => r.FormKey == key)) throw new InvalidOperationException($"{key} is taken");
        Themes.Game.Statics.Set(new Static(key, Release) { EditorID = "Mini" + Path.GetFileNameWithoutExtension(model), Model = new() { File = model } });
        return key;
    }

    public static void Add(FormList list, FormKey item) => list.Items.Add(item.ToLink<ISkyrimMajorRecordGetter>());

    public FormList List(string editorId) => Themes.Main.FormLists.Single(l => l.EditorID == editorId);

    public PlacedObject Marker(string list, int index) => Themes.Placed(List(list).Items[index].FormKey);

    /// <summary>What follows a marker, as the plugin holds it.</summary>
    public IReadOnlyList<PlacedObject> Followers(PlacedObject marker) =>
        Themes.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EnableParent?.Reference.FormKey == marker.FormKey).ToList();

    /// <summary>The pieces that a state shows, among the eight books, their copies, the cups, the dust and the fires.</summary>
    public (int Big, int Small, int Cups, int Dust, int Shadows, int Plain) Shown(string state)
    {
        var on = ThemeStates.Read(Themes.Main).On(ThemeState.Parse(state));
        var shown = Themes.Main.EnumerateMajorRecords<PlacedObject>().Where(p => p.EnableParent == null || on.Contains(p.EnableParent.Reference.FormKey) != p.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))
            .Select(p => p.Base.FormKey).ToList();
        string ModelOf(FormKey key) => (Themes.Game.Statics.TryGetValue(key) ?? Themes.Main.Statics.TryGetValue(key))?.Model?.File.GivenPath ?? "";
        int Of(string model) => shown.Count(k => ModelOf(k).EndsWith(model, StringComparison.OrdinalIgnoreCase));
        return (Of(BigBook), Of(SmallBook), Of(CupModel), Of(Beam), shown.Count(k => k == Fire.Base.FormKey), shown.Count(k => Themes.Main.Lights.TryGetValue(k)?.EditorID == "BSC_Detail_FireShadow"));
    }
}
