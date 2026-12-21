using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The rules of the sorting chest, and where they send an item. <see cref="BinOf"/> and <see cref="TraitOf"/> follow
/// FindBin and GetTrait of BSC_SortChest.psc: change them together.</summary>
sealed class SortingRules
{
    public const int AnyTrait = -1;

    /// <param name="Type">As returned by Form.GetType in Papyrus.</param>
    public readonly record struct Rule(int Type, int Trait, FormKey Filter, FormKey Bin)
    {
        /// <summary>True when everything the other rule accepts is already taken by this one.</summary>
        public bool Covers(Rule other) => Type == other.Type && (Trait == AnyTrait || Trait == other.Trait) && (Filter.IsNull || Filter == other.Filter);
    }

    readonly ILinkCache links;
    readonly IReadOnlyList<string> schools;
    readonly IReadOnlyList<FormKey> restore;
    readonly FormKey drinkSound;

    public SortingRules(IScriptEntryGetter chest, ILinkCache links)
    {
        this.links = links;
        schools = chest.Texts("Schools");
        restore = chest.Many("RestoreKeywords");
        drinkSound = chest.One("DrinkSound");
        Other = chest.One("OtherBin");

        var (types, traits, filters, bins) = (chest.Numbers("RuleTypes"), chest.Numbers("RuleTraits"), chest.Many("RuleFilters"), chest.Many("RuleBins"));
        if (new[] { types.Count, traits.Count, filters.Count, bins.Count }.Distinct().Count() > 1)
            throw new InvalidOperationException($"the rule arrays have {types.Count}, {traits.Count}, {filters.Count} and {bins.Count} entries");
        All = types.Select((type, i) => new Rule(type, traits[i], filters[i], bins[i])).ToList();
    }

    public IReadOnlyList<Rule> All { get; }
    public FormKey Other { get; }

    /// <summary>Index of the rule that takes an item, below 0 when none does.</summary>
    public int RuleOf(ISkyrimMajorRecordGetter item)
    {
        int type = TypeOf(item), trait = TraitOf(item);
        for (int i = All.ToList().FindIndex(r => r.Type == type); i >= 0 && i < All.Count && All[i].Type == type; i++)
            if ((All[i].Trait == AnyTrait || All[i].Trait == trait) && Passes(item, All[i].Filter)) return i;
        return -1;
    }

    public FormKey BinOf(ISkyrimMajorRecordGetter item) => RuleOf(item) is >= 0 and var rule ? All[rule].Bin : Other;

    public static int TypeOf(ISkyrimMajorRecordGetter item) => item switch
    {
        IScrollGetter => 23,
        IArmorGetter => 26,
        IBookGetter => 27,
        IIngredientGetter => 30,
        ILightGetter => 31,
        IMiscItemGetter => 32,
        IWeaponGetter => 41,
        IAmmunitionGetter => 42,
        IKeyGetter => 45,
        IIngestibleGetter => 46,
        ISoulGemGetter => 52,
        _ => 0,
    };

    int TraitOf(ISkyrimMajorRecordGetter item) => item switch
    {
        IWeaponGetter weapon => weapon.ObjectEffect.IsNull ? 0 : 1,
        IArmorGetter armor => armor.ObjectEffect.IsNull ? 0 : 1,
        IBookGetter { Teaches: IBookSpellGetter lesson } when links.TryResolve<ISpellGetter>(lesson.Spell.FormKey, out var spell) =>
            Costliest(spell.Effects) is { } main ? schools.ToList().IndexOf(main.MagicSkill.ToString()) + 1 : 0,
        IIngestibleGetter potion => PotionTrait(potion),
        _ => 0,
    };

    int PotionTrait(IIngestibleGetter potion)
    {
        if (potion.Flags.HasFlag(Ingestible.Flag.FoodItem)) return potion.ConsumeSound.FormKey == drinkSound ? 2 : 1;
        if (potion.Flags.HasFlag(Ingestible.Flag.Poison)) return 3;
        int restored = Costliest(potion.Effects) is { } main ? restore.ToList().FindIndex(k => HasKeyword(main, k)) : -1;
        return restored < 0 ? 0 : 4 + restored;
    }

    bool Passes(ISkyrimMajorRecordGetter item, FormKey filter)
    {
        if (filter.IsNull) return true;
        return links.TryResolve<IFormListGetter>(filter, out var list) ? list.Items.Any(i => i.FormKey == item.FormKey) : HasKeyword(item, filter);
    }

    static bool HasKeyword(IMajorRecordGetter record, FormKey keyword) =>
        record is IKeywordedGetter<IKeywordGetter> { Keywords: { } keywords } && keywords.Any(k => k.FormKey == keyword);

    /// The cost formula of the game. An effect without a duration counts for ten seconds.
    IMagicEffectGetter Costliest(IReadOnlyList<IEffectGetter> effects) => effects
        .Select(e => (e.Data, Base: links.TryResolve<IMagicEffectGetter>(e.BaseEffect.FormKey, out var known) ? known : null))
        .Where(e => e.Base != null)
        .OrderByDescending(e => e.Base.BaseCost * Math.Pow(Math.Max(1, e.Data?.Magnitude ?? 0) * (e.Data is { Duration: > 0 } timed ? timed.Duration : 10) / 10.0, 1.1))
        .FirstOrDefault().Base;
}
