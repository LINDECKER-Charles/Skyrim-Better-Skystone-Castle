namespace CastleTests;

/// <summary>How long a script keeps the player waiting, in frames of the game. Two things take time: the game answers most questions of a script once per frame, and it runs a hundred
/// instructions of a script per frame. Checked against the one delay that a player has measured: the register of the Great Library took "easily 5 seconds" to open on 2026-12-23,
/// when it counted its 618 titles twice, about 250 frames of instructions and 40 of questions.</summary>
sealed class ScriptTime
{
    public const int InstructionsPerFrame = 100, FramesPerSecond = 60;

    /// <summary>What the game answers at once: the category "Non-delayed Native Function" of the wiki of the Creation Kit, read on 2026-12-23. The functions of SKSE are not in it: each
    /// one counts for a frame here, which is the worst case.</summary>
    static readonly HashSet<string> AtOnce = new(StringComparer.OrdinalIgnoreCase)
    {
        "Abs", "Acos", "Asin", "Atan", "Ceiling", "Cos", "Floor", "Pow", "Sin", "Sqrt", "Tan", "Trace", "GetForm", "GetFormFromFile", "GetValue", "GetValueInt", "SetValue", "SetValueInt",
        "GetReference", "GetActorReference", "ForceRefTo", "GetOwningQuest", "DisableNoWait", "EnableNoWait", "RegisterForSingleUpdate", "RegisterForSingleUpdateGameTime", "UnregisterForUpdate",
        "UnregisterForUpdateGameTime", "GoToState", "PluginName",
    };

    int answers, instructions;

    public int Frames => answers + instructions / InstructionsPerFrame;

    public void Asked(string function)
    {
        if (!AtOnce.Contains(function)) answers++;
    }

    public void Ran(int count) => instructions += count;
}
