namespace CastleScenery;

/// <summary>What a shape wears against what its shader reads: files that are not there, maps that are missing or serve for nothing, surfaces that cannot be lit.</summary>
static class SkinCheck
{
    static readonly string[] Names = ["colour", "normal", "glow", "height", "cube", "mask", "inner", "backlight"];

    /// <param name="exists">True for a path under textures\ that some archive or folder has.</param>
    public static IEnumerable<Defect> Find(IReadOnlyList<Worn> room, Func<string, bool> exists)
    {
        foreach (var same in room.GroupBy(w => (w.Piece.Model, w.Shape.Number, w.Shape.Name, w.Set)))
        {
            var (worn, count) = (same.First(), same.Count());
            var (look, slots) = (worn.Shape.Look, worn.Shape.Slots);
            bool ours = same.Any(w => w.Piece.IsOurs) || GameFiles.IsOurs(worn.Piece.Model), made = GameFiles.IsOurs(worn.Piece.Model);
            Defect Found(string text) => new("skin", $"{worn.Label}{(count > 1 ? $" and {count - 1} more" : "")}: {text}", ours, count, count, worn.Piece);

            foreach (int slot in worn.Shape.Read.Append(LitShape.Mask).Where(s => worn.Shape.Uses(s)))
                if (slots[slot] != "" && !exists(slots[slot])) yield return Found($"{slots[slot]} ({Names[slot]}) is in no archive nor folder{(slot == LitShape.Diffuse ? ", purple in the game" : "")}");
            if (look.IsEffect) continue;
            if (slots[LitShape.Diffuse] == "" && (made || worn.Set != null)) yield return Found("no colour texture");
            // The game has a few models without one, that nobody chose here.
            if (slots[LitShape.Normal] == "" && (made || worn.Set != null)) yield return Found("no normal map: it is lit as a flat board");
            if (worn.Set != null && !worn.IsCast)
            {
                foreach (int slot in new[] { LitShape.Glow, LitShape.Cube })
                    if (worn.Shape.Uses(slot) && slots[slot] == "") yield return Found($"its shader reads a {Names[slot]} map, and {worn.Set} has none");
                foreach (int slot in new[] { LitShape.Glow, LitShape.Cube })
                    if (!worn.Shape.Uses(slot) && slots[slot] != "") yield return Found($"{worn.Set} gives a {Names[slot]} map that the shader of the shape does not read");
            }
            if (look.IsBlack && made) yield return Found("its vertex colours turn it black");
            if (!made) continue;
            if (worn.Shape.Normals == null && !look.IsModelSpace) yield return Found("no normals: no light falls on it");
            else if (!look.HasTangents && !look.IsModelSpace) yield return Found("no tangents: its normal map does nothing");
        }
    }
}
