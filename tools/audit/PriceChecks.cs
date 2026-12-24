using System.Text.RegularExpressions;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The level of the prices: it starts at the prices as made, no purchase has a price in its text, which would be wrong at every other level, and the sign that sells the
/// castle, which is not ours, is still the one that our scripts know how to talk to.</summary>
static class PriceChecks
{
    const string Level = "BSC_PriceLevel", Finder = "BSC_Castle", PlaceScript = "BSC_SignPrice", SignScript = "LA_ForSale";
    const int SignPrice = 60000;
    static readonly FormKey Sign = FormKey.Factory("7992C1:SkystoneCastle.esp");

    /// What the castle costs at the levels 1 to 3, as a player reads it.
    static readonly string[] Asked = ["120,000", "15,000", "30,000"];

    /// The texts that receive the price of a purchase.
    static readonly string[] Told = ["Offer", "TooPoorMessage", "DismissMessage"];

    /// <summary>A number that a reader takes for a price: one that counts gold, or any of three figures and more.</summary>
    public static bool HoldsPrice(string text) => Regex.IsMatch(text ?? "", @"\d[\d,. ]*(?:gold|septims?|coins?)\b|\d{3}|\d[,. ]\d{3}\b", RegexOptions.IgnoreCase);

    public static void Run(PluginSet plugins, Report report)
    {
        var found = plugins.Ours.SelectMany(m => m.Globals).Where(g => g.EditorID == Level).ToList();
        if (found.Count == 0) report.Problem($"the global {Level} is missing: every price would stay as it is written");
        foreach (var level in found)
        {
            if (!plugins.Sources.LookedUpBy(Level).Contains(level.FormKey.ID)) report.Problem($"{level} is not where {Level} looks for it");
            if (level is not IGlobalShortGetter { Data: 0 }) report.Problem($"{level} does not start at 0: the prices of everyone would change");
        }
        CheckTexts(plugins, report);
        CheckSign(plugins, report);
    }

    /// The price is a number of the purchase, which its texts receive when they show.
    static void CheckTexts(PluginSet plugins, Report report)
    {
        foreach (var script in plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(p => p.VirtualMachineAdapter != null).SelectMany(p => p.VirtualMachineAdapter.Scripts).Where(s => plugins.Sources.Extends(s.Name, "BSC_Purchase")))
        {
            if (HoldsPrice(script.Title())) report.Problem($"{script.Title()} has a price in its title: it would be wrong at every other level of prices");
            foreach (var property in script.Properties.OfType<IScriptObjectPropertyGetter>())
            {
                if (!plugins.Records.TryGetValue(property.Object.FormKey, out var record) || record is not IMessageGetter message) continue;
                var texts = message.MenuButtons.Select(b => b.Text?.String).Append(message.Name?.String).Append(message.Description?.String);
                if (texts.Any(HoldsPrice)) report.Problem($"{message} has a price in its text: it would be wrong at every other level of prices, use %.0f");
                if (Told.Contains(property.Name) && Regex.Matches(message.Description?.String ?? "", "%.0f").Count != 1) report.Problem($"{message} does not tell the price of {script.Title()} once");
            }
        }
    }

    static void CheckSign(PluginSet plugins, Report report)
    {
        // The author may change his sign: what our scripts expect of it would then be wrong, and they would leave it alone.
        var (home, sign) = Found(plugins.Castle, p => p.FormKey == Sign).SingleOrDefault();
        if (sign?.Script(SignScript) is not { } sale) report.Problem($"{plugins.Castle.ModKey} has no {Sign} with {SignScript}: the price of the castle cannot follow the level");
        else
        {
            // Its plugin does not write the name as its script does: the game does not mind.
            if (sale.Properties.OfType<IScriptIntPropertyGetter>().FirstOrDefault(p => p.Name.Equals("Cost", StringComparison.OrdinalIgnoreCase))?.Data != SignPrice) report.Problem($"{sign} does not ask for {SignPrice}: change BSC_Castle.BasePrice and the questions of the levels");
            if (!plugins.Sources.Lookups.Contains((Finder, sale.One("MainMenu")))) report.Problem($"{sign} does not ask the question that {Finder} knows");
        }

        var questions = plugins.Sources.LookedUpIn(Finder, "QuestionAt");
        if (questions.Count != Asked.Length) report.Problem($"{Finder} knows {questions.Count} questions for {Asked.Length} levels of prices");
        foreach (var (id, price) in questions.Zip(Asked))
            if (!plugins.Records.TryGetValue(new FormKey(plugins.Main.ModKey, id), out var record) || record is not IMessageGetter question) report.Problem($"{Finder} looks up the question {id:X6}, which does not exist");
            // The sign gives its question no number, and sells on the first button.
            else if (!Regex.Matches(question.Description?.String ?? "", @"\d[\d,]*|%").Select(m => m.Value).SequenceEqual([price])) report.Problem($"{question} does not ask for {price} gold, which the sign takes at that level");
            else if (question.MenuButtons.Count != 2 || question.MenuButtons[0].Text?.String?.StartsWith("Buy", StringComparison.Ordinal) != true) report.Problem($"{question} must buy with the first of its two buttons");

        var places = Found(plugins.Main, p => p.Script(PlaceScript) != null).ToList();
        if (places.Count != 1) report.Problem($"{places.Count} references have {PlaceScript}: one must stand by the sign");
        else if (places[0].Cell.FormKey != home?.FormKey) report.Problem($"{places[0].Placed} is not in the cell of the sign: it would not load with it");
    }

    static IEnumerable<(ICellGetter Cell, IPlacedObjectGetter Placed)> Found(ISkyrimModGetter mod, Func<IPlacedObjectGetter, bool> which) =>
        mod.EnumerateMajorRecords<ICellGetter>().SelectMany(c => c.Persistent.Concat(c.Temporary).OfType<IPlacedObjectGetter>().Where(which).Select(p => (c, p)));
}
