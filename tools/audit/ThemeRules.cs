namespace CastleAudit;

/// <summary>What the audit expects of the decoration themes that the plugins do not say: how many themes, how many elements each, and which
/// elements the theme files still mark as pending.</summary>
/// <param name="Pending">What is still missing, by <c>&lt;Theme&gt;.&lt;Element&gt;</c>.</param>
sealed record ThemeRules(int Themes, int Elements, IReadOnlyDictionary<string, string> Pending)
{
    public const int LowestPrice = 250, HighestPrice = 20000, PriceStep = 50;

    /// <summary>Largest gap between the total price of a theme and the mean of all of them.</summary>
    public const double TotalSpread = .1;

    /// <summary>Three themes of thirty elements, none pending.</summary>
    public static readonly ThemeRules Game = new(3, CastleWorks.Themes.Elements, new Dictionary<string, string>());

    /// <summary>The game's, with the pending elements of the theme files built into the works.</summary>
    public static ThemeRules FromThemeFiles() => Game with
    {
        Pending = CastleWorks.Themes.ReadAll().SelectMany(t => t.Elements.Where(e => e.Pending != null).Select(e => (Name: $"{t.Key}.{e.Key}", e.Pending)))
            .ToDictionary(p => p.Name, p => p.Pending),
    };

    /// <summary>What a save may hold as hidden: <see cref="CastleWorks.Delivered"/>, or what a test gives.</summary>
    public IReadOnlyList<CastleWorks.Delivered.Group> Delivered { get; init; } = CastleWorks.Delivered.Read();

    /// <summary>What a save made at a low level of detail may hold as hidden: <see cref="CastleWorks.Detail.Delivered"/>, or what a test gives.</summary>
    public IReadOnlyDictionary<Mutagen.Bethesda.Plugins.FormKey, int> DeliveredDetail { get; init; } = CastleWorks.Detail.Delivered();

    /// <summary>The rules of the levels of detail.</summary>
    public CastleWorks.Detail.Rules Detail { get; init; } = CastleWorks.Detail.Rules.Read();

    /// <summary>Numbers of references that are gone, by plugin: <see cref="CastleWorks.Retired"/>, or what a test gives.</summary>
    public IReadOnlyDictionary<Mutagen.Bethesda.Plugins.ModKey, IReadOnlySet<uint>> Retired { get; init; } = CastleWorks.Retired.Read();

    /// <summary>What a save may hold in the chests of the Great Library: <see cref="CastleWorks.Books.Delivered"/>, or what a test gives.</summary>
    public IReadOnlyDictionary<string, Mutagen.Bethesda.Plugins.FormKey[]> DeliveredBooks { get; init; } = CastleWorks.Books.Delivered();

    /// <summary>The plugins are a draft of the works, which <c>tools/supports.ps1</c> has not followed yet.</summary>
    public bool Draft { get; init; }

    /// <summary>What an element still misses, or null.</summary>
    public string PendingOf(string theme, string element) => Pending.TryGetValue($"{theme}.{element}", out var what) ? what : null;
}
