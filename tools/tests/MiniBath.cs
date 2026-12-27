using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>The smallest baths that pass every check: two pools of the castle where triggers undress people, the second one with a trigger of
/// another mod too, and our box that undresses the player. <see cref="Drain"/> dries the second one.</summary>
sealed class MiniBath
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Persistent = 0x400;

    static readonly P3Float Size = new(200, 200, 100);
    static readonly P3Float Drained = new(2000, 0, 0);

    readonly SkyrimMod castle;
    readonly P3Float here;
    readonly FormKey spell, effect;
    readonly Cell baths;

    /// What a trigger of another mod is placed with.
    readonly FormKey otherBox;
    FormKey towel;

    /// <summary>Water and trigger of the bath, and of the pool to drain, as the castle has them.</summary>
    public PlacedObject Pool { get; }
    public PlacedObject Trigger { get; }
    public PlacedObject DryPool { get; }
    public PlacedObject DryTrigger { get; }

    /// <summary>The trigger of the other mod in the pool to drain.</summary>
    public PlacedObject OtherTrigger { get; }

    /// <summary>Cell of the baths of the castle.</summary>
    public FormKey Cell => baths.FormKey;

    /// <summary>Location of the rooms of the castle, a part of the one of the grounds.</summary>
    public FormKey Rooms => Id(0x000947);

    public FormKey Gone { get; private set; }
    public PlacedObject Box { get; private set; }

    /// <summary>Our box over the bath of the castle.</summary>
    public PlacedObject Watch { get; private set; }
    public Quest Quest { get; private set; }

    /// <summary>The bath that lost the trigger of the castle: its water, our box that undresses everyone there, and the marker that tells how high it is.</summary>
    public PlacedObject SecondPool { get; private set; }
    public PlacedObject SecondBox { get; private set; }
    public PlacedObject Surface { get; private set; }
    public FormList Pools { get; private set; }

    /// <summary>The baths as the castle has them, before our plugin.</summary>
    public MiniBath(SkyrimMod castle, Cell baths, P3Float here)
    {
        (this.castle, this.baths, this.here) = (castle, baths, here);
        (spell, effect, otherBox) = (Id(0x000940), Id(0x000941), Id(0x000942));
        castle.MagicEffects.Add(new MagicEffect(effect, Release) { EditorID = "Naked" });
        castle.Spells.Add(new Spell(spell, Release) { EditorID = "NakedSpell" });
        castle.Activators.Add(new Activator(otherBox, Release) { EditorID = "OtherBox", VirtualMachineAdapter = Scripts.Attach("dz_undress_player_NPC_script") });
        castle.Activators.Add(new Activator(Id(0x000943), Release) { EditorID = "Box" });
        var water = new Activator(Id(0x000944), Release) { EditorID = "Water", ObjectBounds = PluginBuilder.Bounds(-100, -100, 0, 100, 100, 0) };
        water.WaterType.SetTo(Id(0x000945));
        castle.Activators.Add(water);
        castle.Locations.Add(new Location(Id(0x000946), Release) { EditorID = "GroundsLocation" });
        var rooms = new Location(Rooms, Release) { EditorID = "CastleLocation" };
        rooms.ParentLocation.SetTo(Id(0x000946));
        castle.Locations.Add(rooms);
        baths.Location.SetTo(rooms);
        castle.Waters.Add(new Water(Id(0x000945), Release) { EditorID = "Clear" });

        Pool = Place(0x000950, water.FormKey, default, Persistent);
        Trigger = AddTrigger(0x000951, default);
        DryPool = Place(0x000952, water.FormKey, Drained, Persistent);
        DryTrigger = AddTrigger(0x000953, Drained);
        OtherTrigger = Place(0x000954, otherBox, Drained, 0);
        OtherTrigger.Primitive = Box200();
    }

    /// <summary>What our plugin adds: a bath of its own in the hall, which undresses the player.</summary>
    public void AddWorks(PluginBuilder plugin, Cell hall, SkyrimMod main)
    {
        Box = plugin.PlaceBox(hall, "bathWater", plugin.BoxActivator("bathWater", "BSC_BathWater", null, null, Size), here - new P3Float(0, 0, Size.Z / 2), Size, 0, BoxLayer.Enter);
        var cloth = plugin.PlaceHidden(hall, here, "ref:towel", "BSC_Towel");
        cloth.VirtualMachineAdapter = Scripts.Attach("BSC_Refreshment");
        towel = cloth.FormKey;
        Box.VirtualMachineAdapter = Scripts.Attach("BSC_BathWater", Scripts.Of("Bath", towel));
        Watch = plugin.PlaceBox(plugin.CellOf(baths.FormKey), "bathWatch", plugin.BoxActivator("bathWatch", "BSC_BathWatch", null, null, Size), here, Size, 0, BoxLayer.Enter);
        Watch.VirtualMachineAdapter = Scripts.Attach("BSC_BathWatch");
        plugin.Global(plugin.Fixed("bathundress", BathWriter.SwitchId), "BSC_BathUndress", 1);
        Quest = plugin.Add(new Quest(plugin.Fixed("bather", BathWriter.QuestId), Release) { EditorID = "BSC_BatherQuest", VirtualMachineAdapter = new QuestAdapter() });
        Quest.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Bather", Scripts.Of("BathCell", hall.FormKey), Scripts.Of("Surface", here.Z), Scripts.Of("Brim", here.Z + 10)));
        var alias = new QuestAlias { ID = 0, Name = "Player" };
        alias.ForcedReference.SetTo(FormKey.Factory("000014:Skyrim.esm"));
        Quest.Aliases.Add(alias);
        var pools = plugin.FormList("Baths", "BSC_Baths", [Pool.FormKey]);
        Pools = main.FormLists[pools];
        Scripts.AttachToAlias(Quest, 0, "BSC_BathPeople", Scripts.Of("Pools", pools), Scripts.Of("CastleSpell", spell), Scripts.Of("CastleEffect", effect), Scripts.Of("Castle", Id(0x000946)));
    }

    /// <summary>Takes the water out of the second pool with its triggers: the one of the castle in our plugin, the one of the other mod in a patch.</summary>
    public void Drain(PluginBuilder plugin, Cell hall, SkyrimMod patch)
    {
        Gone = plugin.PlaceHidden(hall, here, "marker:Gone", "BSC_GoneMarker", true).FormKey;
        plugin.Borrow(DryPool.FormKey, Gone);
        plugin.Borrow(DryTrigger.FormKey, Gone);
        var off = OtherTrigger.DeepCopy();
        off.EnableParent = PluginBuilder.Follow(Gone);
        var copy = new Cell(baths.FormKey, Release) { EditorID = baths.EditorID, Flags = baths.Flags };
        copy.Location.SetTo(baths.Location.FormKey);
        MiniCastle.AddCell(patch, copy).Temporary.Add(off);
    }

    /// <summary>One more bath, outside: persistent, so recorded in the cell of the world, far from the one where it stands.</summary>
    /// <param name="located">The cell where it stands has the location of the grounds.</param>
    public void AddOutside(bool located)
    {
        var world = castle.Worldspaces.Single();
        var ground = world.SubCells.Single().Items.Single().Items.Single();
        if (located) ground.Location.SetTo(Id(0x000946));
        var pool = new PlacedObject(Id(0x000955), Release) { MajorRecordFlagsRaw = Persistent, Placement = new Placement { Position = new(6000, 6000, 0) } };
        pool.Base.SetTo(Pool.Base);
        world.TopCell.Persistent.Add(pool);
        Pools.Items.Add(pool.ToLink<ISkyrimMajorRecordGetter>());
    }

    /// <summary>One more bath of ours beside the pool to drain, in the cell of the baths: the one the bather finds by its number.</summary>
    public void AddSecond(PluginBuilder plugin)
    {
        var (cell, at) = (plugin.CellOf(baths.FormKey), here + new P3Float(4000, 0, 0));
        SecondPool = plugin.Place(cell, "secondPool", Pool.Base.FormKey, at, default, persistent: true);
        SecondBox = plugin.PlaceBox(cell, "secondBox", plugin.BoxActivator("secondBox", "BSC_SecondWater", null, null, Size), at - new P3Float(0, 0, Size.Z / 2 + 10), Size, 0, BoxLayer.Enter);
        SecondBox.VirtualMachineAdapter = Scripts.Attach("BSC_BathWater", Scripts.Of("Bath", towel), Scripts.Of("Undressing", spell));
        Surface = plugin.Place(cell, plugin.Fixed("pool:surface", BathWriter.SurfaceId), PluginBuilder.Marker, at - new P3Float(0, 0, 10), default, editorId: "BSC_PoolSurface", persistent: true);
        Pools.Items.Add(SecondPool.ToLink<ISkyrimMajorRecordGetter>());
    }

    /// <summary>A trigger over the second bath: of the castle, or of the other mod.</summary>
    public PlacedObject AddTriggerOverSecond(bool castles)
    {
        var at = new P3Float(4000, 0, 0);
        if (castles) return AddTrigger(0x000956, at);
        var trigger = Place(0x000956, otherBox, at, 0);
        trigger.Primitive = Box200();
        return trigger;
    }

    FormKey Id(uint id) => new(castle.ModKey, id);

    static PlacedPrimitive Box200() => new() { Type = PlacedPrimitive.TypeEnum.Box, Bounds = Size };

    PlacedObject AddTrigger(uint id, P3Float at)
    {
        var trigger = Place(id, Id(0x000943), at, 0);
        trigger.Primitive = Box200();
        trigger.VirtualMachineAdapter = Scripts.Attach("LA_NakedActivator");
        return trigger;
    }

    PlacedObject Place(uint id, FormKey piece, P3Float at, int flags)
    {
        var placed = new PlacedObject(Id(id), Release) { Placement = new Placement { Position = here + at }, MajorRecordFlagsRaw = flags };
        placed.Base.SetTo(piece);
        (flags == Persistent ? baths.Persistent : baths.Temporary).Add(placed);
        return placed;
    }
}
