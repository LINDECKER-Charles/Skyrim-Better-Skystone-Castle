using System.Globalization;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Color = System.Drawing.Color;

namespace CastleWorks;

/// <summary>Writes the air of the rooms that the element <see cref="Themes.AtmosphereElement"/> of a theme changes. A cell has one fog and one
/// lighting template, whatever follows a marker: a script gives them (<c>BSC_RoomAir</c>). For each room, a reference that wakes with it, and the
/// list of its airs: as built, then one per theme.</summary>
/// <param name="cellOf">The cell of the plugin for an EditorID, its version of the castle's included.</param>
/// <param name="cache">The masters.</param>
/// <param name="store">Cell and place of what is only data.</param>
sealed class AirWriter(PluginBuilder plugin, Func<string, Cell> cellOf, ILinkCache cache, (Cell Cell, P3Float At) store)
{
    /// <summary>BSC_Atmosphere looks its quest up by this FormID.</summary>
    public const uint QuestId = 0x0F0003;

    public const string QuestScript = "BSC_Atmosphere", RoomScript = "BSC_RoomAir", AirScript = "BSC_Air";

    /// <summary>What a theme makes of the air of a cell.</summary>
    /// <param name="Element">The reference of the element that brings it.</param>
    /// <param name="Fog">The one of the room when null.</param>
    /// <param name="Light">Lighting template; the one of the room when null.</param>
    public sealed record Air(string Cell, string Theme, FormKey Element, Themes.Fog Fog, FormKey? Light);

    /// <summary>The air of a cell, whole.</summary>
    sealed record Whole(float Near, float Far, float Power, IReadOnlyList<int> Colors, FormKey Light);

    /// <param name="quest">FormID of the quest, which its script looks up by number (<see cref="QuestId"/>).</param>
    public void Write(IEnumerable<Air> airs, FormKey quest)
    {
        var rooms = airs.GroupBy(a => a.Cell).OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => Write(r.Key, r.ToList())).ToList();
        var record = new Quest(quest, SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_AtmosphereQuest", Name = "Air of Skystone Castle", Flags = HouseholdWriter.Running, QuestFormVersion = 0, NextAliasID = 0,
            VirtualMachineAdapter = new QuestAdapter { Version = 5, ObjectFormat = 2 },
        };
        record.VirtualMachineAdapter.Scripts.Add(Scripts.Entry(QuestScript, Scripts.Of("Rooms", plugin.FormList("AirRooms", "BSC_AirRooms", rooms))));
        plugin.Add(record);
    }

    FormKey Write(string name, IReadOnlyList<Air> airs)
    {
        var cell = cellOf(name);
        var bare = AsBuilt(cell);
        var written = new List<FormKey> { Place(name, "Bare", bare, FormKey.Null) };
        written.AddRange(airs.OrderBy(a => a.Theme, StringComparer.Ordinal).Select(air => Place(name, air.Theme, air.Fog is { } fog
            ? new(fog.Near, fog.Far, fog.Power, [.. fog.Color, .. fog.FarColor ?? fog.Color], air.Light ?? bare.Light)
            : bare with { Light = air.Light ?? bare.Light }, air.Element)));
        // Persistent: it hears of its room before the player sees it, and the quest finds it. Beside something of the room: ours lie far from the origin.
        var at = cell.Persistent.Concat(cell.Temporary).OfType<PlacedObject>().FirstOrDefault(p => p.Placement != null)?.Placement.Position ?? default;
        var room = plugin.Place(cell, "air:" + name, PluginBuilder.Marker, at, default, 1, "BSC_Air_" + name, persistent: true);
        room.VirtualMachineAdapter = Scripts.Attach(RoomScript, Scripts.Of("Airs", plugin.FormList("Airs" + name, "BSC_Airs_" + name, written)));
        return room.FormKey;
    }

    /// <summary>One reference per set of values: the key says them, so that new values come on a reference that no save knows.</summary>
    FormKey Place(string cell, string theme, Whole air, FormKey element)
    {
        string values = string.Join(",", new[] { air.Near, air.Far, air.Power }.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)).Concat(air.Colors.Select(c => c.ToString())).Append(air.Light.ToString()));
        var reference = plugin.PlaceHidden(store.Cell, store.At, $"air:{cell}:{theme}:{values}", $"BSC_Air_{cell}_{theme}");
        var properties = new List<ScriptProperty>
        {
            Scripts.Of("FogNear", air.Near), Scripts.Of("FogFar", air.Far), Scripts.Of("FogPower", air.Power), Scripts.Of("FogColors", air.Colors),
        };
        if (!air.Light.IsNull) properties.Add(Scripts.Of("Template", air.Light));
        if (!element.IsNull) properties.Add(Scripts.Of("Element", element));
        reference.VirtualMachineAdapter = Scripts.Attach(AirScript, [.. properties]);
        return reference.FormKey;
    }

    Whole AsBuilt(Cell cell)
    {
        cache.TryResolve<ILightingTemplateGetter>(cell.LightingTemplate.FormKey, out var template);
        GiveOwnFog(cell, template);
        var light = cell.Lighting;
        return new(light.FogNear, light.FogFar, light.FogPower, [.. Parts(light.FogNearColor), .. Parts(light.FogFarColor)], cell.LightingTemplate.FormKey);
    }

    /// <summary>A room that takes its fog from its template would not care for the one of a script: it gets the very same values as its own, and looks
    /// the same.</summary>
    /// <param name="template">The one of the room; null when it has none.</param>
    public static void GiveOwnFog(Cell cell, ILightingTemplateGetter template)
    {
        var light = cell.Lighting ??= new CellLighting();
        if (template != null)
        {
            if (light.Inherits.HasFlag(CellLighting.Inherit.FogColor)) (light.FogNearColor, light.FogFarColor) = (template.FogNearColor, template.FogFarColor);
            if (light.Inherits.HasFlag(CellLighting.Inherit.FogNear)) light.FogNear = template.FogNear;
            if (light.Inherits.HasFlag(CellLighting.Inherit.FogFar)) light.FogFar = template.FogFar;
            if (light.Inherits.HasFlag(CellLighting.Inherit.FogPower)) light.FogPower = template.FogPower;
        }
        light.Inherits &= ~Fogs;
    }

    /// <summary>True for a room that has its own fog here and not in its master.</summary>
    public static bool HasOwnFog(ICellGetter master, ICellGetter ours) => ((master.Lighting?.Inherits ?? 0) & Fogs) != 0 && ((ours.Lighting?.Inherits ?? 0) & Fogs) == 0;

    /// <summary>What a room that a script gives a fog must not take from its template.</summary>
    public const CellLighting.Inherit Fogs = CellLighting.Inherit.FogColor | CellLighting.Inherit.FogNear | CellLighting.Inherit.FogFar | CellLighting.Inherit.FogPower;

    static int[] Parts(Color color) => [color.R, color.G, color.B];
}
