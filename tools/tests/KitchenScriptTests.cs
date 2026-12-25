using System.Text.RegularExpressions;
using Xunit;

namespace CastleTests;

/// <summary>Runs the scripts of the order book, of the waitress and of the service at the tables: a dish is on the table as soon as it is ordered, for three hours, and once.</summary>
public class KitchenScriptTests
{
    const int Feast = 0, Stew = 1, Leave = 2;

    [Theory, InlineData(Feast), InlineData(Stew)]
    public void A_dish_is_served_as_soon_as_it_is_ordered(int dish)
    {
        var hall = new Hall();
        hall.Order(dish);
        Assert.Equal(["Served"], hall.Said);
        Assert.Equal(($"{dish}", true, 1, 1000 - hall.Price(dish)), (hall.OnTheTable, hall.CanEat, hall.Sold, hall.Gold));
        hall.Kitchen.Call("Eat");
        hall.Kitchen.Call("Eat");
        Assert.Equal([$"Meal {dish}"], hall.Eaten);
    }

    [Fact]
    public void The_table_is_cleared_after_three_hours()
    {
        var hall = new Hall();
        hall.Order(Feast);
        hall.Pass(2.9);
        Assert.True(hall.CanEat);
        hall.Pass(0.2);
        Assert.False(hall.CanEat);
        Assert.Empty(hall.OnTheTable);
        Assert.Equal(["Served", "Cold"], hall.Said);
        hall.Pass(48);
        Assert.Equal((1, 2), (hall.Sold, hall.Said.Count));
    }

    [Theory, InlineData(Feast), InlineData(Stew)]
    public void The_next_one_waits_eight_hours_and_no_longer(int next)
    {
        var hall = new Hall();
        hall.Order(Feast);
        hall.Pass(7.9);
        hall.Order(next);
        Assert.Equal("Not yet", hall.Said[^1]);
        hall.Pass(0.2);
        hall.Order(next);
        Assert.Equal(($"{next}", true, 2), (hall.OnTheTable, hall.CanEat, hall.Sold));
    }

    /// <summary>The game missed the hour: the meal is still there when the book is used again, and its table is laid again at once.</summary>
    [Theory, InlineData(Feast), InlineData(Stew)]
    public void A_table_cleared_and_laid_in_one_go_ends_up_laid(int next)
    {
        var hall = new Hall { MissesTheHour = true };
        hall.Order(Feast);
        hall.Pass(9);
        Assert.True(hall.CanEat);
        hall.Order(next);
        Assert.Equal(($"{next}", true, 2), (hall.OnTheTable, hall.CanEat, hall.Sold));
        Assert.Equal(["Served", "Cold", "Served"], hall.Said);
    }

    [Fact]
    public void Nothing_is_paid_nor_laid_without_a_choice_or_the_gold()
    {
        var hall = new Hall();
        hall.Order(Leave);
        Assert.Equal((1000, 0), (hall.Gold, hall.Sold));
        hall.Gold = 5;
        hall.Order(Feast);
        Assert.Equal((5, 0, false), (hall.Gold, hall.Sold, hall.CanEat));
        Assert.Equal(["Too poor"], hall.Said);
        hall.Gold = 1000;
        hall.Order(Feast);
        Assert.True(hall.CanEat);
    }

    /// <summary>A save made with 0.3.0 while the chef was cooking: that meal is paid for.</summary>
    [Fact]
    public void A_meal_ordered_with_an_older_version_is_still_served_once()
    {
        var hall = new Hall();
        (hall.Kitchen["Ordered"], hall.Kitchen["NextStepAt"], hall.WakesAt) = (Stew, hall.Now + 0.5 / 24, hall.Now + 0.5 / 24);
        hall.Pass(0.6);
        Assert.Equal(($"{Stew}", true, 1), (hall.OnTheTable, hall.CanEat, hall.Sold));
        hall.Pass(3.1);
        Assert.Equal((false, 1), (hall.CanEat, hall.Sold));
        Assert.Empty(hall.OnTheTable);
    }

    /// <summary>Woken up at any moment of an order, the kitchen lays one table and sells one meal.</summary>
    [Fact]
    public void A_wake_up_in_the_middle_changes_nothing()
    {
        for (int at = 1; at < 40; at++)
        {
            var hall = new Hall { MissesTheHour = true };
            hall.Order(Feast);
            hall.Pass(9);
            hall.Meanwhile = (at, () => hall.Kitchen.Call("OnUpdateGameTime"));
            hall.Order(Stew);
            Assert.Equal(($"{Stew}", true, 2), (hall.OnTheTable, hall.CanEat, hall.Sold));
        }
    }

    [Theory, InlineData(true), InlineData(false)]
    public void The_waitress_comes_back_with_the_meal_when_the_player_is_seated(bool seated)
    {
        var hall = new Hall { SitState = seated ? 3 : 0 };
        if (seated) hall.SitDown();
        Assert.Equal(seated, hall.IsCalled);
        hall.TalkToTheWaitress(0, Feast);
        Assert.Equal((true, seated), (hall.CanEat, hall.IsCalled));
        hall.TalkToTheWaitress(1);
        Assert.Equal(["Meal 0"], hall.Eaten);
        Assert.False(hall.IsCalled);
    }

    [Fact]
    public void She_leaves_when_nothing_was_ordered()
    {
        var hall = new Hall { SitState = 3 };
        hall.SitDown();
        hall.TalkToTheWaitress(0, Leave);
        Assert.Equal((false, false), (hall.CanEat, hall.IsCalled));
        hall.SitDown();
        hall.TalkToTheWaitress(1);
        Assert.Equal(["Nothing"], hall.Said);
        Assert.False(hall.IsCalled);
    }

    /// <summary>The Dining Hall around the scripts: what stands on the table, the purse and the clock.</summary>
    sealed class Hall : Papyrus.IHost
    {
        sealed record Thing(string Name);

        sealed class Setting { public int Value; }

        sealed class Marker(int dish) { public int Dish { get; } = dish; public bool On; }

        static readonly int[] prices = [150, 60];
        readonly Thing player = new("Player"), room = new("Room"), middle = new("Middle"), actor = new("Actor"), household = new("Household");
        readonly Papyrus.Instance service, waitress;
        readonly Setting served = new(), called = new();
        readonly Marker laid = new(-1);
        readonly Marker[] dishes = [new(0), new(1)];
        readonly Queue<int> choices = new();
        double? tablesUntil;

        public Hall()
        {
            Kitchen = new([.. new[] { "BSC_Usable", "BSC_Service", "BSC_Kitchen" }.Select(Source)], this);
            service = new(Source("BSC_TableService"), this);
            waitress = new(Source("BSC_Waitress"), this);
            (Kitchen["Household"], Kitchen["Laid"], Kitchen["Served"], Kitchen["Dishes"], Kitchen["RestHours"]) = (household, laid, served, dishes.ToArray<object>(), 8.0);
            (Kitchen["Prices"], Kitchen["Meals"]) = (prices.Cast<object>().ToArray(), new object[] { new Thing("Meal 0"), new Thing("Meal 1") });
            foreach (var (property, says) in new[] { ("Menu", "Menu"), ("TooPoorMessage", "Too poor"), ("ServedMessage", "Served"), ("EatenMessage", "Eaten"), ("AlreadyEatenMessage", "Eaten"), ("ColdMessage", "Cold"), ("NotYetMessage", "Not yet") })
                Kitchen[property] = new Thing(says);
            var person = new Papyrus.Instance("Actor Property Who Auto\nBool Function IsOwned()\nReturn True\nEndFunction", this);
            person["Who"] = actor;
            (service["Staff"], service["Called"], service["Tables"]) = (new object[] { person }, called, middle);
            (waitress["Kitchen"], waitress["Menu"], waitress["NothingServedMessage"]) = (Kitchen, new Thing("Menu"), new Thing("Nothing"));
        }

        public Papyrus.Instance Kitchen { get; }
        public double Now { get; private set; } = 10;
        public double? WakesAt { get; set; }
        public bool MissesTheHour { get; init; }
        public int SitState { get; init; }
        public int Gold { get; set; } = 1000;
        public int Sold { get; private set; }
        public List<string> Said { get; } = [];
        public List<string> Eaten { get; } = [];
        public string OnTheTable => string.Join(" ", dishes.Where(d => d.On).Select(d => d.Dish));
        public bool CanEat => laid.On && served.Value == 1;
        public bool IsCalled => called.Value == 1;

        /// <summary>Runs once, that many calls to the game later.</summary>
        public (int In, Action Do)? Meanwhile { get; set; }

        public int Price(int dish) => prices[dish];

        public void Order(int dish)
        {
            choices.Enqueue(dish);
            Kitchen.Call("Use");
            choices.Clear();
        }

        public void SitDown() => service.Call("SitDown", new Thing("Chair"));

        public void TalkToTheWaitress(params int[] chosen)
        {
            foreach (int choice in chosen) choices.Enqueue(choice);
            waitress.Call("Serve", service);
        }

        public void Pass(double hours)
        {
            double until = Now + hours / 24;
            while (!MissesTheHour && WakesAt is { } wake && wake <= until)
            {
                (Now, WakesAt) = (Math.Max(Now, wake), null);
                Kitchen.Call("OnUpdateGameTime");
            }
            Now = until;
        }

        /// <summary>Without the states: the tests call what they lead to.</summary>
        static string Source(string script) => Regex.Replace(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n"), @"^(?:Auto )?State \w+\n.*?^EndState$", "", RegexOptions.Multiline | RegexOptions.Singleline);

        public object Call(object target, string function, object[] arguments)
        {
            if (Meanwhile is var (left, act))
            {
                Meanwhile = left > 1 ? (left - 1, act) : null;
                if (left <= 1) act();
            }
            return (target, function) switch
            {
                (Papyrus.Library { Name: "Utility" }, "GetCurrentGameTime") => Now,
                (Papyrus.Library { Name: "Math" }, "Ceiling") => (int)Math.Ceiling((double)arguments[0]),
                (Papyrus.Library { Name: "Game" }, "GetPlayer") => player,
                (Papyrus.Library { Name: "BSC_TableService" }, "Get") => service,
                (Papyrus.Library { Name: "BSC_Purse" }, "Pay") => Pay((int)arguments[0]),
                (Papyrus.Instance book, "RegisterForSingleUpdateGameTime") when book == Kitchen => WakesAt = Now + (double)arguments[0] / 24,
                (Papyrus.Instance, "RegisterForSingleUpdateGameTime") => tablesUntil = Now + (double)arguments[0] / 24,
                (Papyrus.Instance book, "Activate") when book == Kitchen => Use(),
                (Thing { Name: "Menu" }, "Show") => choices.Dequeue(),
                (Thing says, "Show") => Say(says.Name),
                (Thing { Name: "Household" }, "SellMeal") => Sold++,
                (Thing { Name: "Household" }, "Reconsider") => null,
                (Thing { Name: "Player" }, "GetSitState") => SitState,
                (Thing { Name: "Player" }, "AddItem") => Eat(((Thing)arguments[0]).Name),
                (Thing { Name: "Player" }, "EquipItem") => null,
                (Thing, "GetParentCell") => room,
                (Thing, "GetDistance") => 200.0,
                (Thing { Name: "Actor" }, "EvaluatePackage") => null,
                (Setting setting, "GetValueInt") => setting.Value,
                (Setting setting, "SetValueInt") => setting.Value = (int)arguments[0],
                (Marker marker, "EnableNoWait") => marker.On = true,
                (Marker marker, "DisableNoWait" or "Disable") => marker.On = false,
                _ => throw new NotSupportedException($"{target}.{function}"),
            };
        }

        object Use()
        {
            Kitchen.Call("Use");
            return true;
        }

        bool Pay(int price)
        {
            if (Gold < price) return false;
            Gold -= price;
            return true;
        }

        object Say(string what)
        {
            if (what != "Eaten") Said.Add(what);
            return 0;
        }

        object Eat(string meal)
        {
            Eaten.Add(meal);
            return null;
        }
    }
}
