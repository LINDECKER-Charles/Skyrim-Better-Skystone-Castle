using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>The unique items of the game and of its expansions that the Deep Armory shows, from <c>uniques.json</c>: what they are, where they belong and which way each one is held up.</summary>
static class Uniques
{
    /// <param name="Enabled">False: the room is written without the collection. Its FormIDs stay reserved.</param>
    /// <param name="Strata">Parts of the collection, each with its chest and its register.</param>
    /// <param name="Families">How the items of a kind are shown.</param>
    /// <param name="Models">What differs for one model, by its path.</param>
    /// <param name="Casts">The model that a cast is made of, by the one of the piece: what glows from end to end cannot be glass, and has a solid twin. A jar of
    /// the game has a second skin and an insect, and many players replace it: its cast is a model of ours, that no other mod touches.</param>
    /// <param name="Themes">Sections of the room, by who or what a visitor thinks of. A chest holds a stratum, whatever the section: a save knows the chests.</param>
    public sealed record Catalogue(bool Enabled, Stratum[] Strata, Dictionary<string, Family> Families, Dictionary<string, Look> Models, Item[] Items, Dictionary<string, string> Casts = null,
        Stratum[] Themes = null)
    {
        /// <summary>Everything wrong with the file at once.</summary>
        public Catalogue Checked()
        {
            var wrong = new List<string>();
            var strata = Strata.Select(s => s.Key).ToHashSet();
            var themes = Themes?.Select(t => t.Key).ToHashSet();
            foreach (var twice in Items.GroupBy(i => i.Key).Where(g => g.Count() > 1)) wrong.Add($"two items are named {twice.Key}");
            foreach (var twice in Items.SelectMany(i => i.Records.Select(r => (i.Key, Record: r))).GroupBy(r => r.Record).Where(g => g.Count() > 1)) wrong.Add($"{twice.Key} belongs to {string.Join(" and ", twice.Select(t => t.Key))}");
            foreach (var item in Items)
            {
                if (item.Records is not { Length: > 0 }) wrong.Add($"{item.Key} has no record");
                else if (!item.Records.Contains(item.Shows)) wrong.Add($"{item.Key} shows {item.Shows}, which is not one of its records");
                if (!strata.Contains(item.Stratum)) wrong.Add($"{item.Key} is in {item.Stratum}, which is no part of the collection");
                if (themes?.Contains(item.Theme ?? "") == false) wrong.Add($"{item.Key} has the theme {item.Theme ?? "of nothing"}, which is no section of the room");
                if (!Families.ContainsKey(item.Family)) wrong.Add($"{item.Key} is a {item.Family}, a kind that nothing says how to show");
            }
            foreach (var pair in Items.Where(i => i.Pair != null).GroupBy(i => i.Pair))
                if (pair.Select(i => i.SideOf).Distinct().Count() < 2 || pair.Select(i => i.Stratum).Distinct().Count() > 1) wrong.Add($"the choice {pair.Key} needs two sides at least, all in one part of the collection");
            foreach (var suit in Suits(Items).Where(s => s.Select(i => i.Stratum).Distinct().Count() > 1)) wrong.Add($"the suit {suit.Key} is in several parts of the collection");
            foreach (var group in Items.Where(i => i.Set != null).GroupBy(i => $"the set {i.Set}").Concat(Items.Where(i => i.Pair != null).GroupBy(i => $"the choice {i.Pair}")).Where(g => g.Select(i => i.Theme).Distinct().Count() > 1))
                wrong.Add($"{group.Key} is shown in several sections: {string.Join(", ", group.Select(i => i.Theme).Distinct())}");
            return wrong.Count == 0 ? this : throw new InvalidOperationException("the unique items are refused:\n  " + string.Join("\n  ", wrong));
        }

        public string CastOf(string model) => Casts?.GetValueOrDefault(model) ?? model;

        /// <summary>How an item is held up in a place of this kind. Null when it is not shown there.</summary>
        public Look LookOf(Item item, string model, Hold hold)
        {
            if (item.Worn) return Look.Upright;
            var family = Families[item.Family];
            if ((hold == Hold.Hangs ? family.Hangs : family.Lies) is not { } look) return null;
            return Models.TryGetValue(model, out var own) ? look.With(own) : look;
        }
    }

    /// <param name="Title">What its chest and its register are called after.</param>
    public sealed record Stratum(string Key, string Title);

    /// <param name="Hangs">Against a wall. Null for what never does.</param>
    /// <param name="Lies">On a table, a pedestal or a floor.</param>
    /// <param name="Prefers">Kinds of places, the best one first.</param>
    public sealed record Family(Look Hangs, Look Lies, string[] Prefers);

    /// <param name="Front">Axis of the model that faces the visitor: "-Z". Null in a correction: the one of the family.</param>
    /// <param name="Up">Axis that points up.</param>
    /// <param name="Lean">Degrees that its top leans back.</param>
    /// <param name="Scale">Small pieces may be shown larger than they are.</param>
    /// <param name="Skew">Degrees that the model is made askew around its top, as in <see cref="Review.Skew"/>: its back would not lie flat on its wall.</param>
    public sealed record Look(string Front = null, string Up = null, float? Lean = null, float? Scale = null, float? Skew = null)
    {
        /// <summary>A model that stands as the people of the game do: on its feet, facing +Y.</summary>
        public static readonly Look Upright = new("+Y", "+Z");

        public Look With(Look own) => new(own.Front ?? Front, own.Up ?? Up, own.Lean ?? Lean, own.Scale ?? Scale, own.Skew ?? Skew);

        public float Size => Scale ?? 1;

        /// <summary>What turns the model so that it faces a visitor on the side of -Y.</summary>
        public Matrix4x4 Turn => Poses.Facing(Face, Axis(Up)) * Matrix4x4.CreateRotationX(-(Lean ?? 0) * Geometry.Degree);

        Vector3 Face => new Review(Mount.Stands, Front, Up, Skew: Skew ?? 0).FrontAxis ?? Axis(Front);

        static Vector3 Axis(string name) => new Review(Mount.Stands, name).FrontAxis ?? throw new InvalidOperationException("a look needs the front and the top of the model");
    }

    public enum Hold { Hangs, Lies }

    /// <param name="Key">Gives its FormIDs: never changes once delivered.</param>
    /// <param name="Records">Every version of the item. Any of them fills its place.</param>
    /// <param name="Shows">The one whose name and model are shown.</param>
    /// <param name="Mesh">Model of ours that shows it instead: the piece as someone wears it, or a weapon without the blood drawn on it.</param>
    /// <param name="Origin">Who it comes from: guild, dwemer, vampire... A bay may ask for it.</param>
    /// <param name="Set">Armour that belongs together.</param>
    /// <param name="Tier">1 for the great relics, which stand alone, 3 for the small things.</param>
    /// <param name="Pair">The same word on the items that a quest gives one of: they count for one.</param>
    /// <param name="Side">Items of a choice that come together. The suit of the item when left out, else the item alone.</param>
    /// <param name="Optional">The player only keeps it by leaving a quest unfinished: it does not count.</param>
    /// <param name="QuestItem">Held for a quest while it runs.</param>
    /// <param name="Warning">What the empty place says about it, when the player could lose it by using it.</param>
    /// <param name="Theme">Section of the room where a visitor looks for it. What could go in two goes where the quest that gives it belongs.</param>
    /// <param name="Why">Why that section, when another one was possible. For who reads the file.</param>
    /// <param name="Unseen">Shapes of its model that its cast does without: an emblem drawn on a plate would be a plate of glass.</param>
    /// <param name="Kept">Never in the file: it has a replica because it is wanted elsewhere too, and no quest has to take it.</param>
    /// <param name="Drops">Shapes and nodes of its model that its cast hides by name: what stands inside a glass, or a second skin of it, would be glass in glass.</param>
    /// <param name="Replica">Never in the file: the copy that the player can make once a quest took the item, the last of its records (<see cref="Replicas.Add"/>).</param>
    public sealed record Item(string Key, string Name, string[] Records, string Shows, string Family, string Origin, string Stratum, int Tier, string Set = null, string Mesh = null,
        string Pair = null, string Side = null, bool Optional = false, bool QuestItem = false, string Warning = null, string Replica = null, string ReplicaName = null,
        string Theme = null, string Why = null, string[] Unseen = null, string[] Drops = null, bool Kept = false)
    {
        /// <summary>What must be there together for a choice to be made: the suit, or the item alone.</summary>
        public string SideOf => Side ?? Set ?? Key;

        public IEnumerable<FormKey> Forms => Records.Select(r => FormKey.Factory(r));
        public FormKey Shown => FormKey.Factory(Shows);
        public FormKey? Copy => Replica == null ? null : FormKey.Factory(Replica);

        /// <summary>Drawn around a body, as the other pieces of its suit.</summary>
        public bool Worn => Mesh?.Contains(@"\Worn\", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>Pieces shown together, on one plinth.</summary>
    public static IEnumerable<IGrouping<string, Item>> Suits(IEnumerable<Item> items) => items.Where(i => i.Worn).GroupBy(i => i.Set);

    /// <summary>The items of the file, with their replicas.</summary>
    public static Catalogue Read() => Layout.Read<Catalogue>("uniques").Checked().Add(Replicas.Read(), ModKey.FromFileName("BetterSkystoneCastle.esp"));
}

/// <summary>Which way a model is turned, whatever the angles that say so.</summary>
static class Poses
{
    /// <summary>Turns <paramref name="front"/> to -Y and <paramref name="up"/> to +Z.</summary>
    public static Matrix4x4 Facing(Vector3 front, Vector3 up)
    {
        if (MathF.Abs(Vector3.Dot(front, up)) > 0.001f) throw new InvalidOperationException($"a model cannot face {front} with its top towards {up}");
        var side = Vector3.Cross(up, front);
        // The rows are what the three axes of the model become.
        return Matrix4x4.Transpose(new(side.X, side.Y, side.Z, 0, -front.X, -front.Y, -front.Z, 0, up.X, up.Y, up.Z, 0, 0, 0, 0, 1));
    }

    /// <summary>The angles that a reference holds for a turn: the reverse of <see cref="Piece.Rotation"/>.</summary>
    public static Vector3 Angles(Matrix4x4 turn)
    {
        float y = MathF.Asin(Math.Clamp(-turn.M31, -1, 1));
        // Straight up or down, the two others turn about the same axis.
        return MathF.Abs(turn.M31) > 0.99999f ? new(MathF.Atan2(-turn.M23, turn.M22), y, 0) : new(MathF.Atan2(turn.M32, turn.M33), y, MathF.Atan2(turn.M21, turn.M11));
    }
}
