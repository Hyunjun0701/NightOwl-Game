using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class NightOwlQuaterniusCyberpunkShell
{
    const string RootName = "NightOwl Quaternius Cyberpunk Shell V1";
    const string MaterialFolder = "Assets/Art/Materials/CyberSteamDressing";
    const string KitRoot = "Assets/ThirdParty/Quaternius/ModularSciFiMegaKit/Modular SciFi MegaKit[Standard]/FBX";

    const string PanelDark = KitRoot + "/Platforms/Platform_DarkPlates.fbx";
    const string PanelMetal = KitRoot + "/Platforms/Platform_Metal2.fbx";
    const string PanelSquares = KitRoot + "/Platforms/Platform_Squares.fbx";
    const string RampWide = KitRoot + "/Platforms/Platform_Ramp_4Wide.fbx";
    const string StairsWide = KitRoot + "/Platforms/Platform_Stairs_4Wide.fbx";
    const string DoorFrameTall = KitRoot + "/Platforms/Door_Frame_SquareTall.fbx";
    const string DoorBlocked = KitRoot + "/Platforms/Door_Frame_Square_Blocked.fbx";
    const string WallAstra = KitRoot + "/Walls/WallAstra_Straight.fbx";
    const string WallWindow = KitRoot + "/Walls/WallAstra_Straight_Window.fbx";
    const string TopCables = KitRoot + "/Walls/TopCables_Straight_Hanging.fbx";
    const string ShortWallAccent = KitRoot + "/Walls/ShortWall_AccentStrip_Straight.fbx";
    const string ColumnAstra = KitRoot + "/Columns/Column_Astra.fbx";
    const string ColumnPipe = KitRoot + "/Columns/Column_Pipes.fbx";
    const string PropComputer = KitRoot + "/Props/Prop_Computer.fbx";
    const string PropLightWide = KitRoot + "/Props/Prop_Light_Wide.fbx";
    const string PropRail4 = KitRoot + "/Props/Prop_Rail_4.fbx";
    const string PropRailInclineLongL = KitRoot + "/Props/Prop_Rail_Incline_Long_L.fbx";
    const string PropRailInclineLongR = KitRoot + "/Props/Prop_Rail_Incline_Long_R.fbx";
    const string PropCable1 = KitRoot + "/Props/Prop_Cable_1.fbx";
    const string PropCable3 = KitRoot + "/Props/Prop_Cable_3.fbx";
    const string DecalLine = KitRoot + "/Decals/Decal_Line_Straight.fbx";
    const string DecalLogo = KitRoot + "/Decals/Decal_Logo.fbx";

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    [MenuItem("NightOwl/98. Legacy Quaternius Overlay (Do Not Use)")]
    public static void ApplyShell()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before applying the Quaternius cyberpunk shell.");
            return;
        }

        AssetDatabase.Refresh();
        EnsureMaterials();

        if (!CanLoad(PanelDark) || !CanLoad(WallAstra) || !CanLoad(DoorFrameTall))
        {
            EditorUtility.DisplayDialog(
                "NightOwl Quaternius Shell",
                "Quaternius Modular Sci-Fi MegaKit Standard was not found or Unity has not imported it yet.\n\nExpected folder:\n" +
                KitRoot,
                "OK");
            return;
        }

        DestroyNamedObject(RootName);

        Transform root = new GameObject(RootName).transform;

        ApplyDarkCyberBaseMaterials();
        BuildTiledFloorShell(root);
        BuildRampAndStairShell(root);
        BuildGateShell(root);
        BuildContainmentWallShell(root);
        BuildCoreReactorShell(root);
        BuildTurretCornerShell(root);
        BuildShopAndCommandShell(root);
        BuildDreamlikeNeonLayer(root);

        SetCollidersEnabled(root, false);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log("Applied Quaternius cyberpunk shell. Gameplay blockout geometry was preserved; imported models are decorative and non-colliding.");
    }

    [MenuItem("NightOwl/99. Remove Legacy Quaternius Overlay")]
    public static void RemoveShell()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before removing the Quaternius cyberpunk shell.");
            return;
        }

        DestroyNamedObject(RootName);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Removed NightOwl Quaternius cyberpunk shell only. Gameplay blockout geometry was not touched.");
    }

    static void BuildTiledFloorShell(Transform root)
    {
        Transform group = CreateGroup("Tiled Sci-Fi Floor And Platform Skin", root);

        TileTarget(group, "Lower Kill Ring Floor", PanelDark, 6f, 0.06f, 0.28f, 13);

        string[] galleryTargets =
        {
            "North Upper Machine Gallery",
            "South Upper Machine Gallery",
            "East Upper Machine Gallery",
            "West Upper Machine Gallery",
            "Upper Core Defense Platform",
            "Player High Command Deck",
            "North Level 2 Core Bridge",
            "South Level 2 Core Bridge",
            "East Level 2 Core Bridge",
            "West Level 2 Core Bridge",
        };

        foreach (string target in galleryTargets)
            TileTarget(group, target, PanelMetal, 4f, 0.08f, 0.24f, 9);
    }

    static void BuildRampAndStairShell(Transform root)
    {
        Transform group = CreateGroup("Quaternius Ramp Stair And Rail Skin", root);

        string[] ramps =
        {
            "North Gate Ascent Ramp To Level 2",
            "South Gate Ascent Ramp To Level 2",
            "East Gate Ascent Ramp To Level 2",
            "West Gate Ascent Ramp To Level 2",
            "North Level 2 Ascent Ramp To Upper Core",
            "South Level 2 Ascent Ramp To Upper Core",
            "East Level 2 Ascent Ramp To Upper Core",
            "West Level 2 Ascent Ramp To Upper Core",
        };

        foreach (string rampName in ramps)
        {
            Transform target = GameObject.Find(rampName)?.transform;
            if (target == null)
                continue;

            Bounds bounds = GetWorldBounds(target.gameObject);
            Vector3 size = bounds.size;
            string rampModel = rampName.Contains("Gate Ascent") ? StairsWide : RampWide;
            Vector3 shellSize = new Vector3(Mathf.Max(2f, size.x), Mathf.Max(0.35f, size.y), Mathf.Max(2f, size.z));

            InstantiateFitted(
                $"{rampName} Quaternius Step Skin",
                rampModel,
                group,
                bounds.center + target.up * 0.28f,
                target.rotation,
                shellSize);

            AddRampRail($"{rampName} Left Rail", target, group, -0.58f);
            AddRampRail($"{rampName} Right Rail", target, group, 0.58f);
        }
    }

    static void AddRampRail(string name, Transform target, Transform parent, float side)
    {
        Bounds bounds = GetWorldBounds(target.gameObject);
        Vector3 sideOffset = target.right * (Mathf.Max(bounds.size.x, bounds.size.z) * 0.18f * side);
        string railModel = side < 0f ? PropRailInclineLongL : PropRailInclineLongR;

        InstantiateFitted(
            name,
            railModel,
            parent,
            bounds.center + sideOffset + target.up * 0.92f,
            target.rotation,
            new Vector3(0.5f, 1.2f, Mathf.Max(bounds.size.x, bounds.size.z)));
    }

    static void BuildGateShell(Transform root)
    {
        Transform group = CreateGroup("Quaternius Red Breach Gate Shells", root);

        AddGate(group, "North", new Vector3(0f, 2.2f, 38.25f), Quaternion.Euler(0f, 180f, 0f), new Vector3(13f, 6.2f, 3.2f));
        AddGate(group, "South", new Vector3(0f, 2.2f, -38.25f), Quaternion.identity, new Vector3(13f, 6.2f, 3.2f));
        AddGate(group, "East", new Vector3(38.25f, 2.2f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector3(13f, 6.2f, 3.2f));
        AddGate(group, "West", new Vector3(-38.25f, 2.2f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(13f, 6.2f, 3.2f));
    }

    static void AddGate(Transform parent, string direction, Vector3 position, Quaternion rotation, Vector3 size)
    {
        Transform gate = CreateGroup($"Gate {direction} Quaternius Breach Portal", parent);
        gate.SetPositionAndRotation(position, rotation);

        InstantiateFitted("Outer Door Frame", DoorFrameTall, gate, position, rotation, size);
        InstantiateFitted("Blocked Inner Mechanism", DoorBlocked, gate, position + rotation * Vector3.forward * 0.35f, rotation, new Vector3(size.x * 0.78f, size.y * 0.82f, 1.2f));
        CreateCube("Red Breach Energy Plane", gate, position + rotation * Vector3.forward * -0.1f, new Vector3(size.x * 0.68f, size.y * 0.56f, 0.08f), "NightOwl_Quaternius_RedGlow", rotation);
        CreateCube("Cyan Diagnostic Header", gate, position + rotation * new Vector3(0f, size.y * 0.48f, -0.12f), new Vector3(size.x * 0.72f, 0.12f, 0.12f), "NightOwl_Quaternius_CyanGlow", rotation);
        CreateCube("Magenta Gate Data Rail", gate, position + rotation * new Vector3(0f, -size.y * 0.34f, -0.14f), new Vector3(size.x * 0.52f, 0.09f, 0.09f), "NightOwl_Quaternius_MagentaGlow", rotation);

        Light light = new GameObject("Red Gate Volumetric Spill").AddComponent<Light>();
        light.transform.SetParent(gate);
        light.transform.position = position + rotation * Vector3.forward * -2.2f + Vector3.up * 1.2f;
        light.color = new Color(1f, 0.05f, 0.03f);
        light.range = 13f;
        light.intensity = 3.2f;
    }

    static void BuildContainmentWallShell(Transform root)
    {
        Transform group = CreateGroup("Layered Quaternius Containment Wall Skin", root);

        AddWallRun(group, "North Containment Wall Skin", new Vector3(0f, 7.2f, 41.15f), Quaternion.Euler(0f, 180f, 0f), 84f);
        AddWallRun(group, "South Containment Wall Skin", new Vector3(0f, 7.2f, -41.15f), Quaternion.identity, 84f);
        AddWallRun(group, "East Containment Wall Skin", new Vector3(41.15f, 7.2f, 0f), Quaternion.Euler(0f, -90f, 0f), 84f);
        AddWallRun(group, "West Containment Wall Skin", new Vector3(-41.15f, 7.2f, 0f), Quaternion.Euler(0f, 90f, 0f), 84f);

        for (int i = 0; i < 8; i++)
        {
            float x = -31.5f + i * 9f;
            InstantiateFitted($"North Hanging Cable Top {i + 1}", TopCables, group, new Vector3(x, 20.8f, 39.4f), Quaternion.Euler(0f, 180f, 0f), new Vector3(7f, 3.2f, 1.2f));
            InstantiateFitted($"South Hanging Cable Top {i + 1}", TopCables, group, new Vector3(x, 20.8f, -39.4f), Quaternion.identity, new Vector3(7f, 3.2f, 1.2f));
        }
    }

    static void AddWallRun(Transform parent, string name, Vector3 center, Quaternion rotation, float length)
    {
        Transform run = CreateGroup(name, parent);

        int count = Mathf.CeilToInt(length / 7f);
        float start = -(count - 1) * 3.5f;
        for (int i = 0; i < count; i++)
        {
            bool useWindow = i % 3 == 1;
            Vector3 local = new Vector3(start + i * 7f, 0f, 0f);
            InstantiateFitted(
                $"{name} Panel {i + 1:00}",
                useWindow ? WallWindow : WallAstra,
                run,
                center + rotation * local,
                rotation,
                new Vector3(6.8f, 12f, 1f));
        }
    }

    static void BuildCoreReactorShell(Transform root)
    {
        Transform group = CreateGroup("Quaternius Dream Core Reactor", root);

        InstantiateFitted("Central Astra Reactor Column", ColumnAstra, group, new Vector3(0f, 14.4f, 0f), Quaternion.identity, new Vector3(5.5f, 13f, 5.5f));
        InstantiateFitted("Core Pipe Column North", ColumnPipe, group, new Vector3(0f, 13.2f, 8.2f), Quaternion.identity, new Vector3(2.2f, 8f, 2.2f));
        InstantiateFitted("Core Pipe Column South", ColumnPipe, group, new Vector3(0f, 13.2f, -8.2f), Quaternion.identity, new Vector3(2.2f, 8f, 2.2f));
        InstantiateFitted("Core Pipe Column East", ColumnPipe, group, new Vector3(8.2f, 13.2f, 0f), Quaternion.identity, new Vector3(2.2f, 8f, 2.2f));
        InstantiateFitted("Core Pipe Column West", ColumnPipe, group, new Vector3(-8.2f, 13.2f, 0f), Quaternion.identity, new Vector3(2.2f, 8f, 2.2f));

        CreateCylinder("Cyan Transparent Reactor Tube", group, new Vector3(0f, 14.5f, 0f), new Vector3(3.2f, 7.4f, 3.2f), "NightOwl_Quaternius_HologramCyan");
        CreateCylinder("Magenta Reactor Equator Ring", group, new Vector3(0f, 14.5f, 0f), new Vector3(6.8f, 0.08f, 6.8f), "NightOwl_Quaternius_MagentaGlow");
        CreateCylinder("Cyan Reactor Upper Ring", group, new Vector3(0f, 18.2f, 0f), new Vector3(5.8f, 0.08f, 5.8f), "NightOwl_Quaternius_CyanGlow");
        CreateCylinder("Cyan Reactor Lower Ring", group, new Vector3(0f, 10.8f, 0f), new Vector3(5.8f, 0.08f, 5.8f), "NightOwl_Quaternius_CyanGlow");

        Light coreLight = new GameObject("Dream Core Cyan Area Light").AddComponent<Light>();
        coreLight.transform.SetParent(group);
        coreLight.transform.position = new Vector3(0f, 17f, 0f);
        coreLight.color = new Color(0.2f, 0.95f, 1f);
        coreLight.range = 32f;
        coreLight.intensity = 4.8f;
    }

    static void BuildTurretCornerShell(Transform root)
    {
        Transform group = CreateGroup("Quaternius Corner Turret Machinery", root);

        Vector3[] corners =
        {
            new Vector3(-6.8f, 13.55f, 6.8f),
            new Vector3(6.8f, 13.55f, 6.8f),
            new Vector3(6.8f, 13.55f, -6.8f),
            new Vector3(-6.8f, 13.55f, -6.8f),
        };

        for (int i = 0; i < corners.Length; i++)
        {
            float angle = i * 90f + 45f;
            Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
            InstantiateFitted($"Turret Corner {i + 1} Sci-Fi Base", PanelSquares, group, corners[i], rotation, new Vector3(3.2f, 0.42f, 3.2f));
            InstantiateFitted($"Turret Corner {i + 1} Wide Light", PropLightWide, group, corners[i] + Vector3.up * 0.58f, rotation, new Vector3(2.4f, 0.45f, 0.6f));
            InstantiateFitted($"Turret Corner {i + 1} Cable Coil", PropCable3, group, corners[i] + rotation * new Vector3(1.1f, 0.45f, -1.15f), rotation, new Vector3(1.8f, 0.7f, 1.8f));
        }
    }

    static void BuildShopAndCommandShell(Transform root)
    {
        Transform group = CreateGroup("Quaternius Shop And Command Deck Shell", root);

        InstantiateFitted("Shop Cyber Counter Computer", PropComputer, group, new Vector3(-7.5f, 15.2f, -31.6f), Quaternion.Euler(0f, 180f, 0f), new Vector3(3.2f, 2.2f, 2.2f));
        InstantiateFitted("Command Deck Back Computer A", PropComputer, group, new Vector3(-5.5f, 15.0f, -36.6f), Quaternion.identity, new Vector3(2.6f, 1.9f, 1.7f));
        InstantiateFitted("Command Deck Back Computer B", PropComputer, group, new Vector3(5.5f, 15.0f, -36.6f), Quaternion.identity, new Vector3(2.6f, 1.9f, 1.7f));

        CreateCube("Shop Magenta Holo Sign", group, new Vector3(-7.5f, 17.4f, -31.9f), new Vector3(5.8f, 1.1f, 0.06f), "NightOwl_Quaternius_MagentaGlow", Quaternion.identity);
        CreateCube("Command Cyan Tactical Glass", group, new Vector3(0f, 17.2f, -36.85f), new Vector3(13f, 1.6f, 0.06f), "NightOwl_Quaternius_HologramCyan", Quaternion.identity);
    }

    static void BuildDreamlikeNeonLayer(Transform root)
    {
        Transform group = CreateGroup("Dreamlike Neon Data Lines", root);

        for (int i = -4; i <= 4; i++)
        {
            if (i == 0)
                continue;

            CreateCube($"Lower Floor Cyan Data Line X {i}", group, new Vector3(i * 7f, 0.12f, 0f), new Vector3(0.09f, 0.035f, 52f), "NightOwl_Quaternius_CyanGlow", Quaternion.identity);
            CreateCube($"Lower Floor Magenta Data Line Z {i}", group, new Vector3(0f, 0.13f, i * 7f), new Vector3(52f, 0.035f, 0.09f), "NightOwl_Quaternius_MagentaGlow", Quaternion.identity);
        }

        for (int i = 0; i < 14; i++)
        {
            float angle = i * (360f / 14f);
            Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
            Vector3 position = rotation * new Vector3(0f, 18.5f + Mathf.Sin(i * 1.7f) * 1.8f, 29f);
            InstantiateFitted($"Floating Cyber Decal {i + 1:00}", i % 2 == 0 ? DecalLogo : DecalLine, group, position, rotation, new Vector3(3.2f, 0.1f, 1.6f));
        }
    }

    static void TileTarget(Transform parent, string targetName, string prefabPath, float tileSize, float yOffset, float targetHeight, int maxTilesPerAxis)
    {
        Transform target = GameObject.Find(targetName)?.transform;
        if (target == null)
            return;

        Bounds bounds = GetWorldBounds(target.gameObject);
        int xCount = Mathf.Clamp(Mathf.CeilToInt(bounds.size.x / tileSize), 1, maxTilesPerAxis);
        int zCount = Mathf.Clamp(Mathf.CeilToInt(bounds.size.z / tileSize), 1, maxTilesPerAxis);
        float stepX = bounds.size.x / xCount;
        float stepZ = bounds.size.z / zCount;
        float startX = -bounds.size.x * 0.5f + stepX * 0.5f;
        float startZ = -bounds.size.z * 0.5f + stepZ * 0.5f;

        for (int x = 0; x < xCount; x++)
        {
            for (int z = 0; z < zCount; z++)
            {
                Vector3 local = new Vector3(startX + x * stepX, 0f, startZ + z * stepZ);
                Vector3 position = new Vector3(bounds.center.x + local.x, bounds.max.y + yOffset, bounds.center.z + local.z);
                string variant = ((x + z) % 3) switch
                {
                    0 => prefabPath,
                    1 => PanelMetal,
                    _ => PanelSquares,
                };

                InstantiateFitted(
                    $"{targetName} Quaternius Panel {x + 1:00}-{z + 1:00}",
                    variant,
                    parent,
                    position,
                    Quaternion.identity,
                    new Vector3(stepX * 0.96f, targetHeight, stepZ * 0.96f));
            }
        }
    }

    static GameObject InstantiateFitted(string name, string prefabPath, Transform parent, Vector3 desiredCenter, Quaternion rotation, Vector3 desiredSize)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning($"Missing Quaternius asset: {prefabPath}");
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);

        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.SetPositionAndRotation(desiredCenter, rotation);
        instance.transform.localScale = Vector3.one;

        Bounds original = GetWorldBounds(instance);
        Vector3 safeSize = new Vector3(
            Mathf.Max(0.01f, original.size.x),
            Mathf.Max(0.01f, original.size.y),
            Mathf.Max(0.01f, original.size.z));

        Vector3 scale = new Vector3(
            desiredSize.x / safeSize.x,
            desiredSize.y / safeSize.y,
            desiredSize.z / safeSize.z);

        instance.transform.localScale = Vector3.Scale(instance.transform.localScale, scale);

        Bounds fitted = GetWorldBounds(instance);
        instance.transform.position += desiredCenter - fitted.center;

        return instance;
    }

    static Bounds GetWorldBounds(GameObject gameObject)
    {
        Renderer[] renderers = gameObject.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(gameObject.transform.position, Vector3.one);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return bounds;
    }

    static void ApplyDarkCyberBaseMaterials()
    {
        Material dark = Materials["NightOwl_Quaternius_DarkBase"];
        Material wet = Materials["NightOwl_Quaternius_WetPanel"];

        string[] darkTargets =
        {
            "Lower Kill Ring Floor",
            "North Upper Machine Gallery",
            "South Upper Machine Gallery",
            "East Upper Machine Gallery",
            "West Upper Machine Gallery",
            "Upper Core Defense Platform",
            "North Level 2 Core Bridge",
            "South Level 2 Core Bridge",
            "East Level 2 Core Bridge",
            "West Level 2 Core Bridge",
        };

        foreach (string targetName in darkTargets)
            ApplyMaterialToNamed(targetName, dark);

        string[] wallTargets =
        {
            "North Containment Mega Wall",
            "South Containment Mega Wall",
            "East Containment Mega Wall",
            "West Containment Mega Wall",
        };

        foreach (string targetName in wallTargets)
            ApplyMaterialToNamed(targetName, wet);
    }

    static void ApplyMaterialToNamed(string name, Material material)
    {
        GameObject target = GameObject.Find(name);
        if (target == null)
            return;

        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            renderer.sharedMaterial = material;
            EditorUtility.SetDirty(renderer);
        }
    }

    static void EnsureMaterials()
    {
        EnsureFolder("Assets", "Art");
        EnsureFolder("Assets/Art", "Materials");
        EnsureFolder("Assets/Art/Materials", "CyberSteamDressing");

        Materials["NightOwl_Quaternius_DarkBase"] = LoadOrCreateMaterial("NightOwl_Quaternius_DarkBase", new Color(0.018f, 0.02f, 0.03f), 0.45f, 0.85f, Color.black);
        Materials["NightOwl_Quaternius_WetPanel"] = LoadOrCreateMaterial("NightOwl_Quaternius_WetPanel", new Color(0.035f, 0.045f, 0.065f), 0.2f, 0.92f, Color.black);
        Materials["NightOwl_Quaternius_CyanGlow"] = LoadOrCreateMaterial("NightOwl_Quaternius_CyanGlow", new Color(0.05f, 0.85f, 1f), 0f, 0.15f, new Color(0.1f, 4.5f, 5.5f));
        Materials["NightOwl_Quaternius_MagentaGlow"] = LoadOrCreateMaterial("NightOwl_Quaternius_MagentaGlow", new Color(1f, 0.05f, 0.9f), 0f, 0.18f, new Color(4.8f, 0.12f, 4.2f));
        Materials["NightOwl_Quaternius_RedGlow"] = LoadOrCreateMaterial("NightOwl_Quaternius_RedGlow", new Color(1f, 0.04f, 0.02f), 0f, 0.22f, new Color(5.2f, 0.08f, 0.03f));
        Materials["NightOwl_Quaternius_HologramCyan"] = LoadOrCreateMaterial("NightOwl_Quaternius_HologramCyan", new Color(0.12f, 0.75f, 1f, 0.42f), 0f, 0.02f, new Color(0.35f, 3.2f, 4.4f));
    }

    static Material LoadOrCreateMaterial(string materialName, Color baseColor, float metallic, float smoothness, Color emission)
    {
        string path = $"{MaterialFolder}/{materialName}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            material = new Material(shader) { name = materialName };
            AssetDatabase.CreateAsset(material, path);
        }

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", baseColor);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", baseColor);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    static void CreateCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        gameObject.name = name;
        gameObject.transform.SetParent(parent);
        gameObject.transform.SetPositionAndRotation(position, rotation);
        gameObject.transform.localScale = scale;
        gameObject.GetComponent<Renderer>().sharedMaterial = Materials[materialKey];
        Object.DestroyImmediate(gameObject.GetComponent<Collider>());
    }

    static void CreateCylinder(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        gameObject.name = name;
        gameObject.transform.SetParent(parent);
        gameObject.transform.position = position;
        gameObject.transform.localScale = scale;
        gameObject.GetComponent<Renderer>().sharedMaterial = Materials[materialKey];
        Object.DestroyImmediate(gameObject.GetComponent<Collider>());
    }

    static Transform CreateGroup(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent);
        return group;
    }

    static bool CanLoad(string path)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
    }

    static void SetCollidersEnabled(Transform root, bool enabled)
    {
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
            collider.enabled = enabled;
    }

    static void DestroyNamedObject(string name)
    {
        GameObject existing = GameObject.Find(name);
        if (existing != null)
            Object.DestroyImmediate(existing);
    }

    static void EnsureFolder(string parent, string child)
    {
        string path = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }
}
