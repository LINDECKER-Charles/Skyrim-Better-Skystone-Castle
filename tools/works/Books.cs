using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>Every book of the game and of its expansions that the Great Library shows, and every paper that it files, from <c>books.json</c>: see <c>docs/BOOKS.md</c>.</summary>
static class Books
{
    /// <param name="Enabled">False: the room is written without its books. Their FormIDs stay reserved.</param>
    /// <param name="Models">What stands on the shelf for a model of the game, by its path under meshes.</param>
    /// <param name="Vaults">The chests that hold the books, out of sight: a hundred titles each, so that none takes long to read.</param>
    /// <param name="Sections">In the order of the shelves.</param>
    /// <param name="Archives">The cabinets of what is no book: letters, notes, recipes, maps.</param>
    /// <param name="Items">In the order of the shelves: section by section, the volumes of a series side by side.</param>
    public sealed record Catalogue(bool Enabled, Dictionary<string, Twin> Models, Drawer[] Vaults, Section[] Sections, Drawer[] Archives, Book[] Items, Note[] Notes)
    {
        /// <summary>Everything wrong with the file at once.</summary>
        /// <param name="elsewhere">Records that have a place in another room.</param>
        public Catalogue Checked(IEnumerable<FormKey> elsewhere = null)
        {
            var wrong = new List<string>();
            var (sections, vaults, archives) = (Sections.ToDictionary(s => s.Key), Vaults.Select(v => v.Key).ToHashSet(), Archives.Select(a => a.Key).ToHashSet());
            foreach (var section in Sections.Where(s => !vaults.Contains(s.Vault))) wrong.Add($"the section {section.Key} is kept in {section.Vault}, which is no chest");
            foreach (var twice in Items.GroupBy(b => b.Key).Where(g => g.Count() > 1)) wrong.Add($"two books are named {twice.Key}");
            var records = Items.SelectMany(b => b.Records.Select(r => (Of: b.Key, Record: r))).Concat(Notes.Select(n => (Of: n.Archive, n.Record))).ToList();
            foreach (var twice in records.GroupBy(r => r.Record).Where(g => g.Count() > 1)) wrong.Add($"{twice.Key} belongs to {string.Join(" and ", twice.Select(t => t.Of))}");
            var others = (elsewhere ?? []).ToHashSet();
            foreach (var (of, record) in records.Where(r => others.Contains(FormKey.Factory(r.Record)))) wrong.Add($"{record} of {of} is shown in the Deep Armory");
            foreach (var book in Items)
            {
                if (book.Records is not { Length: > 0 }) wrong.Add($"{book.Key} has no record");
                if (!sections.ContainsKey(book.Section)) wrong.Add($"{book.Key} is in {book.Section}, which is no section");
                if (book.Doubt != null && !book.Uncounted) wrong.Add($"nobody is sure that {book.Key} can be had: it must not count");
            }
            foreach (var same in Items.GroupBy(b => b.Title).Where(g => g.Count() > 1)) wrong.Add($"{string.Join(" and ", same.Select(b => b.Key))} are both called {same.Key}: nobody could tell them apart");
            foreach (var note in Notes.Where(n => !archives.Contains(n.Archive))) wrong.Add($"{note.Name} is filed under {note.Archive}, which is no cabinet");
            // One run for each: what the shelves, the chests and the counts of the register all go by.
            foreach (string split in Broken(Items.Select(b => b.Section))) wrong.Add($"the books of {split} do not follow one another");
            foreach (string split in Broken(Sections.Select(s => s.Vault))) wrong.Add($"the sections of the chest {split} do not follow one another");
            if (!Items.Select(b => b.Section).Distinct().SequenceEqual(Sections.Select(s => s.Key))) wrong.Add("the books are not in the order of the sections, or a section has none");
            foreach (var series in Items.Where(b => b.Series != null).GroupBy(b => b.Series))
                if (!series.Select(b => b.Volume).SequenceEqual(Enumerable.Range(1, series.Count())) || Array.IndexOf(Items, series.Last()) - Array.IndexOf(Items, series.First()) != series.Count() - 1)
                    wrong.Add($"the volumes of {series.Key} are not side by side, from the first to the last");
            return wrong.Count == 0 ? this : throw new InvalidOperationException("the books are refused:\n  " + string.Join("\n  ", wrong));
        }

        static IEnumerable<string> Broken(IEnumerable<string> keys)
        {
            var runs = new List<string>();
            foreach (string key in keys) if (runs.Count == 0 || runs[^1] != key) runs.Add(key);
            return runs.GroupBy(r => r).Where(g => g.Count() > 1).Select(g => g.Key);
        }

        public string VaultOf(Book book) => Sections.Single(s => s.Key == book.Section).Vault;
    }

    /// <param name="Solid">Model of assets/meshes/BSC/Books: the same book, that stays where it is put.</param>
    /// <param name="Glass">The same shape in glass.</param>
    public sealed record Twin(string Solid, string Glass)
    {
        public string SolidFile => $@"BSC\Books\{Solid}.nif";
        public string GlassFile => $@"BSC\Books\{Glass}.nif";
    }

    public sealed record Drawer(string Key, string Title);

    /// <param name="Vault">The chest that holds its books.</param>
    public sealed record Section(string Key, string Title, string Vault);

    /// <param name="Key">Name of the record that gives its look. It gives the FormIDs: never changes once delivered.</param>
    /// <param name="Records">Every version of the same text. Any of them fills its place. The first one gives its model.</param>
    /// <param name="Place">Where it was found, for books that share their name and not their text.</param>
    /// <param name="Series">Books that belong side by side.</param>
    /// <param name="Volume">From 1 on, in its series.</param>
    /// <param name="Skill">What it teaches.</param>
    /// <param name="Level">Spell tomes only: 1 for a novice, 5 for a master.</param>
    /// <param name="Uncounted">A quest takes it back, or nobody is sure that it can be had: it has a place, and does not count.</param>
    /// <param name="Doubt">Why nobody is sure.</param>
    public sealed record Book(string Key, string Name, string Section, string[] Records, string Place = null, string Series = null, int Volume = 0, string Skill = null, int Level = 0,
        bool Uncounted = false, string Doubt = null)
    {
        /// <summary>What the crosshair says.</summary>
        public string Title => Place == null ? Name : $"{Name} ({Place})";

        public IEnumerable<FormKey> Forms => Records.Select(r => FormKey.Factory(r));
        public FormKey Shown => FormKey.Factory(Records[0]);
    }

    /// <summary>A paper: it goes to its cabinet, and is not on show.</summary>
    public sealed record Note(string Archive, string Name, string Record)
    {
        public FormKey Form => FormKey.Factory(Record);
    }

    /// <summary>The file, held against the unique items of the Deep Armory.</summary>
    public static Catalogue Read(Uniques.Catalogue uniques) => Layout.Read<File>("books").Whole.Checked(uniques.Items.SelectMany(i => i.Forms));

    /// The books of the file are under a name of their own.
    sealed record File(bool Enabled, Dictionary<string, Twin> Models, Drawer[] Vaults, Section[] Sections, Drawer[] Archives, Book[] Books, Note[] Notes)
    {
        public Catalogue Whole => new(Enabled, new(Models, StringComparer.OrdinalIgnoreCase), Vaults, Sections, Archives, Books, Notes);
    }
}
