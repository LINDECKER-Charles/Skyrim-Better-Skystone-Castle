using System.Text.RegularExpressions;
using CastleAudit;
using CastleScenery;
using CastleWorks;

namespace CastleTests;

/// <summary>What the audit reads in the Papyrus sources.</summary>
public sealed class ScriptSourcesTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("bsc-scripts-").FullName;
    readonly ScriptSources sources;

    public ScriptSourcesTests()
    {
        File.WriteAllText(Path.Combine(folder, "Base.psc"), "ScriptName Base Extends ObjectReference\r\nInt Property Price Auto\r\nInt Property Kind = 3 AutoReadOnly Hidden\r\nint property chosen = 0 auto hidden\r\n");
        File.WriteAllText(Path.Combine(folder, "Shop.psc"), "scriptname Shop extends Base\n{Comment}\nObjectReference[] Property Doors Auto\n{Which doors.}\nInt Counter = 0\nForm A = Game.GetFormFromFile(0x7992C1, \"Castle.esp\")\nForm B = Game.GetFormFromFile(0x000800, PluginName())\n");
        File.WriteAllText(Path.Combine(folder, "Other.psc"), "ScriptName Other Extends Quest\r\n; Optional.\r\nString Function Name() Global\r\n\tReturn \"Other.esp\"\r\nEndFunction\r\n"
            + "Spell A = Game.GetFormFromFile(0x000801, Name()) as Spell\r\nForm B = Game.GetFormFromFile(0x000802, other.name())\r\nForm C = Game.GetFormFromFile(0x000803, Unknown())\r\n");
        sources = new ScriptSources(folder);
    }

    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void Properties_come_with_the_inherited_ones()
    {
        var properties = sources.PropertiesOf("Shop");
        Assert.Equal(new[] { "Doors", "Price" }, properties.Keys.Order());
        Assert.Equal("ObjectReference[]", properties["doors"]);
    }

    [Fact]
    public void A_script_extends_everything_up_to_the_native_type()
    {
        Assert.True(sources.Extends("Shop", "ObjectReference"));
        Assert.True(sources.Extends("shop", "base"));
        Assert.False(sources.Extends("Base", "Shop"));
    }

    [Fact]
    public void Records_of_a_plugin_named_in_full_are_looked_up()
    {
        var (script, record) = Assert.Single(sources.Lookups);
        Assert.Equal(("Shop", "7992C1:Castle.esp"), (script, record.ToString()));
    }

    [Fact]
    public void Records_of_a_plugin_named_by_a_function_are_looked_up_with_their_type() =>
        Assert.Equal(new[] { ("Other", "000801:Other.esp", "Spell"), ("Other", "000802:Other.esp", "Form") }, sources.OptionalLookups.Select(l => (l.Script, l.Record.ToString(), l.Type)));

    [Fact]
    public void A_script_without_a_file_is_unknown() => Assert.False(sources.Knows("ObjectReference"));
}

/// <summary>Our real scripts of the decoration themes: what the generator, the audit and the scenery rely on, and the rules that keep saves
/// loading (spec 1.8, 3.4).</summary>
public sealed class ThemeScriptTests
{
    static readonly ScriptSources Sources = new(Repository.Scripts);
    static readonly string[] New = { ThemeStates.ControllerScript, ThemeStates.ThemeScript, ThemeStates.ElementScript, "BSC_ThemeStand", "BSC_ThemeSelector" };

    static string Text(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

    [Theory]
    [InlineData("BSC_DecorThemes", "ObjectReference")]
    [InlineData("BSC_Theme", "ObjectReference")]
    [InlineData("BSC_ThemeElement", "BSC_Purchase")]
    [InlineData("BSC_ThemeStand", "BSC_Usable")]
    [InlineData("BSC_ThemeSelector", "BSC_Usable")]
    public void Each_script_extends_what_its_records_are(string script, string type) => Assert.True(Sources.Extends(script, type));

    /// <summary>The names that ThemeStates reads and the generator writes: a renamed property would be left empty in the game.</summary>
    [Fact]
    public void The_scripts_take_the_properties_the_tools_write()
    {
        AssertProperties(ThemeStates.ControllerScript, ("Theme", "GlobalVariable"), ("Themes", "FormList"), ("Markers", "FormList"),
            ("Fixtures", "FormList"), ("IdleLayers", "FormList"), ("StartsOn", "FormList"), ("TryingMessage", "Message"));
        AssertProperties(ThemeStates.ThemeScript, ("Number", "Int"), ("Title", "String"), ("Elements", "FormList"), ("Showroom", "ObjectReference"),
            ("ChosenMessage", "Message"));
        AssertProperties(ThemeStates.ElementScript, ("Theme", "Int"), ("Marker", "ObjectReference"), ("Carries", "FormList"), ("Replaces", "FormList"),
            ("Needs", "FormList"), ("Title", "String"), ("Price", "Int"), ("Owned", "GlobalVariable"), ("AllFree", "GlobalVariable"),
            ("Shown", "ObjectReference"), ("Offer", "Message"), ("TooPoorMessage", "Message"));
        AssertProperties("BSC_ThemeStand", ("Element", "BSC_ThemeElement"), ("AlreadyOwned", "Message"), ("ChangedMessage", "Message"));
        AssertProperties("BSC_ThemeSelector", ("Menu", "Message"));
    }

    static void AssertProperties(string script, params (string Name, string Type)[] expected) =>
        Assert.Equal(expected.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase),
            Sources.PropertiesOf(script).Select(p => (p.Key, p.Value)).OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase));

    /// <summary>A save keeps a property's value as it was: what may grow lives in a FormList.</summary>
    /// <summary>The compiler of the game refuses it, and the tests that play the scripts do not notice.</summary>
    [Fact]
    public void No_variable_of_a_function_has_the_name_of_one_of_its_script()
    {
        Assert.Equal(["Here", "Player", "akShelf"], Shadowed("ScriptName A\nInt Here ; where\nActor Property Player Auto\nForm akShelf\nInt Other\nFunction F(Form akShelf, Int aiMine)\n\tCell here = None\n\tActor[] Player = None\n\tInt Mine\n"
            + "\tReturn Other\nEndFunction\n").Order(StringComparer.Ordinal));
        Assert.Empty(Directory.GetFiles(Repository.Scripts, "*.psc").SelectMany(file => Shadowed(File.ReadAllText(file)).Select(name => $"{Path.GetFileName(file)}: {name}")));
    }

    static IEnumerable<string> Shadowed(string source)
    {
        const string Declared = @"^(?!Return\b|Function\b|Event\b)\w+(?:\[\])?\s+(?:Property\s+)?(\w+)\s*(?:=(?!=).*|\bAuto\b.*|\bAutoReadOnly\b.*|\bConditional\b.*)?$";
        var (own, used, inside) = (new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), new List<string>(), false);
        foreach (string line in Regex.Replace(source, @"\{[^}]*\}", "").Split('\n').Select(l => Regex.Replace(l, ";.*$", "").Trim()))
        {
            if (Regex.Match(line, @"^(?:\w+(?:\[\])?\s+)?(?:Function|Event)\s+\w+\s*\((.*)\)(.*)$", RegexOptions.IgnoreCase) is { Success: true } opening)
            {
                inside = !Regex.IsMatch(opening.Groups[2].Value, @"\bnative\b", RegexOptions.IgnoreCase);
                used.AddRange(Regex.Matches(opening.Groups[1].Value, @"(?:^|,)\s*\S+\s+(\w+)").Select(m => m.Groups[1].Value));
            }
            else if (Regex.IsMatch(line, "^End(Function|Event)$", RegexOptions.IgnoreCase)) inside = false;
            else if (Regex.IsMatch(line, @"^(ScriptName|Import|(Auto\s+)?State|EndState|If|ElseIf|While)\b", RegexOptions.IgnoreCase)) continue;
            else if (Regex.Match(line, Declared, RegexOptions.IgnoreCase) is { Success: true } variable)
            {
                if (inside) used.Add(variable.Groups[1].Value);
                else own[variable.Groups[1].Value] = variable.Groups[1].Value;
            }
        }
        return used.Where(own.ContainsKey).Select(name => own[name]).Distinct();
    }

    [Fact]
    public void No_theme_script_has_an_array_property()
    {
        foreach (var script in New)
            Assert.DoesNotContain(Sources.PropertiesOf(script), p => p.Value.EndsWith("[]"));
    }

    [Fact]
    public void The_kinds_of_decoration_left_only_the_stubs_that_old_saves_need()
    {
        foreach (var (script, parent) in new[] { ("BSC_DecorKind", "BSC_Purchase"), ("BSC_DecorStand", "BSC_Usable") })
        {
            Assert.True(Sources.Extends(script, parent));
            Assert.DoesNotMatch(new Regex(@"^\s*(\w+(\[\])?\s+)?(Property|Function|Event)\b", RegexOptions.IgnoreCase | RegexOptions.Multiline), Text(script));
        }
        Assert.DoesNotContain("Decors", Sources.PropertiesOf("BSC_Works").Keys, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Only the controller is looked up by FormID: the other scripts reach it through its Get().</summary>
    [Fact]
    public void Only_the_controller_holds_its_literal()
    {
        Assert.Equal(Themes.ControllerId, Sources.LookedUp(ThemeStates.ControllerScript));
        var literal = $"0x{Themes.ControllerId:X6}";
        Assert.Equal(new[] { ThemeStates.ControllerScript + ".psc" },
            Directory.GetFiles(Repository.Scripts, "*.psc").Where(f => File.ReadAllText(f).Contains(literal, StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName));
    }

    /// <summary>Nothing turns the castle's own walls off, but the repair of those that did not come, while the spare ones stand; and the controller has no word
    /// for them.</summary>
    [Fact]
    public void Nothing_takes_the_walls_of_the_castle_away()
    {
        var shells = Text(ThemeStates.ShellScript);
        Assert.Equal(["DisableNoWait", "DisableNoWait", "Disable"], Regex.Matches(Regex.Replace(shells, ";[^\r\n]*", ""), @"\.(Disable\w*)\(").Select(m => m.Groups[1].Value));
        Assert.Matches(new Regex(@"Extra\.GetAt\(Index\) as ObjectReference\)\.DisableNoWait\(\)[\s\S]+akSpare\.DisableNoWait\(\)[\s\S]+Marker\.Disable\(\)\s+Marker\.Enable\(\)\s"), shells);
        Assert.Equal(["Get", "Stand"], Regex.Matches(Text(ThemeStates.ControllerScript), @"\bBSC_ThemeShells\.(\w+)\(|\bShells\.(\w+)\(").Select(m => m.Groups[1].Value + m.Groups[2].Value).Distinct().Order());
    }

    /// <summary>Before anything else is done with a loaded game.</summary>
    [Fact]
    public void The_walls_stand_again_first() =>
        Assert.Matches(new Regex(@"Event OnPlayerLoadGame\(\)\s+(;[^\n]*\s+)*Bool Behind = False\s+BSC_ThemeShells Shells = BSC_ThemeShells\.Get\(\)\s+If Shells\s+BSC_DecorThemes Themes = BSC_DecorThemes\.Get\(\)\s+If Themes && Themes\.IsOlderThan\(5\)\s+Behind = True\s+(;[^\n]*\s+)*If !BSC_Hall\.LeaveFormerArcanaeum\(\)\s+Shells\.LeaveRebuiltRooms\(\)\s+EndIf\s+EndIf\s+Shells\.Stand\(\)\s"), Text("BSC_WorksLoader"));

    static string Body(string function) =>
        Regex.Match(Text(ThemeStates.ControllerScript), $@"^[^;\r\n]*\bFunction {function}\([^\n]*\n(.*?)^EndFunction", RegexOptions.Multiline | RegexOptions.Singleline).Groups[1].Value;

    /// <summary>In a save made before the quest of the air existed, nothing else starts it.</summary>
    [Fact]
    public void The_air_is_asked_of_a_quest_that_runs() =>
        Assert.Matches(new Regex(@"If !Atmosphere\.IsRunning\(\)\s+Atmosphere\.Start\(\)[^\n]*\s+EndIf\s+Atmosphere\.Apply\(\)"), Body("Switch"));

    /// <summary>A new instance has nothing to repair: it would cycle hundreds of markers in a new game.</summary>
    [Fact]
    public void A_new_controller_starts_at_the_version_of_the_script()
    {
        var controller = Text(ThemeStates.ControllerScript);
        Assert.Equal(Regex.Match(controller, @"^Int Property Release = (\d+)", RegexOptions.Multiline).Groups[1].Value, Regex.Match(controller, @"^Int Refreshed = (\d+)", RegexOptions.Multiline).Groups[1].Value);
    }

    /// <summary>The pages of the configuration menu are literals that must equal the titles of the theme files, in order.</summary>
    [Fact]
    public void The_menu_pages_are_the_theme_titles()
    {
        var menu = Text("BSC_ConfigMenu");
        var pages = Regex.Matches(menu, @"^String Property Theme(\d)Page = ""([^""]*)"" AutoReadOnly Hidden\s*$", RegexOptions.Multiline)
            .ToDictionary(m => int.Parse(m.Groups[1].Value), m => m.Groups[2].Value);
        Assert.Equal(Themes.ReadAll().Select(t => (t.Number, t.Title)), pages.Select(p => (p.Key, p.Value)).OrderBy(p => p.Key));
        Assert.Matches(new Regex(@"Int Function GetVersion\(\)\s+Return 10\b"), menu);
        foreach (var number in pages.Keys)
        {
            Assert.Contains($"Names[{number + 5}] = Theme{number}Page", menu);
            Assert.Contains($"Names[{number + 12}] = DeveloperMark + Theme{number}Page", menu);
        }
    }
}
