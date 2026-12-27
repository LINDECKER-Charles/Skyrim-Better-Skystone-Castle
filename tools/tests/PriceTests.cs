using System.Globalization;
using System.Text.RegularExpressions;
using CastleWorks;

namespace CastleTests;

/// <summary>The four levels of prices, on the text of the real scripts: what each thing costs, what the player pays and is told, and the sign that sells the castle.</summary>
public class PriceTests
{
    static readonly int[] Levels = [0, 1, 2, 3];

    /// <summary>Every price of the plugin, by what it buys.</summary>
    static readonly IReadOnlyList<(string What, int Price)> Everything =
    [
        .. Catalog.Sections.Select(s => (s.Title, s.Price)), .. Catalog.Merchants.Select(m => (m.Title, m.Price)), .. People.All.Select(p => (p.Title, p.Price)),
        .. CastleWorks.Themes.ReadAll().SelectMany(t => t.Elements).Select(e => (e.Title, e.Price)), ("Skystone Castle", PriceWriter.CastlePrice),
    ];

    static int At(int level, int price) => (int)Level.Call("PriceAt", level, price);

    static Papyrus.Instance Level => new(File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_PriceLevel.psc")), new Nothing());

    sealed class Nothing : Papyrus.IHost
    {
        public object Call(object target, string function, object[] arguments) => throw new NotSupportedException(function);
    }

    // ---- The numbers

    [Fact]
    public void The_scripts_and_the_plugin_agree_on_every_price()
    {
        var script = Level;
        foreach (int level in Levels)
            foreach (int price in Enumerable.Range(-1, 2502).Concat(Everything.Select(e => e.Price)).Append(1_000_000)) Assert.Equal(PriceWriter.PriceAt(level, price), script.Call("PriceAt", level, price));
    }

    [Fact]
    public void Nothing_ever_becomes_free_nor_cheaper_than_something_less_dear()
    {
        foreach (int level in Levels)
            for (int price = 1; price <= 20000; price++)
            {
                int now = PriceWriter.PriceAt(level, price);
                Assert.True(now >= 1 && now >= PriceWriter.PriceAt(level, price - 1), $"{price} at level {level} is {now}");
                Assert.True(level == 1 ? now >= price : now <= price, $"{price} at level {level} is {now}");
            }
    }

    [Fact]
    public void Every_price_of_the_castle_is_a_round_number_at_every_level()
    {
        foreach (var (what, price) in Everything)
            foreach (int level in Levels)
            {
                int now = At(level, price);
                Assert.True(now % (now < 1000 ? 25 : 50) == 0, $"{what} costs {now}");
                Assert.InRange(now, price * PriceWriter.Percents[level] / 100.0 * .93, price * PriceWriter.Percents[level] / 100.0 * 1.07);
            }
    }

    [Theory, InlineData(0, 15000), InlineData(1, 30000), InlineData(2, 3750), InlineData(3, 7500)]
    public void The_example_of_the_menu_is_the_Dining_Hall(int level, int price)
    {
        Assert.Equal(15000, Catalog.Sections.Single(s => s.Key == "DiningHall").Price);
        Assert.Contains($"the Dining Hall is {price} gold", (string)Level.Call("Describe", level));
    }

    /// <summary>The table that a player reads before choosing.</summary>
    [Fact]
    public void The_documentation_has_the_total_of_each_level()
    {
        string text = File.ReadAllText(Path.Combine(Repository.Tools, "..", "docs", "CASTLE-WORKS.md"));
        var themes = CastleWorks.Themes.ReadAll();
        void Row(string what, IEnumerable<int> prices)
        {
            string row = $"| {what} | {string.Join(" | ", new[] { 2, 3, 0, 1 }.Select(l => prices.Sum(p => PriceWriter.PriceAt(l, p)).ToString("N0", CultureInfo.InvariantCulture)))} |";
            Assert.Contains(row, text);
        }
        Row("The castle itself", [PriceWriter.CastlePrice]);
        Row($"The {Catalog.Sections.Count()} sections", Catalog.Sections.Select(s => s.Price));
        Row($"The {Catalog.Merchants.Count()} merchants", Catalog.Merchants.Select(m => m.Price));
        Row($"The {People.All.Count()} people for hire", People.All.Select(p => p.Price));
        foreach (var theme in themes) Row(theme.Title, theme.Elements.Select(e => e.Price));
        Row("**Everything**", Everything.Select(e => e.Price));
    }

    // ---- What the player pays

    static Papyrus.Instance[] OneOfEach(MenuGame game) =>
    [
        game.Section("Stables"), game.Section(Catalog.VipQuarters), game.Section(Catalog.DeepArmory), game.Section(Catalog.Terraces[1]),
        (Papyrus.Instance)((object[])game.Works["Merchants"])[0], game.Person(0), (Papyrus.Instance)((MenuGame.List)((Papyrus.Instance)game.Themes[1])["Elements"]).Items[1],
    ];

    static void Prepare(Papyrus.Instance purchase)
    {
        (purchase["Offer"], purchase["TooPoorMessage"], purchase["Shown"]) = (MenuGame.Say("Offer"), MenuGame.Say("Too poor"), new MenuGame.Shelf(0));
    }

    [Theory, InlineData(0), InlineData(1), InlineData(2), InlineData(3)]
    public void Each_kind_of_purchase_asks_for_the_price_of_the_level(int level)
    {
        var game = new MenuGame(full: false);
        game.Prices.Value = level;
        foreach (var purchase in OneOfEach(game))
        {
            Prepare(purchase);
            if (purchase == game.Person(0)) (purchase["Quarters"], purchase["Who"]) = (null, new MenuGame.Follower("Someone"));
            int asked = At(level, (int)purchase["Price"]);
            Assert.Equal(asked, purchase.Call("GetPrice"));
            game.Gold = asked - 1;
            game.Shown.Clear();
            Assert.Equal(false, purchase.Call("Propose"));
            Assert.Equal([("Offer", asked), ("Too poor", asked)], game.Shown.Select(s => (s.Message, (int)s.Numbers.Single())));
            Assert.Equal(asked - 1, game.Gold);
        }
    }

    [Theory, InlineData(0), InlineData(1), InlineData(2), InlineData(3)]
    public void What_is_told_is_what_is_paid(int level)
    {
        var game = new MenuGame(full: false);
        game.Prices.Value = level;
        var merchant = (Papyrus.Instance)((object[])game.Works["Merchants"])[0];
        merchant["Keeper"] = new MenuGame.Shelf(1);
        foreach (var purchase in new[] { game.Section("Stables"), merchant })
        {
            Prepare(purchase);
            int asked = At(level, (int)purchase["Price"]);
            game.Gold = asked + 7;
            Assert.Equal(true, purchase.Call("Propose"));
            Assert.Equal(7, game.Gold);
            Assert.Equal(1, ((MenuGame.Setting)purchase["Owned"]).Value);
        }
    }

    [Theory, InlineData(0), InlineData(1), InlineData(2), InlineData(3)]
    public void The_option_of_the_developer_still_gives_everything(int level)
    {
        var game = new MenuGame(full: false);
        (game.Prices.Value, game.Free.Value) = (level, 1);
        Assert.All(OneOfEach(game), p => Assert.Equal(0, p.Call("GetPrice")));
    }

    /// <summary>Without the record, or with a value that is no level, as it was before.</summary>
    [Theory, InlineData(null), InlineData(-1), InlineData(4), InlineData(99)]
    public void An_older_save_keeps_its_prices(int? value)
    {
        var game = new MenuGame(full: false);
        if (value is { } odd) game.Prices.Value = odd;
        else game.ForgetPrices();
        game.ComeToTheGate();
        Assert.All(OneOfEach(game), p => Assert.Equal(p["Price"], p.Call("GetPrice")));
        Assert.Equal((60000, game.OwnQuestion), (game.Sign["Cost"], game.Sign["MainMenu"]));
        game.Open("Settings");
        Assert.Equal("High (as made)", game.ValueOf("Price level"));
    }

    // ---- What comes back: nothing

    /// <summary>Hired cheaply, dismissed at the highest prices: the message tells what hiring again would cost, and no gold moves.</summary>
    [Fact]
    public void A_contract_that_ends_at_another_level_gives_nothing_back()
    {
        var game = new MenuGame(full: false);
        var person = game.Person(0);
        Prepare(person);
        (person["Quarters"], person["Who"], person["DismissMessage"]) = (null, new MenuGame.Follower("Guard"), MenuGame.Say("Dismiss"));
        game.Prices.Value = 2;
        game.Gold = 10000;
        Assert.Equal(true, person.Call("Propose"));
        int left = game.Gold;
        Assert.Equal(10000 - At(2, (int)person["Price"]), left);
        game.Prices.Value = 1;
        game.Shown.Clear();
        person.Call("Dismiss");
        Assert.Equal(("Dismiss", At(1, (int)person["Price"])), game.Shown.Select(s => (s.Message, (int)s.Numbers.Single())).Single());
        Assert.Equal(left, game.Gold);
        Assert.Equal(0, ((MenuGame.Setting)person["Owned"]).Value);
    }

    /// <summary>A refund would have to know what was paid. Whoever writes one meets this test first: gold only comes from the guests, into the strongbox.</summary>
    [Fact]
    public void No_script_gives_gold_back()
    {
        var giving = Directory.GetFiles(Repository.Scripts, "*.psc").SelectMany(f => File.ReadLines(f).Where(l => Regex.IsMatch(l, @"AddItem\([^;]*(Gold|Coin)|0x0*F\b.*AddItem", RegexOptions.IgnoreCase)).Select(l => (Path.GetFileNameWithoutExtension(f), l.Trim())));
        Assert.Equal([("BSC_Household", "Strongbox.AddItem(BSC_Purse.Gold(), aiGold, True)")], giving);
    }

    /// <summary>Of a purchase, only GetPrice tells the price: a script that reads the property would forget the level.</summary>
    [Fact]
    public void Only_GetPrice_reads_the_price()
    {
        var reading = Directory.GetFiles(Repository.Scripts, "*.psc").SelectMany(f => File.ReadLines(f).Select(l => Regex.Replace(l, @";.*|""[^""]*""", "")).Where(l => Regex.IsMatch(l, @"(?<![\w])Price\b(?!\s*Auto)", RegexOptions.None)).Select(l => (Path.GetFileNameWithoutExtension(f), l.Trim())));
        Assert.Equal([("BSC_Purchase", "Return BSC_PriceLevel.Scale(Price)")], reading);
    }

    // ---- The sign that sells the castle

    static string Asked(MenuGame game) => game.Sign["MainMenu"]?.ToString();

    [Fact]
    public void The_sign_follows_the_level_when_the_player_comes_to_it()
    {
        var game = new MenuGame(full: false);
        foreach (int level in new[] { 2, 3, 1, 0, 2 })
        {
            game.LeaveTheGate();
            game.Prices.Value = level;
            game.ComeToTheGate();
            Assert.Equal(At(level, 60000), game.Sign["Cost"]);
            Assert.Contains($"Question {level}", Asked(game));
        }
    }

    [Fact]
    public void The_sign_follows_the_menu_when_the_player_stands_by_it()
    {
        var game = new MenuGame(full: false);
        game.ComeToTheGate();
        game.Open("Settings");
        foreach (int cost in new[] { 120000, 15000, 30000, 60000 })
        {
            game.Select("Price level");
            Assert.Equal(cost, game.Sign["Cost"]);
        }
        Assert.Same(game.OwnQuestion, game.Sign["MainMenu"]);
    }

    /// <summary>Another mod gave it another price, or another question: that one wins.</summary>
    [Fact]
    public void A_sign_that_another_mod_changed_is_left_alone()
    {
        var game = new MenuGame(full: false);
        game.ComeToTheGate();
        game.Prices.Value = 2;
        game.Sign["Cost"] = 25000;
        game.ComeToTheGate();
        Assert.Equal((25000, game.OwnQuestion), (game.Sign["Cost"], game.Sign["MainMenu"]));
        (game.Sign["Cost"], game.Sign["MainMenu"]) = (60000, MenuGame.Say("Theirs"));
        game.ComeToTheGate();
        Assert.Equal(60000, game.Sign["Cost"]);
        Assert.Contains("Theirs", Asked(game));
    }

    /// <summary>The save went for a while without this mod: its questions are gone from the sign.</summary>
    [Theory, InlineData(0, 60000), InlineData(3, 30000)]
    public void A_sign_that_lost_its_question_finds_one(int level, int cost)
    {
        var game = new MenuGame(full: false);
        game.ComeToTheGate();
        (game.Prices.Value, game.Sign["Cost"], game.Sign["MainMenu"]) = (level, 15000, null);
        game.ComeToTheGate();
        Assert.Equal(cost, game.Sign["Cost"]);
        Assert.Contains($"Question {level}", Asked(game));
    }

    [Fact]
    public void A_sign_that_has_sold_is_left_alone()
    {
        var game = new MenuGame { SignIsGone = true };
        game.Prices.Value = 1;
        game.ComeToTheGate();
        Assert.Equal(60000, game.Sign["Cost"]);
    }
}
