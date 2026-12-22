using System.Numerics;
using CastleScenery;
using nifly;
using Vector3 = System.Numerics.Vector3;

namespace CastleContainers;

/// <summary>What a model has that does not come from the game, and where its textures come from and go.</summary>
/// <param name="Textures">Path under Data, without the extension, of the textures made for this model alone.</param>
sealed record OwnPieces(IReadOnlyList<Import> Imports, IReadOnlyList<Turned> Turned, IReadOnlyList<Hanging> Hangings, IReadOnlyList<Dome> Domes, int Hulls, Library Library, string Textures)
{
    public bool IsSolid => Imports.Count > 0 && Hulls > 0 || Turned.Any(t => t.Solid);
}

/// <summary>The shapes that do not come from the game: imported models and turned pieces, with materials of our own.</summary>
sealed partial class MeshWriter
{
    /// Flags of the lighting shader, by the names of nif.xml.
    const uint GlowMap = 1 << 6, Layered = 1 << 24;
    const uint GlowShader = 2, LayeredShader = 11;
    /// The texture stops at its edges.
    const uint WrapNone = 0;
    /// Above this, a corner of a triangle gives light.
    const float Lit = 0.1f;
    /// An import with more than this many times the triangles that it asks for is reported.
    const float TooMany = 1.25f;

    void AddOwn(NifFile nif, OwnPieces own, Assembly assembly)
    {
        AddSkinnedFlats(nif, assembly.Flats, own.Library);
        foreach (var hanging in own.Hangings)
        {
            var shape = AddModel(nif, hanging.Shape());
            Dress(nif, shape, own.Library.Tiled(hanging.Skin));
            Lighting(nif, shape).textureClampMode = WrapNone;
        }
        foreach (var dome in own.Domes) SetEffect(nif, AddModel(nif, dome.Shape()), own.Library.Tiled(dome.Skin).Colour, ZBufferWrite | DoubleSided, dome.Brightness, WrapNone);
        var solid = own.Imports.SelectMany(import => AddImport(nif, own, import)).ToList();
        var hulls = solid.Count > 0 && own.Hulls > 0 ? Hulls.Cover(solid, own.Hulls) : [];
        foreach (var alike in own.Turned.GroupBy(t => t.Skin))
        {
            var models = alike.Select(t => (t.Solid, Model: t.Shape(own.Library.Recipe(t.Skin).Tile))).ToList();
            foreach (var piece in Model.Join(models.Select(m => m.Model).ToList()).Pieces(MostOfEach)) Dress(nif, AddModel(nif, piece), own.Library.Tiled(alike.Key));
            hulls.AddRange(models.Where(m => m.Solid).SelectMany(m => Hulls.Cover(m.Model.Solid().ToList(), 1)));
        }
        if (hulls.Count > 0) AddHulls(nif, hulls, assembly.Material);
    }

    /// Faces of one material become one shape: the frame of a window has fifty of them.
    static void AddSkinnedFlats(NifFile nif, IEnumerable<Flat> flats, Library library)
    {
        foreach (var alike in flats.Where(f => f.Skin != null).GroupBy(f => (f.Skin, f.Fit, f.DoubleSided)))
        {
            var faces = alike.Select(f => f.Shape(library.Recipe(f.Skin).Tile)).Select(s => new Model(s.Corners, s.Corners.Select(_ => s.Normal).ToArray(), s.TextureAt, s.Triangles)).ToList();
            foreach (var piece in Model.Join(faces).Pieces(MostOfEach))
            {
                var shape = AddModel(nif, piece);
                Dress(nif, shape, library.Tiled(alike.Key.Skin));
                var shader = Lighting(nif, shape);
                if (alike.Key.DoubleSided) shader.shaderFlags2 |= DoubleSided;
                if (alike.Key.Fit) shader.textureClampMode = WrapNone;
            }
        }
    }

    static BSLightingShaderProperty Lighting(NifFile nif, NiShape shape) => (BSLightingShaderProperty)nif.GetHeader().GetBlockById(nif.GetHeader().GetBlockID(nif.GetShader(shape)));

    /// <returns>Triangles of what was added, for the collision.</returns>
    IReadOnlyList<Vector3> AddImport(NifFile nif, OwnPieces own, Import import)
    {
        var parts = own.Library.Model(import.Model).Taken(import.Only, import.Without).Pieces.GroupBy(p => p.Material).Select(g => (Material: g.Key, Model: Model.Join(g.Select(p => p.Model).ToList()))).ToList();
        // The parts are placed together: each one alone would lose its place next to the others.
        var whole = import.Place(Model.Join(parts.Select(p => p.Model).ToList()));
        var solid = new List<Vector3>();
        int start = 0, kept = 0;
        foreach (var (material, model) in parts)
        {
            var full = whole.Only(whole.Faces.Skip(start).Take(model.Faces.Length));
            start += model.Faces.Length;
            var reduced = Decimator.Reduce(full, (int)Math.Max(12, import.Triangles * (long)full.Triangles / whole.Triangles));
            solid.AddRange(reduced.Solid());
            kept += reduced.Triangles;
            Console.WriteLine($"  {import.Model} {material.Name}: {full.Triangles} -> {reduced.Triangles} triangles");
            AddDressed(nif, own.Library, import, material, full, reduced, $"{own.Textures}{(parts.Count > 1 || own.Imports.Count > 1 ? "_" + ++madeHere : "")}");
        }
        if (kept > TooMany * import.Triangles) Console.WriteLine($"HEAVY {own.Textures}: {import.Model} keeps {kept} triangles, for {import.Triangles} asked: its seams and small parts hold");
        return solid;
    }

    /// Number of the textures made for the model that is being written: two parts of it have their own.
    int madeHere;

    void AddDressed(NifFile nif, Library library, Import import, OwnMaterial material, Model full, Model reduced, string textures)
    {
        string skin = import.SkinOf(material);
        if (library.Recipe(skin).IsOwn)
        {
            if (import.Bake != null) throw new InvalidOperationException($"{skin} has no colour picture: there is nothing to bake");
            if (material.SeeThrough) throw new InvalidOperationException($"{material.Name} of {import.Model} is see-through, which is not handled: leave it out with \"without\", or give it a material in \"skins\"");
            AddInOwnPictures(nif, reduced, new(library.Recipe(skin), null, material), library.Own(import.Model, skin, material, textures));
        }
        // Without its pictures, a material that is painted falls back to the one that repeats.
        else if (import.Bake is { } bake && library.Has(skin) && (bake.Inlay == null || library.Has(bake.Inlay.Skin)))
        {
            if (reduced.Corners.Length > MostOfEach || reduced.Triangles > MostOfEach) throw new InvalidOperationException($"{import.Model}: a painted model has at most {MostOfEach} triangles and corners");
            library.Claim(textures + ".dds");
            var shape = AddModel(nif, reduced);
            var (alongU, alongV) = Directions(nif, shape);
            var inlay = bake.Inlay == null ? null : library.Maps(bake.Inlay.Skin);
            Dress(nif, shape, Baker.Paint(textures, bake, full, reduced, alongU, alongV, library.Maps(skin), inlay, new(new(Size: bake.Size, Occlusion: bake.Hollows), library.Read, material), library.Data));
        }
        else foreach (var piece in Import.Boxed(reduced, library.Recipe(skin).Tile).Pieces(MostOfEach)) Dress(nif, AddModel(nif, piece), library.Tiled(skin));
    }

    /// A shape has one shader: what glows is set apart from what reflects.
    static void AddInOwnPictures(NifFile nif, Model model, SkinMaps maps, GameSkin skin)
    {
        bool Lights(int f)
        {
            var places = Enumerable.Range(0, 3).Select(k => model.TextureAt[model.Faces[3 * f + k]]).ToList();
            return places.Append((places[0] + places[1] + places[2]) / 3).Any(uv => maps.BrightnessAt(uv) > Lit);
        }
        foreach (var side in Enumerable.Range(0, model.Triangles).GroupBy(f => skin.Glows && Lights(f)))
            foreach (var piece in model.Picked(side).Pieces(MostOfEach)) Dress(nif, AddModel(nif, piece), skin, side.Key);
    }

    static NiShape AddModel(NifFile nif, Model model)
    {
        var (corners, faces, uvs, normals) = (new vectorVector3(), new vectorTriangle(), new vectorVector2(), new vectorVector3());
        for (int i = 0; i < model.Corners.Length; i++)
        {
            corners.Add(new nifly.Vector3(model.Corners[i].X, model.Corners[i].Y, model.Corners[i].Z));
            normals.Add(new nifly.Vector3(model.Normals[i].X, model.Normals[i].Y, model.Normals[i].Z));
            uvs.Add(new nifly.Vector2(model.TextureAt[i].X, model.TextureAt[i].Y));
        }
        for (int i = 0; i < model.Faces.Length; i += 3) faces.Add(new Triangle((ushort)model.Faces[i], (ushort)model.Faces[i + 1], (ushort)model.Faces[i + 2]));
        var shape = nif.CreateShapeFromData($"Own {nif.GetShapes().Count}", corners, faces, uvs, normals);
        if (nif.GetParentNode(shape) == null) nif.SetParentNode(shape, nif.GetRootNode());
        nif.CalcTangentsForShape(shape);
        shape.UpdateBounds();
        return shape;
    }

    /// Where the texture goes at each corner. In a model of the game, the field named tangent holds its way down, and bitangent its way across.
    static (Vector3[] AlongU, Vector3[] AlongV) Directions(NifFile nif, NiShape shape)
    {
        var header = nif.GetHeader();
        var plain = (BSTriShape)header.GetBlockById(header.GetBlockID(shape));
        static Vector3[] Read(vectorVector3 values) => values.Select(v => new Vector3(v.x, v.y, v.z)).ToArray();
        return (Read(plain.UpdateRawBitangents()), Read(plain.UpdateRawTangents()));
    }

    static void Dress(NifFile nif, NiShape shape, GameSkin skin) => Dress(nif, shape, skin, skin.Glows);

    /// <param name="glowing">The glow shader, instead of the one that reflects.</param>
    static void Dress(NifFile nif, NiShape shape, GameSkin skin, bool glowing)
    {
        var header = nif.GetHeader();
        var shader = (BSLightingShaderProperty)header.GetBlockById(header.GetBlockID(nif.GetShader(shape)));
        bool layered = !glowing && skin.InnerLayer != null, reflects = !glowing && !layered && skin.CubemapPath != null;
        shader.SetShaderType(glowing ? GlowShader : layered ? LayeredShader : reflects ? ReflectingShader : PlainShader);
        shader.shaderFlags1 = Specular | ReceiveShadows | CastShadows | OwnEmit | RemappableTextures | ZBufferTest | (reflects ? EnvironmentMapping : 0);
        shader.shaderFlags2 = ZBufferWrite | EnvMapLightFade | (glowing ? GlowMap : 0) | (layered ? Layered : 0) | (shape.HasVertexColors() ? VertexColours : 0);
        shader.emissiveColor = glowing ? new nifly.Vector3(1, 1, 1) : new nifly.Vector3(0, 0, 0);
        shader.emissiveMultiple = glowing ? skin.Recipe.GlowStrength : 1;
        shader.alpha = 1;
        shader.glossiness = skin.Shine;
        shader.specularColor = new nifly.Vector3(1, 1, 1);
        shader.specularStrength = skin.Recipe.Specular;
        shader.environmentMapScale = skin.Recipe.Reflection;
        nif.SetTextureSlot(shape, skin.Colour, 0);
        nif.SetTextureSlot(shape, skin.Normals, 1);
        if (glowing) nif.SetTextureSlot(shape, skin.Glow, 2);
        if (layered)
        {
            var inner = skin.Recipe.Inner;
            (shader.parallaxInnerLayerThickness, shader.parallaxRefractionScale, shader.parallaxEnvmapStrength) = (inner.Depth, inner.Refraction, skin.CubemapPath == null ? 0 : skin.Recipe.Reflection);
            shader.parallaxInnerLayerTextureScale = new nifly.Vector2(inner.Repeat, inner.Repeat);
            nif.SetTextureSlot(shape, skin.InnerLayer, 6);
        }
        if ((reflects || layered) && skin.CubemapPath != null)
        {
            nif.SetTextureSlot(shape, skin.CubemapPath, 4);
            nif.SetTextureSlot(shape, skin.Mask, 5);
        }
        if (skin.Cutout is { } cutout) SetAlpha(nif, shape, AlphaTestGreater, (byte)Math.Clamp(cutout * 255, 1, 254));
    }

    /// A fixed body made of hulls, one or a list of them. Same body as the boxes.
    static void AddHulls(NifFile nif, IReadOnlyList<List<Vector3>> hulls, Material material)
    {
        var header = nif.GetHeader();
        var ids = hulls.Select(hull =>
        {
            using var shape = new bhkConvexVerticesShape { radius = Skin };
            shape.SetMaterial((uint)material);
            var points = hull.Distinct().ToList();
            using var corners = new vectorVector4();
            foreach (var p in points) corners.Add(new nifly.Vector4 { x = p.X / Scale, y = p.Y / Scale, z = p.Z / Scale, w = 0 });
            using var planes = new vectorVector4();
            foreach (var n in Hulls.Sides(hull)) planes.Add(new nifly.Vector4 { x = n.X, y = n.Y, z = n.Z, w = -points.Max(p => Vector3.Dot(p, n)) / Scale - Skin });
            shape.verts.SetItems(corners);
            shape.normals.SetItems(planes);
            shape.vertsProp.capacityAndFlags = shape.normalsProp.capacityAndFlags = 0x80000000;
            return Add(header, shape);
        }).ToList();
        uint held = ids[0];
        if (ids.Count > 1)
        {
            using var list = new bhkListShape();
            list.SetMaterial((uint)material);
            list.childShapeProp.capacityAndFlags = list.childFilterProp.capacityAndFlags = 0x80000000;
            foreach (uint id in ids) list.subShapeRefs.AddBlockRef(id);
            using var filters = new vectorHavokFilter();
            foreach (var _ in ids) filters.Add(new HavokFilter());
            list.filters.SetItems(filters);
            held = Add(header, list);
        }
        AddBody(nif, nif.AddNode($"{CollisionName} {header.GetNumBlocks()}", new MatTransform(), nif.GetRootNode()), held);
    }
}
