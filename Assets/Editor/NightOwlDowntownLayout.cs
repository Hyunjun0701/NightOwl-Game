using System.Collections.Generic;
using System.Linq;
using NightOwl;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Sector 7 Downtown: a 7x7-line street grid of real 4-lane roads (Quaternius Downtown City MegaKit)
// with 48 m city blocks — modular brick / metal buildings with lit interiors, storefronts and neon,
// open plazas for horde fights, the Night Owl HQ square, and a tall perimeter wall of towers.
public static partial class NightOwlArenaBuilder
{
    public const string DowntownScenePath = "Assets/Scenes/NightOwl_Downtown.unity";
    const float DtPitch = 66.67f;          // 24.67 m intersection + 7 x 6 m street tiles
    const int DtLineMax = 3;               // grid lines at -3..3 * pitch (±200 m)
    const float DtIsectHalf = 12.335f;
    const float DtBlockHalf = 24.3f;       // buildable half-size inside the sidewalks
    const float DtRoad = -0.15f;           // asphalt height; sidewalks / blocks top out at 0
    static Transform dtRoot, dtStreets;
    static System.Random dtRng;
    static Material dtPave, dtGlass, dtDecal;
    static float DtR() => (float)dtRng.NextDouble();

    // ------------------------------------------------------------------ materials

    static Texture2D DtTex(string f, bool normal = false, bool linear = false)
    {
        string p = $"{DtRoot}/Textures/{f}.png";
        if (!System.IO.File.Exists(p)) return null;
        if (normal) return LoadNormal(p);
        if (linear) return LoadLinear(p);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    static Material DtMaterial(Material src, int variant)
    {
        if (src == null) return null;
        string n = src.name;
        // only a handful of looks exist per material family: fold the variant so the cache stays small
        int fold = n.StartsWith("MI_FakeInterior") ? 6 : n.StartsWith("MI_RedBrick_Pale") || n.StartsWith("MI_Trim_MetalConcrete") || n.StartsWith("MI_Trim_Green") ? 2
                 : n.StartsWith("MI_RedBrick") || (n.StartsWith("MI_Trim") && !n.StartsWith("MI_Trim_Dark")) ? 3 : 1;
        variant = ((variant % fold) + fold) % fold;
        string key = n + "#" + variant;
        if (dtMats.TryGetValue(key, out var m)) return m;
        var pbr = Shader.Find("NightOwl/Kit PBR");
        string safe = key.Replace("#", "_v");
        Material K(string tex, Color tint, Texture emis = null, Color emisCol = default) => Mat("DT_" + safe, pbr, x =>
        {
            x.SetTexture("_MainTex", DtTex(tex + "_BaseColor") ?? DtTex(tex));
            x.SetTexture("_BumpMap", DtTex(tex + "_Normal", normal: true) ?? DtTex("T_Concrete_Normal", normal: true));
            x.SetTexture("_ORM", DtTex(tex + "_ORM", linear: true) ?? DtTex("T_Concrete_ORM", linear: true));
            x.SetTexture("_EmissionMap", emis != null ? emis : Texture2D.blackTexture);
            x.SetColor("_EmissionColor", emisCol);
            x.SetColor("_Color", tint);
            x.SetFloat("_Smoothness", 1f);
        });
        Color[] brick = { new Color(0.78f, 0.72f, 0.7f), new Color(0.6f, 0.55f, 0.56f), new Color(0.85f, 0.66f, 0.58f) };
        Color[] interior = { new Color(1f, 0.72f, 0.45f) * 1.3f, new Color(0.55f, 0.8f, 1f) * 1.1f, new Color(1f, 0.45f, 0.8f), new Color(0.15f, 0.12f, 0.1f), new Color(1f, 0.85f, 0.6f) * 0.9f, new Color(0.08f, 0.08f, 0.1f) };
        if (n.StartsWith("MI_RedBrick_Pale")) m = K("T_RedBrick", new Color(1.15f, 1.02f, 0.92f) * (variant % 2 == 0 ? 1f : 0.8f));
        else if (n.StartsWith("MI_RedBrick")) m = K("T_RedBrick", brick[variant % brick.Length]);
        else if (n.StartsWith("MI_Trim_MetalConcrete")) m = K("T_MetalConcrete", variant % 2 == 0 ? new Color(0.8f, 0.8f, 0.82f) : new Color(0.55f, 0.58f, 0.62f));
        else if (n.StartsWith("MI_Trim_Dark")) m = K("T_Trim", new Color(0.3f, 0.3f, 0.33f));
        else if (n.StartsWith("MI_Trim_Green")) m = K("T_Trim", variant % 2 == 0 ? new Color(0.35f, 0.55f, 0.45f) : new Color(0.55f, 0.28f, 0.3f));
        else if (n.StartsWith("MI_Trim")) m = K("T_Trim", variant % 3 == 2 ? new Color(0.6f, 0.62f, 0.66f) : new Color(0.9f, 0.86f, 0.78f));
        else if (n.StartsWith("MI_Concrete")) m = K("T_Concrete", Color.white * 0.8f);
        else if (n.StartsWith("MI_Asphalt")) m = Mat("DT_Asphalt", pbr, x =>
        {
            x.SetTexture("_MainTex", DtTex("T_Concrete_Asphalt_BaseColor"));
            x.SetTexture("_BumpMap", DtTex("T_Concrete_Normal", normal: true));
            x.SetTexture("_ORM", DtTex("T_Concrete_ORM", linear: true));
            x.SetTexture("_EmissionMap", Texture2D.blackTexture);
            x.SetColor("_EmissionColor", Color.black);
            x.SetColor("_Color", new Color(0.62f, 0.62f, 0.66f));
            x.SetFloat("_Smoothness", 1.35f);   // wet night asphalt
        });
        else if (n.StartsWith("MI_Roof_Slate")) m = K("T_RoofSlate", new Color(0.7f, 0.72f, 0.78f));
        else if (n.StartsWith("MI_Ornaments")) m = K("T_Ornaments", Color.white * 0.85f);
        else if (n.StartsWith("MI_Dirt")) m = K("T_Dirt", Color.white * 0.7f);
        else if (n.StartsWith("MI_FakeInterior"))
        {
            // lit rooms behind the windows: warm / cool / neon-pink / dark / warm-dim / off
            int v = variant % interior.Length;
            var tex = v == 3 || v == 5 ? DtTex("T_dark_interior") : v == 1 ? DtTex("T_lit_interior_2") : DtTex("T_lit_interior_1");
            m = Mat("DT_Interior_" + v, pbr, x =>
            {
                x.SetTexture("_MainTex", tex);
                x.SetTexture("_BumpMap", null);
                x.SetTexture("_ORM", null);
                x.SetTexture("_EmissionMap", tex);
                x.SetColor("_EmissionColor", interior[v]);
                x.SetColor("_Color", new Color(0.25f, 0.25f, 0.25f));
            });
        }
        else if (n.StartsWith("MI_Glass")) m = dtGlass;
        else if (n.StartsWith("MI_StreetDecals")) m = dtDecal;
        else if (n.StartsWith("MI_Interior")) m = Lit("DT_InteriorDark", new Color(0.06f, 0.055f, 0.05f), 0f, 0.2f);
        else m = src;
        dtMats[key] = m;
        return m;
    }

    static void DtBaseMaterials()
    {
        dtGlass = Mat("DT_Glass", "Standard", x =>
        {
            x.color = new Color(0.05f, 0.07f, 0.09f, 0.28f);
            x.SetFloat("_Mode", 3f);
            x.SetOverrideTag("RenderType", "Transparent");
            x.SetInt("_SrcBlend", (int)BlendMode.One);
            x.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            x.SetInt("_ZWrite", 0);
            x.DisableKeyword("_ALPHATEST_ON");
            x.DisableKeyword("_ALPHABLEND_ON");
            x.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            x.SetFloat("_Glossiness", 0.96f);
            x.SetFloat("_Metallic", 0.2f);
            x.renderQueue = 3000;
        });
        dtDecal = Mat("DT_StreetDecals", "Standard", x =>
        {
            x.mainTexture = DtTex("T_Street_Decals");
            x.color = new Color(0.8f, 0.8f, 0.78f);
            x.SetFloat("_Mode", 1f);
            x.SetOverrideTag("RenderType", "TransparentCutout");
            x.EnableKeyword("_ALPHATEST_ON");
            x.SetFloat("_Cutoff", 0.4f);
            x.SetFloat("_Glossiness", 0.5f);
            x.renderQueue = 2450;
        });
        dtPave = Tri("DT_BlockPave", Shader.Find("NightOwl/Triplanar PBR"), new[] { "PavingStones130", "Concrete" }, new Color(0.42f, 0.4f, 0.4f), 1.4f, 0.25f, 0f, 0.75f, Color.black, 4f, 0.001f);
    }

    // one kit piece: facade modules face +Z with their back at z = -0.2; yaw turns +Z to the outward normal
    static GameObject Dt(string name, Transform parent, Vector3 pos, float yaw, int variant = 0)
    {
        var model = DtModel(name);
        if (model == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = DtMaterial(mats[i], variant);
            r.sharedMaterials = mats;
        }
        return go;
    }

    static float Yaw(Vector3 n) => Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;

    // ------------------------------------------------------------------ scene

    public static void BuildDowntownScene()
    {
        NightOwlGameSetup.SetupConfig();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        floorLayer = LayerMask.NameToLayer("Floor");
        padLayer = LayerMask.NameToLayer("TurretPlace");
        coreLayer = LayerMask.NameToLayer("MainCenter");
        Random.InitState(1107);
        dtRng = new System.Random(20260929);
        kitCache.Clear(); kitMats.Clear(); usedSets.Clear(); dtCache.Clear(); dtMats.Clear(); dtBuildingCache.Clear();
        AssetDatabase.DeleteAsset(DtGenDir);

        var rootGo = new GameObject("NightOwl City");
        Transform root = rootGo.transform;
        geo = Group(root, "City Geometry");
        dress = Group(root, "City Dressing");
        city = Group(root, "Far Skyline");
        markers = Group(null, "Gameplay Markers");
        routesRoot = Group(null, "Enemy Gate Routes");
        padsRoot = Group(null, "Turret Placement Pads");
        lights = Group(root, "Lighting");
        districts = Group(geo, "Outer Districts");     // survival megacity rules (NOArena.IsMegacity)
        dtRoot = Group(geo, "Downtown");
        dtStreets = Group(dtRoot, "Streets");

        CreateMaterials();
        EnsureSignFonts();
        DistrictMaterials();
        DtBaseMaterials();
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
        cityArtKey = Art("Board_KeyArt", NightOwlGameSetup.KeyArt, new Color(1f, 0.9f, 1f));
        cityArtMina = Art("Board_Mina", NightOwlGameSetup.PortraitDir + "comms_mina.png", new Color(1f, 0.7f, 1f));
        cityArtRaven = Art("Board_Raven", NightOwlGameSetup.PortraitDir + "comms_raven.png", new Color(0.7f, 0.9f, 1f));
        footprints.Clear(); openings.Clear(); cacheSpots.Clear(); shrineSpots.Clear();

        // ground: asphalt level everywhere (roads), blocks raise to sidewalk level
        Box(geo, "Street Ground", new Vector3(0f, DtRoad - 0.5f, 0f), new Vector3(OuterHalf * 2f + 40f, 1f, OuterHalf * 2f + 40f), mDarkMetal, true, true);
        DtStreetGrid();
        Vector3 hq = DtBlocks();
        DtPerimeter();
        DtStreetDressing();
        DtStreetChaos();
        DistrictMarkers();
        Physics.SyncTransforms();
        CityDetail();
        DtMerge(dtRoot, 48f);
        CityFarSkyline();
        CityLighting();
        DtPoses(hq);

        var marker = new GameObject("Player Start Marker");
        marker.transform.SetParent(markers, false);
        marker.transform.position = hq + new Vector3(0f, 0.1f, -6f);
        var shop = new GameObject("Shop Console Marker");
        shop.transform.SetParent(markers, false);
        shop.transform.position = hq + new Vector3(-6f, 0f, 4f);
        var gameRoot = new GameObject("NightOwl Game");
        gameRoot.AddComponent<NOGame>();

        RenderSettings.skybox = Mat("Sky_Night", "NightOwl/Night Sky", m => { });
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.1f, 0.07f, 0.095f);
        RenderSettings.fogDensity = 0.0045f;
        RenderSettings.ambientMode = AmbientMode.Trilight;

        StaticBatch(root);
        CityRenderTuning(root);
        EditorSceneManager.SaveScene(scene, DowntownScenePath);
        StaticOcclusionCulling.smallestOccluder = 4f;
        StaticOcclusionCulling.smallestHole = 0.3f;
        StaticOcclusionCulling.backfaceThreshold = 100f;
        Debug.Log("[NightOwl] Occlusion bake: " + StaticOcclusionCulling.Compute());
        EditorSceneManager.SaveScene(scene, DowntownScenePath);
        Debug.Log("[NightOwl] Downtown built: " + DowntownScenePath);
    }

    // ------------------------------------------------------------------ streets

    static void DtStreetGrid()
    {
        int tiles = 0;
        for (int a = -DtLineMax; a <= DtLineMax; a++)
        {
            float line = a * DtPitch;
            for (int i = -DtLineMax; i <= DtLineMax; i++)
            {
                Dt("Street_4WayIntersection", dtStreets, new Vector3(i * DtPitch, 0f, line), 0f);
                if (i == DtLineMax) continue;
                for (int k = 0; k < 7; k++)
                {
                    float s = i * DtPitch + DtIsectHalf + 3f + 6f * k;
                    Dt("Street_4Lane", dtStreets, new Vector3(s, 0f, line), 0f);           // along x
                    Dt("Street_4Lane", dtStreets, new Vector3(line, 0f, s), 90f);          // along z
                    tiles += 2;
                    // lane arrows / markings for variety near intersections
                    if (k == 0 && (a + i) % 2 == 0) Dt("Decal_Crosswalk_Wide", dtStreets, new Vector3(s - 1f, 0.005f, line), 0f);
                }
            }
        }
        // dead ends at the perimeter: the grid's outer arms stop at a barrier line
        Debug.Log($"[NightOwl] Downtown street tiles: {tiles}");
    }

    // ------------------------------------------------------------------ blocks

    enum BlockKind { Buildings, Plaza, Park, HQ }

    static Vector3 DtBlocks()
    {
        Vector3 hq = Vector3.zero;
        var kinds = new Dictionary<(int, int), BlockKind>();
        // HQ square next to the centre; a ring of open plazas spread across the grid for horde fights
        kinds[(-1, -1)] = BlockKind.HQ;
        foreach (var p in new[] { (1, 1), (-3, 2), (2, -3) }) kinds[p] = BlockKind.Plaza;
        foreach (var p in new[] { (-2, 0), (1, -1) }) kinds[p] = BlockKind.Park;
        int buildings = 0;
        for (int i = -DtLineMax; i < DtLineMax; i++)
            for (int j = -DtLineMax; j < DtLineMax; j++)
            {
                Vector3 c = new Vector3((i + 0.5f) * DtPitch, 0f, (j + 0.5f) * DtPitch);
                var kind = kinds.TryGetValue((i, j), out var k) ? k : BlockKind.Buildings;
                var block = Group(dtRoot, $"Block {i},{j} {kind}");
                // sidewalk-level pad (walkable) — the street tiles carry the curb visuals
                Box(block, "Block Pad", c + Vector3.up * -0.075f, new Vector3(DtPitch - 12f, 0.15f, DtPitch - 12f), dtPave, true, true);
                float dist = c.magnitude;
                switch (kind)
                {
                    case BlockKind.HQ: hq = c; DtPlaza(block, c, true); break;
                    case BlockKind.Plaza: DtPlaza(block, c, false); break;
                    case BlockKind.Park: DtPark(block, c); break;
                    default: buildings += DtBuildingBlock(block, c, dist); break;
                }
            }
        Debug.Log($"[NightOwl] Downtown buildings: {buildings}");
        return hq;
    }

    // four lot layouts; every lot keeps >= 6 m alleys so the horde (and the player) can flow through
    static int DtBuildingBlock(Transform block, Vector3 c, float dist)
    {
        int n = 0;
        float H = DtBlockHalf;
        int pattern = dtRng.Next(4);
        var lots = new List<(Vector3 centre, float w, float d)>();
        switch (pattern)
        {
            case 0: // 2x2 towers with 4 m service alleys
                foreach (var sx in new[] { -1f, 1f })
                    foreach (var sz in new[] { -1f, 1f })
                        lots.Add((c + new Vector3(sx * 13.2f, 0f, sz * 13.2f), 22f, 22f));
                break;
            case 1: // slab + two towers
                lots.Add((c + new Vector3(0f, 0f, 13.2f), 48f, 22f));
                lots.Add((c + new Vector3(-13.2f, 0f, -13.2f), 22f, 22f));
                lots.Add((c + new Vector3(13.2f, 0f, -13.2f), 22f, 22f));
                break;
            case 2: // two slabs
                lots.Add((c + new Vector3(0f, 0f, 13.2f), 48f, 22f));
                lots.Add((c + new Vector3(0f, 0f, -13.2f), 48f, 22f));
                break;
            default: // mega tower + two towers
                lots.Add((c + new Vector3(-11.2f, 0f, 11.2f), 26f, 26f));
                lots.Add((c + new Vector3(13.2f, 0f, 13.2f), 22f, 22f));
                lots.Add((c + new Vector3(0f, 0f, -13.2f), 48f, 22f));
                break;
        }
        foreach (var (lc, w, d) in lots)
        {
            // kit podium is 3 or 4 storeys (few archetypes -> shared meshes); the tower above makes the skyline
            int podium = 3 + dtRng.Next(2);
            float centre = 1f - Mathf.Clamp01(dist / 240f);
            int tower = Mathf.RoundToInt(Mathf.Lerp(8f, 34f, centre) + dtRng.Next(-4, 14));
            if (w >= 48f) tower = Mathf.RoundToInt(tower * 0.6f);
            if (dtRng.NextDouble() < 0.12) tower = 0;   // the odd low building keeps the skyline ragged
            DtBuilding(block, lc, w, d, podium, dtRng.Next(4), dtRng.Next(1000), tower);
            n++;
        }
        return n;
    }

    static readonly string[] BrickUpper = { "Brick_Window_Trim", "Brick_Window_Trim_Single", "Brick_Plain_3", "Brick_Window_Square_Single", "Brick_Window_Trim" };
    static readonly string[] MetalUpper = { "Metal_FullWindow", "Metal_Window_Half", "Metal_FullWindow", "Metal_Plain_3" };
    static readonly string[] PaleUpper4 = { "Brick_Inset_Window", "Brick_Inset_Window_Curved", "Brick_RedWhite_DoubleWindow", "Brick_Window_CurvedDouble", "Brick_Inset_Window_Curved_Small" };

    // Buildings are assembled from kit modules once per archetype (size, floors, style, variant), baked into
    // a single multi-material mesh asset and instanced: one renderer per building, identical buildings share
    // the mesh (the raw modules would be ~80k renderers / GBs of duplicated vertices).
    const string DtGenDir = "Assets/Art/Generated/Downtown";
    static readonly Dictionary<string, (Mesh mesh, Material[] mats)> dtBuildingCache = new Dictionary<string, (Mesh, Material[])>();

    static void DtBuilding(Transform parent, Vector3 c, float w, float d, int floors, int style, int seed, int towerFloors = 0)
    {
        var root = Group(parent, $"Building {style}");
        float H = floors * 3f;
        if (towerFloors > 0) DtTower(root, c, w, d, H, towerFloors, seed);
        var col = new GameObject("Building Collider");
        col.transform.SetParent(root, false);
        col.transform.position = c + Vector3.up * (H * 0.5f);
        col.AddComponent<BoxCollider>().size = new Vector3(w, H, d);
        col.layer = floorLayer;
        col.tag = "Floor";
        footprints.Add(Rect.MinMaxRect(c.x - w * 0.5f, c.z - d * 0.5f, c.x + w * 0.5f, c.z + d * 0.5f));

        int sv = 0;
        var (mesh, mats) = DtBuildingMesh(w, d, floors, style, sv);
        var body = new GameObject("Building Body");
        body.transform.SetParent(root, false);
        body.transform.position = c;
        // square footprints can face any way; long slabs flip end-for-end — cheap variety on shared meshes
        body.transform.rotation = Quaternion.Euler(0f, Mathf.Approximately(w, d) ? (seed % 4) * 90f : (seed % 2) * 180f, 0f);
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        body.AddComponent<MeshRenderer>().sharedMaterials = mats;
        DtBuildingExtras(root, c, w, d, floors, seed);
    }

    static (Mesh, Material[]) DtBuildingMesh(float w, float d, int floors, int style, int sv)
    {
        string key = $"B_{w:0}x{d:0}_f{floors}_s{style}_v{sv}";
        if (dtBuildingCache.TryGetValue(key, out var hit)) return hit;
        var tmp = new GameObject("tmp " + key);
        DtBuildingPieces(tmp.transform, w, d, floors, style, sv * 7 + style);
        var byMat = new Dictionary<Material, List<CombineInstance>>();
        foreach (var mf in tmp.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || mf.sharedMesh == null) continue;
            var ms = r.sharedMaterials;
            for (int k = 0; k < mf.sharedMesh.subMeshCount && k < ms.Length; k++)
            {
                if (ms[k] == null) continue;
                if (!byMat.TryGetValue(ms[k], out var list)) byMat[ms[k]] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = k, transform = mf.transform.localToWorldMatrix });
            }
        }
        var parts = new List<CombineInstance>();
        var mats = new List<Material>();
        foreach (var kv in byMat)
        {
            var sub = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            sub.CombineMeshes(kv.Value.ToArray(), true, true);
            parts.Add(new CombineInstance { mesh = sub, transform = Matrix4x4.identity });
            mats.Add(kv.Key);
        }
        var mesh = new Mesh { name = key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.CombineMeshes(parts.ToArray(), false, false);
        mesh.RecalculateBounds();
        // lightmap UVs / vertex colours are unused at runtime: drop them, then quantise the rest
        mesh.uv2 = null; mesh.uv3 = null; mesh.uv4 = null; mesh.colors = null;
        MeshUtility.Optimize(mesh);
        MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
        foreach (var part in parts) Object.DestroyImmediate(part.mesh);
        Object.DestroyImmediate(tmp);
        if (!AssetDatabase.IsValidFolder("Assets/Art/Generated")) AssetDatabase.CreateFolder("Assets/Art", "Generated");
        if (!AssetDatabase.IsValidFolder(DtGenDir)) AssetDatabase.CreateFolder("Assets/Art/Generated", "Downtown");
        string path = $"{DtGenDir}/{key}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        var result = (mesh, mats.ToArray());
        dtBuildingCache[key] = result;
        return result;
    }

    // kit modules only, relative to the building centre at the origin
    static void DtBuildingPieces(Transform root, float w, float d, int floors, int style, int v)
    {
        float H = floors * 3f;
        var sides = new[]
        {
            (new Vector3(-w * 0.5f, 0f, d * 0.5f), Vector3.right, Vector3.forward, w),
            (new Vector3(w * 0.5f, 0f, d * 0.5f), Vector3.back, Vector3.right, d),
            (new Vector3(w * 0.5f, 0f, -d * 0.5f), Vector3.left, Vector3.back, w),
            (new Vector3(-w * 0.5f, 0f, -d * 0.5f), Vector3.forward, Vector3.left, d),
        };
        bool metal = style == 1 || style == 3;
        foreach (var (start, along, n, len) in sides)
        {
            float yaw = Yaw(n);
            int slots = Mathf.RoundToInt(len / 2f);
            for (int s = 0; s < slots; s++)
            {
                Vector3 p = start + along * (s * 2f + 1f);
                string gf = metal
                    ? (s % 5 == 2 ? "DoorFrame_Metal_Single" : s % 5 == 4 ? "Metal_FirstFloor_Wall" : "Metal_FirstFloor_Window")
                    : (s % 5 == 2 ? "DoorFrame_Trim" : s % 7 == 6 ? "Trim_FirstFloor_Wall" : "Trim_FirstFloor_Window_001");
                Dt(gf, root, p, yaw, v + s);
            }
            for (int f = 1; f < floors; f++)
            {
                float y = f * 3f;
                bool top = f == floors - 1;
                if (style == 2)
                {
                    int s = 0;
                    while (s < slots)
                    {
                        if (s + 1 < slots) { Dt(PaleUpper4[(f + s / 2 + v) % PaleUpper4.Length], root, start + along * (s * 2f + 2f) + Vector3.up * y, yaw, v + f + s); s += 2; }
                        else { Dt(top ? "Brick_TopTrim" : "Brick_HalfTrim", root, start + along * (s * 2f + 1f) + Vector3.up * y, yaw, v); s++; }
                    }
                }
                else
                {
                    for (int s = 0; s < slots; s++)
                    {
                        Vector3 p = start + along * (s * 2f + 1f) + Vector3.up * y;
                        string piece = metal
                            ? (s == 0 || s == slots - 1 ? "Metal_Plain_3" : MetalUpper[(s + f * 3 + v) % MetalUpper.Length])
                            : (s == 0 || s == slots - 1 ? (top ? "Brick_TopTrim" : "Brick_Plain_3") : top && s % 3 == 1 ? "Brick_TopTrim" : BrickUpper[(s + f + v) % BrickUpper.Length]);
                        Dt(piece, root, p, yaw, v + s + f);
                    }
                }
            }
            string cornice = metal ? "Cornice_Metal_Center" : style == 2 ? "Cornice_Trim_Center" : "Cornice_Brick_Center";
            for (int s = 0; s < slots; s++) Dt(cornice, root, start + along * (s * 2f + 1f) + Vector3.up * H, yaw, v);
            string colPiece = metal ? "Metal_Column_Center" : style == 2 ? "Trim_Column_Center" : "Brick_Column_TrimBricks";
            for (int f = 0; f < floors; f++) Dt(f == 0 && style != 0 ? colPiece.Replace("Center", "Bottom") : colPiece, root, start + Vector3.up * f * 3f, yaw, v);
        }
        for (float x = -w * 0.5f + 2f; x < w * 0.5f; x += 4f)
            for (float z = -d * 0.5f + 2f; z < d * 0.5f; z += 4f)
                Dt("Roof_4x4", root, new Vector3(Mathf.Min(x, w * 0.5f - 2f), H, Mathf.Min(z, d * 0.5f - 2f)), 0f);
    }

    // per-instance dressing: storefront neon, blade signs, billboards, rooftop clutter
    static void DtBuildingExtras(Transform root, Vector3 c, float w, float d, int floors, int seed)
    {
        float H = floors * 3f;
        var sides = new[]
        {
            (new Vector3(c.x - w * 0.5f, 0f, c.z + d * 0.5f), Vector3.right, Vector3.forward, w),
            (new Vector3(c.x + w * 0.5f, 0f, c.z + d * 0.5f), Vector3.back, Vector3.right, d),
            (new Vector3(c.x + w * 0.5f, 0f, c.z - d * 0.5f), Vector3.left, Vector3.back, w),
            (new Vector3(c.x - w * 0.5f, 0f, c.z - d * 0.5f), Vector3.forward, Vector3.left, d),
        };
        int sideIdx = 0;
        foreach (var (start, along, n, len) in sides)
        {
            Color nc = NeonPalette[(seed + sideIdx) % NeonPalette.Length];
            var strip = Neon("SignNeonStrip" + ((seed + sideIdx) % NeonPalette.Length), nc, 3f);
            NoShadow(Box(root, "Storefront Neon", start + along * len * 0.5f + n * 0.14f + Vector3.up * 3.05f, Scale3(along, len - 1f, 0.08f, 0.06f, n), strip, false));
            int signs = Mathf.Clamp(Mathf.FloorToInt(len / 12f), 1, 3);
            for (int k = 0; k < signs; k++)
            {
                if (DtR() < 0.35f) continue;
                int wIdx = (seed * 7 + sideIdx * 5 + k * 3) % BladeWords.Length;
                Vector3 fp = start + along * (len * (k + 0.5f) / signs);
                BladeSign(root, fp + n * 1.3f + Vector3.up * (4.2f + DtR() * 1.8f), along, BladeWords[wIdx], NeonPalette[(wIdx + sideIdx) % NeonPalette.Length]);
            }
            if (false)
            {
                var bb = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(bb.GetComponent<Collider>());
                bb.name = "Tower Billboard";
                bb.transform.SetParent(root, false);
                float bw = Mathf.Min(len * 0.55f, 14f);
                bb.transform.position = start + along * len * 0.5f + n * 0.45f + Vector3.up * (H * 0.62f);
                bb.transform.rotation = Quaternion.LookRotation(-n);
                bb.transform.localScale = new Vector3(bw, bw * 0.56f, 1f);
                int pick = (seed + sideIdx) % 5;
                bb.GetComponent<Renderer>().sharedMaterial = AdMat();
                NoShadow(bb);
            }
            sideIdx++;
        }
        int acs = 1 + dtRng.Next(4);
        for (int k = 0; k < acs; k++)
            Dt("Prop_ACUnit", root, c + new Vector3((DtR() - 0.5f) * (w - 4f), H, (DtR() - 0.5f) * (d - 4f)), dtRng.Next(4) * 90f);
        if (DtR() < 0.5f)
        {
            Vector3 tp = c + new Vector3((DtR() - 0.5f) * (w - 6f), H, (DtR() - 0.5f) * (d - 6f));
            Cyl(root, "Water Tank", tp + Vector3.up * 3.2f, 1.4f, 2.6f, sleeper);
            for (int k = 0; k < 4; k++) Box(root, "Tank Leg", tp + new Vector3((k % 2 - 0.5f) * 1.8f, 1f, (k / 2 - 0.5f) * 1.8f), new Vector3(0.15f, 2f, 0.15f), mDarkMetal, false);
        }
        NoShadow(Box(root, "Roof Beacon", c + Vector3.up * (H + 2.4f), Vector3.one * 0.35f, nRed, false));
        Box(root, "Roof Mast", c + Vector3.up * (H + 1.1f), new Vector3(0.1f, 2.2f, 0.1f), mDarkMetal, false);
    }

    // Fold every static kit renderer under root into one mesh per (cell, material, shadow mode).
    // Text, lights, holograms and blinking beacons stay separate; colliders stay on the originals.
    static void DtMerge(Transform root, float cell)
    {
        var groups = new Dictionary<(int, int, Material, bool), List<CombineInstance>>();
        int before = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || mf.sharedMesh == null) continue;
            if (mf.GetComponent<TMP_Text>() != null || mf.GetComponentInParent<Light>() != null) continue;
            string nm = mf.name;
            if (nm.Contains("Holo") || nm.Contains("Billboard") || nm.Contains("Beacon") || nm.Contains("Seg") || nm == "Building Body") continue;
            var mats = r.sharedMaterials;
            Vector3 c = r.bounds.center;
            bool shadows = r.shadowCastingMode != ShadowCastingMode.Off;
            before++;
            for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
            {
                if (mats[s] == null) continue;
                var key = (Mathf.FloorToInt(c.x / cell), Mathf.FloorToInt(c.z / cell), mats[s], shadows);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = mf.transform.localToWorldMatrix });
            }
            Object.DestroyImmediate(r);
            Object.DestroyImmediate(mf);
        }
        var merged = Group(root, "Merged");
        int count = 0;
        foreach (var kv in groups)
        {
            // split huge groups so no mesh exceeds ~1M indices
            var all = kv.Value;
            for (int start = 0; start < all.Count; start += 4000)
            {
                var part = all.GetRange(start, Mathf.Min(4000, all.Count - start));
                var mesh = new Mesh { name = $"DT_{kv.Key.Item1}_{kv.Key.Item2}_{kv.Key.Item3.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(part.ToArray(), true, true);
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name);
                go.transform.SetParent(merged, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key.Item3;
                mr.shadowCastingMode = kv.Key.Item4 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                count++;
            }
        }
        // drop now-empty helper objects (keep colliders / text / lights)
        var ts = root.GetComponentsInChildren<Transform>(true);
        for (int i = ts.Length - 1; i >= 0; i--)
        {
            var t = ts[i];
            if (t == null || t == root || t == merged) continue;
            if (t.childCount == 0 && t.GetComponents<Component>().Length == 1) Object.DestroyImmediate(t.gameObject);
        }
        Debug.Log($"[NightOwl] Downtown merge: {before} renderers -> {count}");
    }

    static Vector3 Scale3(Vector3 along, float len, float h, float depth, Vector3 n)
        => new Vector3(Mathf.Abs(along.x) * len + Mathf.Abs(n.x) * depth, h, Mathf.Abs(along.z) * len + Mathf.Abs(n.z) * depth);

    // open square: kiosks, planters, cover and a hologram monument; the HQ variant hosts the shop
    static void DtPlaza(Transform block, Vector3 c, bool hq)
    {
        var holoMat = hq ? holoMagenta : holoCyan;
        NoShadow(Cyl(block, "Monument Base", c + Vector3.up * 0.4f, 3.2f, 0.8f, mDarkMetal, true));
        Ring(block, "Monument Ring", c + Vector3.up * 0.85f, 3.3f, 0.08f, hq ? nMagenta : nCyanSoft, 0, 0.7f);
        NoShadow(Cyl(block, "Monument Holo", c + Vector3.up * 4.8f, 1.6f, 8f, holoMat));
        foreach (var s in new[] { new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
        {
            Vector3 p = c + s * 13f;
            Dt("Prop_Planter_Single", block, p, 0f);
            Box(block, "Planter Collider", p + Vector3.up * 0.3f, new Vector3(2f, 0.6f, 2f), mConcrete, true).GetComponent<Renderer>().enabled = false;
            Lamp(block, c + s * 19f, -s.normalized);
            // low cover lines for the fights
            Jersey(block, "Jersey Barrier", c + new Vector3(s.x * 8f, 0.55f, s.z * 17f), new Vector3(4.5f, 1.1f, 1f), mConcrete);
            NoShadow(Box(block, "Barrier Stripe", c + new Vector3(s.x * 8f, 0.85f, s.z * 17f), new Vector3(4.52f, 0.2f, 0.46f), mHazard, false));
        }
        for (int k = 0; k < 3; k++)
            Stall(block, c + new Vector3(-20f + k * 7f, 0f, 21f), 180f, k + (hq ? 3 : 0));
        Vending(block, c + new Vector3(21f, 0f, -8f), -90f, 1);
        Vending(block, c + new Vector3(21f, 0f, -5f), -90f, 2);
        if (hq)
        {
            // Night Owl HQ kiosk: the shop console lives here
            var kiosk = Group(block, "HQ Kiosk");
            Vector3 kp = c + new Vector3(-6f, 0f, 4f);
            Box(kiosk, "Kiosk Body", kp + Vector3.up * 1.4f, new Vector3(5f, 2.8f, 3f), mDarkMetal, true);
            NoShadow(Box(kiosk, "Kiosk Neon", kp + new Vector3(0f, 2.85f, -1.52f), new Vector3(5f, 0.1f, 0.05f), Neon("SignNeonHQ", NOMaterials.Magenta, 4f), false));
            SignText(kiosk, "NIGHT OWL  //  夜梟", kp + new Vector3(0f, 3.4f, -1.55f), Quaternion.identity, 14f, new Color(1f, 0.35f, 0.8f), enFont);
        }
        else
        {
            cacheSpots.Add(c + new Vector3(15f, 0.1f, -15f));
            shrineSpots.Add(c + new Vector3(0f, 0.1f, -9f));
        }
    }

    // pocket park / parking lot: trees-in-planters, parked wrecks, a food stall
    static void DtPark(Transform block, Vector3 c)
    {
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.PI / 3f + 0.3f;
            Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 14f;
            Dt("Sidewalk_Planter", block, p, k * 60f);
        }
        for (int k = 0; k < 4; k++)
            Hovercar(block, c + new Vector3(-15f + k * 10f, 0f, (k % 2 == 0 ? 1 : -1) * 6f), k * 37f, k);
        Stall(block, c + new Vector3(0f, 0f, 20f), 180f, 5);
        Lamp(block, c + new Vector3(-20f, 0f, 0f), Vector3.right);
        Lamp(block, c + new Vector3(20f, 0f, 0f), Vector3.left);
        cacheSpots.Add(c + new Vector3(-12f, 0.1f, 12f));
    }


    static readonly string[] TowerWords = { "新東京", "夜市", "電脳", "カラオケ", "호텔", "ホテル", "銀河", "薬局", "焼肉", "노래방", "CASINO", "義体", "24H", "未来", "酒", "PC방", "占い", "銭湯", "龍", "夜梟" };

    // stepped tower above the podium: lit-window facade shader, neon edges on every tier, giant vertical
    // sign boards, holo billboards and a crown of antennas / beacons
    static void DtTower(Transform root, Vector3 c, float w, float d, float baseY, int floors, int seed)
    {
        float total = floors * 3f;
        int tiers = total > 60f ? 3 : total > 30f ? 2 : 1;
        float y = baseY, fw = w - 2f, fd = d - 2f;
        Color edge = NeonPalette[seed % NeonPalette.Length];
        var edgeMat = Neon("SignNeonTower" + (seed % NeonPalette.Length), edge, 2.6f);
        for (int t = 0; t < tiers; t++)
        {
            float th = total * (t == 0 ? (tiers == 1 ? 1f : 0.58f) : t == 1 ? (tiers == 2 ? 0.42f : 0.3f) : 0.12f);
            if (fw < 8f || fd < 8f) break;
            var body = Box(root, "Tower", c + Vector3.up * (y + th * 0.5f), new Vector3(fw, th, fd), cityMat, true);
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat("_Seed", seed * 1.7f + t * 13f);
            mpb.SetFloat("_Density", 0.3f + DtR() * 0.35f);
            body.GetComponent<Renderer>().SetPropertyBlock(mpb);
            body.name = "Building Collider";   // minimap + navmesh carving treat it as a building
            // neon corner edges + tier crown band
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                    if ((seed + t) % 3 != 0 || (sx > 0 && sz > 0))
                        NoShadow(Box(root, "Tower Edge", c + new Vector3(sx * (fw * 0.5f + 0.06f), y + th * 0.5f, sz * (fd * 0.5f + 0.06f)), new Vector3(0.14f, th, 0.14f), edgeMat, false));
            NoShadow(Box(root, "Tier Band", c + Vector3.up * (y + th - 0.4f), new Vector3(fw + 0.3f, 0.35f, fd + 0.3f), edgeMat, false));
            // giant vertical sign on one face, holo billboard on another
            for (int f = 0; f < 4; f++)
            {
                Vector3 n = Rot(Vector3.forward, f);
                float half = Mathf.Abs(n.x) > 0.5f ? fw * 0.5f : fd * 0.5f;
                float faceW = Mathf.Abs(n.x) > 0.5f ? fd : fw;
                float roll = DtR();
                if (roll < 0.38f && th > 18f)
                {
                    string word = TowerWords[(seed + f * 3 + t) % TowerWords.Length];
                    float sh = Mathf.Min(th * 0.7f, 6f + word.Length * 4.5f);
                    Vector3 along = Rot(Vector3.right, f);
                    Vector3 sp = c + n * (half + 0.9f) + along * (faceW * (DtR() - 0.5f) * 0.6f) + Vector3.up * (y + th * 0.55f);
                    DtVerticalSign(root, sp, n, sh, word, NeonPalette[(seed + f) % NeonPalette.Length]);
                }
                else if (roll < 0.7f && th > 14f)
                {
                    var bb = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(bb.GetComponent<Collider>());
                    bb.name = "Tower Billboard";
                    bb.transform.SetParent(root, false);
                    float bw = Mathf.Min(faceW * 0.8f, 16f);
                    bb.transform.position = c + n * (half + 0.3f) + Vector3.up * (y + th * (0.35f + DtR() * 0.4f));
                    bb.transform.rotation = Quaternion.LookRotation(-n);
                    bb.transform.localScale = new Vector3(bw, bw * (0.45f + DtR() * 0.5f), 1f);
                    int pick = (seed + f + t) % 5;
                    bb.GetComponent<Renderer>().sharedMaterial = AdMat();
                    NoShadow(bb);
                }
            }
            y += th;
            fw -= 4f + 4f * DtR();
            fd -= 4f + 4f * DtR();
        }
        // crown: antennas with red beacons
        for (int k = 0; k < 2 + dtRng.Next(3); k++)
        {
            Vector3 ap = c + new Vector3((DtR() - 0.5f) * 6f, y, (DtR() - 0.5f) * 6f);
            float ah = 6f + DtR() * 14f;
            Box(root, "Antenna", ap + Vector3.up * ah * 0.5f, new Vector3(0.25f, ah, 0.25f), mDarkMetal, false);
            NoShadow(Box(root, "Roof Beacon", ap + Vector3.up * ah, Vector3.one * 0.6f, nRed, false));
        }
    }

    // tall glowing sign board with a stacked word (reads top-to-bottom like Asian street signage)
    static void DtVerticalSign(Transform root, Vector3 pos, Vector3 n, float h, string word, Color col)
    {
        var g = Group(root, "Vertical Sign");
        g.position = pos;
        g.rotation = Quaternion.LookRotation(n);
        var frame = Neon("SignNeonV" + System.Array.IndexOf(NeonPalette, col), col, 3.5f);
        NoShadow(Box(g, "Sign Back", pos, Vector3.Scale(new Vector3(3.2f, h, 0.3f), Vector3.one), mDarkMetal, false, false, g.eulerAngles));
        NoShadow(Box(g, "Sign Frame L", pos + g.right * 1.62f, new Vector3(0.12f, h, 0.34f), frame, false, false, g.eulerAngles));
        NoShadow(Box(g, "Sign Frame R", pos - g.right * 1.62f, new Vector3(0.12f, h, 0.34f), frame, false, false, g.eulerAngles));
        string stacked = string.Join("\n", word.ToCharArray());
        // BladeSign calibration: font 13 = 2.1 m per stacked glyph; the board faces +n (outwards)
        float fs = Mathf.Min(40f, 13f * (h / Mathf.Max(1, word.Length)) / 2.3f);
        SignText(g, stacked, new Vector3(0f, 0f, 0.2f), Quaternion.Euler(0f, 180f, 0f), fs, col, krFont);
    }

    // skybridges over streets, banners and stalls: the layered clutter that makes it feel crammed
    static void DtStreetChaos()
    {
        var root = Group(dtRoot, "Street Chaos");
        for (int a = -DtLineMax; a <= DtLineMax; a++)
        {
            float line = a * DtPitch;
            for (int i = -DtLineMax; i < DtLineMax; i++)
            {
                float mid = (i + 0.5f) * DtPitch;
                foreach (bool alongX in new[] { true, false })
                {
                    Vector3 across = alongX ? Vector3.forward : Vector3.right;
                    Vector3 along = alongX ? Vector3.right : Vector3.forward;
                    Vector3 at = alongX ? new Vector3(mid, 0f, line) : new Vector3(line, 0f, mid);
                    if (Mathf.Abs(line) > DtLineMax * DtPitch - 1f) continue;
                    // skybridge
                    if (dtRng.NextDouble() < 0.45)
                    {
                        float by = 16f + DtR() * 30f;
                        Vector3 bp = at + along * ((DtR() - 0.5f) * 20f) + Vector3.up * by;
                        Vector3 size = alongX ? new Vector3(5f, 3.2f, 26f) : new Vector3(26f, 3.2f, 5f);
                        var br = Box(root, "Skybridge", bp, size, cityMat, false);
                        var mpb = new MaterialPropertyBlock();
                        mpb.SetFloat("_Seed", DtR() * 100f);
                        mpb.SetFloat("_Density", 0.7f);
                        br.GetComponent<Renderer>().SetPropertyBlock(mpb);
                        var col = NeonPalette[dtRng.Next(NeonPalette.Length)];
                        NoShadow(Box(root, "Skybridge Neon", bp + Vector3.down * 1.65f, alongX ? new Vector3(5.1f, 0.12f, 26f) : new Vector3(26f, 0.12f, 5.1f), Neon("SignNeonBridge" + System.Array.IndexOf(NeonPalette, col), col, 3f), false));
                    }
                    // hanging banner signs over the road
                    int banners = dtRng.Next(3);
                    for (int k = 0; k < banners; k++)
                    {
                        Vector3 p = at + along * ((DtR() - 0.5f) * 36f) + Vector3.up * (6.5f + DtR() * 3f);
                        int wIdx = dtRng.Next(BladeWords.Length);
                        var col = NeonPalette[dtRng.Next(NeonPalette.Length)];
                        var g = Group(root, "Street Banner");
                        g.position = p;
                        g.rotation = Quaternion.LookRotation(along);
                        NoShadow(Box(g, "Banner Board", p, alongX ? new Vector3(0.2f, 1.6f, 8f) : new Vector3(8f, 1.6f, 0.2f), mDarkMetal, false));
                        NoShadow(Box(g, "Banner Neon", p + Vector3.down * 0.85f, alongX ? new Vector3(0.22f, 0.08f, 8f) : new Vector3(8f, 0.08f, 0.22f), Neon("SignNeonBanner" + System.Array.IndexOf(NeonPalette, col), col, 3.5f), false));
                        SignText(g, BladeWords[wIdx] + "  " + BladeWords[(wIdx + 5) % BladeWords.Length], new Vector3(0f, 0f, -0.15f), Quaternion.identity, 7f, col, krFont);
                        SignText(g, BladeWords[wIdx] + "  " + BladeWords[(wIdx + 5) % BladeWords.Length], new Vector3(0f, 0f, 0.15f), Quaternion.Euler(0f, 180f, 0f), 7f, col, krFont);
                    }
                    // street stalls on both sidewalks
                    foreach (var side in new[] { -1f, 1f })
                        for (int k = 0; k < 3; k++)
                            if (dtRng.NextDouble() < 0.35)
                                Stall(root, at + across * side * 7.4f + along * (-18f + k * 18f + (DtR() - 0.5f) * 6f), Yaw(-across * side), dtRng.Next(20));
                }
            }
        }
    }

    // tall wall of towers beyond the outer streets, plus the invisible map edge
    static void DtPerimeter()
    {
        var root = Group(dtRoot, "Perimeter");
        float inner = DtLineMax * DtPitch + 9f;   // outer street edge
        float depth = OuterHalf - inner - 2f;
        for (int g = 0; g < 4; g++)
        {
            Vector3 n = Rot(Vector3.forward, g);
            Vector3 along = Rot(Vector3.right, g);
            for (float s = -OuterHalf + 14f; s < OuterHalf - 14f; s += 28f)
            {
                Vector3 c = n * (inner + depth * 0.5f + 1f) + along * s;
                bool alongX = Mathf.Abs(along.x) > 0.5f;
                float w = alongX ? 26f : depth, d = alongX ? depth : 26f;
                w = alongX ? 26f : 28f; d = alongX ? 28f : 26f;
                DtBuilding(root, c, w, d, 4, dtRng.Next(2) * 3, dtRng.Next(1000), 26 + dtRng.Next(22));
            }
            Box(root, "Map Edge", n * (OuterHalf + 1f) + Vector3.up * 30f, Rot(new Vector3(OuterHalf * 2f + 4f, 60f, 2f), g).Abs(), mDarkMetal, true).GetComponent<Renderer>().enabled = false;
        }
    }

    // lamps, bollards, parked wrecks and manholes along the streets
    static void DtStreetDressing()
    {
        var root = Group(dtRoot, "Street Dressing");
        for (int a = -DtLineMax; a <= DtLineMax; a++)
        {
            float line = a * DtPitch;
            for (int i = -DtLineMax; i < DtLineMax; i++)
                for (int k = 0; k < 3; k++)
                {
                    float s = i * DtPitch + DtIsectHalf + 6f + 15f * k;
                    foreach (var side in new[] { -1f, 1f })
                    {
                        Lamp(root, new Vector3(s, 0f, line + side * 7.8f), new Vector3(0f, 0f, -side));
                        Lamp(root, new Vector3(line + side * 7.8f, 0f, s + 7f), new Vector3(-side, 0f, 0f));
                    }
                    if (dtRng.NextDouble() < 0.18) Hovercar(root, new Vector3(s + 4f, 0f, line + (k % 2 == 0 ? 4f : -4f)), dtRng.Next(360), k);
                    if (k == 1) Dt("Prop_ManholeCover", root, new Vector3(s, DtRoad + 0.01f, line + 2f), 0f);
                }
        }
    }

    static void DtPoses(Vector3 hq)
    {
        var root = Group(null, "Beauty Poses");
        void Pose(string name, Vector3 pos, Vector3 look)
        {
            var t = new GameObject("Beauty Pose " + name).transform;
            t.SetParent(root, false);
            t.position = pos;
            t.rotation = Quaternion.LookRotation(look - pos);
        }
        float P = DtPitch;
        Pose("overview", new Vector3(-60f, 55f, -80f), new Vector3(20f, 5f, 20f));
        Pose("plaza", hq + new Vector3(-14f, 2.2f, -18f), hq + new Vector3(4f, 4f, 6f));
        Pose("street_night", new Vector3(P * 0.5f, 1.8f, -2f), new Vector3(P * 2f, 4f, 2f));
        Pose("avenue", new Vector3(3f, 2f, -P * 0.5f), new Vector3(-2f, 5f, P * 2f));
        Pose("intersection", new Vector3(P + 10f, 2.4f, P + 10f), new Vector3(P - 20f, 6f, P - 25f));
        Pose("rooftops", new Vector3(-P * 0.5f, 32f, P * 0.6f), new Vector3(P, 10f, -P * 0.3f));
        Pose("alley", new Vector3(-P * 1.5f + 1f, 1.8f, -P * 1.5f - 20f), new Vector3(-P * 1.5f, 3f, -P * 1.5f + 20f));
        Pose("z_megacity", new Vector3(-170f, 120f, -210f), new Vector3(20f, 0f, 20f));
        Pose("z_topdown", new Vector3(0f, 430f, -60f), new Vector3(0f, 0f, 0f));
    }
}

static class DtVecExt
{
    public static Vector3 Abs(this Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
