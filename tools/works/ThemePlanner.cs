using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using static CastleWorks.CastleDecor;

namespace CastleWorks;

/// <summary>Works out what each element of each theme shows, copies and hides, and refuses a theme file that does not fit the castle, before
/// anything is placed. Every refusal is listed at once.</summary>
sealed class ThemePlanner
{
    /// <summary>Most radius of the light of a sample: base and reference together.</summary>
    public const float SampleLightRadius = 256;

    readonly CastleDecorWriter decor;
    readonly Zones zones;
    readonly ILinkCache cache;
    readonly Showroom showroom;
    readonly Func<string, bool> meshExists;
    readonly int elements;

    /// <summary>Elements of each theme.</summary>
    public int Elements => elements;
    readonly List<string> problems = new();
    readonly HashSet<string> told = new();

    /// <summary>A copy of one of Lazz's family pieces under a new base.</summary>
    public sealed record Copy(CastleDecorWriter.Placed Original, FormKey Base, P3Float Position, P3Float Rotation, float Scale);

    /// <summary>A copy of one of Lazz's lights under a new base, at its place.</summary>
    /// <param name="Radius">Of the copy: the original's own unless the rule gives one.</param>
    public sealed record Relit(CastleDecorWriter.Lamp Light, FormKey Base, float? Radius, float? Fade);

    public sealed record NewPiece(Themes.Piece Piece, string Cell, string Zone);

    /// <summary>The air of a whole cell.</summary>
    public sealed record RoomAir(string Cell, Themes.Fog Fog, FormKey? Light);

    /// <param name="Carries">Layers it shows, originals and variants, by name.</param>
    /// <param name="Replaces">Fixtures it hides, those of the file and those the writer derives.</param>
    /// <param name="Airs">The cells whose fog and light it changes, once each.</param>
    /// <param name="Zones">Every zone it brings something into, or shows something of.</param>
    /// <param name="Needs">The sections to own before it can be bought: see <see cref="NeedsOf"/>.</param>
    /// <param name="Hides">Things of the bare castle that go while it shows.</param>
    public sealed record ElementPlan(Themes.Element Element, IReadOnlyList<Group> Carries, IReadOnlyList<Fixture> Replaces, IReadOnlyList<Copy> Restyles,
        IReadOnlyList<Relit> Relights, IReadOnlyList<NewPiece> Pieces, IReadOnlyList<RoomAir> Airs, IReadOnlyList<string> Zones, IReadOnlyList<string> Needs,
        IReadOnlyList<CastleDecorWriter.Thing> Hides);

    public sealed record ThemePlan(Themes.Theme Theme, IReadOnlyList<ElementPlan> Elements);

    /// <param name="meshExists">True for a model under meshes that the game's or the castle's archives hold.</param>
    /// <param name="elements">Elements of each theme: <see cref="Themes.Elements"/>, fewer in tests.</param>
    public ThemePlanner(CastleDecorWriter decor, Zones zones, ILinkCache cache, Showroom showroom, Func<string, bool> meshExists, int elements = Themes.Elements) =>
        (this.decor, this.zones, this.cache, this.showroom, this.meshExists, this.elements) = (decor, zones, cache, showroom, meshExists, elements);

    /// <summary>The records that the themes borrow from.</summary>
    public ILinkCache Masters => cache;

    /// <summary>Every light of each zone that some element of some theme relights: an element that relights a zone relights all of them.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<CastleDecorWriter.Lamp>> Lights { get; private set; } = new Dictionary<string, IReadOnlyList<CastleDecorWriter.Lamp>>();

    Dictionary<object, List<CastleDecorWriter.Thing>> hides;

    /// <summary><c>NullTextureSet</c>, which the program of the game makes itself: Skyrim.esm has no record of it. The castle's gate block leaves out a door
    /// of its model with it.</summary>
    public static readonly FormKey NoTexture = FormKey.Factory("000028:Skyrim.esm");

    /// <param name="delivered">What older saves may hold as hidden, and behind which marker: nothing by default.</param>
    /// <exception cref="InvalidOperationException">Lists every refusal.</exception>
    public IReadOnlyList<ThemePlan> Plan(IReadOnlyList<Themes.Theme> themes, IReadOnlyList<Delivered.Group> delivered = null)
    {
        problems.Clear();
        CheckPrices(themes);
        hides = themes.SelectMany(t => t.Elements.Select(e => (Element: e, Things: HidesOf($"{t.Key}.{e.Key}", e)))).ToDictionary(h => (object)h.Element, h => h.Things, ReferenceEqualityComparer.Instance);
        var plans = themes.Select(t => new ThemePlan(t, t.Elements.Select(e => Plan(t, e)).ToList())).ToList();
        Lights = plans.SelectMany(t => t.Elements).SelectMany(e => e.Relights).Select(r => r.Light).DistinctBy(l => l.FormKey)
            .GroupBy(l => l.Zone).ToDictionary(g => g.Key, g => (IReadOnlyList<CastleDecorWriter.Lamp>)g.OrderBy(l => l.FormKey.ID).ToList());
        foreach (var plan in plans)
        {
            CheckTheme(plan);
            CheckHides(plan, delivered ?? []);
            CheckShowroom(plan.Theme);
        }
        if (problems.Count > 0) throw new InvalidOperationException($"the themes are refused:\n  {string.Join("\n  ", problems)}");
        return WithDeliveredLights(plans, delivered ?? []);
    }

    /// <summary>A light that a delivered theme relit and no theme does any more keeps its marker, which goes off with the other lights of its zone: whoever relights the
    /// zone shows it again as it is.</summary>
    IReadOnlyList<ThemePlan> WithDeliveredLights(IReadOnlyList<ThemePlan> plans, IReadOnlyList<Delivered.Group> delivered)
    {
        var known = delivered.Where(g => g.Fixture?.Part == FixturePart.Lights).SelectMany(g => g.References.Select(r => (r, g.Fixture.Value.Zone))).ToHashSet();
        var forgotten = Lights.ToDictionary(z => z.Key, z => decor.Lamps.Where(l => l.Zone == z.Key && known.Contains((l.FormKey, l.Zone)) && z.Value.All(o => o.FormKey != l.FormKey)).ToList());
        Lights = Lights.ToDictionary(z => z.Key, z => (IReadOnlyList<CastleDecorWriter.Lamp>)z.Value.Concat(forgotten[z.Key]).OrderBy(l => l.FormKey.ID).ToList());
        return plans.Select(p => p with
        {
            Elements = p.Elements.Select(e => e with
            {
                Relights = e.Relights.Concat(e.Relights.Select(r => r.Light.Zone).Distinct().SelectMany(z => forgotten[z]).Select(l => new Relit(l, l.Reference.Base.FormKey, l.Reference.Radius, null))).ToList(),
            }).ToList(),
        }).ToList();
    }

    // ---- Themes as a whole

    void CheckPrices(IReadOnlyList<Themes.Theme> themes)
    {
        foreach (var theme in themes)
        {
            if (theme.Elements.Length != elements) Refuse(theme.Key, $"has {theme.Elements.Length} elements, not {elements}");
            // The audit refuses an element without a stand: this only lets the themes be worked on before the showroom has them all.
            if (theme.Elements.Length > showroom.Stands.Length) Tell($"theme {theme.Key}: the showroom has {showroom.Stands.Length} stands for {theme.Elements.Length} elements");
            foreach (var element in theme.Elements.Where(e => e.Price is < Themes.LowestPrice or > Themes.HighestPrice || e.Price % Themes.PriceStep != 0))
                Refuse($"{theme.Key}.{element.Key}", $"costs {element.Price}: a price is a multiple of {Themes.PriceStep} from {Themes.LowestPrice} to {Themes.HighestPrice}");
        }
        if (themes.Count == 0) return;
        double mean = themes.Average(t => t.Elements.Sum(e => (double)e.Price));
        foreach (var theme in themes.Where(t => Math.Abs(t.Elements.Sum(e => e.Price) - mean) > mean * Themes.TotalSpread))
            Refuse(theme.Key, $"costs {theme.Elements.Sum(e => e.Price)} in all, more than {Themes.TotalSpread * 100:0}% from the mean of the themes, {mean:F0}");
    }

    void CheckTheme(ThemePlan plan)
    {
        string theme = plan.Theme.Key;
        foreach (var twice in plan.Elements.SelectMany(e => e.Carries.Select(g => (g, e.Element.Key))).GroupBy(c => c.g).Where(g => g.Count() > 1))
            Refuse(theme, $"carries {twice.Key.Name} twice: {string.Join(", ", twice.Select(t => t.Key))}");

        // Built, a variant and a restyle all stand on the same spots.
        var styles = plan.Elements.SelectMany(e => e.Carries.Where(g => g.Style != CastleDecor.Common && g.Style != CastleDecor.Posts).Select(g => (Kind: g.Kind, g.Zone, Style: g.Style, e.Element.Key))
            .Concat(e.Restyles.Select(c => (Kind: c.Original.Piece.Kind.Key, c.Original.Piece.Zone, Style: "restyle", e.Element.Key))).Distinct());
        foreach (var clash in styles.GroupBy(s => (s.Kind, s.Zone)).Where(g => g.Select(s => (s.Style, s.Key)).Distinct().Count() > 1))
            Refuse(theme, $"shows two family styles of {clash.Key.Kind} in {clash.Key.Zone}: {string.Join(", ", clash.Select(s => $"{s.Style} ({s.Key})").Distinct())}");

        foreach (var element in plan.Elements)
            foreach (var thing in element.Hides.Where(h => Lights.TryGetValue(h.Zone, out var lights) && lights.Any(l => l.FormKey == h.Reference.FormKey)))
                Refuse($"{theme}.{element.Element.Key}", $"hides {thing.Reference.FormKey}, a light that a theme relights: every theme that relights {thing.Zone} takes it out already");
        foreach (var twice in plan.Elements.SelectMany(e => e.Relights.Select(r => (r.Light, e.Element.Key))).GroupBy(r => r.Light.FormKey).Where(g => g.Count() > 1))
            Refuse(theme, $"relights {twice.Key} twice: {string.Join(", ", twice.Select(t => t.Key))}");
        foreach (var element in plan.Elements)
            foreach (var zone in element.Relights.GroupBy(r => r.Light.Zone))
            {
                var missing = Lights[zone.Key].Select(l => l.FormKey).Except(zone.Select(r => r.Light.FormKey)).ToList();
                if (missing.Count > 0)
                    Refuse($"{theme}.{element.Element.Key}", $"relights part of the lights of {zone.Key} and not {string.Join(", ", missing.Take(5))}{(missing.Count > 5 ? $" and {missing.Count - 5} more" : "")}: another theme relights them");
            }
    }

    /// <summary>Its new marker would never show it again in a save that hid it behind the former one.</summary>
    void CheckHides(ThemePlan plan, IReadOnlyList<Delivered.Group> delivered)
    {
        var known = delivered.SelectMany(g => g.References.Select(r => (r, g))).ToDictionary(p => p.r, p => p.g);
        foreach (var element in plan.Elements)
            foreach (var thing in element.Hides.Where(h => known.TryGetValue(h.Reference.FormKey, out var group) && !Equals(group.Fixture, h.Fixture)))
                Refuse($"{plan.Theme.Key}.{element.Element.Key}", $"hides {thing.Reference.FormKey}, which a save may hold as hidden behind {known[thing.Reference.FormKey].Marker}: it follows that marker for ever");
    }

    // ---- One element

    ElementPlan Plan(Themes.Theme theme, Themes.Element element)
    {
        string at = $"{theme.Key}.{element.Key}";
        var except = new HashSet<string>(StringComparer.Ordinal);
        foreach (string zone in element.Except)
            if (zones.Contains(zone)) except.Add(zone);
            else Refuse(at, $"leaves out \"{zone}\", which is not a zone");

        var carries = new List<Group>();
        foreach (string text in element.Castle)
        {
            if (Selected(at, text, except) is not { } found) continue;
            var (selector, inZones) = found;
            if (selector.IsFixture)
            {
                Refuse(at, $"{text}: a fixture is hidden through \"replaces\", not shown through \"castle\"");
                continue;
            }
            var groups = decor.Groups.Where(g => g.Kind == selector.Kind && selector.Styles.Contains(g.Style) && inZones.Contains(g.Zone)).ToList();
            if (groups.Count == 0) Refuse(at, $"{text} matches nothing in the castle");
            carries.AddRange(groups.Where(g => !carries.Contains(g)));
        }

        var restyles = element.Restyle.SelectMany(rule => Restyle(at, rule, except)).ToList();
        var relights = Relight(at, element.Relight, except);
        var pieces = element.Pieces.Select(p => Place(at, p)).Where(p => p != null).ToList();

        var airs = element.Atmosphere.SelectMany(rule => AirsOf(at, rule, except)).ToList();
        foreach (var twice in airs.GroupBy(a => a.Cell).Where(g => g.Count() > 1)) Refuse(at, $"gives {twice.Key} two atmospheres: fog and light belong to the whole cell");

        var replaces = new List<Fixture>();
        foreach (string text in element.Replaces)
        {
            if (Selected(at, text, null) is not { } found) continue;
            var (selector, inZones) = found;
            if (!selector.IsFixture)
            {
                Refuse(at, $"{text}: \"replaces\" names fixtures only, Fixture[.Built|.Common]@<zones>");
                continue;
            }
            var hidden = decor.Fixtures.Keys.Where(f => f.Part < FixturePart.Lights && selector.Styles.Contains(f.Part.ToString()) && inZones.Contains(f.Zone)).ToList();
            if (hidden.Count == 0) Refuse(at, $"{text} matches no chandelier");
            replaces.AddRange(hidden);
        }
        var chandeliers = carries.Where(g => g.Kind == Chandeliers).Select(g => g.Zone).Concat(restyles.Where(c => c.Original.Piece.Kind.IsFixture).Select(c => c.Original.Piece.Zone));
        replaces.AddRange(chandeliers.Select(z => new Fixture(FixturePart.Built, z)).Where(decor.Fixtures.ContainsKey));
        replaces.AddRange(relights.Select(r => new Fixture(FixturePart.Lights, r.Light.Zone)));
        replaces.AddRange(hides[element].Select(h => h.Fixture));
        replaces = replaces.Distinct().OrderBy(f => f.Name, StringComparer.Ordinal).ToList();

        CheckPosts(at, carries, restyles);
        var inside = pieces.Select(p => p.Zone).Concat(carries.Select(g => g.Zone)).Concat(restyles.Select(c => c.Original.Piece.Zone)).Concat(relights.Select(r => r.Light.Zone))
            .Concat(airs.SelectMany(a => ThemedIn(a.Cell))).Concat(hides[element].Select(h => h.Zone)).Distinct().OrderBy(z => z, StringComparer.Ordinal).ToList();
        return new ElementPlan(element, carries.OrderBy(g => g.Name, StringComparer.Ordinal).ToList(), replaces, restyles, relights, pieces, airs, inside,
            NeedsOf(inside.Select(z => zones[z].Section)), hides[element]);
    }

    /// <summary>The things of the bare castle that an element hides. Refused: what somebody uses or takes, ground and walls that keep people in, what holds
    /// such a thing up, and what a script, a quest or another reference looks for.</summary>
    List<CastleDecorWriter.Thing> HidesOf(string at, Themes.Element element)
    {
        var found = new List<CastleDecorWriter.Thing>();
        foreach (string text in element.Hides)
            if (!FormKey.TryFactory(text, out var key)) Refuse(at, $"hides \"{text}\", which is not a FormKey");
            else if (found.Any(t => t.Reference.FormKey == key)) Refuse(at, $"hides {key} twice");
            else if (decor.Find(key) is not { } thing) Refuse(at, $"hides {key}, which stands in no room that the themes decorate");
            else if (WhyNotHidden(thing) is { } reason) Refuse(at, $"hides {key} ({thing.Base.EditorID}) of {thing.Zone}: {reason}");
            else found.Add(thing);
        return found;
    }

    string WhyNotHidden(CastleDecorWriter.Thing thing)
    {
        const int Persistent = 0x400;
        if (!thing.IsFree) return "it already follows a marker, or the rooms decide it. A layer that no element carries stays away by itself, and \"replaces\" takes a chandelier";
        if (!Ground.IsScenery(thing.Base)) return "only a STAT, MSTT, SOUN or LIGH may go: somebody uses the rest";
        if ((thing.Reference.MajorRecordFlagsRaw & Persistent) != 0 || decor.IsLinked(thing.Reference.FormKey)) return "a script, a quest or another reference looks for it";
        if (thing.Base is IStaticGetter wall && decor.IsWall(wall) && decor.IsWalked(thing)) return "people walk on it, or along it";
        if (thing.Base is not (IStaticGetter or IMoveableStaticGetter)) return null;
        if (decor.IsStoodOn(thing)) return "people stand on it";
        return decor.HeldBy(thing) is { } held ? $"{held.Reference.FormKey} ({held.Base.EditorID}) stands on it" : null;
    }

    IEnumerable<string> ThemedIn(string cell) => zones.All.Where(z => z.Cell == cell && z.Themed).Select(z => z.Key);

    /// <summary>One air per cell of the rule. The rule must name every themed zone of the cell: they all change.</summary>
    List<RoomAir> AirsOf(string at, Themes.AirRule rule, ISet<string> except)
    {
        FormKey? light = null;
        if (rule.Template != null)
        {
            if (!FormKey.TryFactory(rule.Template, out var key) || !cache.TryResolve<ILightingTemplateGetter>(key, out _)) Refuse(at, $"\"{rule.Template}\" is no lighting template (LGTM) of the masters");
            else light = key;
        }
        var named = rule.Zones.Where(z => !IsAwaited(z)).SelectMany(z => Expand(at, z, except) ?? []).Distinct().ToList();
        var airs = new List<RoomAir>();
        foreach (string cell in named.Select(z => zones[z].Cell).Distinct())
        {
            var forgotten = ThemedIn(cell).Except(named).ToList();
            var record = decor.CellOf(cell);
            if (forgotten.Count > 0) Refuse(at, $"changes the atmosphere of {cell} and leaves out {string.Join(", ", forgotten)}: fog and light belong to the whole cell");
            else if (!record.Flags.HasFlag(Cell.Flag.IsInteriorCell) || record.Flags.HasFlag(Cell.Flag.ShowSky)) Refuse(at, $"changes the atmosphere of {cell}, where the sky shows: the weather decides there");
            else airs.Add(new(cell, rule.Fog, light));
        }
        return airs;
    }

    /// <summary>What an element needs, from the sections of its zones (null for a zone open from the start): nothing when some of it can be
    /// reached at once, otherwise every section it lies in, in name order. Bought or tried before then, it would show nowhere the player can go.
    /// The ledger asks for them all (<c>BSC_ThemeElement.FirstMissing</c>), so what is bought always shows whole.</summary>
    public static IReadOnlyList<string> NeedsOf(IEnumerable<string> sections)
    {
        var all = sections.ToList();
        return all.Count == 0 || all.Contains(null) ? [] : all.Distinct().Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>A selector and its themed zones, less the zones left out. Null, and a refusal, when it cannot be read.</summary>
    (Selector, IReadOnlyList<string>)? Selected(string at, string text, ISet<string> except)
    {
        try
        {
            var selector = Selector.Parse(text);
            var inZones = Expand(at, selector.Zones, except);
            return inZones == null ? null : (selector, inZones);
        }
        catch (InvalidOperationException problem)
        {
            Refuse(at, problem.Message);
            return null;
        }
    }

    /// <returns>Null, and a refusal, for a zone that no theme decorates.</returns>
    IReadOnlyList<string> Expand(string at, string expression, ISet<string> except)
    {
        IReadOnlyList<string> found;
        try { found = zones.Expand(expression); }
        catch (InvalidOperationException problem)
        {
            Refuse(at, problem.Message);
            return null;
        }
        if (found.FirstOrDefault(z => !zones[z].Themed) is { } closed)
        {
            Refuse(at, $"{expression}: no theme decorates {closed}");
            return null;
        }
        return found.Where(z => except == null || !except.Contains(z)).ToList();
    }

    IEnumerable<Copy> Restyle(string at, Themes.RestyleRule rule, ISet<string> except)
    {
        var kind = All.FirstOrDefault(k => k.Key == rule.Kind);
        if (kind == null)
        {
            Refuse(at, $"restyles {rule.Kind}, which is not a kind of decoration");
            return [];
        }
        if (rule.Families.Length != kind.Families.Length)
        {
            Refuse(at, $"restyles {kind.Key} with {rule.Families.Length} families, not {kind.Families.Length}");
            return [];
        }
        if (Expand(at, rule.Zones, except) is not { } inZones) return [];
        if (rule.Families.FirstOrDefault(f => f != null && (f.Length == 0 || f.Any(PluginBuilder.IsMesh))) is { } wrong)
        {
            Refuse(at, $"restyle of {kind.Key}: a family takes one or more FormKeys, not [{string.Join(", ", wrong)}]");
            return [];
        }
        var bases = rule.Families.Select(f => f?.Select(b => Base(at, b)).ToArray()).ToArray();
        if (bases.Any(f => f != null && f.Contains(FormKey.Null))) return [];
        var used = bases.Where(f => f != null).SelectMany(f => f).Select(b => b.ToString()).ToHashSet();
        if (rule.Heights?.Keys.FirstOrDefault(k => !used.Contains(k)) is { } stray)
            Refuse(at, $"restyle of {kind.Key}: a height is given for {stray}, which none of its families uses");

        var copies = new List<Copy>();
        foreach (var piece in decor.Pieces.Where(p => p.Piece.Kind == kind && p.Piece.Family >= 0 && inZones.Contains(p.Piece.Zone)))
        {
            var choices = bases[piece.Piece.Family];
            if (choices == null) continue;
            var original = piece.Reference;
            var now = choices[piece.Piece.Turn % choices.Length];
            float ratio = Height(kind, null, original.Base.FormKey) is { } from && Height(kind, rule, now) is { } to ? from / to : 1;
            var offset = rule.Offset is [var x, var y, var z] ? new P3Float(x, y, z) : default;
            var turn = rule.Turn is [var tx, var ty, var tz] ? new P3Float(tx, ty, tz) * Geometry.Degree : default;
            var position = original.Placement.Position + Geometry.Rotated(offset, original.Placement.Rotation) + new P3Float(0, 0, rule.Lift ?? 0);
            copies.Add(new Copy(piece, now, position, original.Placement.Rotation + turn, MathF.Round((original.Scale ?? 1) * ratio * (rule.Scale ?? 1), 3)));
        }
        if (copies.Count == 0) Refuse(at, $"restyle of {kind.Key} in {rule.Zones} matches no piece of a family");
        return copies;
    }

    /// <summary>Height of a base: the rule's own, else the one the kind knows.</summary>
    static float? Height(Kind kind, Themes.RestyleRule rule, FormKey piece) =>
        rule?.Heights?.TryGetValue(piece.ToString(), out var given) == true ? given : kind.Heights.TryGetValue(piece.ToString(), out var known) ? known : null;

    List<Relit> Relight(string at, Themes.RelightRule[] rules, ISet<string> except)
    {
        var byRef = new Dictionary<FormKey, Relit>();
        var byBase = new Dictionary<FormKey, Relit>();
        foreach (var rule in rules)
        {
            var to = rule.To == Themes.RelightRule.Same ? FormKey.Null : Light(at, rule.To, lit: true);
            if (to == null) continue;
            List<CastleDecorWriter.Lamp> matched;
            if (rule.Refs != null)
            {
                matched = new();
                foreach (string text in rule.Refs)
                    if (!FormKey.TryFactory(text, out var key)) Refuse(at, $"relight: \"{text}\" is not a FormKey");
                    else if (decor.Lamps.FirstOrDefault(l => l.FormKey == key) is { } lamp)
                    {
                        if (!zones[lamp.Zone].Themed || except.Contains(lamp.Zone)) Refuse(at, $"relights {key}, which lies in {lamp.Zone}, left out");
                        else matched.Add(lamp);
                    }
                    else Refuse(at, $"relights {key}, which is not a free light of the castle");
            }
            else
            {
                if (rule.Base == null || rule.Zones == null)
                {
                    Refuse(at, $"relight to {rule.To}: either refs, or a base and zones");
                    continue;
                }
                if (Light(at, rule.Base, lit: false) is not { } from || Expand(at, rule.Zones, except) is not { } inZones) continue;
                matched = decor.Lamps.Where(l => l.Reference.Base.FormKey == from && inZones.Contains(l.Zone)).ToList();
            }
            if (matched.Count == 0) Refuse(at, $"relight to {rule.To} matches no light of the castle");
            foreach (var lamp in matched)
                (rule.Refs != null ? byRef : byBase)[lamp.FormKey] = new Relit(lamp, to.Value.IsNull ? lamp.Reference.Base.FormKey : to.Value, rule.Radius ?? lamp.Reference.Radius, rule.Fade);
        }
        foreach (var (key, relit) in byRef) byBase[key] = relit;
        return byBase.Values.OrderBy(r => r.Light.FormKey.ID).ToList();
    }

    /// <param name="lit">A light the theme places: it casts no shadow, which costs too much on so many lights.</param>
    FormKey? Light(string at, string text, bool lit)
    {
        if (!FormKey.TryFactory(text ?? "", out var key)) Refuse(at, $"\"{text}\" is not a FormKey");
        else if (!cache.TryResolve<ILightGetter>(key, out var light)) Refuse(at, $"{key} is not a light");
        else if (lit && light.Flags.HasFlag(Mutagen.Bethesda.Skyrim.Light.Flag.ShadowSpotlight) || light.Flags.HasFlag(Mutagen.Bethesda.Skyrim.Light.Flag.ShadowHemisphere)
            || light.Flags.HasFlag(Mutagen.Bethesda.Skyrim.Light.Flag.ShadowOmnidirectional)) Refuse(at, $"{key} casts shadows: use its NS twin");
        else return key;
        return null;
    }

    /// <summary>A zone that another branch makes and that the zones do not have yet: what names it is left out, and told once.</summary>
    bool IsAwaited(string zone)
    {
        if (!Themes.AwaitedZones.Contains(zone) || zones.Contains(zone)) return false;
        Tell($"the zone {zone} does not exist yet: what the themes put there is left out");
        return true;
    }

    void Tell(string note)
    {
        if (told.Add(note)) Console.WriteLine($"themes: {note}");
    }

    /// <returns>Null for a piece that is refused, or whose zone is awaited.</returns>
    NewPiece Place(string at, Themes.Piece piece)
    {
        string where = $"{at}, piece {piece.Key}";
        if (piece.Patch != null) Refuse(where, "belongs to an optional patch: this delivery ships none");
        Base(where, piece.Base);
        if (piece.Zone != null && IsAwaited(piece.Zone)) return null;
        if (piece.Zone != null && !zones.Contains(piece.Zone))
        {
            Refuse(where, $"stands in {piece.Zone}, which is not a zone");
            return null;
        }
        string cell = piece.Zone != null ? zones[piece.Zone].Cell : piece.Cell;
        if (!zones.Cells.Contains(cell))
        {
            Refuse(where, $"stands in {cell}, which has no zone");
            return null;
        }
        string zone = zones.Of(cell, new P3Float(piece.At[0], piece.At[1], piece.At[2]));
        if (piece.Zone != null && zone != piece.Zone)
        {
            Refuse(where, $"stands in {zone}, not in {piece.Zone}");
            return null;
        }
        if (!zones[zone].Themed)
        {
            Refuse(where, $"stands in {zone}, which no theme decorates");
            return null;
        }
        return new NewPiece(piece, cell, zone);
    }

    /// <summary>The base of a piece: a STAT, MSTT, LIGH, SOUN or TREE without an ingredient, or a model that the game's archives hold. Null, and
    /// a refusal, otherwise.</summary>
    FormKey Base(string at, string text)
    {
        if (PluginBuilder.IsMesh(text))
        {
            if (!meshExists(text)) Refuse(at, $"{text} is in none of the archives of the game or of the castle, nor built from assets/meshes next to the plugin");
            return FormKey.Null;
        }
        if (!FormKey.TryFactory(text, out var key))
        {
            Refuse(at, $"\"{text}\" is neither a FormKey nor a model");
            return FormKey.Null;
        }
        if (!cache.TryResolve<ISkyrimMajorRecordGetter>(key, out var record))
        {
            Refuse(at, $"{key} is no record of the masters");
            return FormKey.Null;
        }
        switch (record)
        {
            case IStaticGetter or IMoveableStaticGetter or ILightGetter or ISoundMarkerGetter:
            case ITreeGetter { Ingredient.IsNull: true }:
                return key;
            case IFurnitureGetter or IContainerGetter or IActivatorGetter or IDoorGetter or IFloraGetter or ITreeGetter:
                Refuse(at, $"{key} ({record.EditorID}) is something the player uses: a piece is only looked at");
                return FormKey.Null;
            default:
                Refuse(at, $"{key} ({record.EditorID}) is not a STAT, MSTT, LIGH, SOUN or TREE");
                return FormKey.Null;
        }
    }

    /// <summary>Posts never stand empty, and banners never float: an element that shows family banners in a zone with posts shows the
    /// posts, and an element that shows posts shows banners there.</summary>
    void CheckPosts(string at, List<Group> carries, List<Copy> restyles)
    {
        var withPosts = decor.Groups.Where(g => g.Kind == Heraldry && g.Style == Posts).Select(g => g.Zone).ToHashSet();
        var banners = carries.Where(g => g.Kind == Heraldry && g.Style is not (Common or Posts)).Select(g => g.Zone)
            .Concat(restyles.Where(c => c.Original.Piece.Kind.Key == Heraldry && c.Original.Piece.Family == 0).Select(c => c.Original.Piece.Zone)).ToHashSet();
        var posts = carries.Where(g => g.Kind == Heraldry && g.Style == Posts).Select(g => g.Zone).ToHashSet();
        foreach (string zone in posts.Where(z => !banners.Contains(z)).Order(StringComparer.Ordinal)) Refuse(at, $"shows the banner posts of {zone} without banners on them");
        foreach (string zone in banners.Where(z => withPosts.Contains(z) && !posts.Contains(z)).Order(StringComparer.Ordinal))
            Refuse(at, $"shows banners in {zone} without Heraldry.Posts@{zone}: they would float");
    }

    // ---- The showroom

    void CheckShowroom(Themes.Theme theme)
    {
        for (int i = 0; i < theme.Elements.Length && i < showroom.Stands.Length; i++)
        {
            var element = theme.Elements[i];
            var stand = showroom.Stands[i];
            int lights = 0;
            foreach (var sample in element.Sample)
            {
                string at = $"{theme.Key}.{element.Key}, sample {sample.Key}";
                var key = Base(at, sample.Base);
                var (position, rotation) = stand.Place(sample, showroom.Origin);
                if (!key.IsNull && cache.TryResolve<ILightGetter>(key, out var light))
                {
                    if (++lights == 2) Refuse(at, "is a second light: a sample has one at most");
                    if (light.Radius + (sample.Radius ?? 0) > SampleLightRadius) Refuse(at, $"lights {light.Radius + (sample.Radius ?? 0)} around, more than {SampleLightRadius}");
                }
                if (!stand.Holds(Within(key, position, rotation, sample.Scale), showroom.Origin)) Refuse(at, $"does not fit in the box of {stand.Key}");
            }
        }
        if (theme.Dressing.Length > Themes.MostDressing) Refuse(theme.Key, $"dresses the showroom with {theme.Dressing.Length} pieces, more than {Themes.MostDressing}");
        foreach (var piece in theme.Dressing)
        {
            string at = $"{theme.Key}, dressing {piece.Key}";
            var key = Base(at, piece.Base);
            var box = Within(key, piece.ToLayout().Position, piece.ToLayout().Rotation, piece.Scale);
            if (showroom.Stands.FirstOrDefault(s => s.Overlaps(box, showroom.Origin)) is { } stand) Refuse(at, $"stands in the box of {stand.Key}");
            else if (!showroom.Dresses(box)) Refuse(at, "lies outside the dressing boxes of the showroom");
        }
    }

    /// <summary>What a piece covers, or its origin alone when its base has no bounds.</summary>
    Geometry.Footprint Within(FormKey key, P3Float position, P3Float rotation, float scale) =>
        (key.IsNull ? null : Geometry.BoxOf(key, position, rotation, scale, cache)) ?? new Geometry.Footprint(position, position);

    void Refuse(string at, string problem) => problems.Add($"{at}: {problem}");
}
