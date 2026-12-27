using System.Numerics;
using CastleContainers.Lights;
using CastleContainers.Shards;
using CastleScenery;
using nifly;
using Vector3 = System.Numerics.Vector3;

namespace CastleContainers;

/// <summary>Writes an assembly as one model, so that the player points at one thing. Pieces that share a material become one shape.</summary>
sealed partial class MeshWriter
{
    /// Game units per Havok unit, and thickness of the skin that Havok keeps around a shape.
    const float Scale = 69.99125f, Skin = 0.01f;
    /// Value of the fixed containers of the game.
    const uint FixedWithCollision = 0x82;
    /// Room in a shape for corners, and for faces: both are numbered on 16 bits.
    const int MostOfEach = 65000;
    const string CollisionName = "Collision";
    /// Collision layers: what stops everything, and what only the crosshair meets, like the flowers of the game.
    const byte Static = 1, NonCollidable = 15;
    /// Flags of the shaders, as the game names them.
    const uint Specular = 1, VertexAlpha = 1 << 3, ReceiveShadows = 1 << 8, CastShadows = 1 << 9, ZBufferTest = 1u << 31;
    const uint EnvironmentMapping = 1 << 7, OwnEmit = 1 << 22, RemappableTextures = 1 << 25;
    const uint ZBufferWrite = 1, DoubleSided = 1 << 4, VertexColours = 1 << 5, EnvMapLightFade = 1 << 15;
    /// The texture repeats both ways.
    const uint WrapBoth = 3;
    /// Shader types: plain, and with the reflection of a cube map, whose texture has its slot.
    const uint PlainShader = 0, ReflectingShader = 1;
    const uint ReflectionSlot = 4;
    /// No blending; drawn where the alpha of the texture is above the threshold.
    const ushort AlphaTestGreater = 4844;
    /// Added to what is behind: the blending of the beams and glows of the game.
    const ushort Added = 4109;
    /// Drawn over what is behind, by its opacity: the glass of the alchemy table and the gems of the dragon claws.
    const ushort Blended = 4333;
    readonly GameFiles files;

    public MeshWriter(GameFiles files) => this.files = files;

    /// <param name="own">What does not come from the game. Null when all of it does.</param>
    public void Write(string name, Assembly assembly, string file, OwnPieces own = null)
    {
        using var nif = Started(name, assembly.Boxes.Count + assembly.Ramps.Count + assembly.Flights.Count > 0 || own?.IsSolid == true);
        foreach (var (low, high) in assembly.Boxes) AddCollision(nif, new() { translation = Of((low + high) / 2) }, high - low, assembly.Material);
        if (assembly.Ramps.Select(r => r.Body).Concat(assembly.Flights.SelectMany(f => f.Bodies)).ToList() is { Count: > 0 } slopes) AddHulls(nif, slopes, assembly.Material);
        foreach (var sameModel in assembly.Placed.Where(p => p.Part.Glass == null).GroupBy(p => (p.Part.File, Skins: p.Part.SkinNames, p.Part.Detail, p.Part.Mannequin, p.Part.Colours, Box: string.Join(";", p.Part.Within ?? []))))
        {
            using var source = new NifFile(new vectoruchar(files.Read(sameModel.Key.File)));
            var outline = sameModel.Key.Detail < 1 ? new Outline() : null;
            foreach (var shape in source.GetShapes().Where(s => MeshReader.IsShown(source, s) && source.GetShader(s) != null)) // without a material, the game draws nothing either
            {
                string shapeName = shape.name?.get() ?? "";
                var places = sameModel.Where(p => Assembly.Keeps(p.Part, shapeName)).Select(p => p.Place).ToList();
                if (places.Count == 0) continue;
                if (sameModel.Key.Mannequin && IsSkin(source, shape))
                {
                    foreach (var place in places) AddWood(nif, source, shape, place);
                    continue;
                }
                var copies = AddShapes(nif, source, shape, places, sameModel.Key.Detail, outline, sameModel.First().Part.Within, sameModel.Key.Colours);
                if (sameModel.First().Part.SkinOf(source.GetTexturePathByIndex(shape, 0)) is { } skin) foreach (var copy in copies) Dress(nif, copy, own.Library.Tiled(skin));
            }
            outline?.Check(sameModel.Key.File, sameModel.Key.Detail);
        }
        foreach (var (part, place) in assembly.Placed.Where(p => p.Part.Glass != null)) AddGlass(nif, part, place);
        foreach (var alike in assembly.Flats.Where(f => f.Skin == null).GroupBy(f => (f.ColourPath, f.NormalsPath, f.DoubleSided, f.Glass))) AddFlat(nif, alike.First(), alike.Select(f => f.Shape()).ToList());
        foreach (var glow in assembly.Glows) AddGlow(nif, glow, own?.Library);
        madeHere = 0;
        if (own != null) AddOwn(nif, own, assembly);
        RemoveLeftovers(nif);
        Save(nif, file);
    }

    /// <summary>Writes a model made of light. Its textures are those of the base game, or built along with it.</summary>
    public void Write(string name, LightModel model, string file)
    {
        using var nif = Started(name, true);
        var (low, high) = model.Box;
        AddCollision(nif, new() { translation = Of((low + high) / 2) }, high - low, Material.Stone, NonCollidable);
        foreach (var light in model.Shapes) AddLight(nif, light);
        Save(nif, file);
    }

    /// <summary>Writes a stone that shines by itself, in the textures of the base game. Nothing collides with it: the crosshair goes through.</summary>
    public void Write(string name, Model model, GemLook look, string file)
    {
        using var nif = Started(name, false);
        foreach (var piece in model.Pieces(MostOfEach))
        {
            var shape = AddModel(nif, piece);
            var shader = LightPlainly(nif, shape, doubleSided: false);
            shader.SetShaderType(ReflectingShader);
            shader.shaderFlags1 = Specular | EnvironmentMapping | ReceiveShadows | OwnEmit | RemappableTextures | ZBufferTest;
            shader.environmentMapScale = 1;
            shader.emissiveColor = Of(look.Light);
            shader.emissiveMultiple = look.Strength;
            shader.specularColor = Of(look.Highlight);
            nif.SetTextureSlot(shape, Texture(TexturePath.Of(look.Texture)), 0);
            nif.SetTextureSlot(shape, Texture(TexturePath.Of(look.Texture + "_n")), 1);
            nif.SetTextureSlot(shape, Texture(TexturePath.Of(look.Reflection)), ReflectionSlot);
        }
        Save(nif, file);
    }

    static NifFile Started(string name, bool isSolid)
    {
        var nif = new NifFile();
        nif.CreateNamedBSFadeNode(NiVersion.getSSE(), name);
        if (isSolid)
        {
            using var flags = new BSXFlags { name = new NiStringRef("BSX"), integerData = FixedWithCollision };
            nif.AssignExtraData(nif.GetRootNode(), (NiExtraData)flags.Clone());
        }
        return nif;
    }

    static void Save(NifFile nif, string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        CheckLinks(nif);
        if (nif.Save(file) != 0) throw new InvalidOperationException($"cannot write {file}");
    }

    /// <summary>The game follows the links of a model without a look: one that leads to no block stops it while the room loads. The clock of
    /// another model is refused even when its links lead somewhere, for what it moves is not there.</summary>
    internal static void CheckLinks(NifFile nif)
    {
        var header = nif.GetHeader();
        uint blocks = header.GetNumBlocks();
        for (uint id = 0; id < blocks; id++)
        {
            var block = header.GetBlockById(id);
            if (block is NiTimeController or NiInterpolator) throw new InvalidOperationException($"it still has a {block.GetBlockName()}, that moved a piece in the model it comes from");
            using var links = new setNiRef();
            block.GetChildRefs(links);
            block.GetPtrs(links);
            foreach (var link in links)
                if (!link.IsEmpty() && link.index >= blocks) throw new InvalidOperationException($"its {block.GetBlockName()} leads to block {link.index}, of {blocks}");
        }
    }

    /// What came along with the shapes: their nodes, the bones of the bows and books, and the blocks that nothing refers to any more.
    static void RemoveLeftovers(NifFile nif)
    {
        var header = nif.GetHeader();
        for (uint id = header.GetNumBlocks() - 1; id > 0; id--)
            if (header.GetBlockById(id) is NiNode node && !node.name.get().StartsWith(CollisionName)) header.DeleteBlock(id);
        for (bool again = true; again;)
        {
            again = false;
            for (uint id = header.GetNumBlocks() - 1; id > 0; id--)
                if (!header.IsBlockReferenced(id, false))
                {
                    header.DeleteBlock(id);
                    again = true;
                }
        }
    }

    static IReadOnlyList<NiShape> AddShapes(NifFile nif, NifFile source, NiShape shape, IReadOnlyList<Matrix4x4> places, float detail, Outline outline, float[] within, bool isPainted)
    {
        if (shape.GetBlockName() != "BSTriShape") throw new InvalidOperationException($"{shape.name.get()} is a {shape.GetBlockName()}, that changes with the character who wears it: use the model of the item on the ground");
        int each = Math.Max(1, MostOfEach / (int)Math.Max(shape.GetNumVertices(), shape.GetNumTriangles()));
        return places.Chunk(each).Select(some => AddShape(nif, source, shape, some, detail, outline, within, isPainted)).Where(s => s != null).ToList();
    }

    /// One shape that holds the model at each of its places.
    /// <param name="isPainted">Keeps the colours of its points. How opaque each point is stays anyway.</param>
    static NiShape AddShape(NifFile nif, NifFile source, NiShape shape, IReadOnlyList<Matrix4x4> places, float detail, Outline outline, float[] within, bool isPainted)
    {
        var inModel = MeshReader.Place(source, shape);
        var (corners, normals, uvs) = (source.GetVertsForShape(shape), source.GetNormalsForShape(shape), source.GetUvsForShape(shape));
        if (normals == null || normals.Count == 0) throw new InvalidOperationException($"{shape.name.get()} is lit by a map of its own directions: it cannot be turned in a recipe. Leave it out, or take another model");
        var colours = MeshReader.Tints(source, shape);
        var faces = new vectorTriangle();
        shape.GetTriangles(faces);
        var left = faces.SelectMany(f => new int[] { f.p1, f.p2, f.p3 }).ToArray();
        if (outline != null)
        {
            var (points, whole) = (corners.Select(p => inModel.ApplyTransform(p)).Select(p => new Vector3(p.x, p.y, p.z)).ToList(), left);
            left = Simplifier.Reduce(points, whole, detail);
            outline.Add(points, whole, left);
        }
        if (within != null) left = Cut(inModel, ref corners, ref normals, ref uvs, ref colours, left, within);
        if (left.Length == 0) return null;
        var kept = detail < 1 ? left.Distinct().Order().ToArray() : Enumerable.Range(0, corners.Count).ToArray();
        var number = kept.Select((point, i) => (point, i)).ToDictionary(k => k.point, k => k.i);

        var (allCorners, allNormals, allUvs, allColours, allFaces) = (new vectorVector3(), new vectorVector3(), new vectorVector2(), new vectorColor4(), new vectorTriangle());
        foreach (var place in places)
        {
            int start = allCorners.Count;
            foreach (int i in kept)
            {
                allCorners.Add(Moved(inModel.ApplyTransform(corners[i]), place));
                allNormals.Add(Turned(inModel.ApplyTransformToDir(normals[i]), place));
                if (uvs.Count > 0) allUvs.Add(uvs[i]);
                if (colours != null) allColours.Add(isPainted ? colours[i] : new Color4(1, 1, 1, colours[i].a));
            }
            for (int i = 0; i < left.Length; i += 3)
                allFaces.Add(new Triangle((ushort)(start + number[left[i]]), (ushort)(start + number[left[i + 1]]), (ushort)(start + number[left[i + 2]])));
        }

        // The copy brings the material of the shape along. Only its geometry is replaced.
        var header = nif.GetHeader();
        var copy = (BSTriShape)header.GetBlockById(header.GetBlockID(nif.CloneShape(shape, $"{shape.name.get()} {nif.GetShapes().Count}", source)));
        // It stays still: the glow of a soul gem beats, and the mask of Miraak dissolves, with a clock of the model they come from.
        copy.controllerRef.Clear();
        nif.GetShader(copy).controllerRef.Clear();
        nif.GetAlphaProperty(copy)?.controllerRef.Clear();
        if (copy.IsSkinned()) // Bows bend and books open. Here they are at rest.
        {
            nif.DeleteSkinning(copy);
            nif.GetShader(copy).SetSkinned(false);
        }
        copy.Create(NiVersion.getSSE(), allCorners, allFaces, allUvs, allNormals);
        copy.SetTransformToParent(new MatTransform());
        if (colours != null)
        {
            copy.SetVertexColors(true);
            nif.SetColorsForShape(copy, allColours);
        }
        nif.CalcTangentsForShape(copy);
        copy.UpdateBounds();
        nif.SetParentNode(copy, nif.GetRootNode());
        return copy;
    }

    const string Wood = @"textures\actors\character\manekin\";

    static bool IsSkin(NifFile source, NiShape shape) => shape.GetBlockName() == "BSDynamicTriShape" || source.GetNormalsForShape(shape) is not { Count: > 0 };

    /// <summary>The body of a suit in the wood of a mannequin of the game, whose pictures fit every body and hand. Its grain is the one of the head: the other maps hold
    /// their own directions too.</summary>
    void AddWood(NifFile nif, NifFile source, NiShape shape, Matrix4x4 place)
    {
        var inModel = MeshReader.Place(source, shape);
        var faces = new vectorTriangle();
        shape.GetTriangles(faces);
        var corners = source.GetVertsForShape(shape).Select(p => inModel.ApplyTransform(p)).Select(p => Vector3.Transform(new Vector3(p.x, p.y, p.z), place)).ToArray();
        var model = Model.Checked(corners, new Vector3[corners.Length], source.GetUvsForShape(shape).Select(t => new System.Numerics.Vector2(t.u, t.v)).ToArray(), faces.SelectMany(f => new int[] { f.p1, f.p2, f.p3 }).ToArray());
        var made = AddModel(nif, model);
        made.name = new NiStringRef($"{shape.name.get()} {nif.GetShapes().Count - 1}");
        string skin = Path.GetFileNameWithoutExtension(source.GetTexturePathByIndex(shape, 0));
        string picture = skin.Contains("head", StringComparison.OrdinalIgnoreCase) ? "ManakinMaleHead" : skin.Contains("hand", StringComparison.OrdinalIgnoreCase) ? "ManakinHandM" : "ManakinBodyM";
        LightPlainly(nif, made, doubleSided: false);
        nif.SetTextureSlot(made, Texture(Wood + picture + ".dds"), 0);
        nif.SetTextureSlot(made, Texture(Wood + "ManakinMaleHead_n.dds"), 1);
    }

    /// <summary>The faces of a shape that lie in a box of its model, cut along it. Every face gets corners of its own.</summary>
    /// <param name="inModel">Takes the shape to its place in the model, where the box is.</param>
    /// <returns>Three numbers of corners for each face.</returns>
    static int[] Cut(MatTransform inModel, ref vectorVector3 corners, ref vectorVector3 normals, ref vectorVector2 uvs, ref vectorColor4 colours, int[] faces, float[] box)
    {
        var (points, directions, places, tints) = (corners, normals, uvs, colours);
        Vector3 Numbers(nifly.Vector3 v) => new(v.x, v.y, v.z);
        var whole = faces.Select(i => new Corner(Numbers(inModel.ApplyTransform(points[i])), Numbers(directions[i]), places.Count > 0 ? new(places[i].u, places[i].v) : default,
            tints != null ? new(tints[i].r, tints[i].g, tints[i].b, tints[i].a) : default)).ToList();
        var kept = Clipper.Inside(whole, box);
        var back = inModel.InverseTransform();
        (corners, normals, uvs) = (new(), new(), new());
        var kinds = new vectorColor4();
        foreach (var corner in kept)
        {
            corners.Add(back.ApplyTransform(Of(corner.At)));
            normals.Add(Of(corner.Normal));
            if (places.Count > 0) uvs.Add(new nifly.Vector2(corner.Uv.X, corner.Uv.Y));
            kinds.Add(new Color4(corner.Colour.X, corner.Colour.Y, corner.Colour.Z, corner.Colour.W));
        }
        if (tints != null) colours = kinds;
        return Enumerable.Range(0, kept.Count).ToArray();
    }

    /// <summary>A face lit like the walls of the game: specular, casting and receiving shadows, without vertex colours.</summary>
    /// <param name="flat">Gives its textures to all the faces: they make one shape.</param>
    void AddFlat(NifFile nif, Flat flat, IReadOnlyList<Surface> faces)
    {
        var shape = AddSurface(nif, "Flat", faces);
        var shader = LightPlainly(nif, shape, flat.DoubleSided);
        nif.SetTextureSlot(shape, Texture(flat.ColourPath), 0);
        nif.SetTextureSlot(shape, Texture(flat.NormalsPath), 1);
        if (flat.Glass is { } glass) MakeGlass(nif, shape, shader, glass);
        nif.CalcTangentsForShape(shape);
    }

    /// <summary>A whole model as one shape of glass. It is see-through by itself, as the glass of the game is: its opacity, and an alpha property that blends it. It still writes its
    /// depth: of two pieces of glass one behind the other, the front one alone shows, and they never fight for the order.</summary>
    void AddGlass(NifFile nif, Part part, Matrix4x4 place)
    {
        using var source = new NifFile(new vectoruchar(files.Read(part.File)));
        var shapes = source.GetShapes().Where(s => MeshReader.IsShown(source, s) && source.GetShader(s) != null && Assembly.Keeps(part, s.name?.get() ?? ""))
            .Select(s => (Normals: source.GetTexturePathByIndex(s, 1), Corners: CornersOf(source, s, part))).ToList();
        var main = shapes.MaxBy(s => Area(s.Corners));
        // One relief for all of it: what comes from another shape, the pages of a book, only sees a small patch of it.
        const float Patch = 0.1f;
        IReadOnlyList<Corner> all = shapes.SelectMany(s => part.Glass.Normals != null || s == main ? s.Corners : s.Corners.Select(c => c with { Uv = c.Uv * Patch })).ToList();
        if (part.Glass.Edge is { } edge) all = Rimmed(all, part.Glass.Rim, part.Glass.Opacity / edge);

        var (corners, normals, uvs, colours, faces, known) = (new vectorVector3(), new vectorVector3(), new vectorVector2(), new vectorColor4(), new vectorTriangle(), new Dictionary<Corner, int>());
        var numbers = all.Select(c =>
        {
            if (known.TryGetValue(c, out int number)) return number;
            corners.Add(Moved(Of(c.At), place));
            normals.Add(Turned(Of(c.Normal), place));
            uvs.Add(new nifly.Vector2(c.Uv.X, c.Uv.Y));
            colours.Add(new Color4(c.Colour.X, c.Colour.Y, c.Colour.Z, c.Colour.W));
            return known[c] = known.Count;
        }).ToList();
        if (known.Count > MostOfEach) throw new InvalidOperationException($"{part.Mesh} is too large to be one shape");
        for (int i = 0; i < numbers.Count; i += 3) faces.Add(new Triangle((ushort)numbers[i], (ushort)numbers[i + 1], (ushort)numbers[i + 2]));
        var made = nif.CreateShapeFromData($"Glass {nif.GetShapes().Count}", corners, faces, uvs, normals);
        if (nif.GetParentNode(made) == null) nif.SetParentNode(made, nif.GetRootNode());
        made.UpdateBounds();
        var shader = LightPlainly(nif, made, doubleSided: false);
        nif.SetTextureSlot(made, Texture(TexturePath.Of(part.Glass.Texture)), 0);
        nif.SetTextureSlot(made, part.Glass.Normals == null ? main.Normals : Texture(TexturePath.Of(part.Glass.Normals)), 1);
        MakeGlass(nif, made, shader, part.Glass);
        if (part.Glass.Edge is { } strongest)
        {
            nif.SetColorsForShape(made, colours);
            shader.alpha = strongest;
            shader.shaderFlags1 |= Specular | VertexAlpha;
            shader.shaderFlags2 |= VertexColours;
        }
        SetAlpha(nif, made, Blended, 0);
        nif.CalcTangentsForShape(made);
    }

    static IReadOnlyList<Corner> CornersOf(NifFile source, NiShape shape, Part part)
    {
        var inModel = MeshReader.Place(source, shape);
        var (points, directions, pictures, triangles) = (source.GetVertsForShape(shape), source.GetNormalsForShape(shape), source.GetUvsForShape(shape), new vectorTriangle());
        if (directions is not { Count: > 0 } || pictures.Count == 0) throw new InvalidOperationException($"{part.Mesh}: {shape.name.get()} has no normals or no picture, it cannot be glass");
        shape.GetTriangles(triangles);
        return triangles.SelectMany(t => new[] { t.p1, t.p2, t.p3 }).Select(i =>
        {
            var (at, normal) = (inModel.ApplyTransform(points[i]), inModel.ApplyTransformToDir(directions[i]));
            return new Corner(new(at.x, at.y, at.z), new(normal.x, normal.y, normal.z), new(pictures[i].u, pictures[i].v), System.Numerics.Vector4.One);
        }).ToList();
    }

    static float Area(IReadOnlyList<Corner> triangles) => Enumerable.Range(0, triangles.Count / 3).Sum(i => Vector3.Cross(triangles[3 * i + 1].At - triangles[3 * i].At, triangles[3 * i + 2].At - triangles[3 * i].At).Length());

    /// <summary>Whole along the edges of its box, fainter on its faces: what tells a block of glass from a white card.</summary>
    /// <param name="face">Share of the opacity that is left on a face, away from its edges.</param>
    static IReadOnlyList<Corner> Rimmed(IReadOnlyList<Corner> triangles, float rim, float face)
    {
        const float Unseen = 0.15f;
        var (low, high) = Solid.Bounds(triangles.Select(c => c.At));
        // A thin side keeps a face between its two edges.
        var width = Vector3.Min(new(rim), (high - low) / 3);
        var limits = Enumerable.Range(0, 3).SelectMany(a => new[] { (Axis: a, At: low[a] + width[a]), (Axis: a, At: high[a] - width[a]) }).ToList();
        return Enumerable.Range(0, triangles.Count / 3).SelectMany(i => Cut([triangles[3 * i], triangles[3 * i + 1], triangles[3 * i + 2]])).Select(c => c with { Colour = new(1, 1, 1, Seen(c.At)) }).ToList();

        // How far from each pair of sides, 0 on it and 1 inside. On a face one of them is 0; on an edge, two are.
        float Seen(Vector3 at)
        {
            var inside = Enumerable.Range(0, 3).Select(a => Math.Clamp(MathF.Min(at[a] - low[a], high[a] - at[a]) / width[a], 0, 1)).Order().ToArray();
            return float.Lerp(1, face, inside[1]);
        }

        // Only where the game, which blends the three corners, would show something else: a model that is finely cut already stays as it is.
        IEnumerable<Corner> Cut(IReadOnlyList<Corner> triangle)
        {
            if (Wrong(triangle) <= Unseen) return triangle;
            var pieces = limits.Select(l => Clipper.Split(triangle, l.Axis, l.At)).Where(p => p.Count > 3).MinBy(p => p.Chunk(3).Sum(t => Wrong(t)) + p.Count / 3 * Unseen);
            return pieces == null ? triangle : pieces.Chunk(3).SelectMany(Cut);
        }

        float Wrong(IReadOnlyList<Corner> triangle)
        {
            const int Steps = 6;
            var seen = triangle.Select(c => Seen(c.At)).ToArray();
            float worst = 0;
            for (int i = 0; i <= Steps; i++)
                for (int k = 0; k <= Steps - i; k++)
                {
                    var (a, b) = ((float)i / Steps, (float)k / Steps);
                    float c = 1 - a - b;
                    worst = MathF.Max(worst, MathF.Abs(Seen(triangle[0].At * a + triangle[1].At * b + triangle[2].At * c) - (seen[0] * a + seen[1] * b + seen[2] * c)));
                }
            return worst;
        }
    }

    static BSLightingShaderProperty LightPlainly(NifFile nif, NiShape shape, bool doubleSided)
    {
        var header = nif.GetHeader();
        var shader = (BSLightingShaderProperty)header.GetBlockById(header.GetBlockID(nif.GetShader(shape)));
        shader.SetShaderType(PlainShader);
        shader.shaderFlags1 = Specular | ReceiveShadows | CastShadows | ZBufferTest;
        shader.shaderFlags2 = ZBufferWrite | EnvMapLightFade | (doubleSided ? DoubleSided : 0u);
        shader.emissiveColor = new nifly.Vector3(0, 0, 0);
        shader.emissiveMultiple = 1;
        shader.alpha = 1;
        shader.glossiness = 80;
        shader.specularColor = new nifly.Vector3(1, 1, 1);
        shader.specularStrength = 1;
        return shader;
    }

    /// <summary>The flags of the wayshrine water of the game. The light of its own is black, and multiplied by zero: a shape
    /// that this material is copied to may have an animation of the colour, or of the strength, of its light.</summary>
    void MakeGlass(NifFile nif, NiShape shape, BSLightingShaderProperty shader, GlassLook glass)
    {
        shader.SetShaderType(ReflectingShader);
        shader.shaderFlags1 = EnvironmentMapping | ReceiveShadows | CastShadows | OwnEmit | RemappableTextures | ZBufferTest;
        shader.emissiveMultiple = 0;
        shader.alpha = glass.Opacity;
        shader.environmentMapScale = 1;
        shader.uvScale = new nifly.Vector2(glass.Repeat, glass.Repeat);
        nif.SetTextureSlot(shape, Texture(glass.ReflectionPath), ReflectionSlot);
    }

    /// <summary>A picture drawn as it is, without light, from both sides: the effect shader of glows and spells.</summary>
    void AddGlow(NifFile nif, Glow glow, Library library)
    {
        var shape = AddSurface(nif, "Glow", [glow.Shape()]);
        SetEffect(nif, shape, glow.Skin == null ? Texture(glow.PicturePath) : library.Tiled(glow.Skin).Colour, ZBufferWrite | DoubleSided, glow.Brightness);
        if (glow.Cutout is { } cutout) SetAlpha(nif, shape, AlphaTestGreater, (byte)cutout);
    }

    /// <summary>The same shader, its picture times the colour of each corner. What is added to its background leaves no trace in the depths of
    /// the room: two lights never hide each other.</summary>
    void AddLight(NifFile nif, LightShape light)
    {
        if (light.Corners.Count > MostOfEach || light.Triangles.Count / 3 > MostOfEach) throw new InvalidOperationException($"{light.Name} has more than {MostOfEach} corners or faces");
        var (corners, faces, uvs, colours) = (new vectorVector3(), new vectorTriangle(), new vectorVector2(), new vectorColor4());
        foreach (var c in light.Corners) corners.Add(new nifly.Vector3(c.X, c.Y, c.Z));
        foreach (var uv in light.TextureAt) uvs.Add(new nifly.Vector2(uv.X, uv.Y));
        foreach (var c in light.Colours) colours.Add(new Color4(c.X, c.Y, c.Z, 1));
        for (int i = 0; i < light.Triangles.Count; i += 3)
            faces.Add(new Triangle((ushort)light.Triangles[i], (ushort)light.Triangles[i + 1], (ushort)light.Triangles[i + 2]));
        var shape = nif.CreateShapeFromData(light.Name, corners, faces, uvs, null);
        if (nif.GetParentNode(shape) == null) nif.SetParentNode(shape, nif.GetRootNode());
        shape.SetVertexColors(true);
        nif.SetColorsForShape(shape, colours);
        shape.UpdateBounds();
        SetEffect(nif, shape, light.Texture, VertexColours | (light.IsAdded ? DoubleSided : ZBufferWrite), light.Brightness);
        if (light.IsAdded) SetAlpha(nif, shape, Added, 0);
    }

    /// <summary>The effect shader of the glows and spells: it does not look at the lights of the room.</summary>
    static void SetEffect(NifFile nif, NiShape shape, string texture, uint secondFlags, float brightness, uint wrap = WrapBoth)
    {
        var header = nif.GetHeader();
        using var shader = new BSEffectShaderProperty
        {
            shaderFlags1 = ZBufferTest, shaderFlags2 = secondFlags,
            sourceTexture = new NiString(texture), textureClampMode = wrap,
            baseColor = new Color4(1, 1, 1, 1), baseColorScale = brightness,
            falloffStartAngle = 1, falloffStopAngle = 1, falloffStartOpacity = 1, falloffStopOpacity = 1,
            uvOffset = new nifly.Vector2(0, 0), uvScale = new nifly.Vector2(1, 1),
        };
        header.ReplaceBlock(header.GetBlockID(nif.GetShader(shape)), shader.Clone());
    }

    static void SetAlpha(NifFile nif, NiShape shape, ushort flags, byte threshold)
    {
        using var alpha = new NiAlphaProperty { flags = flags, threshold = threshold };
        shape.SetAlphaPropertyRef(Add(nif.GetHeader(), alpha));
    }

    string Texture(string path) => files.Has(path) ? path : throw new InvalidOperationException($"{path} is not a texture of the base game");

    static NiShape AddSurface(NifFile nif, string kind, IReadOnlyList<Surface> surfaces)
    {
        var (corners, faces, uvs, normals) = (new vectorVector3(), new vectorTriangle(), new vectorVector2(), new vectorVector3());
        foreach (var surface in surfaces)
        {
            int start = corners.Count;
            if (start + surface.Corners.Length > MostOfEach) throw new InvalidOperationException("too many flats of one texture");
            foreach (var (c, uv) in surface.Corners.Zip(surface.TextureAt))
            {
                corners.Add(Of(c));
                normals.Add(Of(surface.Normal));
                uvs.Add(new nifly.Vector2(uv.X, uv.Y));
            }
            for (int i = 0; i < surface.Triangles.Length; i += 3)
                faces.Add(new Triangle((ushort)(start + surface.Triangles[i]), (ushort)(start + surface.Triangles[i + 1]), (ushort)(start + surface.Triangles[i + 2])));
        }
        var shape = nif.CreateShapeFromData($"{kind} {nif.GetShapes().Count}", corners, faces, uvs, normals);
        if (nif.GetParentNode(shape) == null) nif.SetParentNode(shape, nif.GetRootNode());
        shape.UpdateBounds();
        return shape;
    }

    static nifly.Vector3 Of(Vector3 v) => new(v.X, v.Y, v.Z);

    static nifly.Vector3 Moved(nifly.Vector3 p, Matrix4x4 place)
    {
        var q = Vector3.Transform(new(p.x, p.y, p.z), place);
        return new(q.X, q.Y, q.Z);
    }

    /// A direction square to a face stays square to it, also when the piece is stretched or sloped.
    static nifly.Vector3 Turned(nifly.Vector3 n, Matrix4x4 place)
    {
        if (!Matrix4x4.Invert(place with { M41 = 0, M42 = 0, M43 = 0 }, out var back)) throw new InvalidOperationException("a piece without thickness has no normals");
        var q = Vector3.Normalize(Vector3.TransformNormal(new(n.x, n.y, n.z), Matrix4x4.Transpose(back)));
        return new(q.X, q.Y, q.Z);
    }

    /// A fixed box, on a node of its own: a node holds one collision.
    /// <param name="place">Of its middle, and how it is turned.</param>
    static void AddCollision(NifFile nif, MatTransform place, Vector3 size, Material material, byte layer = Static)
    {
        var header = nif.GetHeader();
        var half = size / 2 / Scale;
        var node = nif.AddNode($"{CollisionName} {header.GetNumBlocks()}", place, nif.GetRootNode());

        using var shape = new bhkBoxShape { radius = Skin, dimensions = new nifly.Vector3(half.X - Skin, half.Y - Skin, half.Z - Skin) };
        shape.SetMaterial((uint)material);
        AddBody(nif, node, Add(header, shape), layer);
    }

    /// A body that nothing moves, on a node of its own.
    static void AddBody(NifFile nif, NiNode node, uint shape, byte layer = Static)
    {
        var header = nif.GetHeader();
        using var body = new bhkRigidBody
        {
            shapeRef = new NiBlockRefbhkShape(shape),
            collisionFilter = On(layer), collisionFilterCopy = On(layer),
            collisionResponse = hkResponseType.RESPONSE_SIMPLE_CONTACT, processContactCallbackDelay = 0xFFFF,
            linearDamping = 0.099609375f, angularDamping = 0.049804688f, timeFactor = 1, gravityFactor = 1, friction = 0.5f, restitution = 0.4f,
            maxLinearVelocity = 104.4f, maxAngularVelocity = 31.57f, penetrationDepth = 0.15f,
            motionSystem = 5, deactivatorType = 1, solverDeactivation = 1, qualityType = 0, numShapeKeysInContactPointProps = 3,
            mass = 0, rollingFrictionMult = 0, broadPhaseType = 1, unkInt1 = 0x80000000,
        };
        using var collision = new bhkCollisionObject { flags = 129 };
        collision.bodyRef.index = Add(header, body);
        collision.targetRef.index = header.GetBlockID(node);
        node.collisionRef.index = Add(header, collision);
    }

    /// The model frees its blocks, and so does the garbage collector with the ones created here: the model gets a copy.
    static uint Add(NiHeader header, NiObject block) => header.AddBlock(block.Clone());

    static HavokFilter On(byte layer) => new() { layer = layer };
}
