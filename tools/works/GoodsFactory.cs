using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>What the services give: benefits, baskets, chests.</summary>
sealed class GoodsFactory
{
    readonly PluginBuilder plugin;

    public GoodsFactory(PluginBuilder plugin) => this.plugin = plugin;

    public static FormKey Vanilla(string id) => FormKey.Factory(id + ":Skyrim.esm");

    /// <summary>Eaten or enjoyed on the spot: never seen in an inventory.</summary>
    /// <param name="food">What it looks like. Null for what is not eaten.</param>
    public FormKey Potion(string key, string name, Services.Benefit[] benefits, FormKey? food)
    {
        var potion = plugin.Add(new Ingestible(plugin.Key("alch:" + key), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_" + key, Name = name, Flags = Ingestible.Flag.NoAutoCalc | Ingestible.Flag.FoodItem, ObjectBounds = new ObjectBounds(),
        });
        if (food is { } mesh)
        {
            potion.Model = plugin.Find<IModeledGetter>(mesh).Model.DeepCopy();
            potion.ConsumeSound.SetTo(plugin.Find<ISoundDescriptorGetter>("ITMFoodEat"));
        }
        foreach (var benefit in benefits)
        {
            var effect = new Effect { Data = new EffectData { Magnitude = benefit.Strength, Duration = benefit.Seconds } };
            effect.BaseEffect.SetTo(plugin.Find<IMagicEffectGetter>(benefit.Effect));
            potion.Effects.Add(effect);
        }
        return potion.FormKey;
    }

    /// <summary>List whose items all come at once, drawn again for each one that is asked for.</summary>
    public FormKey LeveledList(string key, (string Item, int Count)[] items)
    {
        var list = plugin.Add(new LeveledItem(plugin.Key("lvli:" + key), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_" + key, ObjectBounds = new ObjectBounds(), Entries = new(),
            Flags = LeveledItem.Flag.UseAll | LeveledItem.Flag.CalculateForEachItemInCount | LeveledItem.Flag.CalculateFromAllLevelsLessThanOrEqualPlayer,
        });
        foreach (var (item, count) in items)
            list.Entries.Add(new LeveledItemEntry { Data = new LeveledItemEntryData { Level = 1, Count = (short)count, Reference = Vanilla(item).ToLink<IItemGetter>() } });
        return list.FormKey;
    }

    /// <summary>Empty container that never respawns, and looks like what it holds.</summary>
    /// <param name="model">Built by tools/containers.</param>
    public FormKey Chest(string key, string name, string model, ObjectBounds bounds)
    {
        var chest = plugin.Add(new Container(plugin.Key("cont:" + key), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_" + key, Name = name, Model = new Model { File = model }, ObjectBounds = bounds,
        });
        chest.OpenSound.SetTo(Vanilla("03C86D"));
        chest.CloseSound.SetTo(Vanilla("03C870"));
        return chest.FormKey;
    }
}
