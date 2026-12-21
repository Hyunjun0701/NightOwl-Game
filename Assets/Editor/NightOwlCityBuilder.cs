using System.Collections.Generic;
using NightOwl;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// "SECTOR 7 NEON DISTRICT" - a real city block map built from the modular kits.
// Layout (north-authored, rotated 4x): central plaza + raised core dais, four 16 m avenues to breach gates,
// 20 buildings (8 inner ones with walkable rooftops linked by skybridges), corner stair towers,
// a ring road, a monorail and a far skyline.
public static partial class NightOwlArenaBuilder
{
    public const string CityScenePath = "Assets/Scenes/NightOwl_City.unity";
    const float MapHalf = 96f;
    const float RoofY = 12f;
    const float DaisY = 4f;
    const float AveHalf = 8f;
    const float PlazaHalf = 30f;
    const float Walk = 11f;       // building line along avenues (3 m sidewalks)
    const float RingIn = 46f, RingOut = 54f;

    static Material cityArtKey, cityArtMina, cityArtRaven;
    static readonly List<Rect> footprints = new List<Rect>();
    static readonly List<Rect> openings = new List<Rect>();   // ground-floor arcade mouths (2 storeys tall)
    const float ArcadeH = 6f, ArcadeHalf = 3f;

    static bool InOpening(Vector3 p)
    {
        foreach (var r in openings) if (r.Contains(new Vector2(p.x, p.z))) return true;
        return false;
    }

    static readonly (string id, float x0, float x1, float z0, float z1)[] QuadrantBlocks =
    {
        ("A", Walk, 44f, 32f, 44f),
        ("B", 32f, 44f, Walk, 32f),
        ("C", Walk, 44f, RingOut + 2f, MapHalf - 2f),
        ("D", RingOut + 2f, MapHalf - 2f, RingOut + 2f, MapHalf - 2f),
        ("E", RingOut + 2f, MapHalf - 2f, Walk, 44f),
    };

    static bool Covered(Vector3 p)
    {
        foreach (var r in footprints) if (r.Contains(new Vector2(p.x, p.z))) return true;
        return false;
    }

    [MenuItem("NightOwl/Game/0b. Build City Map", priority = -9)]
    public static void BuildCityMenu()
    {
        BuildCityScene();
        NightOwlGameSetup.ConfigureBuildFor(CityScenePath);
    }

    public static void BuildCityScene()
    {
        NightOwlGameSetup.SetupConfig();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        floorLayer = LayerMask.NameToLayer("Floor");
        padLayer = LayerMask.NameToLayer("TurretPlace");
        coreLayer = LayerMask.NameToLayer("MainCenter");
        Random.InitState(1107);
        kitCache.Clear();
        kitMats.Clear();
        usedSets.Clear();

        var rootGo = new GameObject("NightOwl City");
        Transform root = rootGo.transform;
        geo = Group(root, "City Geometry");
        dress = Group(root, "City Dressing");
        city = Group(root, "Far Skyline");
        markers = Group(null, "Gameplay Markers");
        routesRoot = Group(null, "Enemy Gate Routes");
        padsRoot = Group(null, "Turret Placement Pads");
        lights = Group(root, "Lighting");

        CreateMaterials();
        EnsureSignFonts();
        var holo = Shader.Find("NightOwl/Hologram");
        Material Art(string name, string tex, Color tint) => Mat(name, holo, m =>
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
            if (t != null) m.SetTexture("_MainTex", t);
            m.SetColor("_Color", tint);
            m.SetFloat("_Intensity", 1.3f);
            m.SetFloat("_Scan", 140f);
            m.SetFloat("_Flicker", 0.25f);
            m.SetFloat("_Cull", (float)CullMode.Back);
        });
        cityArtKey = Art("Board_KeyArt", NightOwlGameSetup.KeyArt, new Color(1f, 0.9f, 1f));
        cityArtMina = Art("Board_Mina", NightOwlGameSetup.PortraitDir + "comms_mina.png", new Color(1f, 0.7f, 1f));
        cityArtRaven = Art("Board_Raven", NightOwlGameSetup.PortraitDir + "comms_raven.png", new Color(0.7f, 0.9f, 1f));

        footprints.Clear();
        openings.Clear();
        for (int g = 0; g < 4; g++)
            foreach (var b in QuadrantBlocks)
            {
                Vector3 a = Rot(new Vector3(b.x0, 0f, b.z0), g), c = Rot(new Vector3(b.x1, 0f, b.z1), g);
                footprints.Add(Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.z, c.z), Mathf.Max(a.x, c.x), Mathf.Max(a.z, c.z)));
            }
        CityGround();
        CityDais();
        for (int g = 0; g < 4; g++)
        {
            CityAvenue(g);
            CityQuadrant(g);
            CityStairTower(g);
            CitySkybridge(g);
            CityGravLifts(g);
            CityGate(g);
            CityClutter(g);
        }
        CityBoundary();
        CityDistricts();
        DistrictInfill();
        DistrictDress();
        DistrictStreetLife();
        DistrictSkyWall();
        BreachLights();
        NightMarketPockets();
        // survival: no fixed turret pads - kits are dropped anywhere (NOPlayer.PlaceTurret)
        CityRoutes();
        CityHQ();
        CityMonorail();
        CityDetail();
        CityFarSkyline();
        CityLighting();
        CityPoses();
        LogPrimCensus();

        var marker = new GameObject("Player Start Marker");
        marker.transform.SetParent(markers, false);
        marker.transform.position = new Vector3(-24f, RoofY + 0.1f, -36f);
        var shop = new GameObject("Shop Console Marker");
        shop.transform.SetParent(markers, false);
        shop.transform.position = new Vector3(-34f, RoofY, -40f);

        var gameRoot = new GameObject("NightOwl Game");
        gameRoot.AddComponent<NOGame>();

        RenderSettings.skybox = Mat("Sky_Night", "NightOwl/Night Sky", m => { });
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.06f, 0.045f, 0.1f);
        RenderSettings.fogDensity = 0.0055f;
        RenderSettings.ambientMode = AmbientMode.Trilight;

        MergeCityStatic(root, 48f);
        StaticBatch(root);
        CityRenderTuning(root);
        // navmesh: baked at runtime from colliders (< 1 s even for the 480 m map). An editor-baked NavMeshData
        // referenced from the scene corrupted level0 in player builds, so BakeCityNavMesh stays unused.
        AssetDatabase.DeleteAsset(CityNavMeshPath);
        EditorSceneManager.SaveScene(scene, CityScenePath);
        // occlusion culling: the building blocks hide most of the city from street level
        StaticOcclusionCulling.smallestOccluder = 4f;
        StaticOcclusionCulling.smallestHole = 0.3f;
        StaticOcclusionCulling.backfaceThreshold = 100f;
        bool baked = StaticOcclusionCulling.Compute();
        Debug.Log("[NightOwl] Occlusion bake: " + baked);
        EditorSceneManager.SaveScene(scene, CityScenePath);
        Debug.Log("[NightOwl] City map built: " + CityScenePath);
    }

    public const string CityNavMeshPath = "Assets/Scenes/NightOwl_City_NavMesh.asset";

    static bool IsDoorPart(Transform t)
    {
        for (; t != null; t = t.parent) if (t.name.StartsWith("Blast Door")) return true;
        return false;
    }

    // same settings as the runtime fallback, but done once in the editor (the 480 m map takes a while)
    static void BakeCityNavMesh()
    {
        var bounds = new Bounds(new Vector3(0f, 16f, 0f), new Vector3(OuterHalf * 2f + 12f, 48f, OuterHalf * 2f + 12f));
        int mask = ~LayerMask.GetMask("Enemy", "Player", "DeadEnemy", "Exp", "Money", "Weapon", "Ignore Raycast", "UI", "Turret", "MainCenter", "TurretPlace");
        var sources = new List<UnityEngine.AI.NavMeshBuildSource>();
        UnityEngine.AI.NavMeshBuilder.CollectSources(bounds, mask, UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders, 0, new List<UnityEngine.AI.NavMeshBuildMarkup>(), sources);
        // triggers and the blast doors (they slide open during waves) never block the mesh
        sources.RemoveAll(src => src.component is Collider c && (c.isTrigger || IsDoorPart(c.transform) || c.GetComponentInParent<NOJumpPad>() != null));
        var settings = UnityEngine.AI.NavMesh.GetSettingsByID(0);
        settings.agentRadius = 0.45f;
        settings.agentHeight = 1.8f;
        settings.agentClimb = 0.4f;
        settings.agentSlope = 48f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = 0.2f;
        settings.overrideTileSize = true;
        settings.tileSize = 128;
        var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        AssetDatabase.DeleteAsset(CityNavMeshPath);
        AssetDatabase.CreateAsset(data, CityNavMeshPath);
        var holder = new GameObject("Baked NavMesh").AddComponent<NOBakedNavMesh>();
        holder.data = data;
        Debug.Log($"[NightOwl] City navmesh baked from {sources.Count} sources -> {CityNavMeshPath}");
    }

    static void CityRenderTuning(Transform root)
    {
        // moving train must not be static-batched
        var train = root.GetComponentsInChildren<Transform>(true);
        foreach (var t in train)
            if (t.name == "Monorail Train")
                foreach (var c in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(c.gameObject, 0);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            // only solid blockers cast moon shadows: kit trim / props / signage don't (thousands of pieces)
            bool solid = r.GetComponent<Collider>() != null || r.name == "Body" || r.name == "Tower Crown";
            if (!solid) r.shadowCastingMode = ShadowCastingMode.Off;
            // see-through or tiny things never occlude
            bool transparent = false;
            foreach (var m in r.sharedMaterials) if (m != null && m.renderQueue >= 2450) transparent = true;
            if (transparent || r is SkinnedMeshRenderer || r.bounds.size.magnitude < 3f)
            {
                var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.OccluderStatic);
            }
            // detailed prop models are drawn as instances of their shared mesh: static batching would copy
            // every vertex of every crate / car into the scene data (tens of MB)
            var pmf = r.GetComponent<MeshFilter>();
            if (pmf != null && pmf.sharedMesh != null && pmf.sharedMesh.vertexCount > 300 && SkipMerge(r.transform))
            {
                var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.BatchingStatic);
            }
        }
        foreach (var tmp in root.GetComponentsInChildren<TMPro.TextMeshPro>(true))
        {
            var f = GameObjectUtility.GetStaticEditorFlags(tmp.gameObject);
            GameObjectUtility.SetStaticEditorFlags(tmp.gameObject, f & ~(StaticEditorFlags.OccluderStatic | StaticEditorFlags.BatchingStatic));
        }
    }

    // ================================================================== ground

    static void CityGround()
    {
        Box(geo, "Street Ground", new Vector3(0f, -0.5f, 0f), new Vector3(OuterHalf * 2f + 24f, 1f, OuterHalf * 2f + 24f), Tri("Ground_Asphalt", Shader.Find("NightOwl/Triplanar PBR"), new[] { "Asphalt026C", "Concrete033" }, new Color(0.36f, 0.35f, 0.36f), 4f, 0.4f, 0f, 0.6f, Color.black, 4f, 0.001f), true, true);
        // plaza paving
        NoShadow(Box(dress, "Plaza Paving", new Vector3(0f, 0.02f, 0f), new Vector3(PlazaHalf * 2f, 0.04f, PlazaHalf * 2f), mTrim, false));
        Ring(dress, "Plaza Ring A", new Vector3(0f, 0.06f, 0f), 17f, 0.08f, nCyanSoft, 0, 0.7f);
        Ring(dress, "Plaza Ring B", new Vector3(0f, 0.06f, 0f), 22f, 0.08f, nMagenta, 0, 0.35f);
        // road markings are paint, not neon: emissive stripes rendered as glowing white / amber blocks on the asphalt
        var paintWhite = Lit("RoadPaintWhite", new Color(0.46f, 0.46f, 0.48f), 0f, 0.35f);
        var paintAmber = Lit("RoadPaintAmber", new Color(0.5f, 0.34f, 0.08f), 0f, 0.35f);
        for (int g = 0; g < 4; g++)
        {
            // avenue asphalt markings
            for (float z = PlazaHalf + 4f; z < MapHalf - 6f; z += 6f)
            {
                if (z > RingIn - 1f && z < RingOut + 1f) continue;
                NoShadow(Box(dress, "Lane Dash", Rot(new Vector3(0f, 0.03f, z), g), Scale(g, new Vector3(0.25f, 0.02f, 2.6f)), paintAmber, false));
            }
            foreach (float s in new[] { -1f, 1f })
            {
                // curbs + neon curb line along both sidewalks
                Box(geo, "Curb", Rot(new Vector3(s * (AveHalf + 1.5f), 0.08f, (PlazaHalf + MapHalf) * 0.5f), g), Scale(g, new Vector3(3f, 0.16f, MapHalf - PlazaHalf)), mPanel, true, true);
                NoShadow(Box(dress, "Curb Neon", Rot(new Vector3(s * AveHalf, 0.18f, (PlazaHalf + MapHalf) * 0.5f), g), Scale(g, new Vector3(0.08f, 0.04f, MapHalf - PlazaHalf)), s < 0 ? nCyanSoft : nMagenta, false));
            }
            // crosswalks at the plaza mouth and the ring road
            foreach (float z in new[] { PlazaHalf + 1.5f, RingIn - 1.5f, RingOut + 1.5f })
                for (int k = -6; k <= 6; k += 2)
                    NoShadow(Box(dress, "Crosswalk", Rot(new Vector3(k, 0.03f, z), g), Scale(g, new Vector3(1.1f, 0.02f, 2.4f)), paintWhite, false));
            // ring road lane lines
            NoShadow(Box(dress, "Ring Dash", Rot(new Vector3((RingIn + RingOut) * 0.25f + 25f, 0.03f, (RingIn + RingOut) * 0.5f), g), Scale(g, new Vector3(70f, 0.02f, 0.2f)), paintAmber, false));
        }
        // plaza planters as cover (off the lanes)
        for (int g = 0; g < 4; g++)
        {
            Vector3 p = Rot(new Vector3(14f, 0f, 14f), g);
            Cyl(geo, "Planter", p + Vector3.up * 0.5f, 2.2f, 1f, mDarkMetal, true);
            NoShadow(Cyl(dress, "Planter Neon", p + Vector3.up * 1.02f, 2.25f, 0.04f, nCyanSoft));
            Cyl(dress, "Planter Tree", p + Vector3.up * 2.4f, 0.22f, 3.2f, Lit("TreeBark", new Color(0.12f, 0.08f, 0.07f), 0f, 0.2f));
            var frond = Neon("PalmFrondB" + (g % 2), g % 2 == 0 ? new Color(0.05f, 0.9f, 0.45f) : new Color(0.95f, 0.1f, 0.6f), 0.7f);
            for (int k = 0; k < 4; k++) Cyl(dress, "Trunk Ring", p + Vector3.up * (1.6f + k * 0.8f), 0.26f, 0.08f, mBrass);
            // arching neon fronds (two tiers, curved blade mesh)
            for (int k = 0; k < 10; k++)
            {
                float yawDeg = k * 36f + g * 20f + (k % 2) * 12f;
                float pitch = k % 2 == 0 ? -12f : 4f;
                Leaf(dress, p + Vector3.up * 4.15f, Quaternion.Euler(pitch, yawDeg, 0f), k % 2 == 0 ? 2.8f : 2.2f, frond);
            }
            NoShadow(Pillow(dress, "Palm Crown", p + Vector3.up * 4.15f, new Vector3(0.5f, 0.4f, 0.5f), nAmber, false));
            foreach (float s in new[] { -1f, 1f })
            {
                Jersey(geo, "Plaza Barrier", Rot(new Vector3(s * 12f, 0.6f, 21f), g), Scale(g, new Vector3(3.5f, 1.2f, 0.7f)), mConcrete);
                NoShadow(Box(dress, "Barrier Hazard", Rot(new Vector3(s * 12f, 0.9f, 21f), g), Scale(g, new Vector3(3.52f, 0.25f, 0.36f)), mHazard, false));
            }
        }
    }

    // ================================================================== core dais

    static void CityDais()
    {
        var root = Group(geo, "Reactor Dais");
        var dais = Cyl(root, "Core Dais", new Vector3(0f, DaisY * 0.5f, 0f), 12f, DaisY, mDeck, true);
        dais.layer = floorLayer;
        dais.tag = "Floor";
        Ring(root, "Dais Edge Neon", new Vector3(0f, DaisY + 0.02f, 0f), 12.05f, 0.1f, nCyan, 0, 0.92f);
        Ring(root, "Dais Base Neon", new Vector3(0f, 0.3f, 0f), 12.1f, 0.12f, nMagenta, 0, 0.5f);
        for (int g = 0; g < 4; g++) Ramp(geo, "Dais Ramp " + "NESW"[g], Rot(new Vector3(0f, 0f, 23f), g), Rot(new Vector3(0f, DaisY, 11.6f), g), 7f, mDeck);

        float y = DaisY;
        var coreGo = Cyl(root, "Steam Arc Core", new Vector3(0f, y + 3.5f, 0f), 1.6f, 7f, nCyan);
        coreGo.layer = coreLayer;
        var cc = coreGo.AddComponent<CapsuleCollider>();
        cc.isTrigger = true;
        NoShadow(Cyl(root, "Containment Glass", new Vector3(0f, y + 3.5f, 0f), 2.6f, 7.4f, mGlass));
        // reactor body around the glowing core (Tools/models/landmarks.py): stepped base, brass coils, a cage of eight ribs
        // with lightning arcs, the crowned cap and floor pipes out to the terminals. The core column (NOCore flashes it red
        // on hits) and the glass stay; the base, rib and console colliders below only keep their collision.
        PropModel("Landmarks/reactor.bbmodel", root, new Vector3(0f, y, 0f), Quaternion.identity);
        Hide(Cyl(root, "Core Base", new Vector3(0f, y + 0.5f, 0f), 3.4f, 1f, mDarkMetal, true));
        for (int i = 0; i < 8; i++)
        {
            float deg = 22.5f + i * 45f, a = deg * Mathf.Deg2Rad;
            Hide(Box(root, "Core Frame Rib", new Vector3(Mathf.Cos(a) * 2.75f, y + 3.9f, Mathf.Sin(a) * 2.75f), new Vector3(0.3f, 6.2f, 0.3f), mDarkMetal, true, false, new Vector3(0f, -deg, 0f)));
        }
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f + 45f) * Mathf.Deg2Rad;
            Cyl(root, "Sky Conduit", new Vector3(Mathf.Cos(a) * 1.6f, y + 20f, Mathf.Sin(a) * 1.6f), 0.35f, 24f, mCopper);
            // control terminal facing outward, at the end of the model's floor pipe
            Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var face = Quaternion.LookRotation(-outward);
            PropModel("Landmarks/reactor_terminal.bbmodel", root, outward * 7.5f + Vector3.up * y, face);
            Hide(Box(root, "Core Console", outward * 7.5f + Vector3.up * (y + 0.6f), new Vector3(1.4f, 1.2f, 0.7f), mDarkMetal, true, false, face.eulerAngles));
        }
        NoShadow(Cyl(root, "Energy Beam", new Vector3(0f, y + 22f, 0f), 0.5f, 28f, nCyanSoft));
        // holo rings floating above the core
        for (int i = 0; i < 3; i++) Ring(root, "Halo", new Vector3(0f, y + 10f + i * 2.5f, 0f), 4f + i * 1.5f, 0.1f, i % 2 == 0 ? nCyan : nMagenta, 0, 0.45f);
    }

    // ================================================================== avenues

    static readonly string[] AvenueNames = { "北通り // NORTH AVE", "東通り // EAST AVE", "南通り // SOUTH AVE", "西通り // WEST AVE" };

    static void CityAvenue(int g)
    {
        var root = Group(dress, "Avenue " + "NESW"[g]);
        // night market stalls on both sidewalks (inner and outer segments)
        int n = g * 7;
        foreach (float z in new[] { 60f, 65f, 70f, 80f, 84f, 88f })
            foreach (float s in new[] { -1f, 1f })
            {
                if ((n++ % 3) == 2) continue;
                Stall(root, Rot(new Vector3(s * (AveHalf + 1.7f), 0.16f, z), g), g * 90f + (s > 0 ? 90f : -90f), n);
            }
        foreach (float z in new[] { 55f, 74f })
        {
            Vending(root, Rot(new Vector3(AveHalf + 2.3f, 0.16f, z), g), g * 90f + 90f, g + (int)z);
            Vending(root, Rot(new Vector3(-AveHalf - 2.3f, 0.16f, z + 4f), g), g * 90f - 90f, g + (int)z + 1);
        }
        // lantern strings and cables across the avenue
        foreach (float z in new[] { 34f, 43f, 60f, 72f, 86f })
            Lanterns(root, Rot(new Vector3(-Walk, 7.5f, z), g), Rot(new Vector3(Walk, 7.5f, z + 1.5f), g), 1.6f, g + (int)z);
        Cable(root, Rot(new Vector3(-Walk, 11f, 66f), g), Rot(new Vector3(Walk, 10f, 68f), g), 2.4f);
        Cable(root, Rot(new Vector3(-Walk, 9f, 83f), g), Rot(new Vector3(Walk, 11.5f, 81f), g), 2f);
        // the street's overhead layer: cable bundles at several heights and neon banners hung across
        foreach (float z in new[] { 39f, 52f, 63f, 77f, 90f })
            for (int k = 0; k < 3; k++)
                Cable(root, Rot(new Vector3(-Walk, 8.6f + k * 0.9f + (z % 3f) * 0.3f, z + k * 0.5f), g), Rot(new Vector3(Walk, 9.2f + k * 0.7f, z + 1f - k * 0.4f), g), 1.2f + k * 0.6f);
        foreach (float z in new[] { 50f, 70.5f, 79.5f })
        {
            int w = (g * 5 + (int)z) % BladeWords.Length;
            StreetBanner(root, Rot(new Vector3(0f, 9.4f, z), g), g * 90f, w, NeonPalette[(w + g) % NeonPalette.Length]);
        }
        // wrecked hovercars as cover (never in the dead centre lane)
        foreach (var (x, z, yaw) in new[] { (5f, 62f, 20f), (-5f, 80f, -35f), (4f, 40f, 160f) })
            Hovercar(root, Rot(new Vector3(x, 0f, z), g), g * 90f + yaw, g);
        // street lamps
        for (float z = 36f; z < MapHalf - 6f; z += 16f)
        {
            if (z > RingIn - 2f && z < RingOut + 2f) continue;
            float s = ((int)(z / 16f) % 2 == 0) ? 1f : -1f;
            Lamp(root, Rot(new Vector3(s * (AveHalf + 0.6f), 0.16f, z), g), Rot(new Vector3(-s, 0f, 0f), g));
        }
        // avenue name sign over the plaza mouth
        var sign = Group(root, "Avenue Sign");
        sign.position = Rot(new Vector3(0f, 8.5f, PlazaHalf + 2f), g);
        sign.rotation = Quaternion.Euler(0f, g * 90f, 0f);
        Box(sign, "Gantry", sign.position, Scale(g, new Vector3(20f, 0.5f, 0.5f)), mDarkMetal, false);
        foreach (float s in new[] { -1f, 1f }) Box(sign, "Gantry Leg", Rot(new Vector3(s * 9.6f, 4.25f, PlazaHalf + 2f), g), new Vector3(0.4f, 8.5f, 0.4f), mDarkMetal);
        Box(sign, "Gantry Panel", sign.position + Vector3.up * 0.95f, Scale(g, new Vector3(18.4f, 1.6f, 0.4f)), mDarkMetal, false);
        SignText(sign, AvenueNames[g], new Vector3(0f, 0.9f, -0.3f), Quaternion.identity, 16f, NOMaterials.Cyan, krFont);
        SignText(sign, "中央広場 // CORE PLAZA", new Vector3(0f, 0.9f, 0.3f), Quaternion.Euler(0f, 180f, 0f), 14f, NOMaterials.Magenta, krFont);
        NoShadow(Box(sign, "Gantry Neon", sign.position + Vector3.down * 0.3f, Scale(g, new Vector3(19.6f, 0.08f, 0.6f)), nCyanSoft, false));
    }

    static void Hovercar(Transform parent, Vector3 pos, float yaw, int seed)
    {
        var car = Group(parent, "Wrecked Hovercar");
        car.position = pos;
        car.rotation = Quaternion.Euler(Random.Range(-3f, 3f), yaw, Random.Range(-6f, 6f));
        Vector3 P(float x, float y, float z) => car.TransformPoint(new Vector3(x, y, z));
        Vector3 E(float pitch = 0f, float roll = 0f) => (car.rotation * Quaternion.Euler(pitch, 0f, roll)).eulerAngles;
        var paint = Lit("CarPaint" + (seed % 3), seed % 3 == 0 ? new Color(0.35f, 0.05f, 0.1f) : seed % 3 == 1 ? new Color(0.05f, 0.12f, 0.28f) : new Color(0.28f, 0.25f, 0.28f), 0.7f, 0.75f);
        var glass = Neon("CarGlass", new Color(0.2f, 0.5f, 0.7f), 0.8f);
        var accent = seed % 2 == 0 ? nMagenta : nCyanSoft;
        Box(geo, "Hovercar Collider", P(0f, 0.8f, 0f), new Vector3(2.1f, 1.5f, 4.6f), mDarkMetal, true, false, car.eulerAngles).GetComponent<Renderer>().enabled = false;
        string[] hulls = { "craft_speederA", "craft_speederB", "craft_speederC", "craft_speederD", "craft_racer", "craft_cargoA" };
        var hull = SpaceKit(hulls[Mathf.Abs(seed) % hulls.Length], car, P(0f, 0.18f, 0f), car.rotation, new Vector3(3.2f, 2.0f, 5.4f), paint, mDarkMetal, glass);
        if (hull != null)
        {
            // thin neon skirts along the hull instead of a glowing slab on the street
            // sized to the hull actually placed (kit craft differ in width / length)
            var hb = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var hmf in hull.GetComponentsInChildren<MeshFilter>())
            {
                var mb = hmf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                    hb.Encapsulate(car.InverseTransformPoint(hmf.transform.TransformPoint(new Vector3((c & 1) == 0 ? mb.min.x : mb.max.x, (c & 2) == 0 ? mb.min.y : mb.max.y, (c & 4) == 0 ? mb.min.z : mb.max.z))));
            }
            float halfW = hb.size.x * 0.36f, len = hb.size.z * 0.6f;
            foreach (float sx in new[] { -halfW, halfW })
                NoShadow(Box(car, "Underglow", P(sx, 0.2f, 0f), new Vector3(0.05f, 0.04f, len), accent, false, false, E()));
            // a dropped hull plate beside the wreck
            Box(car, "Torn Panel", P(1.55f, 0.06f, -0.6f), new Vector3(0.8f, 0.05f, 1.1f), paint, false, false, E(0f, 4f) + new Vector3(0f, 25f, 0f));
            return;
        }
        // hull: low chassis + wedge nose + tapered tail
        Box(car, "Chassis", P(0f, 0.55f, 0f), new Vector3(2f, 0.5f, 3.6f), paint, false, false, E());
        Box(car, "Nose", P(0f, 0.62f, 2.05f), new Vector3(1.9f, 0.34f, 1.1f), paint, false, false, E(12f));
        Box(car, "Tail", P(0f, 0.7f, -2.05f), new Vector3(1.95f, 0.45f, 0.8f), paint, false, false, E(-8f));
        Box(car, "Skirt L", P(-1.02f, 0.38f, 0f), new Vector3(0.12f, 0.3f, 3.8f), mDarkMetal, false, false, E());
        Box(car, "Skirt R", P(1.02f, 0.38f, 0f), new Vector3(0.12f, 0.3f, 3.8f), mDarkMetal, false, false, E());
        // cabin with raked glass
        Box(car, "Cabin", P(0f, 1.1f, -0.35f), new Vector3(1.6f, 0.55f, 1.9f), mDarkMetal, false, false, E());
        NoShadow(Box(car, "Windshield", P(0f, 1.08f, 0.78f), new Vector3(1.5f, 0.05f, 0.75f), glass, false, false, E(-38f)));
        NoShadow(Box(car, "Side Glass L", P(-0.81f, 1.12f, -0.35f), new Vector3(0.03f, 0.32f, 1.6f), glass, false, false, E()));
        NoShadow(Box(car, "Side Glass R", P(0.81f, 1.12f, -0.35f), new Vector3(0.03f, 0.32f, 1.6f), glass, false, false, E()));
        Box(car, "Roof Fin", P(0f, 1.45f, -0.9f), new Vector3(0.08f, 0.25f, 0.9f), paint, false, false, E());
        // thrusters, lights, underglow
        foreach (float sx in new[] { -0.55f, 0.55f })
        {
            Cyl(car, "Thruster", P(sx, 0.7f, -2.35f), 0.24f, 0.5f, mDarkMetal, false, E(90f));
            NoShadow(Cyl(car, "Thruster Glow", P(sx, 0.7f, -2.62f), 0.17f, 0.04f, nAmber, false, E(90f)));
        }
        NoShadow(Box(car, "Head Light", P(0f, 0.7f, 2.6f), new Vector3(1.6f, 0.07f, 0.05f), nWhite, false, false, E()));
        NoShadow(Box(car, "Tail Light", P(0f, 0.85f, -2.46f), new Vector3(1.7f, 0.08f, 0.05f), nRed, false, false, E()));
        NoShadow(Box(car, "Underglow", P(0f, 0.2f, 0f), new Vector3(1.8f, 0.04f, 3.8f), accent, false, false, E()));
        NoShadow(Box(car, "Side Stripe L", P(-1.09f, 0.55f, 0.2f), new Vector3(0.02f, 0.05f, 2.8f), accent, false, false, E()));
        NoShadow(Box(car, "Side Stripe R", P(1.09f, 0.55f, 0.2f), new Vector3(0.02f, 0.05f, 2.8f), accent, false, false, E()));
        // wreck damage: a torn door panel on the ground
        Box(car, "Torn Panel", P(1.5f, 0.06f, -0.6f), new Vector3(0.9f, 0.05f, 1.2f), paint, false, false, E(0f, 4f) + new Vector3(0f, 25f, 0f));
    }

    static void Lamp(Transform parent, Vector3 pos, Vector3 armDir)
    {
        var lamp = Group(parent, "Street Lamp");
        // Tools/models/street_lamp.py: 7 m pole, arm out along the model's -Z with the head 2 m out
        PropModel("street_lamp_gen.bbmodel", lamp, pos, Quaternion.LookRotation(-armDir));
        var l = new GameObject("Lamp Light").AddComponent<Light>();
        l.transform.SetParent(lamp, false);
        l.transform.position = pos + Vector3.up * 6.4f + armDir * 2f;
        l.type = LightType.Point;
        l.color = new Color(1f, 0.82f, 0.6f);
        l.range = 13f;
        l.intensity = 1.3f;
        l.renderMode = LightRenderMode.ForceVertex;
    }

    // ================================================================== buildings

    static readonly string[] BladeWords = { "ラーメン", "居酒屋", "カラオケ", "호텔", "薬局", "24時", "電脳", "노래방", "質屋", "夜市", "寿司", "PC방", "パチンコ", "占い", "焼肉", "銭湯", "만화방", "修理" };
    static readonly Color[] NeonPalette = { new Color(0.1f, 0.9f, 1f), new Color(1f, 0.15f, 0.7f), new Color(1f, 0.6f, 0.12f), new Color(1f, 0.15f, 0.1f), new Color(0.3f, 1f, 0.5f) };

    static void CityQuadrant(int g)
    {
        // NE-authored quadrant: inner (walkable roofs) A + B, outer towers C, D, E
        var q = QuadrantBlocks;
        Building(g, "A", q[0].x0, q[0].x1, q[0].z0, q[0].z1, RoofY, true, g * 5 + 1, g != 2, 38f);
        Building(g, "B", q[1].x0, q[1].x1, q[1].z0, q[1].z1, RoofY, true, g * 5 + 2, true, 21.5f);
        Building(g, "C", q[2].x0, q[2].x1, q[2].z0, q[2].z1, Random.Range(45f, 80f), false, g * 5 + 3, false);
        Building(g, "D", q[3].x0, q[3].x1, q[3].z0, q[3].z1, Random.Range(90f, 140f), false, g * 5 + 4, false);
        Building(g, "E", q[4].x0, q[4].x1, q[4].z0, q[4].z1, Random.Range(45f, 80f), false, g * 5 + 5, false);
    }

    // Axis-aligned building in NE-authored coordinates, rotated into quadrant g.
    static void Building(int g, string id, float x0, float x1, float z0, float z1, float h, bool roof, int seed, bool roofProps, float arcadeZ = -1f)
    {
        var root = Group(geo, $"Building {"NESW"[g]}-{id}");
        Vector3 a = Rot(new Vector3(x0, 0f, z0), g), b = Rot(new Vector3(x1, 0f, z1), g);
        Vector3 min = Vector3.Min(a, b), max = Vector3.Max(a, b);
        Vector3 c = (min + max) * 0.5f;
        Vector3 size = new Vector3(max.x - min.x, h, max.z - min.z);
        // collision shell + visual body inset behind the facade modules (split around the arcade tunnel)
        var pieces = new List<(Vector3 lo, Vector3 hi)>();
        Rect tunnel = default;
        bool alongX = false;
        if (arcadeZ > 0f)
        {
            Vector3 ta = Rot(new Vector3(x0, 0f, arcadeZ - ArcadeHalf), g), tb = Rot(new Vector3(x1, 0f, arcadeZ + ArcadeHalf), g);
            tunnel = Rect.MinMaxRect(Mathf.Min(ta.x, tb.x), Mathf.Min(ta.z, tb.z), Mathf.Max(ta.x, tb.x), Mathf.Max(ta.z, tb.z));
            alongX = tunnel.width > tunnel.height;
            openings.Add(tunnel);
            if (alongX)
            {
                pieces.Add((new Vector3(min.x, 0f, min.z), new Vector3(max.x, h, tunnel.yMin)));
                pieces.Add((new Vector3(min.x, 0f, tunnel.yMax), new Vector3(max.x, h, max.z)));
                pieces.Add((new Vector3(min.x, ArcadeH, tunnel.yMin), new Vector3(max.x, h, tunnel.yMax)));
            }
            else
            {
                pieces.Add((new Vector3(min.x, 0f, min.z), new Vector3(tunnel.xMin, h, max.z)));
                pieces.Add((new Vector3(tunnel.xMax, 0f, min.z), new Vector3(max.x, h, max.z)));
                pieces.Add((new Vector3(tunnel.xMin, ArcadeH, min.z), new Vector3(tunnel.xMax, h, max.z)));
            }
        }
        else pieces.Add((new Vector3(min.x, 0f, min.z), new Vector3(max.x, h, max.z)));
        Renderer body = null;
        foreach (var (lo, hi) in pieces)
        {
            var col = new GameObject("Building Collider");
            col.transform.SetParent(root, false);
            col.transform.position = (lo + hi) * 0.5f;
            col.AddComponent<BoxCollider>().size = hi - lo;
            if (roof)
            {
                col.layer = floorLayer;
                col.tag = "Floor";
            }
            // body sits 0.8 m behind the outer facade line, flush with the tunnel walls
            Vector3 blo = lo, bhi = hi;
            if (Mathf.Approximately(lo.x, min.x)) blo.x += 0.8f;
            if (Mathf.Approximately(hi.x, max.x)) bhi.x -= 0.8f;
            if (Mathf.Approximately(lo.z, min.z)) blo.z += 0.8f;
            if (Mathf.Approximately(hi.z, max.z)) bhi.z -= 0.8f;
            if (arcadeZ > 0f && lo.y < 0.01f)
            {
                // keep the body out of the tunnel walls' kit depth
                if (alongX) { if (Mathf.Approximately(hi.z, tunnel.yMin)) bhi.z -= 0.3f; if (Mathf.Approximately(lo.z, tunnel.yMax)) blo.z += 0.3f; }
                else { if (Mathf.Approximately(hi.x, tunnel.xMin)) bhi.x -= 0.3f; if (Mathf.Approximately(lo.x, tunnel.xMax)) blo.x += 0.3f; }
            }
            body = Box(root, "Body", (blo + bhi) * 0.5f, bhi - blo, roof ? mDarkMetal : facadeMat, false).GetComponent<Renderer>();
        }
        Vector3 crownSize = size;
        if (!roof)
        {
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat("_Seed", seed * 3.7f);
            mpb.SetFloat("_Density", Random.Range(0.25f, 0.5f));
            mpb.SetFloat("_Pal", Mathf.Abs(seed) % 3);   // same wall colour as the kit storefront floors below
            body.SetPropertyBlock(mpb);
            if (arcadeZ <= 0f) crownSize = TowerTiers(root, body, mpb, h, seed);
        }
        if (arcadeZ > 0f) Arcade(root, tunnel, alongX, seed, g);

        // facades: full modular stack on inner buildings, storefront band (2 floors) on towers
        int floors = roof ? 4 : 2;
        int pal = Mathf.Abs(seed) % 3;
        var sides = new[]
        {
            (new Vector3(min.x, 0f, min.z), new Vector3(max.x, 0f, min.z), new Vector3(0f, 0f, -1f)),
            (new Vector3(max.x, 0f, min.z), new Vector3(max.x, 0f, max.z), new Vector3(1f, 0f, 0f)),
            (new Vector3(max.x, 0f, max.z), new Vector3(min.x, 0f, max.z), new Vector3(0f, 0f, 1f)),
            (new Vector3(min.x, 0f, max.z), new Vector3(min.x, 0f, min.z), new Vector3(-1f, 0f, 0f)),
        };
        int s = 0;
        foreach (var (p0, p1, n) in sides)
        {
            // skip faces pressed against the map boundary
            Vector3 mid = (p0 + p1) * 0.5f;
            if (Mathf.Abs(mid.x) > MapHalf - 3f || Mathf.Abs(mid.z) > MapHalf - 3f || (Covered(p0 + n * 1.5f + (p1 - p0).normalized * 0.5f) && Covered(p1 + n * 1.5f - (p1 - p0).normalized * 0.5f))) { s++; continue; }
            // neon blade signs sticking out along the street (spots first, so the facade keeps its balconies out of their way)
            float len = Vector3.Distance(p0, p1);
            int signs = Mathf.Clamp(Mathf.FloorToInt(len / 9f), 1, 4);
            var signSpots = new List<(int i, Vector3 fp)>();
            for (int i = 0; i < signs; i++)
            {
                Vector3 fp = Vector3.Lerp(p0, p1, (i + 0.5f) / signs);
                if (!Covered(fp + n * 2f)) signSpots.Add((i, fp));
            }
            FacadeRow(root, p0, p1, n, 0f, floors, seed + s * 3, pal, roof ? "t_roof" : "t_cornice", signSpots.ConvertAll(x => x.fp));
            foreach (var (i, fp) in signSpots)
            {
                int w = (seed * 7 + s * 5 + i * 3) % BladeWords.Length;
                BladeSign(root, fp + n * 1.4f + Vector3.up * Random.Range(3.2f, 4.6f), (p1 - p0).normalized, BladeWords[w], NeonPalette[(w + g) % NeonPalette.Length]);
            }
            // big holo billboard on the towers
            if (!roof && len > 20f && (seed + s) % 2 == 0)
            {
                var bb = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(bb.GetComponent<Collider>());
                bb.name = "Tower Billboard";
                bb.transform.SetParent(root, false);
                bb.transform.position = mid + n * 0.6f + Vector3.up * Mathf.Min(h * 0.62f, h - 6f);
                bb.transform.rotation = Quaternion.LookRotation(-n);
                float bw = Mathf.Min(len * 0.6f, 18f);
                bb.transform.localScale = new Vector3(bw, bw * 0.56f, 1f);
                int pick = (seed + s) % 5;
                bb.GetComponent<Renderer>().sharedMaterial = AdMat();
                NoShadow(bb);
                NoShadow(Box(root, "Billboard Frame", bb.transform.position + n * 0.05f + Vector3.down * bw * 0.29f, new Vector3(Mathf.Abs(n.z) * bw + 0.2f, 0.25f, Mathf.Abs(n.x) * bw + 0.2f), mDarkMetal, false));
            }
            s++;
        }
        // corner pilasters
        foreach (var corner in new[] { min, new Vector3(max.x, 0f, min.z), max, new Vector3(min.x, 0f, max.z) })
        {
            if (Mathf.Abs(corner.x) > MapHalf - 3f || Mathf.Abs(corner.z) > MapHalf - 3f) continue;
            FacadeCorner(root, corner, 0f, roof ? floors : Mathf.FloorToInt(Mathf.Min(h, 20f) / 3f), seed, pal);
        }
        if (roof) Rooftop(root, min, max, h, seed, roofProps);
        else TowerCrown(root, c, crownSize, h, seed);
    }

    // towers: a ledge on every 18 m line (the facade's six-floor bands) and, on tall wide ones, a setback upper tier,
    // so the skyline reads as stepped buildings instead of extruded boxes; a third of them carry a neon underglow on
    // the ledges, half a vertical neon tube up one or two corners (glow-only colours: they stay out of NeonSpill).
    // Returns the roof footprint on the outer facade line (body + 0.8 m a side) for TowerCrown.
    static Vector3 TowerTiers(Transform root, Renderer body, MaterialPropertyBlock mpb, float h, int seed)
    {
        Vector3 lo = body.bounds.min, hi = body.bounds.max;
        float w = hi.x - lo.x, d = hi.z - lo.z;
        const float Inset = 2.5f;
        float hs = h > 40f && w > 14f && d > 14f ? Mathf.Max(18f, Mathf.Floor(h * 0.6f / 18f) * 18f) : h;
        if (hs > h - 6f) hs = h;
        Vector3 mid = (lo + hi) * 0.5f;
        if (hs < h)
        {
            body.transform.position = new Vector3(mid.x, hs * 0.5f, mid.z);
            body.transform.localScale = new Vector3(w, hs, d);
            Box(root, "Body Upper", new Vector3(mid.x, (hs + h) * 0.5f, mid.z), new Vector3(w - Inset * 2f, h - hs, d - Inset * 2f), facadeMat, false).GetComponent<Renderer>().SetPropertyBlock(mpb);
        }
        int k = Mathf.Abs(seed);
        Material under = k % 3 == 0 ? nCyanSoft : k % 3 == 1 ? nMagenta : null;
        for (float y = 18f; y < h - 3f; y += 18f)
        {
            float ins = y > hs + 0.01f ? Inset : 0f;
            var s = new Vector3(w - ins * 2f + 0.9f, 0.3f, d - ins * 2f + 0.9f);
            var c = new Vector3(mid.x, y, mid.z);
            Box(dress, "Tower Ledge", c, s, mDarkMetal, false);
            if (under != null) NoShadow(Box(dress, "Ledge Glow", c + Vector3.down * 0.19f, new Vector3(s.x - 0.1f, 0.08f, s.z - 0.1f), under, false));
        }
        if (k % 2 == 0 && hs > 30f)
        {
            // from above the storefront pilasters (20 m) to just under the setback or roof
            var tube = (k / 2) % 2 == 0 ? nCyanSoft : nMagenta;
            float y0 = 21f, y1 = hs - 1f;
            NoShadow(Box(dress, "Corner Neon", new Vector3(lo.x, (y0 + y1) * 0.5f, lo.z), new Vector3(0.2f, y1 - y0, 0.2f), tube, false));
            if (k % 4 == 0) NoShadow(Box(dress, "Corner Neon", new Vector3(hi.x, (y0 + y1) * 0.5f, hi.z), new Vector3(0.2f, y1 - y0, 0.2f), tube, false));
        }
        float cut = hs < h ? Inset * 2f : 0f;
        return new Vector3(w - cut + 1.6f, h, d - cut + 1.6f);
    }

    // cube-modelled facade kit (Tools/models/facade.py): 4 m bays x 3 m floors, wall face on the model origin, front on -Z,
    // every part in three wall colours (_0 teal concrete, _1 beige tile, _2 navy panel)
    static readonly string[] FacadeGround = { "g_ramen", "g_shutter", "g_konbini", "g_entrance" };
    static readonly string[] FacadeUpper = { "u_windows", "u_windows_b", "u_balcony", "u_neon", "u_utility", "u_utility_b" };

    // one bay from floor `from` up, then `top` (t_roof parapet / t_cornice band, or null). Balconies stick out 1 m, so they
    // start at the third floor (clear of ground-floor awnings and shop signs) and never sit behind a blade sign (keepClear)
    static void FacadeBay(Transform parent, Vector3 line, Vector3 n, float y0, int floors, int from, int bay, int seed, int pal, string top, bool keepClear)
    {
        var rot = Quaternion.LookRotation(-n);
        for (int f = from; f < floors; f++)
        {
            int k = (int)((uint)(bay * 73856093 ^ f * 19349663 ^ seed * 83492791) % 997u);
            string part = f == 0 ? FacadeGround[k % FacadeGround.Length] : FacadeUpper[k % FacadeUpper.Length];
            if (part == "u_balcony" && (keepClear || f < 2)) part = "u_windows";
            PropModel($"Facade/{part}_{pal}.bbmodel", parent, new Vector3(line.x, y0 + f * 3f, line.z), rot);
        }
        if (top != null) PropModel($"Facade/{top}_{pal}.bbmodel", parent, new Vector3(line.x, y0 + floors * 3f, line.z), rot);
    }

    static void FacadeCorner(Transform parent, Vector3 corner, float y0, int storeys, int seed, int pal)
    {
        string part = seed % 3 == 0 ? "c_neon" : "c_plain";
        for (int f = 0; f < storeys; f++)
            PropModel($"Facade/{part}_{pal}.bbmodel", parent, new Vector3(corner.x, y0 + f * 3f, corner.z), Quaternion.identity);
    }

    static void FacadeRow(Transform parent, Vector3 a, Vector3 b, Vector3 n, float y0, int floors, int seed, int pal, string top, List<Vector3> signSpots = null)
    {
        Vector3 along = b - a;
        float len = along.magnitude;
        along /= len;
        int count = Mathf.FloorToInt(len / 4f);
        float margin = (len - count * 4f) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            Vector3 line = a + along * (margin + 4f * i + 2f);
            Vector3 c = line + n * 2f;
            if (Covered(c)) continue;
            bool mouth = InOpening(c - n * 2.2f + along * 1.9f) || InOpening(c - n * 2.2f - along * 1.9f) || InOpening(c - n * 2.2f);
            bool clear = signSpots != null && signSpots.Exists(p => (p - line).sqrMagnitude < 6.25f);
            FacadeBay(parent, line, n, y0, floors, mouth ? 2 : 0, i, seed, pal, top, clear);
        }
    }

    // ================================================================== arcade interiors

    static readonly string[] ArcadeShops = { "ゲームセンター", "電脳パーツ", "カプセル", "ラーメン", "코인노래방", "古着", "義体クリニック", "24時間" };

    static void Arcade(Transform root, Rect t, bool alongX, int seed, int g)
    {
        var arc = Group(dress, "Arcade");
        Vector3 c = new Vector3(t.center.x, 0f, t.center.y);
        float len = alongX ? t.width : t.height;
        Vector3 along = alongX ? Vector3.right : Vector3.forward;
        Vector3 side = alongX ? Vector3.forward : Vector3.right;
        float half = (alongX ? t.height : t.width) * 0.5f;
        // interior shop walls (kit modules facing into the tunnel), 2 storeys
        foreach (float sd in new[] { -1f, 1f })
        {
            Vector3 wall = c + side * half * sd;
            Vector3 n = -side * sd;
            Vector3 w0 = wall - along * len * 0.5f, w1 = wall + along * len * 0.5f;
            int count = Mathf.FloorToInt(len / 4f);
            float margin = (len - count * 4f) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                // shop fronts facing into the tunnel, no balconies under the hanging shop signs
                FacadeBay(arc, w0 + along * (margin + 4f * i + 2f), n, 0f, 2, 0, i, seed + (sd > 0 ? 5 : 0), Mathf.Abs(seed) % 3, null, true);
                // hanging shop sign every other bay
                if (i % 2 == 1)
                {
                    string word = ArcadeShops[(seed + i + (sd > 0 ? 3 : 0)) % ArcadeShops.Length];
                    Color col = NeonPalette[(seed + i) % NeonPalette.Length];
                    var sg = Group(arc, "Arcade Sign");
                    sg.position = w0 + along * (margin + 4f * i + 2f) + n * 0.35f + Vector3.up * 3.9f;
                    sg.rotation = Quaternion.LookRotation(-n);
                    Box(sg, "Sign Board", sg.position, alongX ? new Vector3(3.2f, 0.8f, 0.12f) : new Vector3(0.12f, 0.8f, 3.2f), mDarkMetal, false);
                    NoShadow(Box(sg, "Sign Edge", sg.position + Vector3.down * 0.42f, alongX ? new Vector3(3.2f, 0.05f, 0.14f) : new Vector3(0.14f, 0.05f, 3.2f), Neon("SignNeon" + (System.Array.IndexOf(NeonPalette, col) + 10), col, 4f), false));
                    SignText(sg, word, new Vector3(0f, 0f, -0.08f), Quaternion.identity, 7f, col, krFont);
                }
            }
        }
        // ceiling: dark panels + light strips
        NoShadow(Box(arc, "Arcade Ceiling", c + Vector3.up * (ArcadeH - 0.05f), alongX ? new Vector3(len, 0.1f, half * 2f) : new Vector3(half * 2f, 0.1f, len), mPanel, false));
        foreach (float sd in new[] { -0.55f, 0.55f })
            NoShadow(Box(arc, "Arcade Light Strip", c + Vector3.up * (ArcadeH - 0.12f) + side * half * sd, alongX ? new Vector3(len - 1f, 0.05f, 0.18f) : new Vector3(0.18f, 0.05f, len - 1f), sd < 0 ? nCyanSoft : nMagenta, false));
        NoShadow(Box(arc, "Arcade Floor", c + Vector3.up * 0.02f, alongX ? new Vector3(len, 0.04f, half * 2f) : new Vector3(half * 2f, 0.04f, len), mTrim, false));
        for (int k = -1; k <= 1; k += 2)
            NoShadow(Box(arc, "Arcade Floor Neon", c + Vector3.up * 0.05f + side * (half - 0.4f) * k, alongX ? new Vector3(len, 0.02f, 0.08f) : new Vector3(0.08f, 0.02f, len), nAmber, false));
        // mouths: neon frames + name plates at both ends
        foreach (float e in new[] { -1f, 1f })
        {
            Vector3 mouth = c + along * (len * 0.5f + 0.05f) * e;
            Vector3 outN = along * e;
            NoShadow(Box(arc, "Mouth Top", mouth + Vector3.up * (ArcadeH + 0.1f) + outN * 0.2f, alongX ? new Vector3(0.1f, 0.14f, half * 2f + 0.3f) : new Vector3(half * 2f + 0.3f, 0.14f, 0.1f), nCyan, false));
            foreach (float sd in new[] { -1f, 1f })
                NoShadow(Box(arc, "Mouth Side", mouth + Vector3.up * ArcadeH * 0.5f + side * (half + 0.12f) * sd + outN * 0.2f, new Vector3(0.14f, ArcadeH, 0.14f), nCyan, false));
            var plate = Group(arc, "Arcade Plate");
            plate.position = mouth + Vector3.up * (ArcadeH + 1.1f) + outN * 0.5f;
            plate.rotation = Quaternion.LookRotation(-outN);
            Box(plate, "Plate", plate.position, alongX ? new Vector3(0.2f, 1.6f, half * 2f + 1f) : new Vector3(half * 2f + 1f, 1.6f, 0.2f), mDarkMetal, false);
            SignText(plate, "アーケード // ARCADE " + (char)('A' + g) + (seed % 2 == 0 ? "1" : "2"), new Vector3(0f, 0f, -0.14f), Quaternion.identity, 9f, NOMaterials.Amber, krFont);
        }
        // interior clutter + lights
        Vending(arc, c + side * (half - 0.9f) + along * (len * 0.18f), Quaternion.LookRotation(side).eulerAngles.y, seed);
        Vending(arc, c - side * (half - 0.9f) - along * (len * 0.22f), Quaternion.LookRotation(-side).eulerAngles.y, seed + 1);
        foreach (float u in new[] { -0.3f, 0.3f })
        {
            var l = new GameObject("Arcade Light").AddComponent<Light>();
            l.transform.SetParent(lights, false);
            l.transform.position = c + along * len * u + Vector3.up * (ArcadeH - 1f);
            l.type = LightType.Point;
            l.color = u < 0 ? new Color(0.4f, 0.9f, 1f) : new Color(1f, 0.4f, 0.85f);
            l.range = 10f;
            l.intensity = 1.2f;
            l.renderMode = LightRenderMode.ForceVertex;
        }
    }

    static void BladeSign(Transform parent, Vector3 pos, Vector3 along, string word, Color col)
    {
        float h = Mathf.Max(3.2f, word.Length * 2.1f);
        pos += Vector3.up * h * 0.5f;
        var sign = Group(parent, "Blade Sign " + word);
        sign.position = pos;
        sign.rotation = Quaternion.LookRotation(along);
        Box(sign, "Sign Body", pos, new Vector3(2.4f, h, 0.35f), mDarkMetal, false, false, sign.eulerAngles);
        var edge = Neon("SignNeon" + (System.Array.IndexOf(NeonPalette, col) + 10), col, 4f);
        foreach (float s in new[] { -1f, 1f })
        {
            NoShadow(Box(sign, "Sign Edge", pos + sign.right * 1.2f * s, new Vector3(0.08f, h, 0.4f), edge, false, false, sign.eulerAngles));
            // riveted housing with a row of bulbs (Tools/models/sign_cap.py); the bottom one hangs upside down
            PropModel("sign_cap_gen.bbmodel", sign, pos + Vector3.up * (h * 0.5f) * s, sign.rotation * Quaternion.Euler(0f, 0f, s > 0f ? 0f : 180f));
        }
        string vertical = string.Join("\n", word.ToCharArray());
        SignText(sign, vertical, new Vector3(0f, 0f, -0.2f), Quaternion.identity, 13f, col, krFont);
        SignText(sign, vertical, new Vector3(0f, 0f, 0.2f), Quaternion.Euler(0f, 180f, 0f), 13f, col, krFont);
    }

    static void Rooftop(Transform root, Vector3 min, Vector3 max, float h, int seed, bool props)
    {
        NoShadow(Box(dress, "Roof Deck", new Vector3((min.x + max.x) * 0.5f, h + 0.02f, (min.z + max.z) * 0.5f), new Vector3(max.x - min.x, 0.04f, max.z - min.z), mGrate, false));
        RooftopDress(dress, min, max, h, seed);
        // HVAC, water tank, antenna, rooftop neon
        Vector3 c = (min + max) * 0.5f;
        Vector3 ext = (max - min) * 0.5f;
        if (!props) goto Edges;
        Vector3 R(float u, float v) => new Vector3(c.x + ext.x * u, h, c.z + ext.z * v);
        Box(root, "HVAC", R(0.55f, 0.5f) + Vector3.up * 0.9f, new Vector3(2.6f, 1.8f, 2f), mPanel);
        Kit("Prop_Fan_Small", root, R(0.55f, 0.5f) + Vector3.up * 1.82f, 0f, 1f, seed);
        Cyl(root, "Water Tank", R(-0.6f, 0.4f) + Vector3.up * 2f, 1.4f, 3.2f, mPanel, true);
        Cyl(dress, "Tank Band", R(-0.6f, 0.4f) + Vector3.up * 2.9f, 1.45f, 0.2f, mBrass);
        Box(dress, "Antenna", R(0.8f, -0.6f) + Vector3.up * 5f, new Vector3(0.15f, 10f, 0.15f), mDarkMetal, false);
        NoShadow(Box(dress, "Antenna Beacon", R(0.8f, -0.6f) + Vector3.up * 10.1f, Vector3.one * 0.35f, nRed, false));
        Kit("Prop_Crate4", root, R(-0.3f, -0.55f) + Vector3.up * 0.56f, 20f, 1f, seed);
        Kit("Prop_Barrel_Large", root, R(-0.15f, -0.6f), 0f, 1.3f, seed);
    Edges:
        // low neon parapet edge (no collision: you can drop to the street)
        NoShadow(Box(dress, "Roof Edge Neon", new Vector3(c.x, h + 0.12f, min.z + 0.1f), new Vector3(max.x - min.x, 0.06f, 0.06f), nCyanSoft, false));
        NoShadow(Box(dress, "Roof Edge Neon", new Vector3(c.x, h + 0.12f, max.z - 0.1f), new Vector3(max.x - min.x, 0.06f, 0.06f), nCyanSoft, false));
        NoShadow(Box(dress, "Roof Edge Neon", new Vector3(min.x + 0.1f, h + 0.12f, c.z), new Vector3(0.06f, 0.06f, max.z - min.z), nCyanSoft, false));
        NoShadow(Box(dress, "Roof Edge Neon", new Vector3(max.x - 0.1f, h + 0.12f, c.z), new Vector3(0.06f, 0.06f, max.z - min.z), nCyanSoft, false));
    }

    static void TowerCrown(Transform root, Vector3 c, Vector3 size, float h, int seed)
    {
        // setback crown + neon band + beacon
        var crown = Box(root, "Tower Crown", new Vector3(c.x, h + 3f, c.z), new Vector3(size.x * 0.6f, 6f, size.z * 0.6f), facadeMat, false);
        var mpb = new MaterialPropertyBlock();
        mpb.SetFloat("_Seed", seed * 5.1f);
        mpb.SetFloat("_Density", 0.3f);
        mpb.SetFloat("_Pal", Mathf.Abs(seed) % 3);
        crown.GetComponent<Renderer>().SetPropertyBlock(mpb);
        // neon rim along the roof edge (a frame, not a lit slab over the whole roof)
        var rimMat = NeonPalette[seed % NeonPalette.Length] == NeonPalette[1] ? nMagenta : nCyanSoft;
        foreach (var s in new[] { -1f, 1f })
        {
            NoShadow(Box(root, "Crown Neon", new Vector3(c.x, h + 0.2f, c.z + s * (size.z * 0.5f + 0.05f)), new Vector3(size.x + 0.2f, 0.22f, 0.14f), rimMat, false));
            NoShadow(Box(root, "Crown Neon", new Vector3(c.x + s * (size.x * 0.5f + 0.05f), h + 0.2f, c.z), new Vector3(0.14f, 0.22f, size.z + 0.2f), rimMat, false));
        }
        NoShadow(Box(dress, "Beacon", new Vector3(c.x, h + 8f, c.z), Vector3.one * 0.6f, nRed, false));
        for (int k = 0; k < 3; k++)
        {
            Vector3 hp = new Vector3(c.x + (k - 1) * size.x * 0.28f, h + 6f, c.z + ((k % 2) * 2 - 1) * size.z * 0.15f);
            Kit("Prop_Vent_Big", root, hp, k * 90f, 2.2f, seed + k);
            Box(dress, "Crown Antenna", hp + new Vector3(1.5f, 3f, 1.5f), new Vector3(0.12f, 6f, 0.12f), mDarkMetal, false);
            NoShadow(Box(dress, "Antenna Beacon", hp + new Vector3(1.5f, 6.1f, 1.5f), Vector3.one * 0.25f, nRed, false));
        }
        Cyl(dress, "Crown Tank", new Vector3(c.x - size.x * 0.2f, h + 7.5f, c.z - size.z * 0.18f), 1.6f, 3f, mPanel);
        Box(dress, "Tower Mast", new Vector3(c.x, h + 7f, c.z), new Vector3(0.3f, 2f, 0.3f), mDarkMetal, false);
    }

    // ================================================================== street clutter

    static void CityClutter(int g)
    {
        var root = Group(dress, "Street Clutter " + "NESW"[g]);
        // crate / barrel stacks tucked against the building line (both avenue sidewalks)
        foreach (var (x, z) in new[] { (10.2f, 47.5f), (-10.2f, 53f), (10.2f, 91f), (-10.2f, 90f), (10.3f, 33f), (-10.3f, 38f) })
        {
            Vector3 p = Rot(new Vector3(x, 0.16f, z), g);
            float yaw = g * 90f + (x > 0 ? 90f : -90f);
            Kit(((int)z % 2 == 0) ? "Prop_Crate4" : "Prop_Crate3", root, p, yaw + 8f, 1f, g);
            Kit("Prop_Barrel_Large", root, p + Rot(new Vector3(0f, 0f, 1.4f), g), 0f, 1.2f, g + 1);
            Box(geo, "Clutter Collider", p + Vector3.up * 0.6f + Rot(new Vector3(0f, 0f, 0.6f), g), Scale(g, new Vector3(1.3f, 1.2f, 2.6f)), mDarkMetal).GetComponent<Renderer>().enabled = false;
        }
        // cross streets: parked cargo containers and barriers (cover for flanking)
        foreach (var (x, z, yaw) in new[] { (50f, 70f, 0f), (47.5f, 30f, 0f), (70f, 50f, 90f), (30f, 52.5f, 90f) })
        {
            Vector3 p = Rot(new Vector3(x, 0f, z), g);
            float yw = g * 90f + yaw;
            var cont = Box(geo, "Cargo Container", p + Vector3.up * 1.3f, Vector3.one, Lit("Container" + (g % 3), g % 3 == 0 ? new Color(0.35f, 0.08f, 0.06f) : g % 3 == 1 ? new Color(0.06f, 0.18f, 0.3f) : new Color(0.3f, 0.22f, 0.05f), 0.6f, 0.4f), true, false, new Vector3(0f, yw, 0f));
            cont.transform.localScale = new Vector3(2.5f, 2.6f, 6.1f);
            for (int k = -2; k <= 2; k++)
                Box(dress, "Container Rib", p + Quaternion.Euler(0f, yw, 0f) * new Vector3(1.27f, 1.3f, k * 1.2f), new Vector3(0.06f, 2.5f, 0.12f), mDarkMetal, false, false, new Vector3(0f, yw, 0f));
            NoShadow(Box(dress, "Container Tag", p + Quaternion.Euler(0f, yw, 0f) * new Vector3(1.29f, 2f, 0f), new Vector3(0.03f, 0.35f, 2.2f), g % 2 == 0 ? nCyanSoft : nAmber, false, false, new Vector3(0f, yw, 0f)));
        }
        // vertical pipe runs + wall lights on the inner building corners facing the plaza
        foreach (var (x, z) in new[] { (11.4f, 32.4f), (32.4f, 11.4f) })
        {
            Vector3 p = Rot(new Vector3(x, 0f, z), g);
            Kit("Column_Pipes", root, p, g * 90f + 45f, new Vector3(1f, 1.2f, 1f), g);
            Kit("Prop_Light_Wide", root, p + Vector3.up * 5f, g * 90f + 225f, 1.2f, g);
        }
        // floor lights along the plaza mouth
        foreach (float s in new[] { -1f, 1f })
            for (int k = 0; k < 3; k++)
                Kit("Prop_Light_Floor", root, Rot(new Vector3(s * 7.6f, 0.02f, 34f + k * 4f), g), g * 90f, 1f, k);
    }

    // ================================================================== vertical links

    static void CityStairTower(int g)
    {
        // square spiral ramp around a core in the plaza corner: ground -> 4 -> 8 -> 12 (roof ring)
        var root = Group(geo, "Stair Tower " + "NESW"[g]);
        Vector3 c = Rot(new Vector3(24f, 0f, 24f), g);
        Box(root, "Tower Core", c + Vector3.up * (RoofY * 0.5f), new Vector3(6f, RoofY, 6f), mDarkMetal);
        NoShadow(Box(dress, "Tower Core Neon", c + Vector3.up * RoofY * 0.5f + Rot(new Vector3(0f, 0f, -3.02f), g), Scale(g, new Vector3(0.3f, RoofY - 1f, 0.05f)), nMagenta, false));
        // modular facade wrapped around the core (one bay per side, 4 storeys)
        Vector3 q0 = c + new Vector3(-3f, 0f, -3f), q1 = c + new Vector3(3f, 0f, -3f), q2 = c + new Vector3(3f, 0f, 3f), q3 = c + new Vector3(-3f, 0f, 3f);
        FacadeRow(root, q0, q1, Vector3.back, 0f, 4, g * 3, g % 3, "t_roof");
        FacadeRow(root, q1, q2, Vector3.right, 0f, 4, g * 3 + 1, g % 3, "t_roof");
        FacadeRow(root, q2, q3, Vector3.forward, 0f, 4, g * 3 + 2, g % 3, "t_roof");
        FacadeRow(root, q3, q0, Vector3.left, 0f, 4, g * 3 + 3, g % 3, "t_roof");
        Vector3 L(float x, float z) => c + Rot(new Vector3(x, 0f, z), g);
        // P0 (plaza side) -> P3 -> P2 -> P1 (roof side)
        Vector3 p0 = L(-4.5f, -4.5f), p3 = L(4.5f, -4.5f), p2 = L(4.5f, 4.5f), p1 = L(-4.5f, 4.5f);
        // ramps meet the 3.4 m landings at their edges (flush), not their centres (that left a 0.76 m step)
        const float landHalf = 1.7f;
        Vector3 d1 = (p3 - p0).normalized, d2 = (p2 - p3).normalized, d3 = (p1 - p2).normalized;
        Ramp(geo, "Tower Ramp 1", p0, p3 - d1 * landHalf + Vector3.up * 4f, 3.2f, mGrate);
        Ramp(geo, "Tower Ramp 2", p3 + d2 * landHalf + Vector3.up * 4f, p2 - d2 * landHalf + Vector3.up * 8f, 3.2f, mGrate);
        Ramp(geo, "Tower Ramp 3", p2 + d3 * landHalf + Vector3.up * 8f, p1 - d3 * landHalf + Vector3.up * RoofY, 3.2f, mGrate);
        foreach (var (p, y) in new[] { (p3, 4f), (p2, 8f), (p1, RoofY) })
        {
            var land = Box(geo, "Tower Landing", p + Vector3.up * (y - 0.3f), new Vector3(3.4f, 0.6f, 3.4f), mGrate, true, true);
            NoShadow(Box(dress, "Landing Light", p + Vector3.up * (y - 0.62f), new Vector3(2.4f, 0.05f, 2.4f), nAmber, false));
        }
        // bridge from the top landing onto the A roof (z 32)
        Vector3 top = p1 + Vector3.up * RoofY;
        Vector3 roofEdge = Rot(new Vector3(19.5f, RoofY, 32.5f), g);
        var bridge = Box(geo, "Tower Bridge", (top + roofEdge) * 0.5f + Vector3.down * 0.3f, Scale(g, new Vector3(3.4f, 0.6f, Vector3.Distance(top, roofEdge) + 1f)), mGrate, true, true);
        Label(dress, "屋上 // ROOF", top + Vector3.up * 2.2f + Rot(new Vector3(0f, 0f, -1.8f), g), g * 90f + 180f, 3f, new Color(1f, 0.8f, 0.3f)).font = krFont;
    }

    // street -> roof grav-lifts on the ring road: fast vertical routes onto the walkable A / B roofs,
    // each marked by a tall holo beacon so they read from across the district
    static void CityGravLifts(int g)
    {
        var lifts = new[]
        {
            (from: new Vector3(50f, 0f, 22f), to: new Vector3(37.5f, RoofY, 22f), name: "B"),
            (from: new Vector3(27f, 0f, 50f), to: new Vector3(27f, RoofY, 38.5f), name: "A"),
        };
        foreach (var l in lifts)
        {
            Vector3 p = Rot(l.from, g);
            MakeJumpPad(p, Rot(l.to, g), 4.5f, $"Grav Lift Ring To {l.name} {"NESW"[g]}");
            var beacon = Mat("HoloAmberBeacon", Shader.Find("NightOwl/Hologram"), m => { m.SetColor("_Color", new Color(1f, 0.55f, 0.12f)); m.SetFloat("_Intensity", 0.05f); m.SetFloat("_Scan", 30f); m.SetFloat("_ScrollY", -1.2f); });
            NoShadow(Cyl(dress, "Lift Beacon", p + Vector3.up * 9f, 0.35f, 18f, beacon));
        }
    }

    static void CitySkybridge(int g)
    {
        // bridges the avenue between the NW-A and NE-A roofs (rotated per avenue)
        var root = Group(geo, "Skybridge " + "NESW"[g]);
        float z = 38f;
        Box(root, "Skybridge Deck", Rot(new Vector3(0f, RoofY - 0.3f, z), g), Scale(g, new Vector3(Walk * 2f + 1f, 0.6f, 6f)), mDeck, true, true);
        Box(root, "Skybridge Truss", Rot(new Vector3(0f, RoofY - 1.2f, z), g), Scale(g, new Vector3(Walk * 2f, 1f, 0.6f)), mDarkMetal, false);
        foreach (float s in new[] { -1f, 1f })
        {
            Rail(dress, Rot(new Vector3(-Walk, RoofY, z + s * 3f), g), Rot(new Vector3(Walk, RoofY, z + s * 3f), g), s < 0 ? nCyan : nMagenta);
            NoShadow(Box(dress, "Skybridge Under Neon", Rot(new Vector3(0f, RoofY - 0.62f, z + s * 2.9f), g), Scale(g, new Vector3(Walk * 2f, 0.06f, 0.06f)), s < 0 ? nCyan : nMagenta, false));
        }
        for (int i = -2; i <= 2; i++)
            Kit("Platform_Window_Thin", root, Rot(new Vector3(i * 4f, RoofY + 0.01f, z), g), g * 90f + 90f, 1f, i + 3);
    }

    // ================================================================== gates & boundary

    static void CityGate(int g)
    {
        // open sector arch: the avenue continues into the outer district (the blast doors live at the outer breach)
        var root = Group(dress, "Inner Arch " + "NESW"[g]);
        float gz = MapHalf;
        Box(geo, "Arch Pillar L", Rot(new Vector3(-9.6f, 7f, gz), g), Scale(g, new Vector3(3.2f, 14f, 3f)), mDarkMetal);
        Box(geo, "Arch Pillar R", Rot(new Vector3(9.6f, 7f, gz), g), Scale(g, new Vector3(3.2f, 14f, 3f)), mDarkMetal);
        Box(geo, "Arch Lintel", Rot(new Vector3(0f, 12.4f, gz), g), Scale(g, new Vector3(16f, 3.2f, 3f)), mDarkMetal);
        NoShadow(Box(root, "Arch Neon Top", Rot(new Vector3(0f, 10.9f, gz - 1.55f), g), Scale(g, new Vector3(16f, 0.14f, 0.1f)), nCyan, false));
        foreach (float s in new[] { -1f, 1f }) NoShadow(Box(root, "Arch Neon Side", Rot(new Vector3(s * 7.9f, 5.4f, gz - 1.55f), g), Scale(g, new Vector3(0.14f, 10.8f, 0.1f)), nCyan, false));
        string[] outer = { "蒸気鋳造所 FOUNDRY", "달동네 TERRACES", "第七埠頭 DOCKS", "操車場 RAIL YARD" };
        var l = Label(root, $"SECTOR 7  ▶  {outer[g]}", Rot(new Vector3(0f, 15.6f, gz - 1.7f), g), g * 90f, 8f, new Color(0.4f, 0.95f, 1f));
        if (krFont != null) l.font = krFont;
        foreach (float s in new[] { -1f, 1f })
        {
            Cyl(root, "Vent", Rot(new Vector3(s * 12.5f, 0.3f, gz - 3f), g), 0.9f, 0.6f, mBrass);
            NoShadow(Cyl(root, "Vent Glow", Rot(new Vector3(s * 12.5f, 0.62f, gz - 3f), g), 0.65f, 0.04f, nAmber));
        }
    }

    static void CityBoundary()
    {
        // inner sector wall: 9 m high so the outer districts stay in view from the rooftops,
        // with open archways where the cross streets (x = +-50) continue into the districts
        float h = 9f;
        for (int g = 0; g < 4; g++)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                float a0 = 11.2f, a1 = RingIn - 2f, b0 = RingOut + 2f, b1 = MapHalf + 4f;
                Box(geo, "Sector Wall", Rot(new Vector3(s * (a0 + a1) * 0.5f, h * 0.5f, MapHalf + 1f), g), Scale(g, new Vector3(a1 - a0, h, 2f)), mWall);
                Box(geo, "Sector Wall", Rot(new Vector3(s * (b0 + b1) * 0.5f, h * 0.5f, MapHalf + 1f), g), Scale(g, new Vector3(b1 - b0, h, 2f)), mWall);
                // archway over the cross street
                Box(geo, "Arch Lintel", Rot(new Vector3(s * (RingIn + RingOut) * 0.5f, h - 1.2f, MapHalf + 1f), g), Scale(g, new Vector3(RingOut - RingIn + 4f, 2.4f, 2.4f)), mDarkMetal);
                NoShadow(Box(dress, "Arch Neon", Rot(new Vector3(s * (RingIn + RingOut) * 0.5f, h - 2.5f, MapHalf - 0.25f), g), Scale(g, new Vector3(RingOut - RingIn, 0.12f, 0.1f)), nAmber, false));
                var al = Label(dress, "外郭  //  OUTER DISTRICT", Rot(new Vector3(s * (RingIn + RingOut) * 0.5f, h - 1.2f, MapHalf - 0.3f), g), g * 90f, 4f, new Color(1f, 0.75f, 0.3f));
                al.font = krFont;
                // wall top: neon trim + hazard
                NoShadow(Box(dress, "Wall Crest", Rot(new Vector3(s * (a0 + b1) * 0.5f, h + 0.06f, MapHalf + 1f), g), Scale(g, new Vector3(b1 - a0, 0.12f, 2.05f)), mHazard, false));
            }
        }
    }

    // ================================================================== gameplay placements

    static void CityPads()
    {
        var positions = new List<Vector3>();
        foreach (var c in new[] { new Vector3(-7f, DaisY, 7f), new Vector3(7f, DaisY, 7f), new Vector3(7f, DaisY, -7f), new Vector3(-7f, DaisY, -7f) }) positions.Add(c);
        for (int g = 0; g < 4; g++)
        {
            positions.Add(Rot(new Vector3(12f, 0.02f, 26f), g));
            positions.Add(Rot(new Vector3(-12f, 0.02f, 26f), g));
        }
        for (int g = 0; g < 4; g++) positions.Add(Rot(new Vector3(38f, RoofY, 38f), g));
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
        }
    }

    static void CityRoutes()
    {
        string[] names = { "North", "East", "South", "West" };
        for (int g = 0; g < 4; g++)
        {
            var routeGo = new GameObject(names[g] + " Gate Route");
            routeGo.transform.SetParent(routesRoot, false);
            Vector3[] pts =
            {
                new Vector3(0f, 0.3f, BreachZ - 2f),
                new Vector3(1.5f, 0.2f, 198f),
                new Vector3(-1.5f, 0.2f, 164f),
                new Vector3(1f, 0.2f, 128f),
                new Vector3(0f, 0.2f, MapHalf - 3.4f),
                new Vector3(-2f, 0.2f, 72f),
                new Vector3(2f, 0.2f, 50f),
                new Vector3(0f, 0.2f, 32f),
                new Vector3(0f, 0.2f, 24f),
                new Vector3(0f, DaisY + 0.2f, 10.5f),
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
            routeGo.AddComponent<EnemyRoute>().Configure(spawn, wps.ToArray(), null);
        }
    }

    static void CityHQ()
    {
        // command deck on the SW-A roof (the player's home): consoles, armory kiosk, grav-lifts to the dais
        var root = Group(dress, "NightOwl HQ");
        Vector3 c = new Vector3(-27.5f, RoofY, -38f);
        // dark wall: the pale corrugated panel washed out under the deck lights and swallowed the sign and screens
        Box(root, "HQ Screen Wall", c + new Vector3(0f, 3f, -5.6f), new Vector3(30f, 6f, 0.6f), mDarkMetal);
        for (int i = 0; i < 5; i++)
        {
            float x = -10f + i * 5f;
            // desk with three monitors (Tools/models/landmarks.py), facing the deck; the old box keeps only its collider
            Hide(Box(root, "HQ Console", c + new Vector3(x, 0.6f, -4.3f), new Vector3(3.6f, 1.2f, 1.2f), mDarkMetal));
            PropModel("Landmarks/hq_console.bbmodel", root, c + new Vector3(x, 0f, -4.3f), Quaternion.Euler(0f, 180f, 0f));
            var scr = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(scr.GetComponent<Collider>());
            scr.name = "HQ Screen";
            scr.transform.SetParent(root, false);
            scr.transform.position = c + new Vector3(x, 2.5f, -5.27f);
            scr.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            scr.transform.localScale = new Vector3(3.8f, 2.1f, 1f);
            scr.GetComponent<Renderer>().sharedMaterial = i == 2 ? cityArtKey : i == 1 ? cityArtMina : i == 3 ? cityArtRaven : i == 0 ? holoCyan : holoMagenta;
            NoShadow(scr);
            NoShadow(Box(root, "HQ Screen Frame", c + new Vector3(x, 1.4f, -5.2f), new Vector3(3.9f, 0.08f, 0.1f), i % 2 == 0 ? nCyan : nMagenta, false));
        }
        // a real sign board behind the lettering; latin only, the kanji line was a smear at the 360p pixel target
        Box(root, "HQ Sign Board", c + new Vector3(0f, 5.15f, -5.28f), new Vector3(20f, 1.9f, 0.02f), mDarkMetal, false);
        foreach (float sy in new[] { 4.22f, 6.08f })
            NoShadow(Box(root, "HQ Sign Trim", c + new Vector3(0f, sy, -5.27f), new Vector3(20f, 0.07f, 0.03f), nAmber, false));
        Label(root, "NIGHT OWL  //  HQ", c + new Vector3(0f, 5.2f, -5.25f), 180f, 14f, new Color(1f, 0.7f, 0.25f)).font = krFont;
        var kiosk = Group(root, "Armory Kiosk");
        Vector3 kp = new Vector3(-34f, RoofY, -41.5f);
        Box(kiosk, "Kiosk Body", kp + new Vector3(0f, 1.1f, -0.6f), new Vector3(3.4f, 2.2f, 1.2f), mDarkMetal);
        NoShadow(Box(kiosk, "Kiosk Screen", kp + new Vector3(0f, 1.6f, 0.02f), new Vector3(2.8f, 1.2f, 0.05f), holoCyan, false));
        Label(kiosk, "ARMORY  [E]", kp + new Vector3(0f, 2.9f, 0.05f), 180f, 8f, new Color(0.3f, 0.95f, 1f));
        HQDeckDress(root);
        MakeJumpPad(new Vector3(-16f, RoofY, -34f), new Vector3(-2f, DaisY, -7.5f), 5f, "Grav Lift HQ To Core");
        MakeJumpPad(new Vector3(-3.5f, DaisY, -9f), new Vector3(-20f, RoofY, -37f), 6f, "Grav Lift Core To HQ");
    }

    static void CityMonorail()
    {
        var root = Group(dress, "Monorail");
        float y = 21f, z = -50f;
        Box(root, "Monorail Beam", new Vector3(0f, y, z), new Vector3(OuterHalf * 2f + 40f, 1.2f, 2.4f), mDarkMetal, false);
        NoShadow(Box(root, "Monorail Neon", new Vector3(0f, y - 0.62f, z + 1.22f), new Vector3(OuterHalf * 2f + 40f, 0.08f, 0.08f), nMagenta, false));
        NoShadow(Box(root, "Monorail Neon B", new Vector3(0f, y - 0.62f, z - 1.22f), new Vector3(OuterHalf * 2f + 40f, 0.08f, 0.08f), nCyan, false));
        foreach (float x in new[] { -80f, -62f, -26f, 26f, 62f, 80f })
        {
            foreach (float s in new[] { -1f, 1f })
                Box(geo, "Monorail Pillar", new Vector3(x, y * 0.5f, z + s * 3.2f), new Vector3(0.9f, y, 0.9f), mDarkMetal);
            Box(dress, "Monorail Crossbeam", new Vector3(x, y - 1.2f, z), new Vector3(1f, 0.8f, 7.4f), mDarkMetal, false);
            NoShadow(Box(dress, "Pillar Neon", new Vector3(x, y * 0.5f, z - 3.66f), new Vector3(0.1f, y - 2f, 0.05f), nCyanSoft, false));
        }
        var train = Group(root, "Monorail Train");
        train.position = new Vector3(-160f, y + 1.9f, z);
        var trainWin = Neon("TrainWindow", new Color(1f, 0.8f, 0.5f), 1.6f);
        string[] cars = { "monorail_trainEnd", "monorail_trainPassenger", "monorail_trainFront" };
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = train.position + new Vector3(i * 12.5f, 0f, 0f);
            if (SpaceKit(cars[i], train, p + Vector3.down * 1.4f, Quaternion.Euler(0f, 90f, 0f), new Vector3(3.2f, 3.4f, 12.4f), mPanel, Lit("TrainTrimTeal", new Color(0.05f, 0.16f, 0.18f), 0.7f, 0.6f), trainWin, true) != null) continue;
            Box(train, "Car", p, new Vector3(12f, 2.6f, 3f), mPanel, false);
            NoShadow(Box(train, "Car Windows", p + new Vector3(0f, 0.3f, 1.52f), new Vector3(11f, 0.9f, 0.05f), Neon("TrainWindow", new Color(1f, 0.8f, 0.5f), 1.6f), false));
            NoShadow(Box(train, "Car Windows B", p + new Vector3(0f, 0.3f, -1.52f), new Vector3(11f, 0.9f, 0.05f), Neon("TrainWindow", new Color(1f, 0.8f, 0.5f), 1.6f), false));
            NoShadow(Box(train, "Car Stripe", p + new Vector3(0f, -0.9f, 1.52f), new Vector3(12f, 0.12f, 0.06f), nCyan, false));
        }
    }

    static void CityFarSkyline()
    {
        var holos = new[] { holoCyan, holoMagenta, holoRed, cityArtKey, cityArtMina, cityArtRaven };
        for (int ring = 0; ring < 3; ring++)
        {
            float rMin = OuterHalf + 45f + ring * 60f, rMax = rMin + 45f;
            int n = 26 + ring * 12;
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value * 0.6f) / n * Mathf.PI * 2f;
                float r = Random.Range(rMin, rMax);
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = Random.Range(70f, 160f) + ring * Random.Range(20f, 90f);
                float w = Random.Range(12f, 26f), d = Random.Range(12f, 26f);
                var tower = Box(city, "Tower", p + Vector3.up * (h * 0.5f - 5f), new Vector3(w, h, d), cityMat, false, false, new Vector3(0f, Random.Range(0f, 90f), 0f));
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Seed", Random.Range(0f, 100f));
                mpb.SetFloat("_Density", Random.Range(0.2f, 0.5f));
                tower.GetComponent<Renderer>().SetPropertyBlock(mpb);
                tower.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                // setback tier and/or spire so the skyline is not a row of plain boxes (own generator: the
                // global Random sequence the rest of the city is laid out from stays unchanged)
                var tr = new System.Random(ring * 977 + i * 31);
                float top = h - 5f;
                if (tr.NextDouble() < 0.65)
                {
                    float th = 10f + (float)tr.NextDouble() * 24f, k = 0.55f + (float)tr.NextDouble() * 0.2f;
                    var tier = Box(city, "Tower", p + Vector3.up * (top + th * 0.5f), new Vector3(w * k, th, d * k), cityMat, false, false, tower.transform.eulerAngles);
                    tier.GetComponent<Renderer>().SetPropertyBlock(mpb);
                    tier.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    top += th;
                }
                if (tr.NextDouble() < 0.4)
                {
                    float sh = 8f + (float)tr.NextDouble() * 18f;
                    NoShadow(Box(city, "Spire", p + Vector3.up * (top + sh * 0.5f), new Vector3(0.9f, sh, 0.9f), mDarkMetal, false));
                    top += sh;
                }
                NoShadow(Box(city, "Beacon", p + Vector3.up * (top + 1f), new Vector3(0.8f, 0.8f, 0.8f), nRed, false));
                if (ring < 2 && Random.value < 0.5f)
                {
                    var bb = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(bb.GetComponent<Collider>());
                    bb.name = "Holo Billboard";
                    bb.transform.SetParent(city, false);
                    Vector3 toCenter = (-p).normalized;
                    bb.transform.position = p + toCenter * (Mathf.Max(w, d) * 0.55f + 0.5f) + Vector3.up * Random.Range(h * 0.35f, h * 0.8f);
                    bb.transform.rotation = Quaternion.LookRotation(-toCenter);
                    float bw = Random.Range(10f, 20f);
                    bb.transform.localScale = new Vector3(bw, bw * Random.Range(0.5f, 1.4f), 1f);
                    bb.GetComponent<Renderer>().sharedMaterial = Random.value < 0.75f ? AdMat() : holos[Random.Range(0, holos.Length)];
                    NoShadow(bb);
                }
            }
        }
    }

    static void CityLighting()
    {
        var moon = new GameObject("Moonlight").AddComponent<Light>();
        moon.transform.SetParent(lights, false);
        moon.type = LightType.Directional;
        moon.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        moon.color = new Color(0.62f, 0.66f, 0.85f);
        moon.intensity = 0.22f;   // a dim rim: the street's light comes from the signs (NeonSpill)
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.75f;
        AddLight("Reactor Light", new Vector3(0f, DaisY + 4f, 0f), new Color(0.45f, 0.8f, 0.95f), 30f, 1.4f, LightShadows.None);
        for (int g = 0; g < 4; g++)
        {
            AddLight("Gate Red " + g, Rot(new Vector3(0f, 6f, MapHalf - 5f), g), new Color(1f, 0.45f, 0.25f), 24f, 1.2f, LightShadows.None);
            AddLight("Plaza Wash " + g, Rot(new Vector3(20f, 8f, 20f), g), g % 2 == 0 ? new Color(0.9f, 0.45f, 0.65f) : new Color(0.45f, 0.7f, 0.9f), 26f, 1f, LightShadows.None);
        }
        foreach (var l in lights.GetComponentsInChildren<Light>())
            if (l.type == LightType.Point && l.name.StartsWith("Plaza Wash")) l.renderMode = LightRenderMode.ForceVertex;
        var probeGo = new GameObject("City Reflection Probe");
        probeGo.transform.SetParent(lights, false);
        probeGo.transform.position = new Vector3(0f, 8f, 0f);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.size = new Vector3(OuterHalf * 2f, 80f, OuterHalf * 2f);
        probe.center = new Vector3(0f, 12f, 0f);
        probe.boxProjection = true;
        probe.resolution = 256;
        probe.intensity = 0.6f;
        probe.farClipPlane = 500f;
        NeonSpill(lights.parent);
    }

    // Real light from the neon: every emissive sign, lantern, stall strip and hologram board near street level
    // is summed into 3 m cells and each cell becomes one point light in the cell's glow colour, so the colour
    // lands on walls, wet asphalt and people instead of staying on the sign (needs the deferred camera, NOPixel).
    static void NeonSpill(Transform root)
    {
        var glow = new Dictionary<(Mesh, int, Material), Color>();
        var emitters = new List<(Vector3 pos, Color col, float power)>();
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.transform.IsChildOf(city)) continue;
            var mf = r.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) continue;
            var mats = r.sharedMaterials;
            for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
            {
                if (mats[s] == null || !Spills(mats[s])) continue;
                if (!glow.TryGetValue((mesh, s, mats[s]), out var e)) glow[(mesh, s, mats[s])] = e = GlowOf(mats[s], mesh, s);
                float lum = e.r * 0.3f + e.g * 0.59f + e.b * 0.11f;
                float max = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
                // only saturated neon throws light: white shop light and lamps washed whole streets to grey-white
                if (lum < 0.15f || max <= 0f || (max - Mathf.Min(e.r, Mathf.Min(e.g, e.b))) / max < 0.45f) continue;
                var sb = mesh.GetSubMesh(s).bounds;
                Vector3 c = r.transform.TransformPoint(sb.center);
                if (c.y > 30f || Mathf.Abs(c.x) > OuterHalf + 4f || Mathf.Abs(c.z) > OuterHalf + 4f) continue;
                Vector3 d = Vector3.Scale(sb.size, r.transform.lossyScale);
                float x = Mathf.Abs(d.x), y = Mathf.Abs(d.y), z = Mathf.Abs(d.z);
                float face = Mathf.Max(x * y, Mathf.Max(y * z, x * z));   // the sign's broad face
                emitters.Add((c, e, lum * Mathf.Max(face, 0.02f)));
            }
        }
        // one light per (cell, hue sextant) so neighbouring pink and cyan signs keep their own colour instead of
        // averaging to white; coarser cells if the city would need too many lights
        var cells = new Dictionary<(Vector3Int, int), (Vector3 pos, Color col, float power)>();
        foreach (float cell in new[] { 3f, 4f, 5.5f })
        {
            cells.Clear();
            foreach (var (p, e, w) in emitters)
            {
                Color.RGBToHSV(e, out float hue, out _, out _);
                var k = (Vector3Int.FloorToInt(p / cell), (int)(hue * 6f) % 6);
                cells.TryGetValue(k, out var acc);
                cells[k] = (acc.pos + p * w, acc.col + e * w, acc.power + w);
            }
            if (cells.Count <= 1500) break;
        }
        // the 2000 strongest cells: the rest are single trim pieces whose own glow already reads
        var kept = new List<(Vector3 pos, Color col, float power)>(cells.Values);
        kept.Sort((a, b) => b.power.CompareTo(a.power));
        if (kept.Count > 2000) kept.RemoveRange(2000, kept.Count - 2000);
        var spill = Group(lights, "Neon Spill");
        foreach (var (p, e, w) in kept)
        {
            Color c = e / w;
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (max <= 0f) continue;
            float k = Mathf.Sqrt(w);
            var l = new GameObject("Neon Spill").AddComponent<Light>();
            l.transform.SetParent(spill, false);
            l.transform.position = p / w;
            l.type = LightType.Point;
            l.color = new Color(c.r / max, c.g / max, c.b / max);
            l.range = Mathf.Clamp(3f + 1.2f * k, 3.5f, 8f);
            l.intensity = Mathf.Clamp(1f + 0.5f * k, 1f, 3.2f);
            l.shadows = LightShadows.None;
            l.bounceIntensity = 0f;
            l.lightmapBakeType = LightmapBakeType.Realtime;
        }
        Debug.Log($"[NightOwl] neon spill: {emitters.Count} emitters -> {spill.childCount} lights");
    }

    // signs, shop fronts, stalls, lanterns, lamps, vending machines and ad boards light the street; trim strips, roof
    // edges and the facade kit's upper-floor windows stay glow-only (lighting all of them washed every block evenly)
    static readonly string[] GlowOnly = { "BB u_windows", "BB u_balcony", "BB u_utility", "BB t_", "BB c_plain" };
    static bool Spills(Material m)
    {
        foreach (var g in GlowOnly) if (m.name.StartsWith(g)) return false;
        return m.name.StartsWith("BB ") || m.shader.name == "NightOwl/Hologram" || IsSignNeon(m.name) || m.name.Contains("Lantern");
    }

    // what one submesh gives off: Standard emission (times the emission map's mean over the submesh's UVs, for the
    // cube models' glow parts) or a hologram board's tint
    static Color GlowOf(Material m, Mesh mesh, int sub)
    {
        if (m.shader.name == "NightOwl/Hologram")
            return m.GetColor("_Color") * Mathf.Clamp(m.GetFloat("_Intensity"), 0f, 1.5f);
        if (!m.IsKeywordEnabled("_EMISSION") || !m.HasProperty("_EmissionColor")) return Color.black;
        Color e = m.GetColor("_EmissionColor");
        if (m.GetTexture("_EmissionMap") is Texture2D map)
        {
            if (!map.isReadable) return e * 0.5f;
            var uv = mesh.uv;
            var tri = mesh.GetTriangles(sub);
            Color sum = Color.black;
            int n = 0;
            for (int i = 0; i + 2 < tri.Length; i += 3, n++)
                sum += map.GetPixelBilinear((uv[tri[i]].x + uv[tri[i + 1]].x + uv[tri[i + 2]].x) / 3f, (uv[tri[i]].y + uv[tri[i + 1]].y + uv[tri[i + 2]].y) / 3f);
            if (n > 0) e *= sum / n;
        }
        return e;
    }

    // camera poses for the automated showcase / screenshots
    static void CityPoses()
    {
        var root = Group(null, "Beauty Poses");
        void Pose(string name, Vector3 pos, Vector3 look)
        {
            var t = new GameObject("Beauty Pose " + name).transform;
            t.SetParent(root, false);
            t.position = pos;
            t.rotation = Quaternion.LookRotation(look - pos);
        }
        Pose("overview", new Vector3(-55f, 48f, -70f), new Vector3(0f, 4f, 0f));
        Pose("plaza", new Vector3(-20f, 3f, -26f), new Vector3(0f, 7f, 0f));
        Pose("north_avenue", new Vector3(-5f, 2.2f, 34f), new Vector3(2f, 4f, 90f));
        Pose("market_street", new Vector3(6f, 2f, 55f), new Vector3(-6f, 3f, 72f));
        Pose("street_props", new Vector3(2f, 2.4f, 58f), new Vector3(9f, 4.5f, 70f));   // avenue lamp at z 68 + facade signs, AC units, lantern strings
        Pose("rooftop_ring", new Vector3(41f, 14.5f, 35f), new Vector3(-20f, 12f, 38f));
        Pose("arcade", new Vector3(13f, 2f, 38.5f), new Vector3(40f, 2.5f, 37.5f));
        Pose("skybridge", new Vector3(-9f, 13.6f, 38f), new Vector3(12f, 12f, 38f));
        Pose("stair_tower", new Vector3(31f, 2.5f, 12f), new Vector3(22f, 7f, 26f));
        Pose("gate_east", new Vector3(70f, 3f, 5f), new Vector3(96f, 5f, 0f));
        Pose("monorail", new Vector3(-30f, 16f, -36f), new Vector3(10f, 21f, -50f));
        Pose("hq_deck", new Vector3(-27f, 14f, -41f), new Vector3(0f, 8f, 0f));
        Pose("hq_consoles", new Vector3(-27.5f, 15f, -30f), new Vector3(-27.5f, 13f, -43f));
        Pose("reactor_close", new Vector3(9f, 6.5f, -11f), new Vector3(0f, 8f, 0f));
        Pose("z_megacity", new Vector3(-150f, 95f, -190f), new Vector3(20f, 0f, 20f));
        Pose("z_topdown", new Vector3(0f, 430f, -60f), new Vector3(0f, 0f, 0f));
        Pose("z_foundry", new Vector3(-12f, 3f, 104f), new Vector3(10f, 12f, 175f));
        Pose("z_terraces", new Vector3(104f, 2.5f, 12f), new Vector3(170f, 10f, -20f));
        Pose("z_docks", new Vector3(12f, 4f, -104f), new Vector3(-50f, 8f, -205f));
        Pose("z_railyard", new Vector3(-104f, 13f, 12f), new Vector3(-200f, 6f, -10f));
        Pose("z_breach", new Vector3(6f, 3f, 200f), new Vector3(0f, 7f, 240f));
    }
}
