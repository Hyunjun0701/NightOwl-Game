using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightOwl;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the redesigned "NightOwl Arena V2" cyberpunk defense scene from scratch.
// Layout: L0 kill floor with 4 blast gates -> switchback ramps -> L1 ring gallery -> core ramps -> reactor platform.
// Player command deck (south, high) with side ramps and a grav-lift to the core.
public static partial class NightOwlArenaBuilder
{
    public const string ScenePath = "Assets/Scenes/NightOwl_Arena.unity";
    const string MatDir = "Assets/Art/Materials/ArenaV2";

    const float L1 = 8f;        // gallery height
    const float CoreY = 12.5f;  // reactor platform height
    const float DeckY = 13.5f;  // command deck height
    const float Half = 40f;     // inner wall distance

    static Transform geo, dress, city, markers, routesRoot, padsRoot, lights;
    static int floorLayer, padLayer, coreLayer;

    // materials
    static Material mFloor, mWall, mPanel, mTrim, mGrate, mDeck, mConcrete, mHazard, mBrass, mCopper, mDarkMetal, mGlass;
    static Material nCyan, nMagenta, nRed, nAmber, nWhite, nCyanSoft, nRedSoft;
    static Material holoCyan, holoMagenta, holoRed;
    static Material cityMat;

    [MenuItem("NightOwl/Game/0. Build Arena V2 Scene", priority = -10)]
    public static void BuildMenu()
    {
        Build();
        NightOwlGameSetup.ConfigureBuildFor(ScenePath);
    }

    public static void Build()
    {
        NightOwlGameSetup.SetupConfig();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        floorLayer = LayerMask.NameToLayer("Floor");
        padLayer = LayerMask.NameToLayer("TurretPlace");
        coreLayer = LayerMask.NameToLayer("MainCenter");
        Random.InitState(7);

        var rootGo = new GameObject("NightOwl Arena V2");
        Transform root = rootGo.transform;
        geo = Group(root, "Arena Geometry");
        dress = Group(root, "Arena Dressing");
        city = Group(root, "Megacity Backdrop");
        markers = Group(null, "Gameplay Markers");
        routesRoot = Group(null, "Enemy Gate Routes");
        padsRoot = Group(null, "Turret Placement Pads");
        lights = Group(root, "Lighting");

        CreateMaterials();
        EnsureSignFonts();
        BuildFloorAndWalls();
        BuildGates();
        BuildFacades();
        BuildGallery();
        BuildRamps();
        BuildCore();
        BuildDeck();
        BuildPads();
        BuildRoutes();
        BuildDressing();
        BuildCity();
        BuildLighting();

        var marker = new GameObject("Player Start Marker");
        marker.transform.SetParent(markers, false);
        marker.transform.position = new Vector3(0f, DeckY + 0.1f, -32f);
        var shop = new GameObject("Shop Console Marker");
        shop.transform.SetParent(markers, false);
        shop.transform.position = new Vector3(-9f, DeckY, -33.5f);

        var gameRoot = new GameObject("NightOwl Game");
        gameRoot.AddComponent<NOGame>();

        RenderSettings.skybox = null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.05f, 0.04f, 0.09f);
        RenderSettings.fogDensity = 0.0085f;
        RenderSettings.ambientMode = AmbientMode.Trilight;

        StaticBatch(root);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[NightOwl] Arena V2 built: " + ScenePath);
    }

    // ================================================================== materials

    static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatDir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art/Materials")) AssetDatabase.CreateFolder("Assets/Art", "Materials");
            AssetDatabase.CreateFolder("Assets/Art/Materials", "ArenaV2");
        }
        var tri = Shader.Find("NightOwl/Triplanar PBR");

        mFloor = Tri("Floor", tri, new[] { "DiamondPlate008A", "DiamondPlate" }, new Color(0.34f, 0.35f, 0.4f), 2.5f, 0.15f, 0.2f, 1f, new Color(0.03f, 0.05f, 0.06f), 8f, 0.015f);
        mWall = Tri("Wall", tri, new[] { "MetalPlates006", "MetalPlates" }, new Color(0.22f, 0.24f, 0.3f), 4f, 0.1f, 0.3f, 0.9f, new Color(0.03f, 0.06f, 0.08f), 6f, 0.02f);
        mPanel = Tri("Panel", tri, new[] { "SheetMetal004", "SheetMetal" }, new Color(0.3f, 0.32f, 0.38f), 2f, 0.15f, 0.4f, 1f, Color.black, 4f, 0.01f);
        mGrate = Tri("Grate", tri, new[] { "MetalWalkway013", "MetalWalkway" }, new Color(0.35f, 0.36f, 0.4f), 1.5f, 0.3f, 0.3f, 1.1f, Color.black, 4f, 0.01f);
        mDeck = Tri("Deck", tri, new[] { "MetalPlates015A", "MetalPlates" }, new Color(0.24f, 0.24f, 0.26f), 1.8f, 0.4f, 0.3f, 1.1f, new Color(0.4f, 0.22f, 0.02f), 5f, 0.015f);
        mConcrete = Tri("Concrete", tri, new[] { "Concrete033", "Concrete" }, new Color(0.22f, 0.22f, 0.24f), 5f, 0.12f, 0f, 0.75f, Color.black, 4f, 0.01f);
        mDarkMetal = Tri("DarkMetal", tri, new[] { "MetalPlates013", "MetalPlates" }, new Color(0.1f, 0.11f, 0.13f), 2f, 0.1f, 0.6f, 1f, Color.black, 4f, 0.01f);
        mTrim = Tri("Trim", tri, new[] { "Tiles107", "MetalPlates" }, new Color(0.14f, 0.15f, 0.18f), 1.2f, 0.1f, 0.7f, 1.1f, Color.black, 4f, 0.01f);
        mHazard = Mat("Hazard", "Standard", m =>
        {
            m.mainTexture = HazardTexture();
            m.color = new Color(0.9f, 0.75f, 0.2f);
            m.SetFloat("_Glossiness", 0.55f);
            m.SetFloat("_Metallic", 0.2f);
        });
        mBrass = Lit("Brass", new Color(0.62f, 0.42f, 0.18f), 0.95f, 0.72f);
        mCopper = Lit("Copper", new Color(0.55f, 0.27f, 0.14f), 0.9f, 0.55f);
        mGlass = Mat("ReactorGlass", "Standard", m =>
        {
            m.SetFloat("_Mode", 3f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.One);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.color = new Color(0.25f, 0.8f, 0.9f, 0.18f);
            m.SetFloat("_Glossiness", 0.95f);
            m.SetFloat("_Metallic", 0.1f);
        });

        nCyan = Neon("NeonCyan", new Color(0.1f, 0.85f, 1f), 5f);
        nCyanSoft = Neon("NeonCyanSoft", new Color(0.1f, 0.85f, 1f), 2f);
        nMagenta = Neon("NeonMagenta", new Color(1f, 0.12f, 0.7f), 5f);
        nRed = Neon("NeonRed", new Color(1f, 0.08f, 0.05f), 6f);
        nRedSoft = Neon("NeonRedSoft", new Color(1f, 0.08f, 0.05f), 2f);
        nAmber = Neon("NeonAmber", new Color(1f, 0.55f, 0.08f), 4f);
        nWhite = Neon("NeonWhite", new Color(1f, 0.86f, 0.66f), 3f);

        var holo = Shader.Find("NightOwl/Hologram");
        holoCyan = Mat("HoloCyan", holo, m => { m.SetColor("_Color", new Color(0.15f, 0.8f, 1f)); m.SetFloat("_Intensity", 1.6f); });
        holoMagenta = Mat("HoloMagenta", holo, m => { m.SetColor("_Color", new Color(1f, 0.2f, 0.75f)); m.SetFloat("_Intensity", 1.6f); });
        holoRed = Mat("HoloRed", holo, m => { m.SetColor("_Color", new Color(1f, 0.15f, 0.1f)); m.SetFloat("_Intensity", 1.8f); });

        cityMat = Mat("CityTower", Shader.Find("NightOwl/City Tower"), m =>
        {
            m.SetColor("_Band", new Color(0.16f, 0.19f, 0.24f));
            m.SetColor("_WindowA", new Color(1f, 0.6f, 0.3f));
            m.SetColor("_WindowB", new Color(0.55f, 0.72f, 0.9f));
            m.SetColor("_WindowC", new Color(0.9f, 0.45f, 0.6f));
            m.SetFloat("_Intensity", 1.25f);
        });
        // near buildings: brick / curtain-wall facade with interior-mapped windows (Downtown kit textures)
        const string dtTex = "Assets/ThirdParty/Quaternius/DowntownCity/Textures/";
        facadeMat = Mat("CityFacade", Shader.Find("NightOwl/Facade"), m =>
        {
            m.SetTexture("_BrickTex", AssetDatabase.LoadAssetAtPath<Texture2D>(dtTex + "T_RedBrick_BaseColor.png"));
            m.SetTexture("_ConcreteTex", AssetDatabase.LoadAssetAtPath<Texture2D>(dtTex + "T_MetalConcrete_BaseColor.png"));
            m.SetTexture("_TrimTex", AssetDatabase.LoadAssetAtPath<Texture2D>(dtTex + "T_Trim_BaseColor.png"));
            m.SetTexture("_InteriorA", AssetDatabase.LoadAssetAtPath<Texture2D>(dtTex + "T_lit_interior_1.png"));
            m.SetTexture("_InteriorB", AssetDatabase.LoadAssetAtPath<Texture2D>(dtTex + "T_lit_interior_2.png"));
            m.SetTexture("_InteriorDark", AssetDatabase.LoadAssetAtPath<Texture2D>(dtTex + "T_dark_interior.png"));
            m.SetTexture("_Blinds", AssetDatabase.LoadAssetAtPath<Texture2D>(dtTex + "T_Blinds.png"));
            m.SetFloat("_Intensity", 1.35f);
            m.SetFloat("_Density", 0.45f);
        });
        if (facadeMat.shader == null || !facadeMat.shader.isSupported) facadeMat = cityMat;
    }

    static Material facadeMat;
    static Material[] adMats;
    static int adCursor;

    // billboard content: generated ad posters (Art/Generated/Ads) rotating with the key art / portraits
    static Material AdMat()
    {
        if (adMats == null || adMats.Length == 0 || adMats[0] == null)
        {
            var holo = Shader.Find("NightOwl/Hologram");
            var list = new System.Collections.Generic.List<Material>();
            foreach (var path in System.IO.Directory.GetFiles("Assets/Art/Generated/Ads", "*.png"))
            {
                string p2 = path.Replace("\\", "/");
                string nm = System.IO.Path.GetFileNameWithoutExtension(p2);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p2);
                if (tex == null) continue;
                list.Add(Mat("Board_" + nm, holo, m =>
                {
                    m.SetTexture("_MainTex", tex);
                    m.SetColor("_Color", Color.white);
                    m.SetFloat("_Intensity", 1.15f);
                    m.SetFloat("_Scan", 120f);
                    m.SetFloat("_Flicker", 0.08f);
                    m.SetFloat("_Cull", (float)CullMode.Back);   // front only: no mirrored ads from behind
                }));
            }
            if (cityArtKey != null) list.Add(cityArtKey);
            if (cityArtMina != null) list.Add(cityArtMina);
            if (cityArtRaven != null) list.Add(cityArtRaven);
            adMats = list.ToArray();
            adCursor = 0;
        }
        if (adMats.Length == 0) return holoCyan;
        adCursor = (adCursor + 1 + (adCursor * 7) % 3) % adMats.Length;
        return adMats[adCursor];
    }

    static Material Mat(string name, string shader, System.Action<Material> cfg) => Mat(name, Shader.Find(shader), cfg);

    static Material Mat(string name, Shader shader, System.Action<Material> cfg)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        cfg(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Lit(string name, Color c, float metal, float smooth) => Mat(name, "Standard", m =>
    {
        m.color = c;
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Glossiness", smooth);
    });

    // Only signage keeps the full neon punch; trim, strips and windows are toned down and slightly
    // desaturated so the city reads as lit architecture rather than a wall of glowsticks.
    static bool IsSignNeon(string name) => name.StartsWith("Sign") || name.StartsWith("Stall") || name.StartsWith("Can") || name.StartsWith("Banner") || name.Contains("Board");

    static Material Neon(string name, Color c, float intensity) => Mat(name, "Standard", m =>
    {
        if (name.Contains("Lantern")) intensity = Mathf.Min(intensity * 0.5f, 1.7f);   // paper lanterns: soft warm glow
        else if (!IsSignNeon(name)) intensity = Mathf.Min(intensity * 0.4f, 1.8f);
        m.color = c * 0.2f;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * intensity);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        m.SetFloat("_Glossiness", 0.8f);
    });

    static Material Tri(string name, Shader tri, string[] keywords, Color tint, float tiling, float wet, float metalBase, float smooth, Color seam, float seamSpacing, float seamWidth)
    {
        return Mat(name, tri, m =>
        {
            var set = FindTextureSet(keywords);
            m.SetTexture("_MainTex", set.color != null ? set.color : Texture2D.whiteTexture);
            if (set.normal != null) m.SetTexture("_BumpMap", set.normal);
            if (set.rough != null) m.SetTexture("_RoughMap", set.rough);
            if (set.metal != null) m.SetTexture("_MetalMap", set.metal);
            m.SetColor("_Color", tint);
            m.SetFloat("_Tiling", tiling);
            m.SetFloat("_Wetness", wet);
            m.SetFloat("_MetallicBase", metalBase);
            m.SetFloat("_Smoothness", smooth);
            m.SetColor("_SeamColor", seam);
            m.SetFloat("_SeamSpacing", seamSpacing);
            m.SetFloat("_SeamWidth", seamWidth);
        });
    }

    struct TexSet
    {
        public Texture2D color, normal, rough, metal;
    }

    static readonly HashSet<string> usedSets = new HashSet<string>();

    static TexSet FindTextureSet(string[] keywords)
    {
        var set = new TexSet();
        const string root = "Assets/ThirdParty/ambientCG";
        if (!AssetDatabase.IsValidFolder(root)) return set;
        var dirs = AssetDatabase.GetSubFolders(root);
        string dir = null;
        foreach (var k in keywords)
        {
            dir = dirs.FirstOrDefault(d => Path.GetFileName(d) == k) ?? dirs.FirstOrDefault(d => Path.GetFileName(d).StartsWith(k));
            if (dir != null) break;
        }
        if (dir == null) return set;
        usedSets.Add(dir);
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string f = Path.GetFileNameWithoutExtension(p);
            if (f.EndsWith("_Color")) set.color = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            else if (f.EndsWith("_NormalGL")) set.normal = LoadNormal(p);
            else if (f.EndsWith("_Roughness")) set.rough = LoadLinear(p);
            else if (f.EndsWith("_Metalness")) set.metal = LoadLinear(p);
        }
        return set;
    }

    static Texture2D LoadNormal(string p)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(p);
        if (imp != null && imp.textureType != TextureImporterType.NormalMap)
        {
            imp.textureType = TextureImporterType.NormalMap;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    static Texture2D LoadLinear(string p)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(p);
        if (imp != null && imp.sRGBTexture)
        {
            imp.sRGBTexture = false;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    static Texture2D HazardTexture()
    {
        string path = MatDir + "/HazardStripes.png";
        if (!File.Exists(path))
        {
            var t = new Texture2D(256, 256);
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                bool stripe = ((x + y) / 32) % 2 == 0;
                t.SetPixel(x, y, stripe ? new Color(1f, 0.78f, 0.1f) : new Color(0.05f, 0.05f, 0.05f));
            }
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ================================================================== primitives

    static Transform Group(Transform parent, string name)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        return go.transform;
    }

    static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = true, bool walkable = false, Vector3 euler = default)
    {
        CountPrim(name, size);
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.rotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        if (walkable)
        {
            go.layer = floorLayer;
            go.tag = "Floor";
        }
        return go;
    }

    static GameObject Cyl(Transform parent, string name, Vector3 center, float radius, float height, Material mat, bool collider = false, Vector3 euler = default)
    {
        CountPrim(name, new Vector3(radius * 2f, height, radius * 2f));
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.rotation = Quaternion.Euler(euler);
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (collider)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            mc.convex = true;
        }
        return go;
    }

    // Neon ring made of short box segments (a real ring, not a filled disc)
    static void Ring(Transform parent, string name, Vector3 center, float radius, float thickness, Material mat, int segments = 0, float fill = 0.85f)
    {
        if (segments <= 0) segments = Mathf.Clamp(Mathf.RoundToInt(radius * 6f), 12, 96);
        var root = Group(parent, name);
        for (int i = 0; i < segments; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / segments;
            float len = radius * Mathf.PI * 2f / segments * fill;
            var seg = Box(root, "Seg", center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius), new Vector3(thickness, thickness, len), mat, false, false, new Vector3(0f, -a * Mathf.Rad2Deg, 0f));
            seg.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    static void NoShadow(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // Slab whose top surface runs from a (low) to b (high) - both are top-surface centerline points.
    static GameObject Ramp(Transform parent, string name, Vector3 a, Vector3 b, float width, Material mat, float thickness = 0.6f)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
        Vector3 up = rot * Vector3.up;
        Vector3 center = (a + b) * 0.5f - up * thickness * 0.5f;
        var go = Box(parent, name, center, new Vector3(width, thickness, len + 0.4f), mat, true, true, rot.eulerAngles);
        // neon side strips + rails
        Vector3 right = rot * Vector3.right;
        for (int s = -1; s <= 1; s += 2)
        {
            var strip = Box(dress, name + " Neon", (a + b) * 0.5f + right * (width * 0.5f - 0.05f) * s + up * 0.02f, new Vector3(0.08f, 0.05f, len), nMagenta, false, false, rot.eulerAngles);
            NoShadow(strip);
            // rail colliders stop 2 m short of both ends so agents can turn onto landings / bridges
            Vector3 ra = a + right * (width * 0.5f) * s, rb = b + right * (width * 0.5f) * s;
            Vector3 dn = d.normalized;
            if (len > 6f) Rail(dress, ra + dn * 2f, rb - dn * 2f, nCyanSoft, true);
            else Rail(dress, ra, rb, nCyanSoft, false);
        }
        // hazard band at the foot
        var band = Box(dress, name + " Hazard", a + up * 0.01f + d.normalized * 0.6f, new Vector3(width, 0.02f, 1.2f), mHazard, false, false, rot.eulerAngles);
        NoShadow(band);
        return go;
    }

    // Railing along a line: posts, top bar, neon strip and a low collider.
    static void Rail(Transform parent, Vector3 a, Vector3 b, Material neon, bool blockCollider = true, float height = 1.1f)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.1f) return;
        var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
        int posts = Mathf.Max(2, Mathf.CeilToInt(len / 2.5f) + 1);
        for (int i = 0; i < posts; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, i / (float)(posts - 1));
            var post = Box(parent, "Rail Post", p + Vector3.up * height * 0.5f, new Vector3(0.08f, height, 0.08f), mTrim, false);
            post.isStatic = true;
        }
        var top = Box(parent, "Rail Bar", (a + b) * 0.5f + Vector3.up * height, new Vector3(0.07f, 0.07f, len), mBrass, false, false, rot.eulerAngles);
        var mid = Box(parent, "Rail Neon", (a + b) * 0.5f + Vector3.up * height * 0.55f, new Vector3(0.04f, 0.04f, len), neon, false, false, rot.eulerAngles);
        NoShadow(mid);
        if (blockCollider)
        {
            var col = new GameObject("Rail Collider");
            col.transform.SetParent(parent, false);
            col.transform.position = (a + b) * 0.5f + Vector3.up * height * 0.5f;
            col.transform.rotation = rot;
            var bc = col.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.2f, height, len);
        }
    }

    static TextMeshPro Label(Transform parent, string text, Vector3 pos, float yaw, float size, Color color)
    {
        var go = new GameObject("Label " + text);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var t = go.AddComponent<TextMeshPro>();
        var cfg = NOConfig.Instance;
        if (enFont != null) t.font = enFont;
        else if (cfg.latinFont != null) t.font = cfg.latinFont;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = new Vector2(40f, 10f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // rotate a north-authored point to gate g (0=N,1=E,2=S,3=W) around the Y axis
    static Vector3 Rot(Vector3 p, int g)
    {
        for (int i = 0; i < g; i++) p = new Vector3(p.z, p.y, -p.x);
        return p;
    }

    // ================================================================== layout

    static void BuildFloorAndWalls()
    {
        Box(geo, "L0 Kill Floor", new Vector3(0f, -0.5f, 0f), new Vector3(Half * 2f + 4f, 1f, Half * 2f + 4f), mFloor, true, true);
        float wallH = 34f;
        for (int g = 0; g < 4; g++)
        {
            Vector3 c = Rot(new Vector3(0f, wallH * 0.5f, Half + 1f), g);
            Vector3 s = g % 2 == 0 ? new Vector3(Half * 2f + 4f, wallH, 2f) : new Vector3(2f, wallH, Half * 2f + 4f);
            Box(geo, "Outer Wall " + g, c, s, mWall);

        }
        // ceiling lattice ring (open center)
        for (int g = 0; g < 4; g++)
        {
            Vector3 c = Rot(new Vector3(0f, 36f, 34f), g);
            Vector3 s = g % 2 == 0 ? new Vector3(84f, 1.2f, 12f) : new Vector3(12f, 1.2f, 84f);
            Box(dress, "Ceiling Truss", c, s, mDarkMetal, false);
            for (int k = -3; k <= 3; k++)
            {
                Vector3 bc = Rot(new Vector3(k * 11f, 35.3f, 28.5f), g);
                NoShadow(Box(dress, "Ceiling Light", bc, g % 2 == 0 ? new Vector3(6f, 0.1f, 0.3f) : new Vector3(0.3f, 0.1f, 6f), nWhite, false));
            }
        }
        // cross beams over the pit
        for (int i = 0; i < 2; i++)
        {
            Box(dress, "Overhead Beam", new Vector3(0f, 34f, i == 0 ? -14f : 14f), new Vector3(84f, 1.4f, 1.4f), mDarkMetal, false);
            NoShadow(Box(dress, "Overhead Beam Neon", new Vector3(0f, 33.2f, i == 0 ? -14f : 14f), new Vector3(84f, 0.08f, 0.08f), nMagenta, false));
        }
    }

    static void BuildGates()
    {
        for (int g = 0; g < 4; g++)
        {
            float yaw = g * 90f + 180f;
            var root = Group(dress, "Gate " + "NESW"[g]);
            // frame
            // blast door slabs
            // breach tunnel glow revealed when the doors slide open
            var depth = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(depth.GetComponent<Collider>());
            depth.name = "Breach Depth";
            depth.transform.SetParent(root, false);
            depth.transform.position = Rot(new Vector3(0f, 5.4f, Half - 0.03f), g);
            depth.transform.rotation = Quaternion.Euler(0f, g * 90f, 0f);
            depth.transform.localScale = new Vector3(12.4f, 10.8f, 1f);
            depth.GetComponent<Renderer>().sharedMaterial = Mat("BreachDepth", Shader.Find("NightOwl/Hologram"), m => { m.SetColor("_Color", new Color(1f, 0.08f, 0.05f)); m.SetFloat("_Intensity", 0.9f); m.SetFloat("_Scan", 90f); m.SetFloat("_ScrollY", 0.4f); });
            foreach (int side in new[] { -1, 1 })
            {
                var door = new GameObject(side < 0 ? "Blast Door L" : "Blast Door R").transform;
                door.SetParent(root, false);
                door.position = Rot(new Vector3(side * 3.1f, 5.4f, Half - 0.1f), g);
                door.rotation = Quaternion.Euler(0f, g * 90f, 0f);
                Box(door, "Door Slab", door.position, Scale(g, new Vector3(6.2f, 10.8f, 0.6f)), mPanel, true);
                for (int k = 0; k < 4; k++)
                    NoShadow(Box(door, "Door Hazard", door.TransformPoint(new Vector3(0f, -4.2f + k * 2.6f, -0.34f)), Scale(g, new Vector3(5.8f, 0.5f, 0.05f)), mHazard, false));
                NoShadow(Box(door, "Door Edge Neon", door.TransformPoint(new Vector3(-side * 3.05f, 0f, -0.34f)), Scale(g, new Vector3(0.12f, 10.6f, 0.05f)), nRed, false));
                Box(door, "Door Rib", door.TransformPoint(new Vector3(0f, 0f, -0.4f)), Scale(g, new Vector3(0.5f, 10.4f, 0.2f)), mDarkMetal, false);
            }
            // breach glow
            NoShadow(Box(root, "Breach Glow", Rot(new Vector3(0f, 5.4f, Half - 0.45f), g), Scale(g, new Vector3(0.35f, 10.6f, 0.05f)), nRed, false));
            NoShadow(Box(root, "Frame Neon Top", Rot(new Vector3(0f, 11.4f, Half - 1.55f), g), Scale(g, new Vector3(13f, 0.14f, 0.1f)), nRed, false));
            NoShadow(Box(root, "Frame Neon L", Rot(new Vector3(-6.2f, 5.7f, Half - 1.55f), g), Scale(g, new Vector3(0.14f, 11.4f, 0.1f)), nRed, false));
            NoShadow(Box(root, "Frame Neon R", Rot(new Vector3(6.2f, 5.7f, Half - 1.55f), g), Scale(g, new Vector3(0.14f, 11.4f, 0.1f)), nRed, false));
            for (int k = 0; k < 0; k++)
                NoShadow(Box(root, "Door Stripe", Rot(new Vector3(0f, 1.5f + k * 2f, Half - 0.45f), g), Scale(g, new Vector3(12.2f, 0.12f, 0.05f)), nRedSoft, false));
            // hazard floor apron
            NoShadow(Box(root, "Hazard Apron", Rot(new Vector3(0f, 0.01f, Half - 3f), g), Scale(g, new Vector3(14f, 0.02f, 4f)), mHazard, false));
            // red floor lane toward the kill zone
            NoShadow(Box(root, "Lane Neon L", Rot(new Vector3(-4f, 0.02f, Half - 12f), g), Scale(g, new Vector3(0.12f, 0.02f, 14f)), nRedSoft, false));
            NoShadow(Box(root, "Lane Neon R", Rot(new Vector3(4f, 0.02f, Half - 12f), g), Scale(g, new Vector3(0.12f, 0.02f, 14f)), nRedSoft, false));
            // holo sign
            var sign = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(sign.GetComponent<Collider>());
            sign.name = "Gate Holo";
            sign.transform.SetParent(root, false);
            sign.transform.position = Rot(new Vector3(0f, 15.5f, Half - 1.8f), g);
            sign.transform.rotation = Quaternion.Euler(0f, g * 90f, 0f);
            sign.transform.localScale = new Vector3(10f, 3f, 1f);
            sign.GetComponent<Renderer>().sharedMaterial = holoRed;
            Label(root, $"GATE {"NESW"[g]}  //  BREACH", Rot(new Vector3(0f, 15.9f, Half - 1.9f), g), g * 90f, 12f, new Color(1f, 0.35f, 0.3f));
            var warn = Label(root, "危険  立入禁止  //  위험 출입금지", Rot(new Vector3(0f, 14.7f, Half - 1.9f), g), g * 90f, 5.5f, new Color(1f, 0.8f, 0.3f));
            if (krFont != null) warn.font = krFont;
            // side vents
            for (int s = -1; s <= 1; s += 2)
            {
                Cyl(root, "Vent", Rot(new Vector3(s * 10f, 0.3f, Half - 1.8f), g), 0.9f, 0.6f, mBrass);
                NoShadow(Cyl(root, "Vent Glow", Rot(new Vector3(s * 10f, 0.62f, Half - 1.8f), g), 0.65f, 0.04f, nAmber));
            }
        }
    }

    static Vector3 Scale(int g, Vector3 northSize) => g % 2 == 0 ? northSize : new Vector3(northSize.z, northSize.y, northSize.x);

    static void BuildGallery()
    {
        // ring gallery: N/S full width, E/W between
        float inner = 26f, outer = Half;
        float w = outer - inner;
        for (int g = 0; g < 4; g++)
        {
            bool ns = g % 2 == 0;
            // inner strip (routes) + outer strips around a gate well that exposes the blast door
            float ext = ns ? outer : inner;
            float mid = 33f, hole = 9f;
            Box(geo, "L1 Gallery " + "NESW"[g], Rot(new Vector3(0f, L1 - 0.5f, (inner + mid) * 0.5f), g), Scale(g, new Vector3(ext * 2f, 1f, mid - inner)), mGrate, true, true);
            Box(geo, "L1 Gallery Outer A", Rot(new Vector3(-(ext + hole) * 0.5f, L1 - 0.5f, (mid + outer) * 0.5f), g), Scale(g, new Vector3(ext - hole, 1f, outer - mid)), mGrate, true, true);
            Box(geo, "L1 Gallery Outer B", Rot(new Vector3((ext + hole) * 0.5f, L1 - 0.5f, (mid + outer) * 0.5f), g), Scale(g, new Vector3(ext - hole, 1f, outer - mid)), mGrate, true, true);
            Rail(dress, Rot(new Vector3(-hole, L1, mid), g), Rot(new Vector3(hole, L1, mid), g), nRedSoft);
            Rail(dress, Rot(new Vector3(-hole, L1, mid), g), Rot(new Vector3(-hole, L1, outer - 0.3f), g), nRedSoft);
            Rail(dress, Rot(new Vector3(hole, L1, mid), g), Rot(new Vector3(hole, L1, outer - 0.3f), g), nRedSoft);
            // underside girders
            Box(dress, "Gallery Girder", Rot(new Vector3(0f, L1 - 1.4f, inner + 0.4f), g), ns ? new Vector3(outer * 2f, 0.9f, 0.6f) : new Vector3(0.6f, 0.9f, inner * 2f), mDarkMetal, false);
            // support columns (kept off the routes)
            foreach (float x in new[] { -33f, -21f, 21f, 33f })
            {
                if (!ns && Mathf.Abs(x) > 25f) continue;
                Vector3 pc = Rot(new Vector3(x, (L1 - 1f) * 0.5f, inner + 0.8f), g);
                Box(geo, "Gallery Column", pc, new Vector3(1.1f, L1 - 1f, 1.1f), mDarkMetal);
                NoShadow(Box(dress, "Column Neon", Rot(new Vector3(x, (L1 - 1f) * 0.5f, inner + 0.22f), g), ns ? new Vector3(0.5f, L1 - 2f, 0.05f) : new Vector3(0.05f, L1 - 2f, 0.5f), nCyanSoft, false));
            }
            // inner edge railing with gaps for ramps (north-authored ramp top at x=-14, core ramp at x=0)
            float[] gaps = { -14f, 0f };
            float start = -inner;
            float end = inner;
            var cuts = new List<float> { start };
            foreach (float gx in gaps.OrderBy(v => v))
            {
                float half = gx == 0f ? 3.4f : 4f;
                cuts.Add(gx - half);
                cuts.Add(gx + half);
            }
            cuts.Add(end);
            for (int i = 0; i + 1 < cuts.Count; i += 2)
            {
                if (cuts[i + 1] - cuts[i] < 0.5f) continue;
                Rail(dress, Rot(new Vector3(cuts[i], L1, inner + 0.1f), g), Rot(new Vector3(cuts[i + 1], L1, inner + 0.1f), g), nCyan);
            }
            NoShadow(Box(dress, "Gallery Edge Neon", Rot(new Vector3(0f, L1 - 0.02f, inner + 0.03f), g), ns ? new Vector3(outer * 2f, 0.06f, 0.06f) : new Vector3(0.06f, 0.06f, inner * 2f), nCyan, false));
        }
    }

    static void BuildRamps()
    {
        for (int g = 0; g < 4; g++)
        {
            // L0 -> L1 switchback ramp, rising toward the gate side
            Ramp(geo, "L0-L1 Ramp " + "NESW"[g], Rot(new Vector3(-14f, 0f, 6f), g), Rot(new Vector3(-14f, L1, 26.2f), g), 7f, mGrate);
            // L1 -> core ramp
            Ramp(geo, "L1-Core Ramp " + "NESW"[g], Rot(new Vector3(0f, L1, 26.2f), g), Rot(new Vector3(0f, CoreY, 10.1f), g), 6f, mDeck);
            // ramp underside supports
            Box(dress, "Ramp Strut", Rot(new Vector3(-14f, L1 * 0.3f, 20f), g), new Vector3(0.6f, L1 * 0.6f, 0.6f), mDarkMetal, false);
            Box(dress, "Core Ramp Strut", Rot(new Vector3(0f, (L1 + CoreY) * 0.25f, 18f), g), new Vector3(0.8f, (L1 + CoreY) * 0.5f, 0.8f), mDarkMetal, false);
        }
    }

    static void BuildCore()
    {
        var root = Group(geo, "Reactor Core");
        // platform
        var plat = Cyl(root, "Core Platform", new Vector3(0f, CoreY - 0.5f, 0f), 10.5f, 1f, mDeck, true);
        plat.layer = floorLayer;
        plat.tag = "Floor";
        Ring(root, "Platform Edge Neon", new Vector3(0f, CoreY - 0.1f, 0f), 10.6f, 0.1f, nCyan, 0, 0.92f);
        Ring(root, "Platform Inner Neon", new Vector3(0f, CoreY + 0.02f, 0f), 4.6f, 0.06f, nMagenta, 36, 0.5f);
        Cyl(root, "Platform Underside", new Vector3(0f, CoreY - 2f, 0f), 9f, 2.2f, mDarkMetal);
        // stem down to L0
        var stem = Cyl(root, "Reactor Stem", new Vector3(0f, (CoreY - 3f) * 0.5f, 0f), 3.2f, CoreY - 3f, mDarkMetal, true);
        for (int i = 0; i < 4; i++)
            NoShadow(Cyl(root, "Stem Ring", new Vector3(0f, 1.5f + i * 2.2f, 0f), 3.35f, 0.18f, i % 2 == 0 ? nCyan : mBrass));
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f * Mathf.Deg2Rad;
            Cyl(root, "Coolant Pipe", new Vector3(Mathf.Cos(a) * 3.6f, (CoreY - 3f) * 0.5f, Mathf.Sin(a) * 3.6f), 0.3f, CoreY - 3f, i % 2 == 0 ? mBrass : mCopper);
        }

        // the core itself (gameplay object)
        var coreGo = Cyl(root, "Steam Arc Core", new Vector3(0f, CoreY + 3.5f, 0f), 1.6f, 7f, nCyan);
        coreGo.layer = coreLayer;
        var cc = coreGo.AddComponent<CapsuleCollider>();
        cc.isTrigger = true;
        // glass containment + frame
        var glass = Cyl(root, "Containment Glass", new Vector3(0f, CoreY + 3.5f, 0f), 2.6f, 7.4f, mGlass);
        NoShadow(glass);
        Cyl(root, "Core Base", new Vector3(0f, CoreY + 0.5f, 0f), 3.4f, 1f, mDarkMetal, true);
        Cyl(root, "Core Base Brass", new Vector3(0f, CoreY + 1.05f, 0f), 3.0f, 0.2f, mBrass);
        Cyl(root, "Core Cap", new Vector3(0f, CoreY + 7.4f, 0f), 3.1f, 0.9f, mDarkMetal);
        Cyl(root, "Core Cap Brass", new Vector3(0f, CoreY + 7.95f, 0f), 2.4f, 0.3f, mBrass);
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(a) * 2.75f, CoreY + 3.9f, Mathf.Sin(a) * 2.75f);
            Box(root, "Core Frame Rib", p, new Vector3(0.3f, 6.2f, 0.3f), mDarkMetal, true, false, new Vector3(0f, -i * 60f, 0f));
            NoShadow(Box(root, "Core Rib Neon", p * 1.04f + Vector3.up * 0f, new Vector3(0.06f, 5.6f, 0.06f), nMagenta, false));
        }
        // conduits to the ceiling
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f + 45f) * Mathf.Deg2Rad;
            Cyl(root, "Sky Conduit", new Vector3(Mathf.Cos(a) * 1.6f, CoreY + 20f, Mathf.Sin(a) * 1.6f), 0.35f, 24f, mCopper);
        }
        NoShadow(Cyl(root, "Energy Beam", new Vector3(0f, CoreY + 22f, 0f), 0.5f, 28f, nCyanSoft));
        // control consoles on the platform
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f + 22f) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(a) * 5.2f, CoreY + 0.6f, Mathf.Sin(a) * 5.2f);
            var con = Box(root, "Core Console", p, new Vector3(1.4f, 1.2f, 0.7f), mDarkMetal, true, false, new Vector3(0f, -i * 90f - 22f + 90f, 0f));
            NoShadow(Box(root, "Console Screen", p + Vector3.up * 0.4f - new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.36f, new Vector3(1.2f, 0.6f, 0.04f), i % 2 == 0 ? nCyanSoft : nMagenta, false, false, new Vector3(-20f, -i * 90f - 22f + 90f, 0f)));
        }
    }

    static void BuildDeck()
    {
        var root = Group(geo, "Command Deck");
        float z0 = -26.5f, z1 = -38f;
        float zc = (z0 + z1) * 0.5f, depth = z0 - z1;
        Box(root, "Command Deck Floor", new Vector3(0f, DeckY - 0.5f, zc), new Vector3(30f, 1f, depth), mDeck, true, true);
        NoShadow(Box(dress, "Deck Edge Neon", new Vector3(0f, DeckY - 0.02f, z0 + 0.02f), new Vector3(30f, 0.06f, 0.06f), nAmber, false));
        // supports
        foreach (float x in new[] { -13.5f, -10.5f, 10.5f, 13.5f })
            Box(root, "Deck Column", new Vector3(x, (DeckY - 1f + L1) * 0.5f, -37f), new Vector3(0.9f, DeckY - 1f - L1, 0.9f), mDarkMetal);
        // front railing with a gap for the grav-lift
        Rail(dress, new Vector3(-15f, DeckY, z0 + 0.1f), new Vector3(5.2f, DeckY, z0 + 0.1f), nAmber);
        Rail(dress, new Vector3(8.8f, DeckY, z0 + 0.1f), new Vector3(15f, DeckY, z0 + 0.1f), nAmber);
        // side ramps down to the south gallery (outer lane)
        for (int s = -1; s <= 1; s += 2)
            Ramp(geo, "Deck Ramp " + (s < 0 ? "W" : "E"), new Vector3(s * 28.5f, L1, -35f), new Vector3(s * 15.2f, DeckY, -35f), 4.2f, mDeck);
        // back wall console bank + big screen
        Box(root, "Deck Back Wall", new Vector3(0f, DeckY + 3f, z1 - 0.5f), new Vector3(30f, 6f, 1f), mPanel);
        for (int i = 0; i < 5; i++)
        {
            float x = -10f + i * 5f;
            Box(root, "Deck Console", new Vector3(x, DeckY + 0.6f, z1 + 1f), new Vector3(3.6f, 1.2f, 1.2f), mDarkMetal);
            NoShadow(Box(dress, "Deck Screen", new Vector3(x, DeckY + 2.2f, z1 + 0.05f), new Vector3(3.8f, 2f, 0.05f), i % 2 == 0 ? holoCyan : holoMagenta, false));
        }
        Label(dress, "COMMAND DECK // SECTOR 7", new Vector3(0f, DeckY + 4.8f, z1 + 0.02f), 180f, 14f, new Color(1f, 0.7f, 0.25f));
        // shop kiosk
        var kiosk = Group(dress, "Armory Kiosk");
        Vector3 kp = new Vector3(-9f, DeckY, -34.5f);
        Box(kiosk, "Kiosk Body", kp + new Vector3(0f, 1.1f, -0.6f), new Vector3(3.4f, 2.2f, 1.2f), mDarkMetal);
        NoShadow(Box(kiosk, "Kiosk Screen", kp + new Vector3(0f, 1.6f, 0.02f), new Vector3(2.8f, 1.2f, 0.05f), holoCyan, false));
        NoShadow(Box(kiosk, "Kiosk Neon", kp + new Vector3(0f, 2.3f, 0.05f), new Vector3(3.4f, 0.1f, 0.1f), nCyan, false));
        Label(kiosk, "ARMORY  [E]", kp + new Vector3(0f, 2.9f, 0.05f), 180f, 8f, new Color(0.3f, 0.95f, 1f));
        var kl = new GameObject("Kiosk Light").AddComponent<Light>();
        kl.transform.SetParent(kiosk, false);
        kl.transform.position = kp + new Vector3(0f, 2.5f, 1.5f);
        kl.color = new Color(0.2f, 0.9f, 1f);
        kl.range = 8f;
        kl.intensity = 2.5f;

        // grav-lift pads
        MakeJumpPad(new Vector3(7f, DeckY, -27.8f), new Vector3(3.5f, CoreY, -6.5f), 5.5f, "Grav Lift To Core");
        MakeJumpPad(new Vector3(-4.8f, CoreY, -7.2f), new Vector3(-3f, DeckY, -31f), 6f, "Grav Lift To Deck");
    }

    static void MakeJumpPad(Vector3 pos, Vector3 target, float apex, string name)
    {
        var root = Group(geo, name);
        root.position = pos;
        Cyl(root, "Pad Base", pos + Vector3.up * 0.08f, 1.3f, 0.16f, mDarkMetal);
        // a dark plate with a lit core and a thin rim: the old 1.8 m amber disc ringed by 7 cm blocks sat in the
        // foreground of every fight at the core as a flat orange cookie
        NoShadow(Cyl(root, "Pad Glow", pos + Vector3.up * 0.17f, 0.32f, 0.03f, Neon("NeonAmberSoft", new Color(1f, 0.55f, 0.08f), 1.2f)));
        Ring(root, "Pad Rim", pos + Vector3.up * 0.18f, 0.95f, 0.035f, nAmber, 40, 0.9f);
        Ring(root, "Pad Ring", pos + Vector3.up * 0.2f, 1.25f, 0.04f, nAmber, 24, 0.45f);
        // the stacked lift rings above the pad are built at runtime by NOJumpPad (it hides them while the player
        // stands in the lift); left here, the static merge would fold them into the district mesh
        var trig = new GameObject("Pad Trigger");
        trig.transform.SetParent(root, false);
        trig.transform.position = pos + Vector3.up * 0.8f;
        var bc = trig.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(2f, 1.6f, 2f);
        var jp = trig.AddComponent<NOJumpPad>();
        jp.target = target;
        jp.apex = apex;
        var dir = target - pos;
        Label(root, "GRAV-LIFT", pos + Vector3.up * 0.35f + dir.normalized * -1.6f, Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)).eulerAngles.y, 2.2f, new Color(1f, 0.65f, 0.2f)).transform.rotation = Quaternion.LookRotation(Vector3.down, new Vector3(dir.x, 0f, dir.z));
    }

    static void BuildPads()
    {
        var positions = new List<Vector3>();
        foreach (var c in new[] { new Vector3(-6.2f, CoreY, 6.2f), new Vector3(6.2f, CoreY, 6.2f), new Vector3(6.2f, CoreY, -6.2f), new Vector3(-6.2f, CoreY, -6.2f) })
            positions.Add(c);
        for (int g = 0; g < 4; g++)
        {
            positions.Add(Rot(new Vector3(20f, L1, 31f), g));
            positions.Add(Rot(new Vector3(-24f, L1, 31f), g));
        }
        for (int i = 0; i < positions.Count; i++)
        {
            Vector3 p = positions[i];
            var pad = Cyl(padsRoot, $"Turret Pad {i + 1:00}", p + Vector3.up * 0.15f, 1.7f, 0.3f, mDarkMetal);
            pad.layer = padLayer;
            var col = pad.AddComponent<MeshCollider>();
            col.sharedMesh = pad.GetComponent<MeshFilter>().sharedMesh;
            col.convex = true;
            Ring(dress, "Pad Ring", p + Vector3.up * 0.3f, 1.62f, 0.07f, nCyanSoft, 16, 0.6f);
            NoShadow(Cyl(dress, "Pad Core", p + Vector3.up * 0.32f, 0.6f, 0.02f, nAmber));
            for (int k = 0; k < 4; k++)
            {
                float a = (k * 90f + 45f) * Mathf.Deg2Rad;
                Box(dress, "Pad Clamp", p + new Vector3(Mathf.Cos(a) * 1.55f, 0.35f, Mathf.Sin(a) * 1.55f), new Vector3(0.45f, 0.4f, 0.45f), mBrass, false, false, new Vector3(0f, -k * 90f - 45f, 0f));
            }
        }
    }

    static void BuildRoutes()
    {
        string[] names = { "North", "East", "South", "West" };
        for (int g = 0; g < 4; g++)
        {
            var routeGo = new GameObject(names[g] + " Gate Route");
            routeGo.transform.SetParent(routesRoot, false);
            Vector3[] pts =
            {
                new Vector3(0f, 0.3f, 37.6f),
                new Vector3(-4f, 0.2f, 16f),
                new Vector3(-5f, 0.2f, 4.5f),
                new Vector3(-14f, 0.2f, 3.5f),
                new Vector3(-14f, L1 + 0.2f, 27.5f),
                new Vector3(-7f, L1 + 0.2f, 30f),
                new Vector3(0f, L1 + 0.2f, 28.5f),
                new Vector3(0f, CoreY + 0.2f, 9.5f),
            };
            var spawn = new GameObject(names[g] + " Gate Spawn").transform;
            spawn.SetParent(routeGo.transform, false);
            spawn.position = Rot(pts[0], g);
            var wps = new List<Transform>();
            for (int i = 1; i < pts.Length; i++)
            {
                var wp = new GameObject($"{names[g]} Route Point {i:00}").transform;
                wp.SetParent(routeGo.transform, false);
                wp.position = Rot(pts[i], g);
                wps.Add(wp);
            }
            var route = routeGo.AddComponent<EnemyRoute>();
            route.Configure(spawn, wps.ToArray(), null);
        }
    }

    // ================================================================== dressing

    static void BuildDressing()
    {
        // L0 cover crates & barriers (off the lanes)
        var crateMat = mPanel;
        for (int g = 0; g < 4; g++)
        {
            foreach (var p in new[] { new Vector3(12f, 0f, 22f), new Vector3(22f, 0f, 22f), new Vector3(-24f, 0f, 16f), new Vector3(9f, 0f, 30f), new Vector3(-10f, 0f, 30f) })
            {
                Vector3 c = Rot(p, g);
                float s = Random.Range(1.2f, 1.8f);
                Box(geo, "Cargo Crate", c + Vector3.up * s * 0.5f, new Vector3(s * 1.4f, s, s), crateMat, true, false, new Vector3(0f, Random.Range(0f, 90f), 0f));
                NoShadow(Box(dress, "Crate Stripe", c + Vector3.up * (s * 0.5f), new Vector3(s * 1.42f, 0.1f, s * 1.02f), (g + (int)p.x) % 2 == 0 ? nCyanSoft : nAmber, false));
            }
            // barrier blocks near the kill zone
            for (int k = 1; k <= 1; k += 2)
            {
                Vector3 c = Rot(new Vector3(k * 9f, 0.6f, 9f), g);
                Jersey(geo, "Jersey Barrier", c, Scale(g, new Vector3(3.5f, 1.2f, 0.7f)), mConcrete);
                NoShadow(Box(dress, "Barrier Hazard", c + Vector3.up * 0.3f, Scale(g, new Vector3(3.52f, 0.25f, 0.36f)), mHazard, false));
            }
        }
        // floor neon guides from the kill zone to ramp feet
        for (int g = 0; g < 4; g++)
        {
            NoShadow(Box(dress, "Floor Guide", Rot(new Vector3(-9.5f, 0.015f, 4f), g), Scale(g, new Vector3(9f, 0.02f, 0.12f)), nRedSoft, false));
        }
        BuildMarket();

        // Kenney space-station props, retinted to the neon palette
        for (int g = 0; g < 4; g++)
        {
            Prop("container-tall", Rot(new Vector3(-30f, L1, 38f), g), g * 90f + 180f, 2.2f, true);
            Prop("container-wide", Rot(new Vector3(-19f, L1, 38.2f), g), g * 90f + 180f, 2.2f, true);
            Prop("computer-wide", Rot(new Vector3(14f, L1, 38.6f), g), g * 90f + 180f, 2f, true);
            Prop("display-wall-wide", Rot(new Vector3(-12.5f, L1, 39.5f), g), g * 90f + 180f, 2.4f, false);
            Prop("container-tall", Rot(new Vector3(31f, 0f, 33f), g), g * 90f + 45f, 2.6f, true);
            Prop("container", Rot(new Vector3(33.5f, 0f, 27f), g), g * 90f + 10f, 2.6f, true);
            Prop("container-flat", Rot(new Vector3(27f, 0f, 34f), g), g * 90f + 80f, 2.6f, true);
            Prop("structure-barrier-high", Rot(new Vector3(-30f, 0f, 30f), g), g * 90f + 45f, 2.4f, true);
        }

        // concentric floor rings around the reactor stem
        for (int r = 0; r < 3; r++)
            Ring(dress, "Floor Ring", new Vector3(0f, 0.02f, 0f), 5f + r * 2.2f, 0.05f, r == 1 ? nMagenta : nCyanSoft, 0, r == 1 ? 0.4f : 0.8f);
    }

    static Material propMat;

    static void Prop(string model, Vector3 pos, float yaw, float scale, bool collider)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/Models/SpaceStationKit/" + model + ".fbx");
        if (prefab == null) return;
        if (propMat == null)
        {
            propMat = Mat("PropRetint", Shader.Find("NightOwl/Neon Retint"), m =>
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Kenney/Models/SpaceStationKit/Textures/colormap.png");
                if (tex != null) m.mainTexture = tex;
                m.SetColor("_Metal", new Color(0.2f, 0.21f, 0.25f));
                m.SetColor("_Accent", new Color(0.1f, 0.85f, 1f));
                m.SetColor("_Accent2", new Color(1f, 0.2f, 0.75f));
                m.SetFloat("_Glow", 2f);
            });
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, dress);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = propMat;
            r.sharedMaterials = mats;
        }
        if (collider)
        {
            var b = new Bounds(pos, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            var col = new GameObject(model + " Collider");
            col.transform.SetParent(geo, false);
            col.transform.position = b.center;
            var bc = col.AddComponent<BoxCollider>();
            bc.size = b.size;
        }
    }

    static void BuildCity()
    {
        var holos = new[] { holoCyan, holoMagenta, holoRed };
        var holo = Shader.Find("NightOwl/Hologram");
        Material Art(string name, string tex, Color tint) => Mat(name, holo, m =>
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
            if (t != null) m.SetTexture("_MainTex", t);
            m.SetColor("_Color", tint);
            m.SetFloat("_Intensity", 1.3f);
            m.SetFloat("_Scan", 140f);
            m.SetFloat("_Flicker", 0.25f);
        });
        var artBoards = new[]
        {
            Art("Board_KeyArt", NightOwlGameSetup.KeyArt, new Color(1f, 0.9f, 1f)),
            Art("Board_Mina", NightOwlGameSetup.PortraitDir + "comms_mina.png", new Color(1f, 0.7f, 1f)),
            Art("Board_Raven", NightOwlGameSetup.PortraitDir + "comms_raven.png", new Color(0.7f, 0.9f, 1f)),
        };
        int count = 0;
        for (int ring = 0; ring < 3; ring++)
        {
            float rMin = 58f + ring * 45f, rMax = rMin + 40f;
            int n = 22 + ring * 12;
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value * 0.6f) / n * Mathf.PI * 2f;
                float r = Random.Range(rMin, rMax);
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = Random.Range(45f, 110f) + ring * Random.Range(10f, 60f);
                float w = Random.Range(10f, 22f), d = Random.Range(10f, 22f);
                var tower = Box(city, "Tower", p + Vector3.up * (h * 0.5f - 5f), new Vector3(w, h, d), cityMat, false, false, new Vector3(0f, Random.Range(0f, 90f), 0f));
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Seed", Random.Range(0f, 100f));
                mpb.SetFloat("_Density", Random.Range(0.2f, 0.5f));
                tower.GetComponent<Renderer>().SetPropertyBlock(mpb);
                tower.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                // setback crown
                if (Random.value < 0.5f)
                {
                    var crown = Box(city, "Tower Crown", p + Vector3.up * (h - 5f + h * 0.08f), new Vector3(w * 0.6f, h * 0.16f, d * 0.6f), cityMat, false, false, tower.transform.eulerAngles);
                    crown.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                // antenna beacon
                NoShadow(Box(city, "Beacon", p + Vector3.up * (h - 4f), new Vector3(0.6f, 0.6f, 0.6f), nRed, false));
                // billboards facing the arena
                if (ring < 2 && Random.value < 0.55f)
                {
                    var bb = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(bb.GetComponent<Collider>());
                    bb.name = "Holo Billboard";
                    bb.transform.SetParent(city, false);
                    Vector3 toCenter = (-p).normalized;
                    bb.transform.position = p + toCenter * (Mathf.Max(w, d) * 0.55f + 0.5f) + Vector3.up * Random.Range(h * 0.35f, h * 0.8f);
                    bb.transform.rotation = Quaternion.LookRotation(-toCenter);
                    float bw = Random.Range(8f, 16f);
                    bb.transform.localScale = new Vector3(bw, bw * Random.Range(0.4f, 1.6f), 1f);
                    bb.GetComponent<Renderer>().sharedMaterial = Random.value < 0.55f ? artBoards[Random.Range(0, artBoards.Length)] : holos[Random.Range(0, holos.Length)];
                    bb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                count++;
            }
        }
        // hazy ground glow ring
        NoShadow(Cyl(city, "City Glow", new Vector3(0f, -6f, 0f), 260f, 0.2f, Neon("CityGlow", new Color(0.4f, 0.1f, 0.5f), 0.4f)));
        Debug.Log($"[NightOwl] City towers: {count}");
    }

    static void BuildLightShafts()
    {
        var shaft = Mat("LightShaft", Shader.Find("NightOwl/Hologram"), m =>
        {
            m.SetColor("_Color", new Color(0.35f, 0.5f, 0.7f));
            m.SetFloat("_Intensity", 0.05f);
            m.SetFloat("_Scan", 4f);
            m.SetFloat("_Flicker", 0f);
            m.SetFloat("_ScrollY", 0.02f);
        });
        var redShaft = Mat("LightShaftRed", Shader.Find("NightOwl/Hologram"), m =>
        {
            m.SetColor("_Color", new Color(1f, 0.1f, 0.06f));
            m.SetFloat("_Intensity", 0.07f);
            m.SetFloat("_Scan", 4f);
            m.SetFloat("_Flicker", 0.05f);
        });
        var root = Group(dress, "Light Shafts");
        for (int g = 0; g < 4; g++)
        {
            for (int k = -3; k <= 3; k += 2)
            {
                Vector3 top = Rot(new Vector3(k * 11f, 35f, 29f), g);
                var c = Cyl(root, "Ceiling Shaft", top + Vector3.down * 9f, 2.4f, 18f, shaft);
                c.transform.localScale = new Vector3(3.2f, 9f, 3.2f);
                NoShadow(c);
            }
            // red breach beams spilling from each gate
            var beam = Cyl(root, "Gate Beam", Rot(new Vector3(0f, 3.2f, Half - 6f), g), 1f, 1f, redShaft, false, new Vector3(90f, g * 90f, 0f));
            beam.transform.rotation = Quaternion.LookRotation(Rot(Vector3.back, g)) * Quaternion.Euler(90f, 0f, 0f);
            beam.transform.localScale = new Vector3(11f, 6f, 6f);
            NoShadow(beam);
        }
    }

    static void BuildLighting()
    {
        var moon = new GameObject("Moonlight").AddComponent<Light>();
        moon.transform.SetParent(lights, false);
        moon.type = LightType.Directional;
        moon.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        moon.color = new Color(0.45f, 0.55f, 1f);
        moon.intensity = 0.35f;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.8f;

        AddLight("Reactor Light", new Vector3(0f, CoreY + 4f, 0f), new Color(0.2f, 0.9f, 1f), 26f, 1.8f, LightShadows.None);
        AddLight("Reactor Under Light", new Vector3(0f, 4f, 0f), new Color(0.3f, 0.8f, 1f), 18f, 1.1f, LightShadows.None);
        for (int g = 0; g < 4; g++)
        {
            AddLight("Gate Red " + g, Rot(new Vector3(0f, 6f, Half - 4f), g), new Color(1f, 0.12f, 0.08f), 22f, 3f, LightShadows.None);
            AddLight("Gallery Magenta " + g, Rot(new Vector3(-24f, L1 + 4f, 32f), g), new Color(1f, 0.2f, 0.7f), 18f, 2f, LightShadows.None);
        }
        AddLight("Deck Amber", new Vector3(0f, DeckY + 4f, -33f), new Color(1f, 0.6f, 0.25f), 20f, 2f, LightShadows.None);

        var probeGo = new GameObject("Arena Reflection Probe");
        probeGo.transform.SetParent(lights, false);
        probeGo.transform.position = new Vector3(0f, 6f, 0f);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.size = new Vector3(84f, 40f, 84f);
        probe.center = new Vector3(0f, 10f, 0f);
        probe.boxProjection = true;
        probe.resolution = 256;
        probe.intensity = 1.2f;
        probe.farClipPlane = 400f;
    }

    static void AddLight(string name, Vector3 pos, Color c, float range, float intensity, LightShadows shadows)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(lights, false);
        l.transform.position = pos;
        l.type = LightType.Point;
        l.color = c;
        l.range = range;
        l.intensity = intensity;
        l.shadows = shadows;
    }

    static void StaticBatch(Transform root)
    {
        // decorative layers never cast shadows (big CPU/GPU saving with thousands of kit pieces)
        foreach (var r in dress.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        foreach (var r in city.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        foreach (var l in root.GetComponentsInChildren<Light>(true))
            if (l.type == LightType.Point && l.intensity < 2f && l.name != "Reactor Light") l.renderMode = LightRenderMode.ForceVertex;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.GetComponent<Light>() != null || t.GetComponent<ReflectionProbe>() != null) continue;
            if (t.name == "Steam Arc Core" || t.GetComponentInParent<NOJumpPad>() != null) continue;
            if (t.name.StartsWith("Blast Door") || (t.parent != null && t.parent.name.StartsWith("Blast Door"))) continue;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
        }
        foreach (var t in padsRoot.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
    }
}
