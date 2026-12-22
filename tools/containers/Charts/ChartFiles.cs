using CastleScenery;

namespace CastleContainers.Charts;

/// <summary>What a file of assets/charts becomes: the models and the pictures of the observatory, all of them under BSC\Sky.</summary>
static class ChartFiles
{
    const string Folder = @"BSC\Sky", Textures = @"textures\" + Folder;

    /// Width of the picture of the map on the floor, and of the ones in the sky, that are seen from further.
    const int MapWidth = 4096, SkyWidth = 2048, NebulaSize = 2048;

    static readonly string[] Pictures = ["SkyMap", "SkyChart", "SkyZones", "Nebula", "Names", "Lights"];
    static readonly string[] OfAll = ["SkyMap", "SkyChart", "StarDome", "MissingShards", "MissingStars", "WayBack"];
    static readonly string[] OfEachHold = ["Capital", "Shard", "Star", "GroundKnown", "GroundWhole", "SkyKnown", "SkyWhole"];

    /// <summary>Path under Data of everything that the chart becomes, pictures first.</summary>
    public static IReadOnlyList<string> Of(Chart chart) =>
        Pictures.Select(p => $@"{Textures}\{p}.dds")
            .Concat(OfAll.Concat(OfEachHold.SelectMany(kind => chart.Holds.Select(h => kind + h.Name))).Select(m => $@"meshes\{Folder}\{m}.nif")).ToList();

    /// <param name="data">Folder to build into.</param>
    /// <param name="built">Told the path of each file once it is written.</param>
    public static void Write(Chart chart, Land land, MeshReader meshes, MeshWriter writer, string data, Action<string> built)
    {
        // The two surveys only differ by the size of their pictures: the relief is always the one of the large one.
        var (survey, small) = (new Survey(chart, land, MapWidth), new Survey(chart, land, SkyWidth));
        var (painter, sky, models) = (new Painter(survey), new Painter(small), new Models(survey, Textures));

        void Paint(string name, Canvas canvas) => Save($@"{Textures}\{name}.dds", canvas.Write);
        void Model(string name, LightModel model) => Save($@"meshes\{Folder}\{name}.nif", file => writer.Write(name, model, file));
        void Save(string path, Action<string> write)
        {
            write(Path.Combine(data, path));
            built(path);
        }

        Paint("SkyMap", painter.Map());
        Paint("SkyChart", sky.Sky());
        Paint("SkyZones", sky.Zones());
        Paint("Nebula", Painter.Nebula(NebulaSize));
        Paint("Names", Painter.Names(Models.NamesOf(chart)));
        Paint("Lights", Painter.Lights());

        Model("SkyMap", models.Map());
        Model("SkyChart", models.Sky());
        Model("StarDome", models.Dome());
        Model("MissingShards", models.MissingOnGround());
        Model("MissingStars", models.MissingInSky());
        Model("WayBack", models.WayBack());
        foreach (var hold in chart.Holds)
        {
            Model("Capital" + hold.Name, models.Capital(hold, meshes));
            Model("Shard" + hold.Name, models.Shard(hold));
            Model("Star" + hold.Name, models.Star(hold));
            Model("GroundKnown" + hold.Name, models.OnGround(hold, false));
            Model("GroundWhole" + hold.Name, models.OnGround(hold, true));
            Model("SkyKnown" + hold.Name, models.InSky(hold, false));
            Model("SkyWhole" + hold.Name, models.InSky(hold, true));
        }
    }
}
