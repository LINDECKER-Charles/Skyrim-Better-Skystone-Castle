namespace CastleTests;

/// <summary>The lectern of the themes, run on the text of its scripts: what it tells, and how long it takes to open.</summary>
public sealed class ThemeLecternTests
{
    [Fact]
    public void The_lectern_tells_what_is_owned_and_opens_at_once()
    {
        var game = new Showroom(elements: 30, owned: [4, 0, 30]);
        var time = game.Open();
        Assert.Equal("Menu 4 0 30", game.Said);
        Assert.InRange(time.Frames, 1, ScriptTime.FramesPerSecond / 2);
    }

    sealed class Showroom : Papyrus.IHost
    {
        sealed record List(object[] Items);
        sealed record Setting(int Value);
        sealed record Text;

        readonly Papyrus.Instance controller, lectern;
        ScriptTime time;

        public Showroom(int elements, int[] owned)
        {
            controller = Script("BSC_DecorThemes");
            controller["Themes"] = new List(owned.Select(count =>
            {
                var theme = Script("BSC_Theme");
                theme["Elements"] = new List(Enumerable.Range(0, elements).Select(i =>
                {
                    var element = new Papyrus.Instance([Source("BSC_Purchase"), Source("BSC_ThemeElement")], this);
                    element["Owned"] = new Setting(i < count ? 1 : 0);
                    return (object)element;
                }).ToArray());
                return (object)theme;
            }).ToArray());
            lectern = new([Source("BSC_Usable"), Source("BSC_ThemeSelector")], this);
            lectern["Menu"] = new Text();
        }

        public string Said { get; private set; }

        public ScriptTime Open()
        {
            time = new();
            lectern.Call("Use");
            return time;
        }

        Papyrus.Instance Script(string name) => new(Source(name), this);

        static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n");

        public void Spend(int instructions) => time?.Ran(instructions);

        public object Cast(object value, string type) => value;

        public object Call(object target, string function, object[] arguments)
        {
            if (target is Papyrus.Library { Name: "BSC_DecorThemes" }) return controller;
            if (target is Papyrus.Library { Name: "BSC_Works" }) return null; // nothing says that the last count still holds
            time.Asked(function);
            switch (target, function)
            {
                case (List list, "GetSize"): return list.Items.Length;
                case (List list, "GetAt"): return list.Items[(int)arguments[0]];
                case (List list, "ToArray"): return list.Items.ToArray();
                case (Setting setting, "GetValueInt"): return setting.Value;
                case (Text, "Show"): Said = $"Menu {string.Join(' ', arguments)}"; return 3;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
