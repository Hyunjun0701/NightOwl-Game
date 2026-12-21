using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class NightOwlCyberSteamBlockoutBuilder
{
    private const string ScenePath = "Assets/Scenes/NightOwl_CyberSteam_Blockout.unity";
    private const string MaterialFolder = "Assets/Art/Materials/Blockout";

    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    [MenuItem("NightOwl/Build Cyber-Steam Blockout Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("NightOwl scene build skipped. Exit Play Mode before rebuilding the prototype scene.");
            return;
        }

        EnsureFolders();
        Materials.Clear();
        LoadMaterials();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject root = new GameObject("NightOwl Cyber-Steam Blockout");

        BuildLighting(root.transform);
        BuildCamera(root.transform);
        BuildArena(root.transform);
        BuildCore(root.transform);
        BuildSpawnGates(root.transform);
        BuildDefenseRoutes(root.transform);
        BuildTurretPads(root.transform);
        BuildAtmosphere(root.transform);
        BuildCyberSteamDesignPass(root.transform);
        BuildGameplayMarkers(root.transform);
        BuildEnemyRoutes(root.transform);
        BuildPrototypeGameplayWiring(root.transform);
        BuildPlayablePrototype(root.transform);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"NightOwl cyber-steam blockout scene generated: {ScenePath}");
    }

    [MenuItem("NightOwl/1. Rebuild + Open Cyber-Steam Prototype")]
    public static void RebuildAndOpenCyberSteamPrototype()
    {
        Build();
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
            OpenPrototypeScene();
    }

    [MenuItem("NightOwl/Build Cyber-Steam Playable Prototype Scene")]
    public static void BuildPlayablePrototypeScene()
    {
        Build();
    }

    [MenuItem("NightOwl/Open Cyber-Steam Prototype Scene")]
    public static void OpenPrototypeScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("NightOwl prototype scene open skipped. Exit Play Mode first, then open the scene.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject focus = GameObject.Find("Player - FPS Controller") ?? GameObject.Find("NightOwl Cyber-Steam Blockout");
        if (focus != null)
        {
            Selection.activeGameObject = focus;
            EditorGUIUtility.PingObject(focus);
        }

        Debug.Log($"NightOwl cyber-steam prototype scene opened: {scene.path}");
    }

    [MenuItem("NightOwl/Validate Cyber-Steam Playable Prototype Scene")]
    public static void ValidatePlayablePrototypeScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!EditorApplication.isPlayingOrWillChangePlaymode && scene.path != ScenePath && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        int playerCount = Object.FindObjectsByType<Player>(FindObjectsInactive.Include).Length;
        int canvasCount = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include).Length;
        int spawnerCount = Object.FindObjectsByType<MonsterSpawner>(FindObjectsInactive.Include).Length;
        int routeCount = Object.FindObjectsByType<EnemyRoute>(FindObjectsInactive.Include).Length;
        int turretCount = Object.FindObjectsByType<Turret>(FindObjectsInactive.Include).Length;
        Transform startingTurretGroup = GameObject.Find("Starting Defense Turrets")?.transform;
        int startingTurretObjectCount = startingTurretGroup != null ? startingTurretGroup.childCount : 0;
        bool hasCore = GameObject.Find("Steam Arc Core") != null;
        bool hasPlayerStart = GameObject.Find("PLAYER START BEACON") != null;

        string message =
            $"Scene: {scene.path}\n" +
            $"Player: {playerCount}\n" +
            $"Canvas: {canvasCount}\n" +
            $"MonsterSpawner: {spawnerCount}\n" +
            $"EnemyRoute: {routeCount}\n" +
            $"Starting Turret Objects: {startingTurretObjectCount}\n" +
            $"Turret Components: {turretCount}\n" +
            $"Steam Arc Core: {hasCore}\n" +
            $"PLAYER START BEACON: {hasPlayerStart}";

        Debug.Log($"[NightOwl Prototype Validation]\n{message}");
    }

    private static void EnsureFolders()
    {
        EnsureFolder("Assets", "Scenes");
        EnsureFolder("Assets", "Art");
        EnsureFolder("Assets/Art", "Materials");
        EnsureFolder("Assets/Art/Materials", "Blockout");
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }

    private static void LoadMaterials()
    {
        AddMaterial("DarkIron", new Color(0.075f, 0.078f, 0.085f), 0.4f, 0.25f);
        AddMaterial("Gunmetal", new Color(0.16f, 0.17f, 0.18f), 0.7f, 0.2f);
        AddMaterial("Brass", new Color(0.82f, 0.52f, 0.20f), 0.8f, 0.35f);
        AddMaterial("WarningOrange", new Color(1.0f, 0.42f, 0.08f), 0.15f, 0.2f);
        AddMaterial("CoreCyan", new Color(0.0f, 0.85f, 1.0f), 0.0f, 0.8f);
        AddMaterial("NeonMagenta", new Color(1.0f, 0.05f, 0.65f), 0.0f, 0.8f);
        AddMaterial("SteamGrey", new Color(0.42f, 0.44f, 0.46f), 0.2f, 0.1f);
        AddMaterial("PathSlate", new Color(0.11f, 0.12f, 0.14f), 0.45f, 0.15f);
        AddMaterial("RouteGreen", new Color(0.15f, 0.9f, 0.42f), 0.0f, 0.4f);
        AddMaterial("DeepNavy", new Color(0.025f, 0.035f, 0.07f), 0.35f, 0.2f);
        AddMaterial("WetBlackMetal", new Color(0.015f, 0.018f, 0.024f), 0.9f, 0.82f);
        AddMaterial("OxidizedCopper", new Color(0.22f, 0.48f, 0.42f), 0.65f, 0.45f);
        AddMaterial("WarningYellow", new Color(1.0f, 0.75f, 0.08f), 0.25f, 0.3f);
        AddMaterial("RedGateEmission", new Color(1.0f, 0.06f, 0.03f), 0.0f, 0.35f, new Color(3.6f, 0.08f, 0.02f));
        AddMaterial("CyanEmission", new Color(0.0f, 0.85f, 1.0f), 0.0f, 0.9f, new Color(0.0f, 2.6f, 3.8f));
        AddMaterial("MagentaEmission", new Color(1.0f, 0.05f, 0.75f), 0.0f, 0.9f, new Color(3.8f, 0.02f, 2.4f));
        AddMaterial("HologramBlue", new Color(0.16f, 0.85f, 1.0f, 0.62f), 0.0f, 0.95f, new Color(0.0f, 1.8f, 2.5f));
        AddMaterial("DeadScreenRed", new Color(0.52f, 0.015f, 0.035f), 0.05f, 0.35f, new Color(1.8f, 0.0f, 0.04f));
    }

    private static void AddMaterial(string name, Color color, float metallic, float smoothness)
    {
        AddMaterial(name, color, metallic, smoothness, Color.black);
    }

    private static void AddMaterial(string name, Color color, float metallic, float smoothness, Color emission)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.name = name;
        material.color = color;
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Glossiness", smoothness);
        material.SetColor("_EmissionColor", emission);

        if (emission.maxColorComponent > 0.01f)
            material.EnableKeyword("_EMISSION");
        else
            material.DisableKeyword("_EMISSION");

        Materials[name] = material;
    }

    private static void BuildLighting(Transform root)
    {
        RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.16f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.045f, 0.05f, 0.06f);
        RenderSettings.fogDensity = 0.018f;

        GameObject sun = new GameObject("Cold Overhead Work Light");
        sun.transform.SetParent(root);
        Light sunLight = sun.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.color = new Color(0.65f, 0.8f, 1f);
        sunLight.intensity = 0.55f;
        sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

        CreatePointLight("Upper Core Cyan Light", root, new Vector3(0f, 16f, 0f), new Color(0f, 0.85f, 1f), 30f, 6.5f);
        CreatePointLight("North Gate Warning Light", root, new Vector3(0f, 5f, 35f), new Color(1f, 0.25f, 0.05f), 18f, 2.2f);
        CreatePointLight("East Gate Magenta Light", root, new Vector3(35f, 5f, 0f), new Color(1f, 0.05f, 0.65f), 18f, 2.2f);
        CreatePointLight("South Gate Warning Light", root, new Vector3(0f, 5f, -35f), new Color(1f, 0.25f, 0.05f), 18f, 2.2f);
        CreatePointLight("West Gate Magenta Light", root, new Vector3(-35f, 5f, 0f), new Color(1f, 0.05f, 0.65f), 18f, 2.2f);
        CreatePointLight("High Deck Violet Wash", root, new Vector3(0f, 15f, -26f), new Color(0.55f, 0.1f, 1f), 30f, 2.8f);
    }

    private static void BuildCamera(Transform root)
    {
        GameObject cameraObject = new GameObject("Blockout Overview Camera");
        cameraObject.transform.SetParent(root);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 42f, -48f);
        camera.transform.rotation = Quaternion.Euler(58f, 0f, 0f);
        camera.fieldOfView = 48f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 180f;
    }

    private static void BuildArena(Transform root)
    {
        Transform arena = CreateGroup("Arena Shell", root);

        CreateWalkableCube("Lower Kill Ring Floor", arena, new Vector3(0f, -0.35f, 0f), new Vector3(82f, 0.7f, 82f), "PathSlate");
        CreateCube("North Containment Mega Wall", arena, new Vector3(0f, 15f, 43f), new Vector3(90f, 30f, 4f), "DeepNavy");
        CreateCube("South Containment Mega Wall", arena, new Vector3(0f, 15f, -43f), new Vector3(90f, 30f, 4f), "DeepNavy");
        CreateCube("East Containment Mega Wall", arena, new Vector3(43f, 15f, 0f), new Vector3(4f, 30f, 90f), "DeepNavy");
        CreateCube("West Containment Mega Wall", arena, new Vector3(-43f, 15f, 0f), new Vector3(4f, 30f, 90f), "DeepNavy");

        CreateWalkableCube("North Upper Machine Gallery", arena, new Vector3(0f, 8f, 30f), new Vector3(46f, 1f, 8f), "Gunmetal");
        CreateWalkableCube("South Upper Machine Gallery", arena, new Vector3(0f, 8f, -30f), new Vector3(46f, 1f, 8f), "Gunmetal");
        CreateWalkableCube("East Upper Machine Gallery", arena, new Vector3(30f, 8f, 0f), new Vector3(8f, 1f, 46f), "Gunmetal");
        CreateWalkableCube("West Upper Machine Gallery", arena, new Vector3(-30f, 8f, 0f), new Vector3(8f, 1f, 46f), "Gunmetal");

        CreateWalkableCube("Upper Core Defense Platform", arena, new Vector3(0f, 12f, 0f), new Vector3(19f, 1.1f, 19f), "Gunmetal");
        CreateWalkableCube("North Level 2 Core Bridge", arena, new Vector3(0f, 11.7f, 14f), new Vector3(8f, 0.75f, 18f), "Gunmetal", Quaternion.Euler(-7f, 0f, 0f));
        CreateWalkableCube("South Level 2 Core Bridge", arena, new Vector3(0f, 11.7f, -14f), new Vector3(8f, 0.75f, 18f), "Gunmetal", Quaternion.Euler(7f, 0f, 0f));
        CreateWalkableCube("East Level 2 Core Bridge", arena, new Vector3(14f, 11.7f, 0f), new Vector3(18f, 0.75f, 8f), "Gunmetal", Quaternion.Euler(0f, 0f, 7f));
        CreateWalkableCube("West Level 2 Core Bridge", arena, new Vector3(-14f, 11.7f, 0f), new Vector3(18f, 0.75f, 8f), "Gunmetal", Quaternion.Euler(0f, 0f, -7f));

        CreateWalkableCube("Player High Command Deck", arena, new Vector3(0f, 13.5f, -31f), new Vector3(30f, 1f, 12f), "Gunmetal");
        CreateWalkableCube("Command Deck To Core Catwalk", arena, new Vector3(0f, 13f, -17f), new Vector3(9f, 0.7f, 18f), "Gunmetal", Quaternion.Euler(6f, 0f, 0f));
        CreateCube("High Deck Low Front Guard Rail Left", arena, new Vector3(-11f, 14.15f, -22f), new Vector3(8f, 0.42f, 0.38f), "Brass");
        CreateCube("High Deck Low Front Guard Rail Right", arena, new Vector3(11f, 14.15f, -22f), new Vector3(8f, 0.42f, 0.38f), "Brass");
        CreateCube("High Deck Front Cyan Sight Line Left", arena, new Vector3(-11f, 14.55f, -21.75f), new Vector3(8f, 0.08f, 0.08f), "CyanEmission");
        CreateCube("High Deck Front Cyan Sight Line Right", arena, new Vector3(11f, 14.55f, -21.75f), new Vector3(8f, 0.08f, 0.08f), "CyanEmission");
        CreateCube("High Deck Low Left Guard Rail", arena, new Vector3(-15f, 14.15f, -31f), new Vector3(0.38f, 0.42f, 12f), "Brass");
        CreateCube("High Deck Low Right Guard Rail", arena, new Vector3(15f, 14.15f, -31f), new Vector3(0.38f, 0.42f, 12f), "Brass");
        CreateCube("High Deck Left Magenta Sight Line", arena, new Vector3(-14.75f, 14.55f, -31f), new Vector3(0.08f, 0.08f, 12f), "MagentaEmission");
        CreateCube("High Deck Right Magenta Sight Line", arena, new Vector3(14.75f, 14.55f, -31f), new Vector3(0.08f, 0.08f, 12f), "MagentaEmission");

        CreateWalkableRamp("North Gate Ascent Ramp To Level 2", arena, new Vector3(0f, 0.25f, 16f), new Vector3(0f, 8.25f, 30f), 10f, 0.7f, "Gunmetal");
        CreateWalkableRamp("South Gate Ascent Ramp To Level 2", arena, new Vector3(0f, 0.25f, -16f), new Vector3(0f, 8.25f, -30f), 10f, 0.7f, "Gunmetal");
        CreateWalkableRamp("East Gate Ascent Ramp To Level 2", arena, new Vector3(16f, 0.25f, 0f), new Vector3(30f, 8.25f, 0f), 10f, 0.7f, "Gunmetal");
        CreateWalkableRamp("West Gate Ascent Ramp To Level 2", arena, new Vector3(-16f, 0.25f, 0f), new Vector3(-30f, 8.25f, 0f), 10f, 0.7f, "Gunmetal");
        CreateWalkableCube("North Level 2 Open Landing", arena, new Vector3(0f, 8.55f, 30f), new Vector3(12f, 0.45f, 8f), "Gunmetal");
        CreateWalkableCube("South Level 2 Open Landing", arena, new Vector3(0f, 8.55f, -30f), new Vector3(12f, 0.45f, 8f), "Gunmetal");
        CreateWalkableCube("East Level 2 Open Landing", arena, new Vector3(30f, 8.55f, 0f), new Vector3(8f, 0.45f, 12f), "Gunmetal");
        CreateWalkableCube("West Level 2 Open Landing", arena, new Vector3(-30f, 8.55f, 0f), new Vector3(8f, 0.45f, 12f), "Gunmetal");
        CreateWalkableRamp("North Level 2 Ascent Ramp To Upper Core", arena, new Vector3(0f, 8.35f, 30f), new Vector3(0f, 12.75f, 8.5f), 9f, 0.7f, "Gunmetal");
        CreateWalkableRamp("South Level 2 Ascent Ramp To Upper Core", arena, new Vector3(0f, 8.35f, -30f), new Vector3(0f, 12.75f, -8.5f), 9f, 0.7f, "Gunmetal");
        CreateWalkableRamp("East Level 2 Ascent Ramp To Upper Core", arena, new Vector3(30f, 8.35f, 0f), new Vector3(8.5f, 12.75f, 0f), 9f, 0.7f, "Gunmetal");
        CreateWalkableRamp("West Level 2 Ascent Ramp To Upper Core", arena, new Vector3(-30f, 8.35f, 0f), new Vector3(-8.5f, 12.75f, 0f), 9f, 0.7f, "Gunmetal");

        CreateMegastructureColumn(arena, "North West Neon Tower", new Vector3(-31f, 15f, 31f), "NeonMagenta");
        CreateMegastructureColumn(arena, "North East Neon Tower", new Vector3(31f, 15f, 31f), "CoreCyan");
        CreateMegastructureColumn(arena, "South West Neon Tower", new Vector3(-31f, 15f, -31f), "CoreCyan");
        CreateMegastructureColumn(arena, "South East Neon Tower", new Vector3(31f, 15f, -31f), "NeonMagenta");
    }

    private static void BuildCore(Transform root)
    {
        Transform coreGroup = CreateGroup("Upper Core Defense Zone", root);

        MarkWalkable(CreateCylinder("Upper Core Final Defense Platform", coreGroup, new Vector3(0f, 12.65f, 0f), new Vector3(15.5f, 1.1f, 15.5f), "Gunmetal"));
        CreateCylinder("Elevated Brass Pressure Ring", coreGroup, new Vector3(0f, 13.35f, 0f), new Vector3(18f, 0.35f, 18f), "Brass");
        CreateCylinder("Raised Steam Arc Core Base", coreGroup, new Vector3(0f, 14f, 0f), new Vector3(5.5f, 2.1f, 5.5f), "DarkIron");
        GameObject core = CreateCylinder("Steam Arc Core", coreGroup, new Vector3(0f, 16f, 0f), new Vector3(3.2f, 3.8f, 3.2f), "CoreCyan");
        SetLayerIfExists(core, "MainCenter");

        if (core.TryGetComponent(out Collider coreCollider))
            coreCollider.isTrigger = true;

        HpManager coreHp = core.AddComponent<HpManager>();
        coreHp.maxHp = 1000;
        coreHp.hp = 1000;

        MainCenter mainCenter = core.AddComponent<MainCenter>();
        mainCenter.SetHpManager(coreHp);

        GameObject shield = CreateSphere("Core Shield Volume Blockout", coreGroup, new Vector3(0f, 16.2f, 0f), new Vector3(6.2f, 6.2f, 6.2f), "CoreCyan");
        if (shield.TryGetComponent(out Collider shieldCollider))
            shieldCollider.isTrigger = true;
    }

    private static void BuildSpawnGates(Transform root)
    {
        Transform gates = CreateGroup("Zombie Spawn Gates", root);

        CreateGate(gates, "North", new Vector3(0f, 1.6f, 38f), new Vector3(15f, 3.2f, 5f), Quaternion.identity);
        CreateGate(gates, "South", new Vector3(0f, 1.6f, -38f), new Vector3(15f, 3.2f, 5f), Quaternion.identity);
        CreateGate(gates, "East", new Vector3(38f, 1.6f, 0f), new Vector3(5f, 3.2f, 15f), Quaternion.identity);
        CreateGate(gates, "West", new Vector3(-38f, 1.6f, 0f), new Vector3(5f, 3.2f, 15f), Quaternion.identity);
    }

    private static void CreateGate(Transform parent, string direction, Vector3 position, Vector3 size, Quaternion rotation)
    {
        Transform gate = CreateGroup($"Spawn Gate {direction}", parent);
        gate.position = position;
        gate.rotation = rotation;

        CreateCube("Gate Mouth", gate, Vector3.zero, size, "DarkIron");
        CreateCube("Neon Warning Header", gate, new Vector3(0f, size.y * 0.65f, 0f), new Vector3(size.x * 0.75f, 0.25f, size.z * 0.75f), "WarningOrange");
        CreateCube("Inner Spawn Shadow", gate, new Vector3(0f, -0.15f, 0f), new Vector3(size.x * 0.55f, 0.4f, size.z * 0.55f), "PathSlate");
        CreateCube("Red Biohazard Gate Glow", gate, new Vector3(0f, 0.25f, 0f), new Vector3(size.x * 0.64f, size.y * 0.78f, 0.18f), "RedGateEmission");
        CreateCube("Left Hydraulic Gate Rib", gate, new Vector3(-size.x * 0.56f, 0.25f, 0f), new Vector3(0.32f, size.y * 1.45f, size.z * 1.2f), "WetBlackMetal");
        CreateCube("Right Hydraulic Gate Rib", gate, new Vector3(size.x * 0.56f, 0.25f, 0f), new Vector3(0.32f, size.y * 1.45f, size.z * 1.2f), "WetBlackMetal");
        CreateCylinder("Upper Brass Pressure Valve", gate, new Vector3(0f, size.y * 1.02f, 0f), new Vector3(0.35f, size.x * 0.42f, 0.35f), "Brass", Quaternion.Euler(0f, 0f, 90f));
        CreateCylinder("Lower Oxidized Drain Pipe", gate, new Vector3(0f, -size.y * 0.58f, 0f), new Vector3(0.22f, size.x * 0.38f, 0.22f), "OxidizedCopper", Quaternion.Euler(0f, 0f, 90f));
        CreatePointLight($"Spawn Gate {direction} Red Spill", gate, gate.TransformPoint(Vector3.up * 1.2f), new Color(1f, 0.02f, 0.0f), 9f, 3.2f);
        CreateWorldLabel($"Gate {direction} Warning Label", gate, $"GATE {direction.ToUpperInvariant()} // BREACH", new Vector3(0f, size.y * 1.25f, -size.z * 0.52f), Quaternion.Euler(70f, 0f, 0f), 1.3f, new Color(1f, 0.18f, 0.09f));
    }

    private static void BuildDefenseRoutes(Transform root)
    {
        Transform routes = CreateGroup("Vertical Defense Routes", root);
        routes.gameObject.SetActive(true);
    }

    private static void BuildTurretPads(Transform root)
    {
        Transform pads = CreateGroup("Turret Placement Pads", root);
        Vector3[] positions =
        {
            new Vector3(-6.8f, 13.45f, 6.8f),
            new Vector3(6.8f, 13.45f, 6.8f),
            new Vector3(6.8f, 13.45f, -6.8f),
            new Vector3(-6.8f, 13.45f, -6.8f),
            new Vector3(0f, 8.65f, 22f),
            new Vector3(22f, 8.65f, 0f),
            new Vector3(0f, 8.65f, -22f),
            new Vector3(-22f, 8.65f, 0f),
            new Vector3(10f, 8.65f, 30f),
            new Vector3(30f, 8.65f, -10f),
            new Vector3(-10f, 8.65f, -30f),
            new Vector3(-30f, 8.65f, 10f),
        };

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject pad = CreateCylinder($"Turret Pad {i + 1:00}", pads, positions[i], new Vector3(3.6f, 0.35f, 3.6f), "WarningOrange");
            int turretLayer = LayerMask.NameToLayer("TurretPlace");
            if (turretLayer >= 0)
            {
                pad.layer = turretLayer;
            }

            BuildTurretPadDressing(pads, pad.transform, i + 1);
        }
    }

    private static void BuildTurretPadDressing(Transform parent, Transform pad, int index)
    {
        string lightMaterial = index % 2 == 0 ? "MagentaEmission" : "CyanEmission";
        GameObject outerRing = CreateCylinder($"Turret Pad {index:00} Armored Socket Ring", parent, pad.position + Vector3.down * 0.05f, new Vector3(4.6f, 0.18f, 4.6f), "WetBlackMetal");
        GameObject innerGlow = CreateCylinder($"Turret Pad {index:00} Targeting Glow", parent, pad.position + Vector3.up * 0.22f, new Vector3(2.6f, 0.05f, 2.6f), lightMaterial);

        if (outerRing.TryGetComponent(out Collider outerCollider))
            Object.DestroyImmediate(outerCollider);

        if (innerGlow.TryGetComponent(out Collider glowCollider))
            Object.DestroyImmediate(glowCollider);

        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 2.55f;
            CreateCube($"Turret Pad {index:00} Lock Clamp {i + 1}", parent, pad.position + offset + Vector3.up * 0.28f, new Vector3(0.45f, 0.45f, 1.1f), "Brass", Quaternion.Euler(0f, angle, 0f));
            CreateCube($"Turret Pad {index:00} Neon Index {i + 1}", parent, pad.position + offset + Vector3.up * 0.62f, new Vector3(0.18f, 0.12f, 0.9f), lightMaterial, Quaternion.Euler(0f, angle, 0f));
        }
    }

    private static void BuildAtmosphere(Transform root)
    {
        Transform atmosphere = CreateGroup("Cyber-Steam Atmosphere Props", root);

        for (int i = -2; i <= 2; i++)
        {
            CreateCylinder($"North Pressure Pipe {i + 3}", atmosphere, new Vector3(i * 9f, 10f, 36f), new Vector3(0.8f, 24f, 0.8f), "Brass", Quaternion.Euler(0f, 0f, 90f));
            CreateCylinder($"South Pressure Pipe {i + 3}", atmosphere, new Vector3(i * 9f, 10f, -36f), new Vector3(0.8f, 24f, 0.8f), "Brass", Quaternion.Euler(0f, 0f, 90f));
            CreateCube($"North Cyan Neon Strip {i + 3}", atmosphere, new Vector3(i * 9f, 3.5f, 38.9f), new Vector3(5.2f, 0.25f, 0.25f), "CoreCyan");
            CreateCube($"South Magenta Neon Strip {i + 3}", atmosphere, new Vector3(i * 9f, 3.5f, -38.9f), new Vector3(5.2f, 0.25f, 0.25f), "NeonMagenta");
        }

        for (int i = -2; i <= 2; i++)
        {
            CreateCylinder($"East Pressure Pipe {i + 3}", atmosphere, new Vector3(36f, 10f, i * 9f), new Vector3(0.8f, 24f, 0.8f), "Brass", Quaternion.Euler(90f, 0f, 0f));
            CreateCylinder($"West Pressure Pipe {i + 3}", atmosphere, new Vector3(-36f, 10f, i * 9f), new Vector3(0.8f, 24f, 0.8f), "Brass", Quaternion.Euler(90f, 0f, 0f));
            CreateCube($"East Cyan Neon Strip {i + 3}", atmosphere, new Vector3(38.9f, 3.5f, i * 9f), new Vector3(0.25f, 0.25f, 5.2f), "CoreCyan");
            CreateCube($"West Magenta Neon Strip {i + 3}", atmosphere, new Vector3(-38.9f, 3.5f, i * 9f), new Vector3(0.25f, 0.25f, 5.2f), "NeonMagenta");
        }

        Vector3[] vents =
        {
            new Vector3(10f, 0.35f, 23f),
            new Vector3(-10f, 0.35f, 23f),
            new Vector3(10f, 0.35f, -23f),
            new Vector3(-10f, 0.35f, -23f),
            new Vector3(23f, 0.35f, 10f),
            new Vector3(23f, 0.35f, -10f),
            new Vector3(-23f, 0.35f, 10f),
            new Vector3(-23f, 0.35f, -10f),
        };

        for (int i = 0; i < vents.Length; i++)
        {
            CreateCylinder($"Steam Vent {i + 1:00}", atmosphere, vents[i], new Vector3(2f, 0.3f, 2f), "SteamGrey");
            CreateCylinder($"Steam Column Hint {i + 1:00}", atmosphere, vents[i] + Vector3.up * 2.4f, new Vector3(1.1f, 4.8f, 1.1f), "SteamGrey");
        }
    }

    private static void BuildCyberSteamDesignPass(Transform root)
    {
        Transform design = CreateGroup("Intentional Cyber-Steam Arena Design V2", root);

        BuildIntentionalMapComposition(design);
        BuildWetFloorNeonLanguage(design);
        BuildHighDeckCommandSilhouette(design);
        BuildHologramSignage(design);
        BuildCoreReactorArtPass(design);
        SetCollidersEnabled(design, false);
    }

    private static void BuildIntentionalMapComposition(Transform parent)
    {
        Transform plan = CreateGroup("Readable Three-Level Map Composition", parent);

        BuildLowerGateBasin(plan);
        BuildMidDefenseRing(plan);
        BuildUpperCommandDeckFrame(plan);
        BuildVerticalCoreSpine(plan);
    }

    private static void BuildLowerGateBasin(Transform parent)
    {
        Transform basin = CreateGroup("Level 0 Lower Zombie Basin - Red Danger Layer", parent);

        CreateDecorCube("Lower Basin North Red Lane", basin, new Vector3(0f, 0.08f, 27f), new Vector3(12f, 0.06f, 24f), "DeadScreenRed");
        CreateDecorCube("Lower Basin East Red Lane", basin, new Vector3(27f, 0.08f, 0f), new Vector3(24f, 0.06f, 12f), "DeadScreenRed");
        CreateDecorCube("Lower Basin South Red Lane", basin, new Vector3(0f, 0.08f, -27f), new Vector3(12f, 0.06f, 24f), "DeadScreenRed");
        CreateDecorCube("Lower Basin West Red Lane", basin, new Vector3(-27f, 0.08f, 0f), new Vector3(24f, 0.06f, 12f), "DeadScreenRed");

        BuildGateDistrict(basin, "North", new Vector3(0f, 1.7f, 37f), Vector3.back, 18f);
        BuildGateDistrict(basin, "East", new Vector3(37f, 1.7f, 0f), Vector3.left, 18f);
        BuildGateDistrict(basin, "South", new Vector3(0f, 1.7f, -37f), Vector3.forward, 18f);
        BuildGateDistrict(basin, "West", new Vector3(-37f, 1.7f, 0f), Vector3.right, 18f);
    }

    private static void BuildGateDistrict(Transform parent, string directionName, Vector3 center, Vector3 inward, float width)
    {
        Transform gate = CreateGroup($"Designed {directionName} Gate District", parent);
        gate.position = center;
        gate.rotation = Quaternion.LookRotation(inward, Vector3.up);

        CreateDecorCube("Massive Gate Back Plate", gate, new Vector3(0f, 1.6f, 0.5f), new Vector3(width, 6.4f, 0.7f), "WetBlackMetal");
        CreateDecorCube("Red Breach Mouth", gate, new Vector3(0f, 1.15f, -0.05f), new Vector3(width * 0.68f, 3.25f, 0.28f), "RedGateEmission");
        CreateDecorCube("Upper Warning Marquee", gate, new Vector3(0f, 4.9f, -0.12f), new Vector3(width * 0.78f, 0.38f, 0.32f), "WarningYellow");
        CreateDecorCube("Left Load Bearing Pylon", gate, new Vector3(-width * 0.54f, 1.8f, -0.05f), new Vector3(0.8f, 7.4f, 1.15f), "DarkIron");
        CreateDecorCube("Right Load Bearing Pylon", gate, new Vector3(width * 0.54f, 1.8f, -0.05f), new Vector3(0.8f, 7.4f, 1.15f), "DarkIron");
        CreateDecorCylinder("Horizontal Steam Header Pipe", gate, new Vector3(0f, 5.65f, -0.25f), new Vector3(0.24f, width * 0.42f, 0.24f), "Brass", Quaternion.Euler(0f, 0f, 90f));
        CreateDecorCylinder("Lower Sewer Pressure Pipe", gate, new Vector3(0f, -0.4f, -0.28f), new Vector3(0.2f, width * 0.36f, 0.2f), "OxidizedCopper", Quaternion.Euler(0f, 0f, 90f));
        CreateDecorCube("Gate Direction Floor Arrow", gate, new Vector3(0f, -1.53f, -5.2f), new Vector3(width * 0.34f, 0.05f, 3.5f), "RedGateEmission");
        CreateWorldLabel($"Designed Gate {directionName} Label", gate, $"GATE {directionName.ToUpperInvariant()}", new Vector3(0f, 5.32f, -0.42f), Quaternion.identity, 1.05f, new Color(1f, 0.18f, 0.08f));
    }

    private static void BuildMidDefenseRing(Transform parent)
    {
        Transform ring = CreateGroup("Level 1 Mid Defense Ring - Turret Decision Layer", parent);

        CreateDecorCube("North Defense Ring Neon Edge", ring, new Vector3(0f, 8.65f, 20.8f), new Vector3(34f, 0.12f, 0.16f), "CyanEmission");
        CreateDecorCube("East Defense Ring Neon Edge", ring, new Vector3(20.8f, 8.65f, 0f), new Vector3(0.16f, 0.12f, 34f), "CyanEmission");
        CreateDecorCube("South Defense Ring Neon Edge", ring, new Vector3(0f, 8.65f, -20.8f), new Vector3(34f, 0.12f, 0.16f), "MagentaEmission");
        CreateDecorCube("West Defense Ring Neon Edge", ring, new Vector3(-20.8f, 8.65f, 0f), new Vector3(0.16f, 0.12f, 34f), "MagentaEmission");

        Vector3[] bayPositions =
        {
            new Vector3(-12f, 8.65f, 21f),
            new Vector3(12f, 8.65f, 21f),
            new Vector3(21f, 8.65f, -12f),
            new Vector3(21f, 8.65f, 12f),
            new Vector3(-12f, 8.65f, -21f),
            new Vector3(12f, 8.65f, -21f),
            new Vector3(-21f, 8.65f, -12f),
            new Vector3(-21f, 8.65f, 12f),
        };

        for (int i = 0; i < bayPositions.Length; i++)
        {
            Transform bay = CreateGroup($"Turret Bay Composition {i + 1:00}", ring);
            bay.position = bayPositions[i];
            Vector3 faceCore = (Vector3.zero - bay.position).normalized;
            bay.rotation = Quaternion.LookRotation(faceCore, Vector3.up);
            CreateDecorCube("Armored Bay Back Plate", bay, new Vector3(0f, 0.55f, 1.05f), new Vector3(4.8f, 1.05f, 0.28f), "WetBlackMetal");
            CreateDecorCube("Bay Cyan Trim", bay, new Vector3(0f, 1.12f, 0.9f), new Vector3(3.8f, 0.09f, 0.09f), i % 2 == 0 ? "CyanEmission" : "MagentaEmission");
            CreateDecorCylinder("Bay Brass Cable Drum", bay, new Vector3(-2.2f, 0.35f, 0.35f), new Vector3(0.36f, 0.18f, 0.36f), "Brass", Quaternion.Euler(90f, 0f, 0f));
            CreateDecorCylinder("Bay Brass Cable Drum Right", bay, new Vector3(2.2f, 0.35f, 0.35f), new Vector3(0.36f, 0.18f, 0.36f), "Brass", Quaternion.Euler(90f, 0f, 0f));
        }
    }

    private static void BuildUpperCommandDeckFrame(Transform parent)
    {
        Transform upper = CreateGroup("Level 2 Upper Player Command Deck - FPS Layer", parent);
        upper.position = new Vector3(0f, 14.2f, -28f);

        CreateDecorCube("Command Deck Rear Armor Wall", upper, new Vector3(0f, 1.9f, -6.25f), new Vector3(28f, 3.8f, 0.42f), "WetBlackMetal");
        CreateDecorCube("Command Deck Panoramic Cyan Window", upper, new Vector3(0f, 2.05f, -6.02f), new Vector3(19f, 1.9f, 0.08f), "HologramBlue");
        CreateDecorCube("Shop Alcove Left Frame", upper, new Vector3(-9f, 1.35f, -3.9f), new Vector3(6.4f, 2.7f, 0.32f), "DarkIron");
        CreateDecorCube("Ammo Alcove Right Frame", upper, new Vector3(9f, 1.35f, -3.9f), new Vector3(6.4f, 2.7f, 0.32f), "DarkIron");
        CreateDecorCube("Upper Deck Sightline Cutout Label", upper, new Vector3(0f, 0.95f, 5.82f), new Vector3(22f, 0.1f, 0.1f), "CyanEmission");

        for (int i = -3; i <= 3; i++)
        {
            CreateDecorCylinder($"Upper Deck Hanging Cable {i + 4}", upper, new Vector3(i * 3.8f, 3.2f, -0.5f), new Vector3(0.08f, 5.2f, 0.08f), i % 2 == 0 ? "DarkIron" : "OxidizedCopper", Quaternion.Euler(84f, 0f, 90f));
        }
    }

    private static void BuildVerticalCoreSpine(Transform parent)
    {
        Transform spine = CreateGroup("Central Vertical Core Spine - Main Landmark", parent);

        for (int i = 0; i < 4; i++)
        {
            float y = 5.5f + i * 3.1f;
            float size = 9.5f + i * 1.6f;
            CreateDecorCylinder($"Stacked Reactor Crown Ring {i + 1}", spine, new Vector3(0f, y, 0f), new Vector3(size, 0.055f, size), i % 2 == 0 ? "CyanEmission" : "MagentaEmission");
        }

        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f;
            Vector3 anchor = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 10f;
            CreateDecorCube($"Core Buttress {i + 1}", spine, anchor + Vector3.up * 7f, new Vector3(0.65f, 7.5f, 0.65f), "DarkIron", Quaternion.Euler(0f, angle, 0f));
            CreateDecorCube($"Core Buttress Neon Vein {i + 1}", spine, anchor + Vector3.up * 8.2f, new Vector3(0.12f, 5.5f, 0.12f), i % 2 == 0 ? "CyanEmission" : "MagentaEmission", Quaternion.Euler(0f, angle, 0f));
        }
    }

    private static void BuildIntentionalWallModules(Transform parent)
    {
        Transform walls = CreateGroup("Layered Underground City Walls - Cohesive Background", parent);

        for (int side = 0; side < 4; side++)
        {
            Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
            Vector3 sideCenter = rotation * new Vector3(0f, 0f, 42f);

            for (int i = -3; i <= 3; i++)
            {
                Transform module = CreateGroup($"Wall Habitat Module S{side + 1}-{i + 4}", walls);
                module.position = sideCenter + rotation * new Vector3(i * 10f, 8f + Mathf.Abs(i) * 0.8f, -0.9f);
                module.rotation = rotation;

                float height = 8f + (Mathf.Abs(i) % 3) * 2.5f;
                CreateDecorCube("Stacked Closed City Block", module, Vector3.zero, new Vector3(5.2f, height, 1.2f), "DeepNavy");
                CreateDecorCube("Inset Neon Window Strip", module, new Vector3(0f, 0.4f, -0.64f), new Vector3(3.4f, height * 0.62f, 0.08f), (side + i) % 2 == 0 ? "CyanEmission" : "MagentaEmission");
                CreateDecorCylinder("Vertical Utility Pipe", module, new Vector3(3f, 0f, -0.35f), new Vector3(0.14f, height * 0.55f, 0.14f), "OxidizedCopper");
            }
        }
    }

    private static void BuildReadableStairFlow(Transform parent)
    {
        Transform stairs = CreateGroup("Readable Zombie Stair Flow - Gate To Upper Core", parent);

        BuildStairRun(stairs, "North Gate To Level 2 Stair Read", new Vector3(0f, 0.55f, 34f), new Vector3(0f, 8.65f, 18f), 12, 9f, "RedGateEmission");
        BuildStairRun(stairs, "East Gate To Level 2 Stair Read", new Vector3(34f, 0.55f, 0f), new Vector3(18f, 8.65f, 0f), 12, 9f, "RedGateEmission");
        BuildStairRun(stairs, "South Gate To Level 2 Stair Read", new Vector3(0f, 0.55f, -34f), new Vector3(0f, 8.65f, -18f), 12, 9f, "RedGateEmission");
        BuildStairRun(stairs, "West Gate To Level 2 Stair Read", new Vector3(-34f, 0.55f, 0f), new Vector3(-18f, 8.65f, 0f), 12, 9f, "RedGateEmission");

        BuildStairRun(stairs, "North Level 2 To Upper Core Stair Read", new Vector3(0f, 8.65f, 18f), new Vector3(0f, 13.35f, 6f), 9, 6.5f, "CyanEmission");
        BuildStairRun(stairs, "East Level 2 To Upper Core Stair Read", new Vector3(18f, 8.65f, 0f), new Vector3(6f, 13.35f, 0f), 9, 6.5f, "CyanEmission");
        BuildStairRun(stairs, "South Level 2 To Upper Core Stair Read", new Vector3(0f, 8.65f, -18f), new Vector3(0f, 13.35f, -6f), 9, 6.5f, "CyanEmission");
        BuildStairRun(stairs, "West Level 2 To Upper Core Stair Read", new Vector3(-18f, 8.65f, 0f), new Vector3(-6f, 13.35f, 0f), 9, 6.5f, "CyanEmission");
    }

    private static void BuildStairRun(Transform parent, string name, Vector3 from, Vector3 to, int stepCount, float width, string lightMaterial)
    {
        Transform run = CreateGroup(name, parent);
        Vector3 flatDirection = new Vector3(to.x - from.x, 0f, to.z - from.z).normalized;
        Quaternion rotation = flatDirection.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flatDirection, Vector3.up) : Quaternion.identity;

        for (int i = 0; i < stepCount; i++)
        {
            float t = (i + 0.5f) / stepCount;
            Vector3 position = Vector3.Lerp(from, to, t);
            CreateDecorCube($"Step Plate {i + 1:00}", run, position, new Vector3(width, 0.12f, 0.72f), i % 3 == 0 ? lightMaterial : "WetBlackMetal", rotation);
            if (i % 3 == 0)
                CreateDecorCube($"Step Neon Lip {i + 1:00}", run, position + Vector3.up * 0.11f, new Vector3(width * 0.78f, 0.05f, 0.08f), lightMaterial, rotation);
        }
    }

    private static void BuildWetFloorNeonLanguage(Transform parent)
    {
        for (int i = -4; i <= 4; i++)
        {
            float offset = i * 9f;
            CreateCube($"Wet Floor Cyan Reflection Line N {i + 5}", parent, new Vector3(offset, 0.04f, 24f), new Vector3(5.8f, 0.035f, 0.12f), "CyanEmission");
            CreateCube($"Wet Floor Magenta Reflection Line S {i + 5}", parent, new Vector3(offset, 0.04f, -24f), new Vector3(5.8f, 0.035f, 0.12f), "MagentaEmission");
            CreateCube($"Wet Floor Cyan Reflection Line E {i + 5}", parent, new Vector3(24f, 0.04f, offset), new Vector3(0.12f, 0.035f, 5.8f), "CyanEmission");
            CreateCube($"Wet Floor Magenta Reflection Line W {i + 5}", parent, new Vector3(-24f, 0.04f, offset), new Vector3(0.12f, 0.035f, 5.8f), "MagentaEmission");
        }

        CreateCylinder("Upper Core Platform Neon Circuit Outer", parent, new Vector3(0f, 13.25f, 0f), new Vector3(18.5f, 0.04f, 18.5f), "CyanEmission");
        CreateCylinder("Upper Core Platform Neon Circuit Inner", parent, new Vector3(0f, 13.31f, 0f), new Vector3(10.5f, 0.04f, 10.5f), "MagentaEmission");
    }

    private static void BuildHighDeckCommandSilhouette(Transform parent)
    {
        Transform deck = CreateGroup("High Deck Cyber Defense Read", parent);
        deck.position = new Vector3(0f, 14.15f, -28f);

        CreateCube("Command Deck Back Wall", deck, new Vector3(0f, 2.1f, -5.8f), new Vector3(27f, 4.2f, 0.35f), "WetBlackMetal");
        CreateCube("Command Deck Cyan Status Rail", deck, new Vector3(0f, 3.9f, -5.55f), new Vector3(22f, 0.12f, 0.12f), "CyanEmission");
        CreateCube("Command Deck Magenta Power Rail", deck, new Vector3(0f, 0.65f, -5.55f), new Vector3(18f, 0.12f, 0.12f), "MagentaEmission");

        for (int i = -2; i <= 2; i++)
        {
            CreateCylinder($"Overhead Cable Bundle {i + 3}", deck, new Vector3(i * 5f, 4.8f, -1.2f), new Vector3(0.16f, 9f, 0.16f), "DarkIron", Quaternion.Euler(82f, 0f, 90f));
            CreateCube($"Hanging Tactical Monitor {i + 3}", deck, new Vector3(i * 4.8f, 3.1f, -4.9f), new Vector3(2.8f, 1.15f, 0.16f), i % 2 == 0 ? "HologramBlue" : "MagentaEmission");
        }

        CreateWorldLabel("High Deck Objective Label", deck, "NIGHTOWL DEFENSE GRID", new Vector3(0f, 4.28f, -5.35f), Quaternion.identity, 1.1f, new Color(0.12f, 0.95f, 1f));
    }

    private static void BuildIndustrialSkyline(Transform parent)
    {
        Vector3[] anchors =
        {
            new Vector3(-38f, 20f, -18f),
            new Vector3(38f, 22f, -12f),
            new Vector3(-37f, 24f, 18f),
            new Vector3(37f, 18f, 22f),
        };

        for (int i = 0; i < anchors.Length; i++)
        {
            Transform tower = CreateGroup($"Background Machine Habitat {i + 1}", parent);
            tower.position = anchors[i];
            CreateCube("Stacked Housing Block A", tower, Vector3.zero, new Vector3(5f, 18f + i * 2f, 4f), "DeepNavy");
            CreateCube("Stacked Housing Block B", tower, new Vector3(1.8f, 5f, -1.5f), new Vector3(4f, 12f, 3f), "WetBlackMetal");
            CreateCube("Vertical Ad Screen Cyan", tower, new Vector3(-2.55f, 2f, -2.05f), new Vector3(0.12f, 8f, 1.5f), i % 2 == 0 ? "CyanEmission" : "MagentaEmission");
            CreateCylinder("Roof Exhaust Pipe", tower, new Vector3(0f, 11f + i, 2.7f), new Vector3(0.42f, 6f, 0.42f), "OxidizedCopper");
        }
    }

    private static void BuildHologramSignage(Transform parent)
    {
        Transform signs = CreateGroup("Readable Cyber Signage", parent);

        CreateWorldLabel("North Gate Floor Warning", signs, "LOWER GATE // INFECTED FLOW", new Vector3(-14f, 1.2f, 33f), Quaternion.Euler(62f, 0f, 0f), 1.0f, new Color(1f, 0.2f, 0.05f));
        CreateWorldLabel("Core Label", signs, "UPPER STEAM ARC CORE", new Vector3(0f, 18.9f, -4.2f), Quaternion.Euler(25f, 0f, 0f), 1.3f, new Color(0.05f, 0.95f, 1f));
        CreateWorldLabel("Shop Label", signs, "READY SHOP // AMMO // TURRETS", new Vector3(-8f, 17f, -31.2f), Quaternion.Euler(0f, 0f, 0f), 0.82f, new Color(1f, 0.1f, 0.72f));

        CreateCube("Floating Core Hologram Panel", signs, new Vector3(0f, 18.5f, -4.25f), new Vector3(8.8f, 1.8f, 0.08f), "HologramBlue");
        CreateCube("Shop Hologram Panel", signs, new Vector3(-8f, 16.75f, -31.35f), new Vector3(5.8f, 1.25f, 0.08f), "MagentaEmission");
    }

    private static void BuildImportedIndustrialAssetPass(Transform parent)
    {
        Transform imported = CreateGroup("Existing Free Asset Industrial Dressing", parent);

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_Factory_A.prefab",
            "North Background Flooded Factory A",
            imported,
            new Vector3(-27f, 0f, 41f),
            Quaternion.Euler(0f, 180f, 0f),
            17f);

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_Factory_B.prefab",
            "East Background Flooded Factory B",
            imported,
            new Vector3(41f, 0f, 25f),
            Quaternion.Euler(0f, -90f, 0f),
            16f);

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_LargePipe_A.prefab",
            "Overhead Scaled Mega Pipe North South",
            imported,
            new Vector3(-12f, 18f, 0f),
            Quaternion.Euler(0f, 0f, 90f),
            23f,
            false);

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_Pipe_A.prefab",
            "Overhead Scaled Service Pipe East West",
            imported,
            new Vector3(14f, 15.5f, -8f),
            Quaternion.Euler(0f, 90f, 90f),
            16f,
            false);

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Buildings/Bridge/BLD_Bridge_A.prefab",
            "Scaled Upper Cross Transit Bridge A",
            imported,
            new Vector3(0f, 18f, 17f),
            Quaternion.Euler(0f, 90f, 0f),
            22f,
            false);

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_BillBoard_A.prefab",
            "Scaled Magenta Megacity Billboard",
            imported,
            new Vector3(-36.5f, 9f, -8f),
            Quaternion.Euler(0f, 90f, 0f),
            7f,
            false);

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_RadioTower_A.prefab",
            "Scaled Signal Tower Over Core",
            imported,
            new Vector3(33f, 0f, -34f),
            Quaternion.Euler(0f, -35f, 0f),
            18f);

        CreateCube("Billboard Magenta Replacement Screen", imported, new Vector3(-36.1f, 15f, -8f), new Vector3(0.09f, 7f, 4.5f), "MagentaEmission");
        CreateWorldLabel("Billboard NightOwl Advert", imported, "NIGHTOWL // LAST GRID", new Vector3(-36.0f, 15f, -8f), Quaternion.Euler(0f, 90f, 0f), 0.92f, new Color(0.15f, 0.95f, 1f));
    }

    private static void BuildCoreReactorArtPass(Transform parent)
    {
        Transform reactor = CreateGroup("Core Reactor Art Pass", parent);
        reactor.position = Vector3.zero;

        for (int i = 0; i < 3; i++)
        {
            float y = 14.1f + i * 1.25f;
            float angle = i * 24f;
            CreateCylinder($"Floating Reactor Ring {i + 1}", reactor, new Vector3(0f, y, 0f), new Vector3(4.8f + i * 0.75f, 0.08f, 4.8f + i * 0.75f), i % 2 == 0 ? "CyanEmission" : "MagentaEmission", Quaternion.Euler(0f, angle, 0f));
        }

        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 7.8f;
            CreateCylinder($"Core Brass Coolant Pipe {i + 1}", reactor, offset + Vector3.up * 14.2f, new Vector3(0.18f, 4f, 0.18f), "Brass", Quaternion.Euler(72f, angle, 0f));
            CreateCube($"Core Warning Light {i + 1}", reactor, offset + Vector3.up * 13.25f, new Vector3(0.42f, 0.22f, 0.42f), i % 2 == 0 ? "CyanEmission" : "RedGateEmission", Quaternion.Euler(0f, angle, 0f));
        }
    }

    private static void BuildGameplayMarkers(Transform root)
    {
        Transform markers = CreateGroup("Gameplay Markers", root);

        CreateMarker("Player Start Marker", markers, new Vector3(0f, 14.4f, -32f));
        CreatePlayerStartBeacon(markers, new Vector3(0f, 14.4f, -32f));
        CreateMarker("Core Defense Marker", markers, new Vector3(0f, 16f, 0f));
        CreateMarker("Zombie Spawn Marker North", markers, new Vector3(0f, 0.5f, 34f));
        CreateMarker("Zombie Spawn Marker East", markers, new Vector3(34f, 0.5f, 0f));
        CreateMarker("Zombie Spawn Marker South", markers, new Vector3(0f, 0.5f, -34f));
        CreateMarker("Zombie Spawn Marker West", markers, new Vector3(-34f, 0.5f, 0f));
    }

    private static void CreatePlayerStartBeacon(Transform parent, Vector3 position)
    {
        Transform beacon = CreateGroup("PLAYER START BEACON", parent);
        beacon.position = position;

        GameObject baseDisc = CreateCylinder("Start Position Disc", beacon, Vector3.zero, new Vector3(2.2f, 0.08f, 2.2f), "CoreCyan");
        if (baseDisc.TryGetComponent(out Collider baseCollider))
            Object.DestroyImmediate(baseCollider);

        GameObject verticalBeam = CreateCylinder("Cyan Spawn Beam", beacon, Vector3.up * 3f, new Vector3(0.35f, 3f, 0.35f), "CoreCyan");
        if (verticalBeam.TryGetComponent(out Collider beamCollider))
            Object.DestroyImmediate(beamCollider);

        CreateCube("Look Direction Arrow", beacon, new Vector3(0f, 0.25f, 1.8f), new Vector3(0.8f, 0.2f, 2.4f), "WarningOrange");
    }

    private static void BuildEnemyRoutes(Transform root)
    {
        Transform routes = CreateGroup("Enemy Gate Routes", root);
        Transform core = GameObject.Find("Steam Arc Core")?.transform;

        CreateRoute(routes, "North Gate Route", "Zombie Spawn Marker North", core, new[]
        {
            new Vector3(0f, 0.55f, 38f),
            new Vector3(0f, 0.55f, 16f),
            new Vector3(0f, 8.65f, 30f),
            new Vector3(0f, 10.5f, 20f),
            new Vector3(0f, 12.9f, 8.5f),
            new Vector3(0f, 13.35f, 5.8f),
        });

        CreateRoute(routes, "East Gate Route", "Zombie Spawn Marker East", core, new[]
        {
            new Vector3(38f, 0.55f, 0f),
            new Vector3(16f, 0.55f, 0f),
            new Vector3(30f, 8.65f, 0f),
            new Vector3(20f, 10.5f, 0f),
            new Vector3(8.5f, 12.9f, 0f),
            new Vector3(5.8f, 13.35f, 0f),
        });

        CreateRoute(routes, "South Gate Route", "Zombie Spawn Marker South", core, new[]
        {
            new Vector3(0f, 0.55f, -38f),
            new Vector3(0f, 0.55f, -16f),
            new Vector3(0f, 8.65f, -30f),
            new Vector3(0f, 10.5f, -20f),
            new Vector3(0f, 12.9f, -8.5f),
            new Vector3(0f, 13.35f, -5.8f),
        });

        CreateRoute(routes, "West Gate Route", "Zombie Spawn Marker West", core, new[]
        {
            new Vector3(-38f, 0.55f, 0f),
            new Vector3(-16f, 0.55f, 0f),
            new Vector3(-30f, 8.65f, 0f),
            new Vector3(-20f, 10.5f, 0f),
            new Vector3(-8.5f, 12.9f, 0f),
            new Vector3(-5.8f, 13.35f, 0f),
        });
    }

    private static EnemyRoute CreateRoute(Transform parent, string routeName, string spawnMarkerName, Transform core, Vector3[] points)
    {
        Transform routeRoot = CreateGroup(routeName, parent);
        Transform spawn = GameObject.Find(spawnMarkerName)?.transform;
        Transform[] waypoints = new Transform[points.Length];

        for (int i = 0; i < points.Length; i++)
        {
            GameObject waypoint = CreateSphere($"{routeName} Point {i + 1:00}", routeRoot, points[i], new Vector3(0.8f, 0.8f, 0.8f), "RouteGreen");
            if (waypoint.TryGetComponent(out Collider collider))
                Object.DestroyImmediate(collider);

            waypoints[i] = waypoint.transform;
        }

        EnemyRoute route = routeRoot.gameObject.AddComponent<EnemyRoute>();
        route.Configure(spawn, waypoints, core);
        EditorUtility.SetDirty(route);
        return route;
    }

    private static void BuildPrototypeGameplayWiring(Transform root)
    {
        GameObject spawnerObject = new GameObject("Monster Spawner - Gate Prototype");
        spawnerObject.transform.SetParent(root);
        spawnerObject.transform.position = Vector3.zero;

        MonsterSpawner spawner = spawnerObject.AddComponent<MonsterSpawner>();
        spawner.isSpawnReady = false;
        spawner.spawnInterval = 2.5f;
        spawner.spawnRadius = 0f;
        spawner.monsterPrefab = LoadFirstPrefab(
            "Assets/Prefab/Ghoul.prefab",
            "Assets/Prefab/Enemy1.prefab",
            "Assets/_GhoulZombie/Ghoul.prefab",
            "Assets/ART FORLDER/QuarterView 3D Action BE5/Prefabs/Enemy A.prefab");

        Transform core = GameObject.Find("Steam Arc Core")?.transform;
        EnemyRoute[] routes = Object.FindObjectsByType<EnemyRoute>(FindObjectsInactive.Exclude);

        spawner.SetMainTarget(core);
        spawner.SetSpawnRoutes(routes);
        EditorUtility.SetDirty(spawnerObject);

        if (spawner.monsterPrefab == null)
            Debug.LogWarning("Gate prototype spawner was created, but no monster prefab was found.");
    }

    private static void BuildPlayablePrototype(Transform root)
    {
        Transform playerStart = GameObject.Find("Player Start Marker")?.transform;
        Transform core = GameObject.Find("Steam Arc Core")?.transform;

        GameObject canvasObject = InstantiatePrefab("Assets/Scenes/Canvas.prefab", "Gameplay Canvas", root);
        GameObject playerObject = InstantiatePrefab("Assets/Scenes/Player.prefab", "Player", root);
        GameObject shopObject = InstantiatePrefab("Assets/Scenes/Shop.prefab", "Shop - Ready Console", root);

        if (canvasObject != null)
            ConfigureLegacyCanvasForPrototype(canvasObject);

        if (playerObject != null)
        {
            playerObject.transform.position = playerStart != null ? playerStart.position : new Vector3(0f, 14.4f, -32f);
            playerObject.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            playerObject.name = "Player - FPS Controller";
            SetLayerIfExists(playerObject, "Player");
        }

        if (shopObject != null)
        {
            shopObject.transform.position = new Vector3(-8f, 14.6f, -31f);
            shopObject.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            SetLayerRecursive(shopObject, "Shop");
            BuildShopConsoleDressing(root, shopObject.transform);
        }

        Player player = playerObject != null ? playerObject.GetComponent<Player>() : null;
        HpManager playerHp = playerObject != null ? playerObject.GetComponent<HpManager>() : null;
        if (playerObject != null && playerHp == null)
            playerHp = playerObject.AddComponent<HpManager>();

        if (playerHp != null)
        {
            playerHp.maxHp = 300;
            playerHp.hp = 300;
        }

        if (player != null)
        {
            player.money = 250;
            player.ammo = 240;
            player.hasGrenades = 2;
        }

        Camera playerCamera = playerObject != null ? ConfigurePlayerCameras(playerObject) : null;

        Camera overviewCamera = GameObject.Find("Blockout Overview Camera")?.GetComponent<Camera>();
        if (overviewCamera != null)
            overviewCamera.enabled = false;

        StatusUI statusUI = Object.FindAnyObjectByType<StatusUI>(FindObjectsInactive.Include);
        CrossHairUI crossHairUI = Object.FindAnyObjectByType<CrossHairUI>(FindObjectsInactive.Include);
        LevelUpUI levelUpUI = Object.FindAnyObjectByType<LevelUpUI>(FindObjectsInactive.Include);
        PlayerInventoryUI inventoryUI = Object.FindAnyObjectByType<PlayerInventoryUI>(FindObjectsInactive.Include);
        InteractUI interactUI = Object.FindAnyObjectByType<InteractUI>(FindObjectsInactive.Include);
        ShopUI shopUI = Object.FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include);
        EventTextUI eventTextUI = Object.FindAnyObjectByType<EventTextUI>(FindObjectsInactive.Include);
        PlayTimeUI playTimeUI = Object.FindAnyObjectByType<PlayTimeUI>(FindObjectsInactive.Include);
        GameEndUI gameEndUI = Object.FindAnyObjectByType<GameEndUI>(FindObjectsInactive.Include);
        MonsterSpawner spawner = GameObject.Find("Monster Spawner - Gate Prototype")?.GetComponent<MonsterSpawner>();

        if (player != null)
        {
            Transform restartPoint = CreateMarker("Runtime Player Restart Point", root, playerObject.transform.position).transform;
            player.ConfigureSceneReferences(restartPoint, statusUI, crossHairUI, levelUpUI, inventoryUI, interactUI, shopUI, eventTextUI, playTimeUI, gameEndUI, playerHp, playerCamera);
            EditorUtility.SetDirty(player);
        }

        if (statusUI != null)
        {
            statusUI.Configure(player, playerHp);
            EditorUtility.SetDirty(statusUI);
        }

        if (shopUI != null)
        {
            shopUI.Configure(player);
            shopUI.Close();
            EditorUtility.SetDirty(shopUI);
        }

        if (playTimeUI != null)
        {
            playTimeUI.Configure(spawner, shopUI, eventTextUI, gameEndUI, new[] { 20f, 20f, 20f }, new[] { 60f, 75f, 90f });
            EditorUtility.SetDirty(playTimeUI);
        }

        if (spawner != null)
        {
            spawner.playerTarget = playerObject != null ? playerObject.transform : null;
            spawner.SetMainTarget(core);
            EditorUtility.SetDirty(spawner);
        }

        MainCenter mainCenter = core != null ? core.GetComponent<MainCenter>() : null;
        HpManager coreHp = core != null ? core.GetComponent<HpManager>() : null;
        if (mainCenter != null)
        {
            mainCenter.Configure(coreHp, gameEndUI, playTimeUI);
            EditorUtility.SetDirty(mainCenter);
        }

        PlaceStartingTurrets(root);
        BuildCyberHudOverlay(root, player, coreHp, playTimeUI);
        HidePrototypeMarkerRenderers();

        if (canvasObject == null)
            Debug.LogWarning("Gameplay Canvas prefab was not found. Prototype will run without full UI.");

        if (playerObject == null)
            Debug.LogWarning("Player prefab was not found. Prototype scene needs a player before Play testing.");
    }

    private static void ConfigureLegacyCanvasForPrototype(GameObject canvasObject)
    {
        canvasObject.name = "Gameplay Canvas - Legacy Systems Hidden";

        Canvas[] canvases = canvasObject.GetComponentsInChildren<Canvas>(true);
        foreach (Canvas canvas in canvases)
        {
            canvas.enabled = false;
            EditorUtility.SetDirty(canvas);
        }

        GraphicRaycaster[] raycasters = canvasObject.GetComponentsInChildren<GraphicRaycaster>(true);
        foreach (GraphicRaycaster raycaster in raycasters)
        {
            raycaster.enabled = false;
            EditorUtility.SetDirty(raycaster);
        }

        string[] visualNoiseNames =
        {
            "Up BackImage",
            "Down BackImage",
            "Left BackImage",
            "Right BackImage",
            "Shop Background Image",
            "Main Title",
            "Manu Title Panel",
            "LevelUp Background",
            "LevelUp Group",
            "EventText Panel",
        };

        foreach (string objectName in visualNoiseNames)
        {
            Transform target = FindChildRecursive(canvasObject.transform, objectName);
            if (target != null)
                target.gameObject.SetActive(false);
        }

        EditorUtility.SetDirty(canvasObject);
    }

    private static Camera ConfigurePlayerCameras(GameObject playerObject)
    {
        Camera mainCamera = null;
        Camera[] cameras = playerObject.GetComponentsInChildren<Camera>(true);

        foreach (Camera camera in cameras)
        {
            if (camera.name == "Main Camera")
                mainCamera = camera;
        }

        if (mainCamera == null && cameras.Length > 0)
            mainCamera = cameras[0];

        foreach (Camera camera in cameras)
        {
            if (camera == mainCamera)
            {
                camera.enabled = true;
                camera.tag = "MainCamera";
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.01f, 0.012f, 0.022f, 1f);
                camera.depth = 0f;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 180f;
            }
            else
            {
                camera.enabled = false;
                camera.tag = "Untagged";
            }

            EditorUtility.SetDirty(camera);
        }

        if (mainCamera != null)
            BuildPrototypeViewWeapon(mainCamera.transform);

        return mainCamera;
    }

    private static void BuildPrototypeViewWeapon(Transform cameraTransform)
    {
        Transform weapon = CreateGroup("Prototype Cyber Rifle Viewmodel", cameraTransform);
        weapon.localPosition = new Vector3(0.28f, -0.24f, 0.72f);
        weapon.localRotation = Quaternion.Euler(-4f, -5f, 0f);
        weapon.localScale = Vector3.one * 0.72f;

        DestroyColliders(CreateCube("Rifle Main Body", weapon, Vector3.zero, new Vector3(0.26f, 0.18f, 0.78f), "WetBlackMetal"));
        DestroyColliders(CreateCube("Cyan Power Core", weapon, new Vector3(0f, 0.055f, -0.05f), new Vector3(0.29f, 0.035f, 0.36f), "CyanEmission"));
        DestroyColliders(CreateCube("Magenta Heat Rail", weapon, new Vector3(0.015f, -0.095f, 0.04f), new Vector3(0.18f, 0.035f, 0.5f), "MagentaEmission"));
        DestroyColliders(CreateCube("Forward Barrel Shroud", weapon, new Vector3(0f, 0.03f, 0.52f), new Vector3(0.16f, 0.12f, 0.42f), "Gunmetal"));
        DestroyColliders(CreateCylinder("Brass Barrel", weapon, new Vector3(0f, 0.03f, 0.83f), new Vector3(0.045f, 0.42f, 0.045f), "Brass", Quaternion.Euler(90f, 0f, 0f)));
        DestroyColliders(CreateCube("Grip", weapon, new Vector3(0f, -0.23f, -0.18f), new Vector3(0.12f, 0.32f, 0.16f), "DarkIron", Quaternion.Euler(-14f, 0f, 0f)));
        DestroyColliders(CreateCube("Sight Hologram Glass", weapon, new Vector3(0f, 0.19f, 0.1f), new Vector3(0.2f, 0.12f, 0.035f), "HologramBlue"));
    }

    private static void HidePrototypeMarkerRenderers()
    {
        Transform beacon = GameObject.Find("PLAYER START BEACON")?.transform;
        if (beacon != null)
            SetRenderersEnabled(beacon, false);

        Transform routes = GameObject.Find("Enemy Gate Routes")?.transform;
        if (routes != null)
            SetRenderersEnabled(routes, false);
    }

    private static void BuildShopConsoleDressing(Transform root, Transform shop)
    {
        Transform console = CreateGroup("Shop Console Cyber-Steam Dressing", root);
        console.position = shop.position;
        console.rotation = shop.rotation;

        CreateCube("Riveted Service Counter", console, new Vector3(0f, 0.55f, 0f), new Vector3(4.4f, 1.1f, 1.25f), "WetBlackMetal");
        CreateCube("Brass Drawer Bank", console, new Vector3(0f, 0.25f, -0.72f), new Vector3(3.8f, 0.38f, 0.18f), "Brass");
        CreateCube("Cyan Hologram Shop Screen", console, new Vector3(0f, 2.1f, -0.38f), new Vector3(3.9f, 1.75f, 0.08f), "HologramBlue", Quaternion.Euler(-12f, 0f, 0f));
        CreateCube("Magenta Purchase Rail", console, new Vector3(0f, 1.32f, -0.82f), new Vector3(4.1f, 0.08f, 0.08f), "MagentaEmission");
        CreateCylinder("Pressure Gauge Left", console, new Vector3(-1.55f, 1.45f, -0.78f), new Vector3(0.42f, 0.08f, 0.42f), "WarningYellow", Quaternion.Euler(90f, 0f, 0f));
        CreateCylinder("Pressure Gauge Right", console, new Vector3(1.55f, 1.45f, -0.78f), new Vector3(0.42f, 0.08f, 0.42f), "WarningYellow", Quaternion.Euler(90f, 0f, 0f));

        for (int i = 0; i < 3; i++)
        {
            CreateCube($"Ammo Crate Stack {i + 1}", console, new Vector3(-3f, 0.32f + i * 0.52f, 0.25f), new Vector3(1.1f, 0.48f, 0.9f), "Gunmetal");
            CreateCube($"Ammo Crate Neon Tag {i + 1}", console, new Vector3(-3f, 0.33f + i * 0.52f, -0.22f), new Vector3(0.65f, 0.06f, 0.07f), "CyanEmission");
        }

        CreateCylinder("Mini Turret Blueprint Pedestal", console, new Vector3(3f, 0.35f, 0.15f), new Vector3(0.8f, 0.35f, 0.8f), "Brass");
        CreateCylinder("Mini Turret Preview Base", console, new Vector3(3f, 0.9f, 0.15f), new Vector3(0.5f, 0.24f, 0.5f), "WetBlackMetal");
        CreateCube("Mini Turret Preview Barrel", console, new Vector3(3f, 1.14f, -0.32f), new Vector3(0.18f, 0.18f, 0.9f), "CyanEmission");
        CreatePointLight("Shop Console Magenta Work Light", root, shop.position + Vector3.up * 2.2f + shop.forward * -0.4f, new Color(1f, 0.05f, 0.65f), 7f, 2.5f);
    }

    private static void BuildCyberHudOverlay(Transform root, Player player, HpManager coreHp, PlayTimeUI playTimeUI)
    {
        GameObject canvasObject = new GameObject("Cyber HUD Overlay");
        canvasObject.transform.SetParent(root);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform rootRect = canvasObject.GetComponent<RectTransform>();

        Image topFrame = CreateHudPanel("Top Cyan Defense Frame", rootRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(820f, 54f), new Color(0f, 0.85f, 1f, 0.11f));
        Image leftBracket = CreateHudPanel("Left Magenta Combat Bracket", rootRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(16f, 470f), new Color(1f, 0.05f, 0.65f, 0.28f));
        Image rightBracket = CreateHudPanel("Right Cyan Combat Bracket", rootRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-34f, 0f), new Vector2(16f, 470f), new Color(0f, 0.85f, 1f, 0.25f));
        Image bottomFrame = CreateHudPanel("Bottom Resource Rail", rootRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(780f, 56f), new Color(0.02f, 0.02f, 0.035f, 0.42f));
        Image reticleDot = CreateHudPanel("Cyber Reticle Dot", rootRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f), new Color(0.08f, 0.95f, 1f, 0.85f));
        Image reticleTop = CreateHudPanel("Cyber Reticle Top", rootRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(3f, 24f), new Color(0.08f, 0.95f, 1f, 0.55f));
        Image reticleBottom = CreateHudPanel("Cyber Reticle Bottom", rootRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(3f, 24f), new Color(1f, 0.05f, 0.65f, 0.5f));
        Image reticleLeft = CreateHudPanel("Cyber Reticle Left", rootRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-22f, 0f), new Vector2(24f, 3f), new Color(0.08f, 0.95f, 1f, 0.55f));
        Image reticleRight = CreateHudPanel("Cyber Reticle Right", rootRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(24f, 3f), new Color(1f, 0.05f, 0.65f, 0.5f));

        TextMeshProUGUI objective = CreateHudText("HUD Objective Text", rootRect, "DEFEND THE STEAM ARC CORE", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(760f, 42f), 25f, new Color(0.77f, 0.98f, 1f));
        TextMeshProUGUI stage = CreateHudText("HUD Stage Text", rootRect, "READY // WAVE 01", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -46f), new Vector2(360f, 42f), 22f, new Color(1f, 0.18f, 0.68f), TextAlignmentOptions.Left);
        TextMeshProUGUI core = CreateHudText("HUD Core Text", rootRect, "CORE 1000/1000", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -46f), new Vector2(360f, 42f), 22f, new Color(0.15f, 0.95f, 1f), TextAlignmentOptions.Right);
        TextMeshProUGUI resources = CreateHudText("HUD Resource Text", rootRect, "CREDITS 0250  //  AMMO 240  //  GREN 02", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(730f, 42f), 22f, new Color(1f, 0.92f, 0.62f));

        NightOwlPrototypeHud hud = canvasObject.AddComponent<NightOwlPrototypeHud>();
        hud.ConfigureTextTargets(objective, stage, core, resources);
        hud.Configure(player, coreHp, playTimeUI);

        EditorUtility.SetDirty(topFrame);
        EditorUtility.SetDirty(leftBracket);
        EditorUtility.SetDirty(rightBracket);
        EditorUtility.SetDirty(bottomFrame);
        EditorUtility.SetDirty(reticleDot);
        EditorUtility.SetDirty(reticleTop);
        EditorUtility.SetDirty(reticleBottom);
        EditorUtility.SetDirty(reticleLeft);
        EditorUtility.SetDirty(reticleRight);
        EditorUtility.SetDirty(canvasObject);
    }

    private static void PlaceStartingTurrets(Transform root)
    {
        GameObject normalTurretPrefab = LoadFirstPrefab("Assets/Prefab/NormalTurret.prefab", "Assets/Prefab/NormalTurret 1.prefab", "Assets/Prefab/Turret 1.prefab");
        if (normalTurretPrefab == null)
        {
            Debug.LogWarning("No turret prefab found for starting turret placement.");
            return;
        }

        Transform turretGroup = CreateGroup("Starting Defense Turrets", root);
        string[] padNames = { "Turret Pad 01", "Turret Pad 02", "Turret Pad 03", "Turret Pad 04" };

        foreach (string padName in padNames)
        {
            Transform pad = GameObject.Find(padName)?.transform;
            if (pad == null)
                continue;

            GameObject turret = PrefabUtility.InstantiatePrefab(normalTurretPrefab) as GameObject;
            if (turret == null)
                continue;

            turret.name = $"Starting {padName} Turret";
            turret.transform.SetParent(turretGroup);
            turret.transform.position = pad.position + Vector3.up * 0.4f;
            turret.transform.rotation = Quaternion.LookRotation((Vector3.zero - turret.transform.position).normalized, Vector3.up);
            SetLayerRecursive(turret, "Turret");
            BuildCyberSteamTurretDressing(turret.transform);
            EditorUtility.SetDirty(turret);
        }
    }

    private static void BuildCyberSteamTurretDressing(Transform turret)
    {
        if (turret == null)
            return;

        Transform skin = CreateGroup("Cyber-Steam Turret Armor Kit", turret);
        skin.localPosition = Vector3.zero;
        skin.localRotation = Quaternion.identity;

        DestroyColliders(CreateCylinder("Heavy Brass Rotation Bearing", skin, new Vector3(0f, 0.18f, 0f), new Vector3(0.9f, 0.28f, 0.9f), "Brass"));
        DestroyColliders(CreateCube("Black Armored Receiver", skin, new Vector3(0f, 0.75f, 0f), new Vector3(1.1f, 0.55f, 0.95f), "WetBlackMetal"));
        DestroyColliders(CreateCube("Cyan Targeting Core", skin, new Vector3(0f, 0.86f, 0.5f), new Vector3(0.72f, 0.2f, 0.1f), "CyanEmission"));
        DestroyColliders(CreateCube("Magenta Heat Sink Left", skin, new Vector3(-0.62f, 0.76f, 0f), new Vector3(0.08f, 0.42f, 0.74f), "MagentaEmission"));
        DestroyColliders(CreateCube("Magenta Heat Sink Right", skin, new Vector3(0.62f, 0.76f, 0f), new Vector3(0.08f, 0.42f, 0.74f), "MagentaEmission"));

        for (int i = -1; i <= 1; i++)
        {
            DestroyColliders(CreateCylinder($"Triple Barrel {i + 2}", skin, new Vector3(i * 0.18f, 0.83f, 0.95f), new Vector3(0.055f, 0.7f, 0.055f), "Gunmetal", Quaternion.Euler(90f, 0f, 0f)));
            DestroyColliders(CreateCylinder($"Barrel Brass Coil {i + 2}", skin, new Vector3(i * 0.18f, 0.83f, 0.62f), new Vector3(0.075f, 0.12f, 0.075f), "Brass", Quaternion.Euler(90f, 0f, 0f)));
        }

        DestroyColliders(CreateCube("Rear Steam Capacitor Tank", skin, new Vector3(0f, 0.8f, -0.72f), new Vector3(0.55f, 0.75f, 0.28f), "OxidizedCopper"));
        DestroyColliders(CreateCylinder("Pressure Gauge", skin, new Vector3(0f, 1.22f, -0.92f), new Vector3(0.18f, 0.035f, 0.18f), "WarningYellow", Quaternion.Euler(90f, 0f, 0f)));
    }

    private static Transform CreateGroup(string name, Transform parent)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent);
        return group.transform;
    }

    private static GameObject CreateMarker(string name, Transform parent, Vector3 position)
    {
        GameObject marker = new GameObject(name);
        marker.transform.SetParent(parent);
        marker.transform.position = position;
        return marker;
    }

    private static void CreateMegastructureColumn(Transform parent, string name, Vector3 position, string neonMaterialKey)
    {
        Transform column = CreateGroup(name, parent);
        column.position = position;
        CreateCylinder("Core Shaft", column, Vector3.zero, new Vector3(4f, 28f, 4f), "DarkIron");
        CreateCube("Vertical Neon Strip A", column, new Vector3(2.05f, 0f, 0f), new Vector3(0.2f, 22f, 0.35f), neonMaterialKey);
        CreateCube("Vertical Neon Strip B", column, new Vector3(-2.05f, 0f, 0f), new Vector3(0.2f, 22f, 0.35f), neonMaterialKey);
        CreateCylinder("Brass Service Pipe", column, new Vector3(0f, 0f, 2.8f), new Vector3(0.6f, 28f, 0.6f), "Brass");
    }

    private static GameObject CreateCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        return CreateCube(name, parent, position, scale, materialKey, Quaternion.identity);
    }

    private static GameObject CreateWalkableCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        return CreateWalkableCube(name, parent, position, scale, materialKey, Quaternion.identity);
    }

    private static GameObject CreateWalkableCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        GameObject gameObject = CreateCube(name, parent, position, scale, materialKey, rotation);
        MarkWalkable(gameObject);
        return gameObject;
    }

    private static GameObject CreateWalkableRamp(string name, Transform parent, Vector3 lowPoint, Vector3 highPoint, float width, float thickness, string materialKey)
    {
        Vector3 horizontal = new Vector3(highPoint.x - lowPoint.x, 0f, highPoint.z - lowPoint.z);
        float horizontalDistance = horizontal.magnitude;
        float verticalDistance = highPoint.y - lowPoint.y;
        float slopeLength = Vector3.Distance(lowPoint, highPoint);
        Vector3 center = (lowPoint + highPoint) * 0.5f;

        Quaternion rotation = Quaternion.identity;
        if (horizontalDistance > 0.001f)
        {
            Vector3 direction = horizontal / horizontalDistance;
            float pitch = Mathf.Atan2(verticalDistance, horizontalDistance) * Mathf.Rad2Deg;
            rotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(-pitch, 0f, 0f);
        }

        return CreateWalkableCube(name, parent, center, new Vector3(width, thickness, slopeLength), materialKey, rotation);
    }

    private static GameObject CreateDecorCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        return CreateDecorCube(name, parent, position, scale, materialKey, Quaternion.identity);
    }

    private static GameObject CreateDecorCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        GameObject gameObject = CreateCube(name, parent, position, scale, materialKey, rotation);
        DestroyColliders(gameObject);
        return gameObject;
    }

    private static GameObject CreateCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        gameObject.name = name;
        gameObject.transform.SetParent(parent);
        gameObject.transform.localPosition = position;
        gameObject.transform.localRotation = rotation;
        gameObject.transform.localScale = scale;
        ApplyMaterial(gameObject, materialKey);
        return gameObject;
    }

    private static GameObject CreateCylinder(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        return CreateCylinder(name, parent, position, scale, materialKey, Quaternion.identity);
    }

    private static GameObject CreateCylinder(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        gameObject.name = name;
        gameObject.transform.SetParent(parent);
        gameObject.transform.localPosition = position;
        gameObject.transform.localRotation = rotation;
        gameObject.transform.localScale = scale;
        ApplyMaterial(gameObject, materialKey);
        return gameObject;
    }

    private static GameObject CreateDecorCylinder(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        return CreateDecorCylinder(name, parent, position, scale, materialKey, Quaternion.identity);
    }

    private static GameObject CreateDecorCylinder(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        GameObject gameObject = CreateCylinder(name, parent, position, scale, materialKey, rotation);
        DestroyColliders(gameObject);
        return gameObject;
    }

    private static GameObject CreateSphere(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        gameObject.name = name;
        gameObject.transform.SetParent(parent);
        gameObject.transform.localPosition = position;
        gameObject.transform.localScale = scale;
        ApplyMaterial(gameObject, materialKey);
        return gameObject;
    }

    private static void CreatePointLight(string name, Transform parent, Vector3 position, Color color, float range, float intensity)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.transform.SetParent(parent);
        lightObject.transform.position = position;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
    }

    private static Transform FindChildRecursive(Transform parent, string childName)
    {
        if (parent == null)
            return null;

        foreach (Transform child in parent)
        {
            if (child.name == childName)
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private static void SetRenderersEnabled(Transform root, bool enabled)
    {
        if (root == null)
            return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            renderer.enabled = enabled;
            EditorUtility.SetDirty(renderer);
        }
    }

    private static void SetCollidersEnabled(Transform root, bool enabled)
    {
        if (root == null)
            return;

        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
        {
            collider.enabled = enabled;
            EditorUtility.SetDirty(collider);
        }
    }

    private static void DestroyColliders(GameObject gameObject)
    {
        if (gameObject == null)
            return;

        Collider[] colliders = gameObject.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
            Object.DestroyImmediate(collider);
    }

    private static void CreateWorldLabel(string name, Transform parent, string text, Vector3 localPosition, Quaternion localRotation, float fontSize, Color color)
    {
        GameObject labelObject = new GameObject(name);
        labelObject.transform.SetParent(parent);
        labelObject.transform.localPosition = localPosition;
        labelObject.transform.localRotation = localRotation;

        TextMeshPro label = labelObject.AddComponent<TextMeshPro>();
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(12f, 2f);
    }

    private static Image CreateHudPanel(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 size, Color color)
    {
        GameObject panelObject = new GameObject(name);
        panelObject.transform.SetParent(parent, false);

        RectTransform rect = panelObject.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Image image = panelObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI CreateHudText(
        string name,
        RectTransform parent,
        string text,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 anchoredPosition,
        Vector2 size,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        RectTransform rect = textObject.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        TextMeshProUGUI textComponent = textObject.AddComponent<TextMeshProUGUI>();
        textComponent.text = text;
        textComponent.fontSize = fontSize;
        textComponent.alignment = alignment;
        textComponent.color = color;
        textComponent.raycastTarget = false;
        textComponent.textWrappingMode = TextWrappingModes.NoWrap;
        return textComponent;
    }

    private static GameObject InstantiatePrefab(string prefabPath, string instanceName, Transform parent)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            return null;

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            return null;

        instance.name = instanceName;
        instance.transform.SetParent(parent);
        EditorUtility.SetDirty(instance);
        return instance;
    }

    private static GameObject InstantiateSetPiecePrefab(string prefabPath, string instanceName, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        GameObject instance = InstantiatePrefab(prefabPath, instanceName, parent);
        if (instance == null)
        {
            Debug.LogWarning($"Optional set-piece prefab not found: {prefabPath}");
            return null;
        }

        instance.transform.position = position;
        instance.transform.rotation = rotation;
        instance.transform.localScale = scale;
        DestroyColliders(instance);
        EditorUtility.SetDirty(instance);
        return instance;
    }

    private static GameObject InstantiateSetPiecePrefabFitted(
        string prefabPath,
        string instanceName,
        Transform parent,
        Vector3 position,
        Quaternion rotation,
        float targetMaxDimension,
        bool alignBottomToPositionY = true)
    {
        GameObject instance = InstantiatePrefab(prefabPath, instanceName, parent);
        if (instance == null)
        {
            Debug.LogWarning($"Optional set-piece prefab not found: {prefabPath}");
            return null;
        }

        instance.transform.position = position;
        instance.transform.rotation = rotation;
        instance.transform.localScale = Vector3.one;

        if (TryGetRendererBounds(instance, out Bounds bounds))
        {
            float maxDimension = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (maxDimension > 0.001f)
            {
                float scale = Mathf.Clamp(targetMaxDimension / maxDimension, 0.01f, 1.25f);
                instance.transform.localScale = Vector3.one * scale;
            }

            if (alignBottomToPositionY && TryGetRendererBounds(instance, out Bounds fittedBounds))
            {
                Vector3 adjustedPosition = instance.transform.position;
                adjustedPosition.y += position.y - fittedBounds.min.y;
                instance.transform.position = adjustedPosition;
            }
        }

        DestroyColliders(instance);
        EditorUtility.SetDirty(instance);
        return instance;
    }

    private static bool TryGetRendererBounds(GameObject root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bounds = new Bounds(root.transform.position, Vector3.zero);
        bool hasBounds = false;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    private static GameObject LoadFirstPrefab(params string[] prefabPaths)
    {
        foreach (string prefabPath in prefabPaths)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab != null)
                return prefab;
        }

        return null;
    }

    private static void SetLayerIfExists(GameObject gameObject, string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer >= 0)
            gameObject.layer = layer;
    }

    private static void SetLayerRecursive(GameObject gameObject, string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0 || gameObject == null)
            return;

        Transform[] children = gameObject.GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
            child.gameObject.layer = layer;
    }

    private static void MarkWalkable(GameObject gameObject)
    {
        if (gameObject == null)
            return;

        SetLayerIfExists(gameObject, "Floor");

        try
        {
            gameObject.tag = "Floor";
        }
        catch
        {
            Debug.LogWarning($"Floor tag does not exist. Could not tag {gameObject.name}.");
        }
    }

    private static void ApplyMaterial(GameObject gameObject, string materialKey)
    {
        if (Materials.TryGetValue(materialKey, out Material material))
        {
            Renderer renderer = gameObject.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
            }
        }
    }
}
