using System.Collections.Concurrent;
using System.Numerics;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Looks for the defects of texture that a player notices, in any room of the game or of ours, in a state of the decoration themes.</summary>
sealed class DefectCheck(SceneReader reader, GameFiles files, TextureScale scale, Reviews reviews)
{
    readonly ConcurrentDictionary<string, IReadOnlyList<LitShape>> models = new();
    readonly ConcurrentDictionary<string, (int, int)?> sizes = new();

    public sealed record Result(int Pieces, int Shapes, int Places, int LeftOut, IReadOnlyList<Defect> Defects);

    public Result Run(string cell, ThemeState state)
    {
        var room = Dressed(cell, state);
        var pieces = reader.Read(cell, state);
        var arrivals = reader.Arrivals(cell).Concat(reader.ArrivalsByDoors(cell)).ToList();
        var standing = cell == Outside.World ? [] : new ReachCheck(pieces).Standing(arrivals);
        var sight = new BackCheck(room, standing);
        var found = SkinCheck.Find(room, files.Has).Concat(StretchCheck.Find(room, scale, SizeOf)).Concat(FacetCheck.Find(room)).Concat(sight.Find())
            .Concat(Copies.Told(FlickerCheck.Find(room, sight.IsSeen), pieces)).Concat(StackCheck.Find(pieces, p => reviews[p.Model] is { Mount: Mount.Room }, sight.IsSeen)).ToList();
        return new(pieces.Count, room.Count, sight.Places, sight.LeftOut, found.OrderBy(d => d.Rule, StringComparer.Ordinal).ThenByDescending(d => d.Size).ToList());
    }

    /// <summary>Every shape that the state shows, in what its record makes it wear.</summary>
    IReadOnlyList<Worn> Dressed(string cell, ThemeState state)
    {
        var records = reader.Shown(cell, state).ToDictionary(r => r.FormKey.ToString());
        return reader.Read(cell, state).AsParallel().AsOrdered().SelectMany(piece =>
        {
            if (!records.TryGetValue(piece.Id, out var reference)) return []; // The ground.
            var shapes = models.GetOrAdd(piece.Model, path => files.Read(path) is { } bytes ? LitShape.Of(bytes) : []);
            var item = reader.BaseOf(reference);
            bool isCast = GlassCheck.IsCast(reference, item);
            var sets = ((item as IModeledGetter)?.Model?.AlternateTextures ?? []).GroupBy(t => t.Index).ToDictionary(t => t.Key, t => reader.Find<ITextureSetGetter>(t.Last().NewTexture.FormKey));
            return shapes.Select(s => sets.GetValueOrDefault(s.Number) is { } set ? new Worn(piece, s.Wearing(Slots(set)), set.EditorID ?? set.FormKey.ToString(), isCast) : new Worn(piece, s, IsCast: isCast));
        }).ToList();
    }

    /// <summary>The files of a texture set, in the order of the slots of a model.</summary>
    static string[] Slots(ITextureSetGetter set) => new[] { set.Diffuse, set.NormalOrGloss, set.GlowOrDetailMap, set.Height, set.Environment, set.EnvironmentMaskOrSubsurfaceTint, set.Multilayer, set.BacklightMaskOrSpecular }
        .Select(t => string.IsNullOrEmpty(t?.GivenPath) ? "" : TextureCheck.TexturePath(t.GivenPath)).ToArray();

    /// From the header of the file.
    (int, int)? SizeOf(string texture) => sizes.GetOrAdd(texture, path => files.Read(path) is { Length: > 20 } bytes ? (BitConverter.ToInt32(bytes, 16), BitConverter.ToInt32(bytes, 12)) : null);
}
