using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Rule 10: the castle stays bare until something is bought. In a new game, and with every other purchase made, none of the castle's
/// decoration shows but through a fixture: the chandeliers, their glows and the lights. Nothing the player takes waits behind a marker.</summary>
static class BareCastleCheck
{
    public static void Run(ThemeContext themes)
    {
        var report = themes.Report;
        var states = themes.States;
        foreach (var marker in themes.Members.Select(m => m.Element.Marker).Concat(states.Layers.Keys).Where(k => themes.Plugins.Records.ContainsKey(k) && themes.StartsOn(k)))
            report.Problem($"{themes.Name(marker)} is on in a new game");

        // A new game: the markers as the plugin starts them, which the controller has not applied yet. Bare: as the controller wants them.
        var newGame = states.Markers.Where(themes.Plugins.Records.ContainsKey).ToDictionary(m => m, themes.StartsOn);
        var bare = states.Of(new ThemeState.Bare());
        foreach (var piece in themes.Decor)
        {
            if (Shows(themes, piece.Placed, newGame) is { } inNewGame) report.Problem($"{piece.Placed} ({piece.Kind} of {piece.Zone}) shows in a new game: {inNewGame}");
            else if (Shows(themes, piece.Placed, bare) is { } inBare) report.Problem($"{piece.Placed} ({piece.Kind} of {piece.Zone}) shows in the bare castle: {inBare}");
        }

        // What the player takes never waits behind a layer or a fixture: in the bare castle, and in every theme that does not show it, it
        // would be out of his reach.
        foreach (var marker in states.Layers.Keys.Concat(states.Fixtures.Keys))
            foreach (var piece in themes.Plugins.Followers[marker].Where(p => IsTaken(themes, p)))
                report.Problem($"{piece} follows {themes.Name(marker)}, but the player takes it: hidden with it, it is out of his reach");
    }

    /// <summary>An item that the player picks up: a gem, a soul gem, a potion, food, an ingredient.</summary>
    static bool IsTaken(ThemeContext themes, IPlacedObjectGetter piece) =>
        themes.Plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var item)
        && item is IMiscItemGetter or ISoulGemGetter or IIngestibleGetter or IIngredientGetter;

    /// <summary>Why a piece shows outside a fixture in a state of the markers; null when it does not, or when the rooms decide it.</summary>
    static string Shows(ThemeContext themes, IPlacedObjectGetter piece, IReadOnlyDictionary<FormKey, bool> markers)
    {
        if (!themes.Plugins.Links.TryResolve<IPlacedObjectGetter>(piece.FormKey, out var winner) || ThemeContext.IsHidden(winner)) return null;
        if (winner.EnableParent is not { } parent || themes.States.Hall.Decides(parent) is not { } decides)
        {
            // One of the castle's pieces that this mod changes and leaves free: the rooms decided it, as they decide what they move.
            bool changedByRooms = piece.FormKey.ModKey != themes.Plugins.Main.ModKey && themes.Plugins.Records.ContainsKey(piece.FormKey);
            return changedByRooms ? null : "it follows no marker";
        }
        if (!markers.TryGetValue(parent.Reference.FormKey, out bool on)) return null;
        bool shown = on != parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);
        return shown && !themes.States.Fixtures.ContainsKey(decides) ? $"{themes.Name(decides)} is on" : null;
    }
}
