using System.Globalization;
using System.Text;

namespace CastleWorks;

/// <summary>Refits the crafting wing in the text of the main plugin (<c>plugins/</c>), as <c>layouts/wing/refit.json</c> says: the references of the
/// earlier wing that its new rooms do without are taken out, and the ones that stay (containers, registers, stations, merchants, bookcases) go
/// where the new rooms want them. Run again, it changes nothing.</summary>
/// <remarks>A save keeps a persistent reference where it first met it, and a marker as well: what moves gets a new marker, linked to it, and
/// <c>BSC_Fixture</c> takes it there as its cell loads. The old marker stays where it stood, and nothing goes to it any more (audit: PlaceChecks).
/// What is taken out keeps its number in <c>layouts/retired.json</c>: a save that holds it as hidden would hide whatever took it.</remarks>
static class WingRefit
{
    const string Main = "BetterSkystoneCastle", Plugin = Main + ".esp", Cell = "BSC_CraftingWing", Heading = "000034:Skyrim.esm", Fixture = "BSC_Fixture";

    /// <summary>Numbers below this one are references of the plugin itself; the works write the others again on each run.</summary>
    const uint Works = 0x020000;

    /// <param name="Retire">Numbers and ranges of the references taken out, as in <c>layouts/retired.json</c>.</param>
    public sealed record Table(string Retire, Place[] Places)
    {
        public static Table Read() => Layout.Read<Table>("wing/refit");
    }

    /// <param name="Ref">EditorID of the reference, or its number when it has none.</param>
    /// <param name="At">In the cell.</param>
    /// <param name="Turn">Degrees about the vertical.</param>
    /// <param name="Marker">Number of its new marker, for what a save keeps in place: what is persistent.</param>
    public sealed record Place(string Ref, float[] At, float Turn = 0, string Marker = null);

    /// <param name="Files">Text by file name, with LF, of the files that change.</param>
    public sealed record Result(IReadOnlyDictionary<string, string> Files, int Retired, int Moved, int Markers);

    /// <param name="files">Text of every file of the main plugin, by name.</param>
    /// <param name="retired">Numbers of <c>layouts/retired.json</c> for the main plugin.</param>
    public static Result Apply(Table table, IReadOnlyDictionary<string, string> files, IReadOnlySet<uint> retired)
    {
        var gone = Retired.Parse(table.Retire);
        if (gone.FirstOrDefault(n => n >= Works) is var works and > 0) throw new InvalidOperationException($"wing/refit.json: {works:X6} is written by the works, not by the refit");
        if (gone.Where(n => !retired.Contains(n)).Order().ToList() is { Count: > 0 } unlisted)
            throw new InvalidOperationException($"layouts/retired.json has no {string.Join(", ", unlisted.Take(5).Select(n => $"{n:X6}"))}{(unlisted.Count > 5 ? $" and {unlisted.Count - 5} more" : "")}");
        string room = files.Keys.Single(IsRoom);
        var records = Regroup.Split(files[room].Replace("\r\n", "\n"));
        var number = Regroup.Reference(Plugin);

        // What still names a reference that goes: only the works, which are written again.
        foreach (var (name, text) in files)
            foreach (var record in name == room ? records : Regroup.Split(text.Replace("\r\n", "\n")))
            {
                if (OwnNumber(record) is not { } own || own >= Works || gone.Contains(own)) continue;
                if (record.Skip(1).SelectMany(l => number.Matches(l)).Select(m => Convert.ToUInt32(m.Groups[1].Value, 16)).FirstOrDefault(n => n != own && gone.Contains(n)) is var named and > 0)
                    throw new InvalidOperationException($"{own:X6} ({Path.GetFileName(Path.GetDirectoryName(name))}) still names {named:X6}, which the refit takes out");
            }
        int before = records.Count;
        records.RemoveAll(r => OwnNumber(r) is { } own && gone.Contains(own));
        int taken = before - records.Count;

        int moved = 0, markers = 0;
        foreach (var place in table.Places)
        {
            var record = (IsNumber(place.Ref) ? records.SingleOrDefault(r => OwnNumber(r) == Convert.ToUInt32(place.Ref, 16)) : records.SingleOrDefault(r => r.Contains($"  EditorID: {place.Ref}")))
                ?? throw new InvalidOperationException($"{place.Ref} is not in {Cell}");
            // Someone who walks is where his day takes him: the works give each merchant his post (PostWriter).
            bool walks = record[0] == "- MutagenObjectType: PlacedNpc", persistent = record.Any(l => l.Trim() == "- 0x400");
            if (walks && place.Marker != null) throw new InvalidOperationException($"{place.Ref} walks: it has no marker");
            if (persistent && !walks && place.Marker == null) throw new InvalidOperationException($"{place.Ref} is persistent: a save keeps it in place, it needs a new marker");
            if (Move(record, place.At, place.Turn)) moved++;
            if (place.Marker == null) continue;
            uint id = Convert.ToUInt32(place.Marker, 16);
            if (id >= Works || gone.Contains(id) || retired.Contains(id)) throw new InvalidOperationException($"{place.Ref}: {place.Marker} cannot be the number of a new marker");
            var marker = records.SingleOrDefault(r => OwnNumber(r) == id);
            if (marker == null)
            {
                marker = ["- MutagenObjectType: PlacedObject", $"  FormKey: {place.Marker}:{Plugin}", "  MajorRecordFlagsRaw: 1024", "  SkyrimMajorRecordFlags:", "  - 0x400",
                    $"  Base: {Heading}", "  Placement:", "    Position: 0, 0, 0"];
                records.Insert(InsertionPoint(records, id), marker);
                markers++;
            }
            else if (!marker.Contains($"  Base: {Heading}")) throw new InvalidOperationException($"{place.Marker} is not a marker");
            Move(marker, place.At, place.Turn);
            Link(record, $"{place.Marker}:{Plugin}");
            AddFixture(record);
        }

        var changed = new Dictionary<string, string>();
        string after = string.Join('\n', records.SelectMany(r => r));
        if (after != files[room].Replace("\r\n", "\n")) changed[room] = after;
        return new(changed, taken, moved, markers);
    }

    /// <summary>A reference without an EditorID, as a station, is given by its number.</summary>
    static bool IsNumber(string reference) => reference.Length == 6 && reference.All(Uri.IsHexDigit);

    static bool IsRoom(string file) => Path.GetFileName(Path.GetDirectoryName(file) ?? "").StartsWith(Cell + " ", StringComparison.Ordinal) && Path.GetFileName(file) == "RecordData.yaml";

    static uint? OwnNumber(List<string> record) =>
        record.Count > 1 && record[1].StartsWith("  FormKey: ", StringComparison.Ordinal) && record[1].EndsWith(":" + Plugin, StringComparison.Ordinal)
            ? Convert.ToUInt32(record[1]["  FormKey: ".Length..][..6], 16) : null;

    /// <summary>Among the persistent references, in the order of their numbers.</summary>
    static int InsertionPoint(List<List<string>> records, uint id)
    {
        int start = records.FindIndex(r => r[0] == "Persistent:"), end = records.FindIndex(start + 1, r => !r[0].StartsWith('-'));
        if (start < 0) throw new InvalidOperationException($"{Cell} has no persistent references");
        if (end < 0) end = records.Count;
        for (int i = start + 1; i < end; i++)
            if (OwnNumber(records[i]) is { } own && own > id) return i;
        return end;
    }

    /// <returns>True when it was elsewhere.</returns>
    static bool Move(List<string> record, float[] at, float turn)
    {
        const string Position = "    Position: ", Rotation = "    Rotation: ";
        int line = record.FindIndex(l => l.StartsWith(Position, StringComparison.Ordinal));
        if (line < 0) throw new InvalidOperationException($"{record[1].Trim()} has no position");
        string position = Position + Text(at[0], at[1], at[2]);
        float radians = Geometry.Wrapped(turn * Geometry.Degree);
        string rotation = turn % 360 == 0 ? null : Rotation + Text(0, 0, radians);
        int turned = line + 1 < record.Count && record[line + 1].StartsWith(Rotation, StringComparison.Ordinal) ? line + 1 : -1;
        bool same = record[line] == position && (turned < 0 ? rotation == null : record[turned] == rotation);
        if (same) return false;
        record[line] = position;
        if (turned >= 0) record.RemoveAt(turned);
        if (rotation != null) record.Insert(line + 1, rotation);
        return true;
    }

    /// <summary>Links the reference to its marker: the link without a keyword is the way back of <c>BSC_Fixture</c>.</summary>
    static void Link(List<string> record, string marker)
    {
        int links = record.IndexOf("  LinkedReferences:");
        if (links < 0)
        {
            int placement = record.IndexOf("  Placement:");
            record.InsertRange(placement, ["  LinkedReferences:", $"  - Reference: {marker}"]);
            return;
        }
        // A link with a keyword reads "- KeywordOrReference:" first; the one without starts with its reference.
        int own = record.FindIndex(links + 1, l => l.StartsWith("  - Reference: ", StringComparison.Ordinal));
        if (own < 0) record.Insert(links + 1, $"  - Reference: {marker}");
        else record[own] = $"  - Reference: {marker}";
    }

    static void AddFixture(List<string> record)
    {
        if (record.Contains($"    - Name: {Fixture}")) return;
        int scripts = record.IndexOf("    Scripts:");
        if (scripts >= 0) record.Insert(scripts + 1, $"    - Name: {Fixture}");
        else
        {
            int at = record.FindIndex(l => l.StartsWith("  Base: ", StringComparison.Ordinal));
            record.InsertRange(at, ["  VirtualMachineAdapter:", "    Scripts:", $"    - Name: {Fixture}"]);
        }
    }

    static string Text(float x, float y, float z) => string.Create(CultureInfo.InvariantCulture, $"{x + 0f}, {y + 0f}, {z + 0f}");

    /// <summary>Called by <c>tools/refit.ps1</c>.</summary>
    /// <param name="plugins">Folder of the text of the plugins.</param>
    public static int Run(string plugins)
    {
        var folder = Path.Combine(plugins, Main);
        var files = Directory.GetFiles(folder, "*.yaml", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllText);
        var result = Apply(Table.Read(), files, Retired.Read()[Mutagen.Bethesda.Plugins.ModKey.FromFileName(Plugin)]);
        foreach (var (file, text) in result.Files) File.WriteAllText(file, text, new UTF8Encoding(false));
        Console.WriteLine(result.Files.Count == 0 ? "  The crafting wing is refitted already: nothing to change"
            : $"  {Cell}: {result.Retired} references taken out, {result.Moved} moved, {result.Markers} new markers");
        return 0;
    }
}
