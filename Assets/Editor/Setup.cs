using System.Collections.Generic;
using System.IO;
using TableTennis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Builds the hall, the table and the two players as a normal scene: menu Table Tennis / Build Scene.</summary>
public static class Setup
{
    const string Meshes = "Assets/Art/Meshes.asset";
    static Mesh holder;
    static Shader lit;
    static Mesh cube, cylinder, sphere;

    [MenuItem("Table Tennis/Build Scene")]
    public static void Build()
    {
        Directory.CreateDirectory("Assets/Art");
        Directory.CreateDirectory("Assets/Settings");
        AssetDatabase.Refresh();
        Pipeline();
        lit = Shader.Find("Universal Render Pipeline/Lit");
        AssetDatabase.DeleteAsset(Meshes);
        holder = new Mesh { name = "Meshes" };
        AssetDatabase.CreateAsset(holder, Meshes);
        cube = Builtin(PrimitiveType.Cube); cylinder = Builtin(PrimitiveType.Cylinder); sphere = Builtin(PrimitiveType.Sphere);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var hall = new GameObject("Hall").transform;
        Hall(hall);
        var net = Table(new GameObject("Table").transform);
        Lights();

        var game = new GameObject("Game").AddComponent<Game>();
        game.net = net;
        game.near = Person(0, new Color(.80f, .07f, .09f), new Color(.86f, .64f, .50f), new Color(.05f, .035f, .03f));
        game.far = Person(1, new Color(.05f, .24f, .72f), new Color(.80f, .58f, .44f), new Color(.10f, .06f, .035f));
        Ball(game);
        game.sounds = new GameObject("Sounds").AddComponent<Sounds>();
        game.hud = new GameObject("Hud").AddComponent<Hud>();
        game.hud.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/NanumGothic-Bold.ttf");
        var cam = new GameObject("Camera") { tag = "MainCamera" };
        game.view = cam.AddComponent<Camera>();
        cam.AddComponent<AudioListener>();
        cam.transform.position = new Vector3(0, 3.0f, -4.75f);
        cam.transform.LookAt(new Vector3(0, .72f, .1f));
        game.view.fieldOfView = 38; game.view.nearClipPlane = .1f; game.view.farClipPlane = 60;
        game.view.backgroundColor = new Color(.01f, .012f, .02f); game.view.clearFlags = CameraClearFlags.SolidColor;
        var data = cam.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        // In the editor, show the players in place instead of as a heap of parts.
        var match = new Match(() => .4, new double[] { 1, 1 }, new double[] { 0, 0 });
        foreach (var f in new[] { game.near, game.far }) { f.Place(match.players[f.side]); for (int i = 0; i < 90; i++) f.Follow(match, 1 / 60f, Shot.None); }
        game.ball.position = Court.At(match.ball.x, match.ball.y, match.ball.z);

        EditorSceneManager.SaveScene(scene, "Assets/Main.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Main.unity", true) };
        PlayerSettings.productName = "Table Tennis 3D";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();
        Debug.Log("Table Tennis: scene built");
    }

    static void Pipeline()
    {
        const string r = "Assets/Settings/Renderer.asset", a = "Assets/Settings/URP.asset";
        var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(r);
        if (!rd)
        {
            rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rd, r);
            rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(rd);
        }
        var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(a);
        if (!rp) { rp = UniversalRenderPipelineAsset.Create(rd); AssetDatabase.CreateAsset(rp, a); }
        rp.supportsHDR = true; rp.msaaSampleCount = 4; rp.shadowDistance = 16; rp.mainLightShadowmapResolution = 4096; rp.maxAdditionalLightsCount = 8;
        rp.shadowDepthBias = .5f; rp.shadowNormalBias = .3f;
        var so = new SerializedObject(rp);
        void B(string n, bool v) { var q = so.FindProperty(n); if (q != null) q.boolValue = v; }
        void I(string n, int v) { var q = so.FindProperty(n); if (q != null) q.intValue = v; }
        B("m_MainLightShadowsSupported", true); B("m_SoftShadowsSupported", true); I("m_SoftShadowQuality", 3);
        I("m_AdditionalLightsRenderingMode", 1); B("m_AdditionalLightShadowsSupported", true); I("m_AdditionalLightsShadowmapResolution", 2048);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(rp);
        GraphicsSettings.defaultRenderPipeline = rp;
        int was = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i); QualitySettings.renderPipeline = rp; }
        QualitySettings.SetQualityLevel(was);
    }

    // ---- small helpers

    static Mesh Builtin(PrimitiveType type)
    {
        var o = GameObject.CreatePrimitive(type);
        var m = o.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(o);
        return m;
    }

    static Mesh Keep(Mesh m) { AssetDatabase.AddObjectToAsset(m, holder); return m; }

    static Material Mat(string name, Color color, float smooth = .3f, float metal = 0, Texture2D map = null, float tile = 1, Color? glow = null)
    {
        string path = $"Assets/Art/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
        m.shader = lit;
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        m.SetTexture("_BaseMap", map);
        m.SetTextureScale("_BaseMap", Vector2.one * tile);
        if (glow.HasValue) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", glow.Value); }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Clear(Material m, bool add = false)
    {
        m.SetFloat("_Surface", 1); m.SetFloat("_ZWrite", 0); m.SetFloat("_Blend", add ? 2 : 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        return m;
    }

    static Texture2D Picture(string name, int w, int h, System.Func<int, int, Color> at, bool clear = false)
    {
        string path = $"Assets/Art/{name}.png";
        var t = new Texture2D(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, at(x, y));
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var i = (TextureImporter)AssetImporter.GetAtPath(path);
        i.alphaIsTransparency = clear; i.anisoLevel = 8; i.textureCompression = TextureImporterCompression.Uncompressed;
        i.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Transform Put(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Vector3 size, bool shadow = true)
    {
        var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        o.transform.SetParent(parent, false);
        o.transform.localPosition = at;
        o.transform.localScale = size;
        o.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = o.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return o.transform;
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    // ---- the hall

    static void Hall(Transform hall)
    {
        var grain = Picture("grain", 256, 256, (x, y) => Color.white * (.90f + .07f * Mathf.PerlinNoise(x * .31f, y * .31f) + .05f * Mathf.PerlinNoise(x * .9f + 9, y * .9f)));
        var wood = Picture("wood", 512, 512, (x, y) =>
        {
            int plank = x / 64;
            float shade = .78f + .16f * Mathf.PerlinNoise(plank * 7.3f, Mathf.Floor((y + plank * 190) / 256f) * 3.1f) + .10f * Mathf.PerlinNoise(x * .25f, y * .012f + plank * 5);
            if (x % 64 < 1 || (y + plank * 190) % 256 < 1) shade *= .55f;
            return new Color(shade, shade * .78f, shade * .52f);
        });
        Put(hall, "Wooden floor", cube, Mat("Wood", new Color(.48f, .40f, .34f), .55f, 0, wood, 14), V(0, -.06f, 0), V(30, .1f, 34), false);
        Put(hall, "Court mat", cube, Mat("Court mat", new Color(.44f, .10f, .09f), .22f, 0, grain, 10), V(0, -.005f, 0), V(7.4f, .012f, 13), false);
        var line = Mat("Lines", new Color(.92f, .92f, .90f), .3f);
        foreach (int s in new[] { -1, 1 })
        {
            Put(hall, "Line", cube, line, V(s * 3.55f, .0025f, 0), V(.05f, .002f, 12.7f), false);
            Put(hall, "Line", cube, line, V(0, .0025f, s * 6.35f), V(7.15f, .002f, .05f), false);
        }
        // Low barriers round the court.
        var board = Mat("Barrier", new Color(.05f, .13f, .34f), .35f);
        var edge = Mat("Barrier edge", new Color(.75f, .77f, .80f), .5f, .3f);
        void Barrier(Vector3 at, float turn)
        {
            var b = new GameObject("Barrier").transform;
            b.SetParent(hall, false);
            b.localPosition = at;
            b.localRotation = Quaternion.Euler(0, turn, 0);
            Put(b, "Board", cube, board, V(0, .37f, 0), V(1.38f, .68f, .03f));
            Put(b, "Top", cube, edge, V(0, .72f, 0), V(1.40f, .025f, .04f));
            foreach (int s in new[] { -1, 1 }) Put(b, "Foot", cube, edge, V(s * .62f, .02f, 0), V(.04f, .04f, .36f));
        }
        for (int i = -2; i <= 2; i++) Barrier(V(i * 1.42f, 0, 6.7f), 0);
        for (int i = -4; i <= 4; i++) { Barrier(V(3.75f, 0, i * 1.42f), 90); Barrier(V(-3.75f, 0, i * 1.42f), 90); }

        var wall = Mat("Wall", new Color(.10f, .115f, .15f), .1f, 0, grain, 6);
        Put(hall, "Back wall", cube, wall, V(0, 4, 15), V(30, 9, .3f), false);
        Put(hall, "Front wall", cube, wall, V(0, 4, -15), V(30, 9, .3f), false);
        Put(hall, "Left wall", cube, wall, V(-13, 4, 0), V(.3f, 9, 32), false);
        Put(hall, "Right wall", cube, wall, V(13, 4, 0), V(.3f, 9, 32), false);
        Put(hall, "Ceiling", cube, Mat("Ceiling", new Color(.03f, .034f, .045f), .05f), V(0, 8, 0), V(30, .2f, 34), false);
        var lamp = Mat("Lamp", Color.white, .1f, 0, null, 1, new Color(1, .96f, .88f) * 5);
        var frame = Mat("Truss", new Color(.16f, .17f, .19f), .5f, .7f);
        foreach (int s in new[] { -1, 1 })
        {
            Put(hall, "Truss", cube, frame, V(s * 2.6f, 6.4f, 0), V(.12f, .12f, 20), false);
            for (int i = -2; i <= 2; i++) Put(hall, "Lamp", cube, lamp, V(s * 2.6f, 6.3f, i * 3.4f), V(.45f, .05f, 1.5f), false);
        }
        Stands(hall);
    }

    /// <summary>Rows of people on three sides, joined into a few meshes.</summary>
    static void Stands(Transform hall)
    {
        var step = Mat("Stand", new Color(.13f, .14f, .17f), .2f);
        var body = Shapes.Loft("b", 8, new Vector4(0, .17f, .12f, 0), new Vector4(.25f, .18f, .12f, 0), new Vector4(.48f, .20f, .11f, 0), new Vector4(.56f, .07f, .07f, 0));
        var skull = Shapes.Egg("h", .095f, .12f, .105f);
        var legs = Shapes.Loft("l", 6, new Vector4(0, .15f, .08f, .3f), new Vector4(.38f, .16f, .10f, .28f), new Vector4(.44f, .17f, .22f, .1f));
        Color[] shirts = { new Color(.55f, .12f, .12f), new Color(.14f, .24f, .48f), new Color(.62f, .60f, .56f), new Color(.15f, .16f, .18f), new Color(.60f, .46f, .16f), new Color(.16f, .36f, .28f) };
        var parts = new List<CombineInstance>[shirts.Length + 2];
        for (int i = 0; i < parts.Length; i++) parts[i] = new List<CombineInstance>();
        var random = new System.Random(3);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        void Row(Vector3 from, Vector3 to, Quaternion turn)
        {
            int n = Mathf.RoundToInt((to - from).magnitude / .62f);
            for (int i = 0; i <= n; i++)
            {
                if (random.NextDouble() < .24) continue;
                var at = Vector3.Lerp(from, to, i / (float)n) + turn * V(R(-.06f, .06f), 0, R(-.05f, .05f));
                var m = Matrix4x4.TRS(at, turn * Quaternion.Euler(R(-4, 12), R(-14, 14), R(-3, 3)), Vector3.one * R(.92f, 1.06f));
                int c = random.Next(shirts.Length);
                parts[c].Add(new CombineInstance { mesh = body, transform = m * Matrix4x4.Translate(V(0, .42f, 0)) });
                parts[shirts.Length].Add(new CombineInstance { mesh = skull, transform = m * Matrix4x4.Translate(V(0, 1.10f, .02f)) });
                parts[shirts.Length + 1].Add(new CombineInstance { mesh = legs, transform = m });
                parts[shirts.Length + 1].Add(new CombineInstance { mesh = skull, transform = m * Matrix4x4.TRS(V(0, 1.14f, -.018f), Quaternion.identity, V(1.06f, .9f, 1)) });
            }
        }
        for (int r = 0; r < 5; r++)
        {
            float h = .35f + r * .42f, d = r * .85f;
            Put(hall, "Step", cube, step, V(0, h / 2, 9.2f + d), V(17, h, .85f), false);
            Row(V(-8, h, 9.1f + d), V(8, h, 9.1f + d), Quaternion.Euler(0, 180, 0));
            foreach (int s in new[] { -1, 1 })
            {
                Put(hall, "Step", cube, step, V(s * (6.2f + d), h / 2, 0), V(.85f, h, 15), false);
                Row(V(s * (6.1f + d), h, -7), V(s * (6.1f + d), h, 7), Quaternion.Euler(0, -90 * s, 0));
            }
        }
        for (int i = 0; i < parts.Length; i++)
        {
            var m = new Mesh { name = "Crowd " + i, indexFormat = IndexFormat.UInt32 };
            m.CombineMeshes(parts[i].ToArray(), true, true);
            var color = i < shirts.Length ? shirts[i] * .6f : i == shirts.Length ? new Color(.48f, .35f, .28f) : new Color(.05f, .05f, .06f);
            color.a = 1;
            Put(hall, "Crowd", Keep(m), Mat("Crowd " + i, color, .1f), Vector3.zero, Vector3.one, false);
        }
    }

    static Transform Table(Transform table)
    {
        const float L = Court.Length, W = Court.Width, H = Court.Height;
        var top = Mat("Table top", new Color(.018f, .125f, .36f), .58f);
        var white = Mat("Table lines", new Color(.93f, .94f, .95f), .5f);
        var steel = Mat("Steel", new Color(.10f, .11f, .13f), .55f, .6f);
        foreach (int s in new[] { -1, 1 })
        {
            Put(table, "Half", cube, top, V(0, H - .0125f, s * L / 4), V(W, .025f, L / 2 - .003f));
            Put(table, "Side line", cube, white, V(s * (W / 2 - .01f), H + .0004f, 0), V(.02f, .001f, L), false);
            Put(table, "End line", cube, white, V(0, H + .0004f, s * (L / 2 - .01f)), V(W, .001f, .02f), false);
            Put(table, "Frame", cube, steel, V(s * (W / 2 - .05f), H - .05f, 0), V(.03f, .05f, L - .12f));
            Put(table, "Frame", cube, steel, V(0, H - .05f, s * (L / 2 - .07f)), V(W - .1f, .05f, .03f));
            foreach (int e in new[] { -1, 1 })
            {
                Put(table, "Leg", cube, steel, V(s * (W / 2 - .14f), (H - .05f) / 2, e * .95f), V(.05f, H - .07f, .05f));
                Put(table, "Leg", cube, steel, V(s * (W / 2 - .14f), (H - .05f) / 2, e * .28f), V(.05f, H - .07f, .05f));
            }
            Put(table, "Base", cube, steel, V(s * (W / 2 - .14f), .05f, 0), V(.06f, .05f, 2.1f));
            Put(table, "Cross", cube, steel, V(0, .28f, s * .95f), V(W - .28f, .035f, .035f));
        }
        Put(table, "Centre line", cube, white, V(0, H + .0004f, 0), V(.003f, .001f, L), false);

        var net = new GameObject("Net").transform;
        net.SetParent(table, false);
        net.localPosition = V(0, H, 0);
        var mesh = Picture("net", 64, 64, (x, y) => new Color(.03f, .05f, .06f, x % 16 < 3 || y % 16 < 3 ? 1 : 0), true);
        var cord = Mat("Net", Color.white, .1f, 0, mesh);
        cord.SetTextureScale("_BaseMap", new Vector2(36, 3));
        cord.SetFloat("_AlphaClip", 1); cord.SetFloat("_Cutoff", .35f); cord.EnableKeyword("_ALPHATEST_ON"); cord.SetFloat("_Cull", 0);
        cord.renderQueue = (int)RenderQueue.AlphaTest;
        Put(net, "Cord", Builtin(PrimitiveType.Quad), cord, V(0, .071f, 0), V(1.83f, .138f, 1));
        Put(net, "Tape", cube, white, V(0, .1455f, 0), V(1.83f, .014f, .006f));
        foreach (int s in new[] { -1, 1 })
        {
            Put(table, "Post", cylinder, steel, V(s * .915f, H + .065f, 0), V(.022f, .09f, .022f));
            Put(table, "Clamp", cube, steel, V(s * .84f, H - .02f, 0), V(.17f, .03f, .05f));
        }
        return net;
    }

    static void Lights()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.66f, .69f, .76f);
        RenderSettings.ambientEquatorColor = new Color(.46f, .47f, .52f);
        RenderSettings.ambientGroundColor = new Color(.34f, .24f, .22f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.06f, .07f, .10f);
        RenderSettings.fogStartDistance = 12;
        RenderSettings.fogEndDistance = 42;
        Light Lamp(string name, LightType type, Vector3 at, Vector3 to, Color color, float power, LightShadows shadow)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = type; l.color = color; l.intensity = power; l.shadows = shadow;
            l.transform.position = at;
            l.transform.LookAt(to);
            l.range = 16; l.spotAngle = 72; l.innerSpotAngle = 38;
            return l;
        }
        var warm = new Color(1, .955f, .89f);
        RenderSettings.sun = Lamp("Key light", LightType.Directional, V(1.2f, 6, -2.0f), V(0, 0, .2f), warm, .75f, LightShadows.Soft);
        Lamp("Spot left", LightType.Spot, V(-2.6f, 6.2f, -1.5f), V(-.2f, 0, -.6f), warm, 42, LightShadows.Soft);
        Lamp("Spot right", LightType.Spot, V(2.6f, 6.2f, 1.5f), V(.2f, 0, .6f), warm, 42, LightShadows.Soft);
        Lamp("Rim", LightType.Spot, V(0, 5.2f, 6.5f), V(0, 1, 0), new Color(.62f, .76f, 1), 46, LightShadows.None);

        foreach (int s in new[] { -1, 1 }) Lamp("Stand light", LightType.Spot, V(s * 3, 7, 3), V(s * 5, 1, 11), new Color(.8f, .87f, 1), 60, LightShadows.None);
        var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
        probe.transform.position = V(0, 1.6f, 0);
        probe.size = V(26, 10, 30);
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.resolution = 256;
        probe.intensity = .8f;

        const string path = "Assets/Settings/Look.asset";
        AssetDatabase.DeleteAsset(path);
        var look = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(look, path);
        T Add<T>() where T : VolumeComponent { var c = look.Add<T>(true); c.name = typeof(T).Name; c.SetAllOverridesTo(false); AssetDatabase.AddObjectToAsset(c, look); return c; }
        Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var bloom = Add<Bloom>(); bloom.intensity.Override(.45f); bloom.threshold.Override(1.1f); bloom.scatter.Override(.6f);
        var vig = Add<Vignette>(); vig.intensity.Override(.26f); vig.smoothness.Override(.5f);
        var grade = Add<ColorAdjustments>(); grade.postExposure.Override(.35f); grade.contrast.Override(8); grade.saturation.Override(6);
        EditorUtility.SetDirty(look);
        var v = new GameObject("Look").AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = look;
    }

    static void Ball(Game game)
    {
        // A coloured band and a dot, so that the spin can be seen.
        var skin = Picture("ball", 128, 64, (x, y) => y > 25 && y < 39 ? new Color(.95f, .36f, .08f) : Color.white);
        var b = Put(null, "Ball", sphere, Mat("Ball", new Color(1, .97f, .90f), .35f, 0, skin, 1, new Color(.16f, .15f, .13f)), Vector3.zero, Vector3.one * Court.BallRadius * 2);
        game.ball = b;
        var fade = Clear(new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")), true);
        AssetDatabase.DeleteAsset("Assets/Art/Glow.mat");
        AssetDatabase.CreateAsset(fade, "Assets/Art/Glow.mat");
        var t = new GameObject("Trail").AddComponent<TrailRenderer>();
        t.transform.SetParent(b, false);
        t.time = .20f; t.minVertexDistance = .015f; t.sharedMaterial = fade; t.shadowCastingMode = ShadowCastingMode.Off;
        t.widthCurve = AnimationCurve.Linear(0, 1, 1, .1f); t.numCapVertices = 4;
        game.trail = t;
        ParticleSystem Puff(string name, Color color, float speed, float size, float life, float gravity)
        {
            var p = new GameObject(name).AddComponent<ParticleSystem>();
            var m = p.main;
            m.playOnAwake = false; m.loop = false; m.startColor = color; m.startSpeed = new ParticleSystem.MinMaxCurve(speed * .3f, speed);
            m.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size); m.startLifetime = life; m.gravityModifier = gravity; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = p.emission; e.enabled = false;
            var s = p.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = .01f;
            var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            p.GetComponent<ParticleSystemRenderer>().sharedMaterial = fade;
            return p;
        }
        game.spark = Puff("Spark", new Color(1, .86f, .55f, .9f), 2.2f, .016f, .22f, .4f);
        game.dust = Puff("Dust", new Color(.8f, .9f, 1, .35f), .5f, .012f, .2f, 0);
    }

    // ---- the players

    static Figure Person(int side, Color shirt, Color skinTone, Color hairTone)
    {
        string who = side == 0 ? "Near player" : "Far player", key = side == 0 ? "near" : "far";
        var f = new GameObject(who).AddComponent<Figure>();
        f.side = side;
        var root = f.transform;
        var cloth = Mat("Shirt " + key, shirt, .18f);
        var trim = Mat("Trim", new Color(.92f, .92f, .92f), .2f);
        var shorts = Mat("Shorts", new Color(.025f, .027f, .035f), .2f);
        var skin = Mat("Skin " + key, skinTone, .38f);
        var hair = Mat("Hair " + key, hairTone, .45f);
        var shoe = Mat("Shoe " + key, Color.Lerp(shirt, Color.white, .75f), .35f);
        var dark = Mat("Dark", new Color(.02f, .02f, .025f), .6f);

        Transform Part(string name) { var t = new GameObject(name).transform; t.SetParent(root, false); return t; }
        Transform On(Transform t, string name, Mesh m, Material mat, Vector3 at = default) => Put(t, name, AssetDatabase.Contains(m) ? m : Keep(m), mat, at, Vector3.one);

        f.pelvis = Part("Pelvis");
        On(f.pelvis, "Hips", Shapes.Loft("Hips", 28, new Vector4(-.13f, .10f, .085f, 0), new Vector4(-.09f, .158f, .122f, -.01f), new Vector4(-.02f, .168f, .128f, -.014f), new Vector4(.04f, .138f, .100f, 0), new Vector4(.07f, .10f, .07f, 0)), shorts);
        f.torso = Part("Torso");
        On(f.torso, "Shirt", Shapes.Loft("Shirt", 32,
            new Vector4(-.06f, .158f, .122f, 0), new Vector4(.04f, .152f, .114f, 0), new Vector4(.14f, .150f, .110f, 0), new Vector4(.26f, .168f, .118f, 0),
            new Vector4(.35f, .184f, .118f, -.004f), new Vector4(.41f, .188f, .104f, -.008f), new Vector4(.45f, .160f, .088f, -.010f), new Vector4(.48f, .108f, .074f, -.008f), new Vector4(.50f, .066f, .062f, -.004f)), cloth);
        foreach (int s in new[] { -1, 1 })
        {
            var stripe = Put(f.torso, "Stripe", sphere, trim, V(s * .152f, .17f, 0), V(.016f, .36f, .022f));
            stripe.localRotation = Quaternion.Euler(0, 0, -s * 4);
        }
        f.neck = Part("Neck");
        On(f.neck, "Neck", Shapes.Limb("Neck", .09f, .052f, .050f), skin);
        On(f.neck, "Collar", Shapes.Loft("Collar", 24, new Vector4(.0f, .070f, .068f, 0), new Vector4(.03f, .062f, .060f, 0)), trim);
        f.head = Part("Head");
        On(f.head, "Skull", Shapes.Loft("Skull", 28,
            new Vector4(-.035f, .020f, .020f, .050f), new Vector4(-.028f, .042f, .044f, .036f), new Vector4(0, .060f, .070f, .018f), new Vector4(.04f, .070f, .086f, .006f),
            new Vector4(.09f, .075f, .094f, 0), new Vector4(.14f, .072f, .092f, -.002f), new Vector4(.18f, .055f, .072f, -.004f), new Vector4(.205f, .024f, .032f, -.005f)), skin);
        On(f.head, "Hair", Shapes.Loft("Hair", 28,
            new Vector4(.030f, .050f, .030f, -.066f), new Vector4(.06f, .078f, .058f, -.044f), new Vector4(.10f, .083f, .076f, -.028f), new Vector4(.14f, .082f, .096f, -.008f),
            new Vector4(.18f, .068f, .088f, -.004f), new Vector4(.212f, .040f, .052f, -.006f), new Vector4(.222f, .010f, .014f, -.006f)), hair);
        Put(f.head, "Nose", sphere, skin, V(0, .070f, .096f), V(.022f, .042f, .034f));
        foreach (int s in new[] { -1, 1 })
        {
            Put(f.head, "Ear", sphere, skin, V(s * .075f, .078f, -.006f), V(.018f, .052f, .034f));
            Put(f.head, "Eye", sphere, dark, V(s * .030f, .094f, .084f), V(.018f, .011f, .012f));
            Put(f.head, "Brow", cube, hair, V(s * .031f, .112f, .088f), V(.032f, .006f, .010f));
        }

        void Arm(ref Transform upper, ref Transform fore, ref Transform hand, string n)
        {
            upper = Part("Upper arm " + n);
            On(upper, "Skin", Shapes.Limb("Upper arm", .29f, .046f, .037f, .003f), skin);
            On(upper, "Sleeve", Shapes.Loft("Sleeve", 24, new Vector4(-.064f, .020f, .020f, 0), new Vector4(-.050f, .046f, .046f, 0), new Vector4(-.015f, .063f, .063f, 0), new Vector4(.05f, .064f, .064f, 0), new Vector4(.15f, .060f, .060f, 0), new Vector4(.155f, .050f, .050f, 0)), cloth);
            On(upper, "Cuff", Shapes.Loft("Cuff", 24, new Vector4(.135f, .0618f, .0618f, 0), new Vector4(.152f, .0612f, .0612f, 0)), trim);
            fore = Part("Forearm " + n);
            On(fore, "Skin", Shapes.Limb("Forearm", .26f, .037f, .026f, .006f), skin);
            hand = Part("Hand " + n);
            On(hand, "Palm", Shapes.Egg("Palm", .037f, .050f, .018f), skin, V(0, .045f, 0));
        }
        Arm(ref f.upperR, ref f.foreR, ref f.handR, "R");
        Arm(ref f.upperL, ref f.foreL, ref f.handL, "L");
        foreach (int i in new[] { 0, 1, 2, 3 }) On(f.handL, "Finger", Shapes.Limb("Finger", .050f - Mathf.Abs(i - 1.4f) * .006f, .0092f, .0078f), skin, V(-.024f + i * .016f, .084f, 0));
        var thumb = On(f.handL, "Thumb", Shapes.Limb("Thumb", .045f, .010f, .009f), skin, V(.030f, .040f, .004f));
        thumb.localRotation = Quaternion.Euler(0, 0, -42);
        foreach (int i in new[] { 0, 1, 2 })
        {
            var finger = On(f.handR, "Finger", Shapes.Limb("Grip finger", .040f, .0095f, .0085f), skin, V(-.020f, .035f + i * .019f, .021f));
            finger.localRotation = Quaternion.Euler(0, 0, -90);
        }

        f.racket = Part("Racket");
        Mesh Blade(string name, float r, float thick) { var m = Shapes.Loft(name, 40, new Vector4(-thick / 2, r * .965f, r, 0), new Vector4(thick / 2, r * .965f, r, 0)); return Keep(m); }
        Transform Flat(string name, Mesh m, Material mat, float z) { var t = Put(f.racket, name, m, mat, V(0, 0, z), Vector3.one); t.localRotation = Quaternion.Euler(90, 0, 0); return t; }
        var ply = Mat("Racket wood", new Color(.62f, .42f, .22f), .4f);
        Flat("Blade", Blade("Blade", .079f, .007f), ply, 0);
        Flat("Forehand rubber", Blade("Rubber", .076f, .004f), Mat("Rubber red", new Color(.72f, .03f, .03f), .5f), .0055f);
        Flat("Backhand rubber", Blade("Rubber", .076f, .004f), Mat("Rubber black", new Color(.02f, .02f, .022f), .5f), -.0055f);
        Put(f.racket, "Handle", cube, ply, V(0, -.118f, 0), V(.028f, .100f, .022f));
        Put(f.racket, "Throat", cube, ply, V(0, -.078f, 0), V(.040f, .030f, .012f));

        void LegOf(ref Transform thigh, ref Transform shin, ref Transform foot, string n)
        {
            thigh = Part("Thigh " + n);
            On(thigh, "Skin", Shapes.Limb("Thigh", .44f, .078f, .052f, .006f), skin);
            On(thigh, "Shorts", Shapes.Loft("Shorts leg", 26, new Vector4(-.09f, .040f, .040f, 0), new Vector4(-.05f, .088f, .088f, 0), new Vector4(.03f, .102f, .102f, 0), new Vector4(.15f, .100f, .100f, 0), new Vector4(.27f, .097f, .097f, 0), new Vector4(.272f, .08f, .08f, 0)), shorts);
            shin = Part("Shin " + n);
            On(shin, "Skin", Shapes.Limb("Shin", .42f, .050f, .034f, .012f), skin);
            On(shin, "Sock", Shapes.Loft("Sock", 22, new Vector4(.30f, .0405f, .0405f, 0), new Vector4(.305f, .044f, .044f, 0), new Vector4(.42f, .041f, .041f, 0)), trim);
            foot = Part("Shoe " + n);
            var upper = On(foot, "Upper", Shapes.Egg("Shoe", .050f, .078f, .145f, -.55f), shoe, V(0, .048f, .035f));
            Put(foot, "Sole", sphere, dark, V(0, .014f, .035f), V(.104f, .030f, .300f));
        }
        LegOf(ref f.thighR, ref f.shinR, ref f.shoeR, "R");
        LegOf(ref f.thighL, ref f.shinL, ref f.shoeL, "L");
        return f;
    }
}
