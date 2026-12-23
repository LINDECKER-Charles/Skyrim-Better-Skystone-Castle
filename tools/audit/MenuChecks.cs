using Mutagen.Bethesda;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The buttons of a message box stand in one row, whatever its length: past the width of the screen, the first and the last ones cannot be read. The text
/// above them wraps: what a button has to explain goes there.</summary>
static class MenuChecks
{
    /// <summary>Of the screen, in the units of the interface of the game, and what a row may take of it.</summary>
    const float Screen = 1280, Widest = Screen * .96f;

    /// Around each button, and what the last one gives back.
    const float Around = 54, Last = 25, Edges = 40;

    /// Size of the letters, and the space after each one.
    const float Size = 22, Spacing = .8f;

    public static void Run(PluginSet plugins, Report report)
    {
        foreach (var menu in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IMessageGetter>()).Where(m => m.MenuButtons.Count > 0))
            if (Width(menu.MenuButtons.Select(b => b.Text?.String ?? "")) is var width && width > Widest)
                report.Problem($"{menu.EditorID}: its {menu.MenuButtons.Count} buttons take {width:0} of the {Screen:0} units of the screen, {Widest:0} at most: shorten them, and explain in the text, that wraps");
    }

    public static float Width(IEnumerable<string> buttons) => buttons.Sum(b => b.Sum(c => Share(c) * Size + Spacing) + Around) - Last + Edges;

    /// <summary>Of its size, rounded up by kind of letter: measured on the condensed font of the game.</summary>
    static float Share(char letter) => letter switch
    {
        'i' or 'j' or 'l' or ' ' or ',' or '.' or ':' or ';' => .21f,
        't' or 'I' => .225f,
        '\'' or '-' or 'f' or 'r' or 's' or 'c' or '(' or ')' or '!' or '"' => .28f,
        'm' or 'M' or 'W' or '%' => .6f,
        'w' or 'G' or 'D' or 'U' or 'N' or 'H' or 'O' or 'Q' => .49f,
        'e' or 'v' or 'z' or 'o' or 'y' or 'E' or 'F' or 'J' or 'L' or 'S' or 'T' or 'C' or '?' => .376f,
        >= 'a' and <= 'z' or 'P' or 'V' or 'Y' or 'Z' => .396f,
        >= '0' and <= '9' or 'A' or 'B' or 'R' or 'K' or 'X' => .43f,
        _ => .5f,
    };
}
