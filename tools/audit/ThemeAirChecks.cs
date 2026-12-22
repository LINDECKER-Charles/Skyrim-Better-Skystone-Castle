using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The air of the rooms that the themes change. A script gives it, and says nothing when it cannot: a room must be one that takes a fog, know
/// its air as built, and never have to choose between two airs of one theme.</summary>
static class ThemeAirChecks
{
    public static void Run(ThemeContext themes)
    {
        var report = themes.Report;
        var quests = themes.Plugins.Main.Quests.Where(q => q.Script(AirWriter.QuestScript) != null).ToList();
        if (quests.Count != 1)
        {
            report.Problem($"{quests.Count} quests carry {AirWriter.QuestScript}, not one");
            return;
        }
        var looked = themes.Plugins.Sources.LookedUpBy(AirWriter.QuestScript);
        if (looked.Count != 1 || looked[0] != quests[0].FormKey.ID) report.Problem($"{quests[0]} is not where {AirWriter.QuestScript}.Get() looks for it");
        var rooms = themes.List(quests[0].Script(AirWriter.QuestScript).One("Rooms"));
        if (rooms == null)
        {
            report.Problem($"{quests[0]}: Rooms is None, where the list must be, even empty");
            return;
        }
        var woken = themes.Carrying(AirWriter.RoomScript).ToList();
        foreach (var stray in woken.Where(r => !rooms.Contains(r.FormKey))) report.Problem($"{stray} is not in Rooms: a purchase would not change the air around the player");
        foreach (var wrong in rooms.Except(woken.Select(r => r.FormKey))) report.Problem($"Rooms holds {themes.Name(wrong)}, which has no {AirWriter.RoomScript}");

        var cells = themes.Plugins.Main.EnumerateMajorRecords<ICellGetter>().SelectMany(c => c.Persistent.Select(p => (p.FormKey, Cell: c))).ToLookup(p => p.FormKey, p => p.Cell);
        foreach (var room in woken) CheckRoom(themes, room, cells[room.FormKey].FirstOrDefault());
    }

    static void CheckRoom(ThemeContext themes, IPlacedObjectGetter room, ICellGetter cell)
    {
        var report = themes.Report;
        if (cell == null)
        {
            report.Problem($"{room} is not persistent: the quest would not find it");
            return;
        }
        if (!cell.Flags.HasFlag(Cell.Flag.IsInteriorCell) || cell.Flags.HasFlag(Cell.Flag.ShowSky)) report.Problem($"{cell.EditorID} shows the sky: the game takes no fog from a script there");
        if (cell.Lighting is not { } light || (light.Inherits & AirWriter.Fogs) != 0) report.Problem($"{cell.EditorID} takes its fog from its lighting template: the one of a script would not show");

        var airs = (themes.List(room.Script(AirWriter.RoomScript).One("Airs")) ?? []).Select(a => (Key: a, Script: (themes.Plugins.Records.GetValueOrDefault(a) as IPlacedObjectGetter)?.Script(AirWriter.AirScript))).ToList();
        foreach (var wrong in airs.Where(a => a.Script == null)) report.Problem($"the airs of {cell.EditorID} hold {themes.Name(wrong.Key)}, which has no {AirWriter.AirScript}");
        airs.RemoveAll(a => a.Script == null);
        if (airs.Count < 2 || !airs[0].Script.One("Element").IsNull || airs.Skip(1).Any(a => a.Script.One("Element").IsNull))
        {
            report.Problem($"the airs of {cell.EditorID} are not the room as built, then one per theme");
            return;
        }
        foreach (var (key, script) in airs)
        {
            var colors = script.Numbers("FogColors");
            if (colors.Count != 6 || colors.Any(c => c is < 0 or > 255)) report.Problem($"{themes.Name(key)} does not have two colours of three parts from 0 to 255");
        }
        if (cell.Lighting is { } built)
            foreach (string wrong in Differences(airs[0].Script, built, cell.LightingTemplate.FormKey))
                report.Problem($"{themes.Name(airs[0].Key)}: {wrong} is not what {cell.EditorID} has as built: leaving a theme would not give it back");
        var elements = airs.Skip(1).Select(a => (a.Key, Member: themes.Members.FirstOrDefault(m => m.Element.Reference == a.Script.One("Element")))).ToList();
        foreach (var (key, _) in elements.Where(e => e.Member == null)) report.Problem($"{themes.Name(key)} belongs to no element of a theme");
        foreach (var twice in elements.Where(e => e.Member != null).GroupBy(e => e.Member.Theme.Key).Where(g => g.Count() > 1))
            report.Problem($"theme {twice.Key} gives {cell.EditorID} {twice.Count()} airs: {string.Join(" and ", twice.Select(t => themes.Name(t.Key)))}");
    }

    /// <summary>What an air says otherwise than its cell. The template is one of the masters: None stands for a room without one.</summary>
    static IEnumerable<string> Differences(IScriptEntryGetter air, ICellLightingGetter built, FormKey template)
    {
        if (!air.Numbers("FogColors").SequenceEqual(new[] { built.FogNearColor, built.FogFarColor }.SelectMany(c => new int[] { c.R, c.G, c.B }))) yield return "FogColors";
        foreach (var (name, value) in new[] { ("FogNear", built.FogNear), ("FogFar", built.FogFar), ("FogPower", built.FogPower) })
            if (air.Number(name) != value) yield return name;
        if (air.One("Template") != template) yield return "Template";
    }
}
