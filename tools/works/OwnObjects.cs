using System.Globalization;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Statics and lights of this mod that look like an object of the game in other textures, or in another colour
/// (<c>tools/works/layouts/objects.json</c>).</summary>
/// <remarks>The collection patches and the theme files name them by FormID, so each number is chosen in the file and never changes. They are
/// written before anything else, so that the themes find them as they find the records of the masters.</remarks>
static class OwnObjects
{
    /// <summary>The numbers that the file may give, among those that the store never hands out.</summary>
    public const uint First = FormKeyStore.LookedUp + 0x100, Last = FormKeyStore.LookedUp + 0x1FF;

    /// <param name="Skins">Textures by name.</param>
    /// <param name="Shapes">Names of the shapes of a model, by the FormKey of a record that has it, in the order in which the game numbers them.
    /// <c>tools/scenery.ps1 -Textures</c> compares them with the model.</param>
    public record Data(Dictionary<string, Skin> Skins, Dictionary<string, string[]> Shapes, Object[] Statics, Lamp[] Lights);

    /// <param name="Environment">Cube map: only for a shape whose shader reflects.</param>
    /// <param name="Mask">Where it reflects.</param>
    public record Skin(string Diffuse, string Normal, string Environment = null, string Mask = null);

    /// <param name="Id">FormID in this plugin, in hexadecimal.</param>
    /// <param name="Like">FormKey of a record whose model and bounds it takes: a static, or something the player uses, which then only shows.</param>
    /// <param name="Skins">One per shape of the model, null for a shape that keeps its textures. None at all: the model as it is.</param>
    /// <param name="Moves">The model moves by a behaviour graph: a movable static, which plays it. Not to be changed once delivered.</param>
    public record Object(string Key, string Id, string Like, string[] Skins = null, bool Moves = false);

    /// <param name="Color">Red, green and blue, 0 to 255.</param>
    public record Lamp(string Key, string Id, string Like, int[] Color, float Fade);

    public static Data Read() => Layout.Read<Data>("objects");

    /// <summary>The FormIDs that the file gives.</summary>
    public static IReadOnlySet<uint> Ids(Data data) => data.Statics.Select(s => s.Id).Concat(data.Lights.Select(l => l.Id)).Select(Number).ToHashSet();

    public static void Write(SkyrimMod mod, FormKeyStore keys, ILinkCache masters, Data data)
    {
        var skins = new Dictionary<string, FormKey>(StringComparer.Ordinal);
        foreach (var item in data.Statics)
        {
            var made = Static(item);
            if (!item.Moves) mod.Statics.Add(made);
            else mod.MoveableStatics.Add(new MoveableStatic(made.FormKey, SkyrimRelease.SkyrimSE) { EditorID = made.EditorID, ObjectBounds = made.ObjectBounds, Model = made.Model, Flags = MoveableStatic.Flag.OnLocalMap });
        }
        foreach (var lamp in data.Lights) mod.Lights.Add(Light(lamp));

        Static Static(Object item)
        {
            var like = Find<ISkyrimMajorRecordGetter>(item.Key, item.Like);
            if (like is not IModeledGetter { Model: { } model } || like is not IObjectBoundedGetter bounded) throw new InvalidOperationException($"objects: {item.Key} is like {like}, which has no model");
            var made = new Static(KeyOf(item.Key, item.Id), SkyrimRelease.SkyrimSE)
            {
                EditorID = "BSC_" + item.Key, ObjectBounds = bounded.ObjectBounds.DeepCopy(), Model = new Model { File = model.File.GivenPath },
            };
            if (like is IStaticGetter other) made.MaxAngle = other.MaxAngle;
            if (item.Skins == null) return made;
            if (!data.Shapes.TryGetValue(item.Like, out var shapes) || shapes.Length != item.Skins.Length)
                throw new InvalidOperationException($"objects: {item.Key} has {item.Skins.Length} skins, {item.Like} has {shapes?.Length ?? 0} shapes");
            made.Model.AlternateTextures = new();
            for (int i = 0; i < shapes.Length; i++)
            {
                if (item.Skins[i] is not { } skin) continue;
                var texture = new AlternateTexture { Name = shapes[i], Index = i };
                texture.NewTexture.SetTo(SkinOf(item.Key, skin));
                made.Model.AlternateTextures.Add(texture);
            }
            return made;
        }

        Light Light(Lamp lamp)
        {
            var made = Find<ILightGetter>(lamp.Key, lamp.Like).Duplicate(KeyOf(lamp.Key, lamp.Id));
            made.EditorID = "BSC_Light_" + lamp.Key;
            made.Color = System.Drawing.Color.FromArgb(0, lamp.Color[0], lamp.Color[1], lamp.Color[2]);
            made.FadeValue = lamp.Fade;
            return made;
        }

        FormKey SkinOf(string key, string name)
        {
            if (skins.TryGetValue(name, out var known)) return known;
            if (!data.Skins.TryGetValue(name, out var skin)) throw new InvalidOperationException($"objects: {key} wears {name}, which is not a skin");
            var set = new TextureSet(keys["txst:object:" + name], SkyrimRelease.SkyrimSE)
            {
                EditorID = "BSC_Surface_" + name, Diffuse = skin.Diffuse, NormalOrGloss = skin.Normal, Environment = skin.Environment, EnvironmentMaskOrSubsurfaceTint = skin.Mask,
                Flags = 0,
            };
            mod.TextureSets.Add(set);
            return skins[name] = set.FormKey;
        }

        FormKey KeyOf(string key, string id) => keys.Fixed("object:" + key, Number(id));

        T Find<T>(string key, string like) where T : class, ISkyrimMajorRecordGetter =>
            masters.TryResolve<T>(FormKey.Factory(like), out var found) ? found : throw new InvalidOperationException($"objects: {key} is like {like}, which no master has as a {typeof(T).Name}");
    }

    static uint Number(string id) =>
        uint.TryParse(id, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint number) && number is >= First and <= Last ? number
            : throw new InvalidOperationException($"objects: {id} is not a FormID from {First:X6} to {Last:X6}");
}
