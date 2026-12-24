using CastleAudit;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>Each test breaks one thing that the level of the prices needs, and expects the audit to report it.</summary>
public class PriceAuditTests
{
    readonly MiniCastle castle = new();

    GlobalShort Level => (GlobalShort)castle.Main.Globals.Single(g => g.EditorID == "BSC_PriceLevel");
    Message Of(string name) => castle.Main.Messages.Single(m => m.EditorID == name);

    void Finds(string text) => Assert.Contains(castle.Problems(), p => p.Contains(text));

    [Fact]
    public void The_prices_as_the_works_write_them() => Assert.DoesNotContain(castle.Problems(), p => p.Contains("price", StringComparison.OrdinalIgnoreCase) || p.Contains("sign", StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void A_level_that_is_missing()
    {
        castle.Main.Globals.Remove(Level.FormKey);
        Finds("the global BSC_PriceLevel is missing");
    }

    [Fact]
    public void A_level_that_starts_elsewhere()
    {
        Level.Data = 2;
        Finds("the prices of everyone would change");
    }

    [Fact]
    public void A_level_that_scripts_would_not_find()
    {
        castle.Main.Globals.Remove(Level.FormKey);
        castle.Builder.Global("elsewhere", "BSC_PriceLevel");
        Finds("is not where BSC_PriceLevel looks for it");
    }

    // ---- No price in a text

    [Theory]
    [InlineData("Dig a cellar? It costs 2,000 gold.\n\nPrice: %.0f gold.")]
    [InlineData("Dig a cellar for 90 gold?\n\nPrice: %.0f gold.")]
    [InlineData("Dig a cellar? 1500.\n\nPrice: %.0f gold.")]
    public void A_price_in_the_text_of_an_offer(string text)
    {
        Of("BSC_OfferSectionCellar").Description = text;
        Finds("has a price in its text");
    }

    [Fact]
    public void A_price_on_a_button()
    {
        Of("BSC_OfferSectionCellar").MenuButtons[0].Text = "Pay 2000 gold";
        Finds("has a price in its text");
    }

    [Fact]
    public void A_price_in_a_title()
    {
        MiniCastle.Property<ScriptStringProperty>(castle.Section, "Title").Data = "Cellar (2,000 gold)";
        Finds("has a price in its title");
    }

    [Fact]
    public void Someone_too_poor_who_is_not_told_the_price()
    {
        castle.Main.Messages[MiniCastle.Property<ScriptObjectProperty>(castle.Section, "TooPoorMessage").Object.FormKey].Description = "Not enough gold.";
        Finds("does not tell the price of");
    }

    [Theory, InlineData("Price: %.0f gold.", false), InlineData("Six beds, 2 chests and 10 barrels.", false), InlineData("Room 12", false), InlineData("for 5 gold", true), InlineData("2 500", true), InlineData("60,000", true)]
    public void What_reads_as_a_price(string text, bool price) => Assert.Equal(price, PriceChecks.HoldsPrice(text));

    // ---- The sign

    [Fact]
    public void A_question_with_another_price_than_the_one_taken()
    {
        Of("BSC_CastlePrice2").Description = "For sale.\n\nPrice: 20,000 gold.";
        Finds("does not ask for 15,000 gold");
    }

    /// <summary>The sign gives no number to its question.</summary>
    [Fact]
    public void A_question_that_waits_for_a_number()
    {
        Of("BSC_CastlePrice1").Description = "For sale.\n\nPrice: %.0f gold.";
        Finds("does not ask for 120,000 gold");
    }

    [Fact]
    public void A_question_that_buys_with_the_wrong_button()
    {
        Of("BSC_CastlePrice3").MenuButtons.Reverse();
        Finds("must buy with the first of its two buttons");
    }

    [Fact]
    public void A_question_that_is_missing()
    {
        castle.Main.Messages.Remove(Of("BSC_CastlePrice1").FormKey);
        Finds("looks up the question 0F0361");
    }

    [Fact]
    public void A_sign_whose_author_changed_the_price()
    {
        MiniCastle.Property<ScriptIntProperty>(castle.Sign, "Cost").Data = 45000;
        Finds("does not ask for 60000");
    }

    [Fact]
    public void A_sign_whose_author_changed_the_question()
    {
        MiniCastle.Give(castle.Sign, "MainMenu", Of("BSC_CastlePrice1").FormKey);
        Finds("does not ask the question that BSC_Castle knows");
    }

    [Fact]
    public void A_sign_that_works_otherwise()
    {
        castle.Sign.VirtualMachineAdapter = null;
        Finds("the price of the castle cannot follow the level");
    }

    [Fact]
    public void Nothing_that_wakes_with_the_sign()
    {
        castle.Placed("BSC_SignPrice").VirtualMachineAdapter = null;
        Finds("0 references have BSC_SignPrice");
    }

    [Fact]
    public void What_wakes_with_another_room()
    {
        var cell = castle.Main.EnumerateMajorRecords<Cell>().Single(c => c.Temporary.Any(p => p.EditorID == "BSC_SignPrice"));
        var place = cell.Temporary.Single(p => p.EditorID == "BSC_SignPrice");
        cell.Temporary.Remove(place);
        castle.Hall.Temporary.Add(place);
        Finds("is not in the cell of the sign");
    }

    // ---- None for a list

    /// <summary>The audit reads the scripts of the folder it is given: the line of 0.2.0 that emptied the count of the people.</summary>
    [Fact]
    public void A_script_that_gives_None_for_a_list()
    {
        string folder = Directory.CreateTempSubdirectory("bsc-none-").FullName;
        try
        {
            foreach (string file in Directory.GetFiles(Repository.Scripts, "*.psc")) File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            string works = Path.Combine(folder, "BSC_Works.psc");
            File.WriteAllText(works, File.ReadAllText(works).Replace("Service.Staff, Household.Staff)", "Service.Staff, None)"));
            Assert.Contains(castle.Problems(folder), p => p.Contains("BSC_Works, line") && p.Contains("writes None for a list"));
        }
        finally { Directory.Delete(folder, true); }
    }
}
