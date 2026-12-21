using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class NightOwlCyberSteamArtDresser
{
    const string DressingRootName = "NightOwl Cyber-Steam Art Dressing V1";
    const string CleanDesignRootName = "NightOwl Clean Cyber-Steam Design V1";
    const string ModularModelRootName = "NightOwl Modular Model Dressing V1";
    const string CableWiringRootName = "NightOwl Cable Wiring Dressing V1";
    const string MaterialFolder = "Assets/Art/Materials/CyberSteamDressing";

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    [MenuItem("NightOwl/2. Dress Current Cyber-Steam Arena")]
    public static void DressCurrentArena()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before applying NightOwl art dressing.");
            return;
        }

        EnsureFolders();
        LoadMaterials();
        ReplaceExistingDressingRoot();

        Transform root = new GameObject(DressingRootName).transform;

        DressUpperCore(root);
        DressZombieGates(root);
        DressTurretBays(root);
        DressShopAndPlayerDeck(root);
        ApplyTurretArmorKits();

        SetCollidersEnabled(root, false);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log("NightOwl cyber-steam art dressing applied to the current scene.");
    }

    [MenuItem("NightOwl/3. Clean Current Arena Vertical Flow")]
    public static void CleanCurrentVerticalFlow()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before cleaning NightOwl vertical flow.");
            return;
        }

        EnsureFolders();
        LoadMaterials();

        DestroyNamedObject(DressingRootName);
        DestroyNamedObject("Readable Zombie Stair Flow - Gate To Upper Core");
        DestroyNamedObject("Ascent Route Dressing - Stairs Rails Pipes");
        DestroyNamedObject("Layered Underground City Walls - Cohesive Background");
        DestroyNamedObject("Cohesive Underground Cyber City Wall Dressing");
        DestroyNamedObject("Vertical Defense Routes");
        DestroyNamedObject("High Deck Low Front Guard Rail");
        DestroyNamedObject("High Deck Front Cyan Sight Line");
        DestroyNamedObject("High Deck Low Front Guard Rail Left");
        DestroyNamedObject("High Deck Low Front Guard Rail Right");
        DestroyNamedObject("High Deck Front Cyan Sight Line Left");
        DestroyNamedObject("High Deck Front Cyan Sight Line Right");
        DestroyNamedObject("Enemy Gate Routes");
        RemoveZombieCrowdSilhouetteObjects();

        MirrorGateAscentRampsFromEastTemplate();
        RebuildEnemyRoutesFromCurrentRamps();
        ResetSceneViewCamera();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("NightOwl vertical flow cleaned. Preserved user-edited geometry, mirrored the live East 1F-to-2F ramp, rebuilt enemy routes, and reset Scene view.");
    }

    [MenuItem("NightOwl/5. Move Core Turrets To Corners")]
    public static void MoveCoreTurretsToCorners()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before moving NightOwl core turrets.");
            return;
        }

        Vector3[] cornerPositions = GetCoreTurretCornerPositions();
        for (int i = 0; i < cornerPositions.Length; i++)
            MoveCoreTurretPadAndTurret(i + 1, cornerPositions[i]);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("NightOwl core turrets moved to upper-core platform corners. Player-to-core geometry was not touched.");
    }

    [MenuItem("NightOwl/6. Remove Zombie Crowd Silhouettes")]
    public static void RemoveZombieCrowdSilhouettes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before removing NightOwl zombie crowd silhouettes.");
            return;
        }

        int removed = RemoveZombieCrowdSilhouetteObjects();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"Removed {removed} NightOwl zombie crowd silhouette objects.");
    }

    [MenuItem("NightOwl/7. Apply Clean Cyber-Steam Design")]
    public static void ApplyCleanCyberSteamDesign()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before applying NightOwl clean cyber-steam design.");
            return;
        }

        EnsureFolders();
        LoadMaterials();
        RemoveZombieCrowdSilhouetteObjects();
        DestroyNamedObject(CleanDesignRootName);

        ApplyCyberSteamMaterialsToCurrentMap();

        Transform root = new GameObject(CleanDesignRootName).transform;
        BuildCleanCoreLighting(root);
        BuildCleanGateLighting(root);
        BuildCleanLevelLighting(root);
        SetCollidersEnabled(root, false);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Applied clean cyber-steam design: materials, lighting, core rings, and gate labels only. No gameplay path geometry was recreated.");
    }

    [MenuItem("NightOwl/8. Remove Apocalypse Placeholder Model Dressing")]
    public static void ApplyModularModelDressing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before removing NightOwl placeholder model dressing.");
            return;
        }

        DestroyNamedObject(ModularModelRootName);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Removed NightOwl apocalypse/industrial placeholder model dressing. Import a dedicated cyberpunk or sci-fi modular kit before replacing blockout art.");
    }

    [MenuItem("NightOwl/9. Apply Cable Wiring Dressing")]
    public static void ApplyCableWiringDressing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before applying NightOwl cable wiring dressing.");
            return;
        }

        EnsureFolders();
        LoadMaterials();
        DestroyNamedObject(CableWiringRootName);

        Transform root = new GameObject(CableWiringRootName).transform;
        BuildCoreToTurretWiring(root);
        BuildGatePowerWiring(root);
        BuildRampCableTrays(root);
        BuildShopAndPlayerDeckWiring(root);
        BuildOverheadIndustrialCables(root);
        SetCollidersEnabled(root, false);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Applied NightOwl cable wiring dressing. It is decorative/non-colliding and does not rebuild gameplay geometry.");
    }

    static Vector3[] GetCoreTurretCornerPositions()
    {
        return new[]
        {
            new Vector3(-6.8f, 13.45f, 6.8f),
            new Vector3(6.8f, 13.45f, 6.8f),
            new Vector3(6.8f, 13.45f, -6.8f),
            new Vector3(-6.8f, 13.45f, -6.8f),
        };
    }

    static void MoveCoreTurretPadAndTurret(int index, Vector3 padPosition)
    {
        string padName = $"Turret Pad {index:00}";
        Transform pad = GameObject.Find(padName)?.transform;
        Vector3 oldPadPosition = pad != null ? pad.position : padPosition;
        Vector3 delta = padPosition - oldPadPosition;

        if (pad != null)
        {
            pad.position = padPosition;
            EditorUtility.SetDirty(pad);
        }

        MoveObjectsWithPrefix($"{padName} ", delta);
        MoveNamedStartingTurret(index, padPosition);
    }

    static void MoveObjectsWithPrefix(string namePrefix, Vector3 delta)
    {
        if (delta.sqrMagnitude < 0.000001f)
            return;

        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        foreach (Transform transform in transforms)
        {
            if (transform == null || !transform.name.StartsWith(namePrefix))
                continue;

            transform.position += delta;
            EditorUtility.SetDirty(transform);
        }
    }

    static void MoveNamedStartingTurret(int index, Vector3 padPosition)
    {
        string turretName = $"Starting Turret Pad {index:00} Turret";
        Transform turret = GameObject.Find(turretName)?.transform;
        if (turret == null)
            return;

        Vector3 turretPosition = padPosition + Vector3.up * 0.4f;
        turret.position = turretPosition;

        Vector3 lookTarget = new Vector3(0f, turretPosition.y, 0f);
        Vector3 lookDirection = lookTarget - turretPosition;
        if (lookDirection.sqrMagnitude > 0.001f)
            turret.rotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);

        EditorUtility.SetDirty(turret);
    }

    static int RemoveZombieCrowdSilhouetteObjects()
    {
        int removed = 0;
        removed += DestroyObjectsWithPrefix("Gate 1 Zombie Crowd Silhouette");
        removed += DestroyObjectsWithPrefix("Gate 2 Zombie Crowd Silhouette");
        removed += DestroyObjectsWithPrefix("Gate 3 Zombie Crowd Silhouette");
        removed += DestroyObjectsWithPrefix("Gate 4 Zombie Crowd Silhouette");
        removed += DestroyObjectsWithPrefix("Cyber Zombie Read");
        DestroyNamedObject("Zombie Crowd Visual Read - Non Gameplay");
        return removed;
    }

    static void ApplyCyberSteamMaterialsToCurrentMap()
    {
        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        foreach (Transform transform in transforms)
        {
            if (transform == null)
                continue;

            string name = transform.name;
            GameObject obj = transform.gameObject;

            if (name.Contains("Floor") || name.Contains("Platform") || name.Contains("Gallery") || name.Contains("Landing") || name.Contains("Catwalk") || name.Contains("Ramp"))
                ApplyMaterial(obj, "Gunmetal");
            else if (name.Contains("Wall") || name.Contains("Shell") || name.Contains("Column") || name.Contains("Pylon"))
                ApplyMaterial(obj, "DeepPanelBlue");
            else if (name.Contains("Gate") && !name.Contains("Route"))
                ApplyMaterial(obj, "BlackChrome");
            else if (name.Contains("Core"))
                ApplyMaterial(obj, "CoreCyanGlow");
            else if (name.Contains("Turret Pad"))
                ApplyMaterial(obj, "HazardPaint");
        }
    }

    static void BuildCleanCoreLighting(Transform root)
    {
        Transform core = GameObject.Find("Steam Arc Core")?.transform ?? GameObject.Find("Upper Core Defense Platform")?.transform;
        Vector3 corePosition = core != null ? core.position : new Vector3(0f, 16f, 0f);

        Transform group = CreateGroup("Core Light Treatment", root);
        group.position = corePosition;

        CreateDecorCylinder("Core Cyan Reactor Halo", group, new Vector3(0f, -2.55f, 0f), new Vector3(7.2f, 0.035f, 7.2f), "CoreCyanGlow");
        CreateDecorCylinder("Core Magenta Outer Halo", group, new Vector3(0f, -2.35f, 0f), new Vector3(11.5f, 0.035f, 11.5f), "MagentaGlow");
        CreateDecorCylinder("Core Brass Maintenance Ring", group, new Vector3(0f, -2.15f, 0f), new Vector3(13.5f, 0.08f, 13.5f), "AgedBrass");

        CreatePointLight("Core Cyan Key Light", root, corePosition + Vector3.up * 2.4f, new Color(0f, 0.9f, 1f), 24f, 4.5f);
        CreatePointLight("Core Magenta Rim Light", root, corePosition + new Vector3(0f, 0.8f, -5f), new Color(1f, 0.05f, 0.75f), 14f, 2.2f);
        CreateWorldLabel("Core Clean Label", group, "STEAM ARC CORE", new Vector3(0f, 2.8f, -4.6f), Quaternion.Euler(15f, 0f, 0f), 1.0f, new Color(0.2f, 0.95f, 1f));
    }

    static void BuildCleanGateLighting(Transform root)
    {
        AddGateLight(root, "North", FindPosition("Spawn Gate North", new Vector3(0f, 1.6f, 38f)), Vector3.back);
        AddGateLight(root, "East", FindPosition("Spawn Gate East", new Vector3(38f, 1.6f, 0f)), Vector3.left);
        AddGateLight(root, "South", FindPosition("Spawn Gate South", new Vector3(0f, 1.6f, -38f)), Vector3.forward);
        AddGateLight(root, "West", FindPosition("Spawn Gate West", new Vector3(-38f, 1.6f, 0f)), Vector3.right);
    }

    static void AddGateLight(Transform root, string direction, Vector3 position, Vector3 inward)
    {
        Transform group = CreateGroup($"{direction} Gate Clean Lighting", root);
        group.position = position;
        group.rotation = Quaternion.LookRotation(inward, Vector3.up);

        CreatePointLight($"{direction} Gate Red Warning Wash", root, position + Vector3.up * 1.2f + inward * 2f, new Color(1f, 0.03f, 0.01f), 12f, 3.4f);
        CreatePointLight($"{direction} Gate Cyan Counter Light", root, position + Vector3.up * 4.2f + inward * 4f, new Color(0.05f, 0.72f, 1f), 9f, 1.2f);
        CreateWorldLabel($"{direction} Gate Clean Label", group, $"GATE {direction.ToUpperInvariant()}", Vector3.up * 4.15f + inward * 1.5f, Quaternion.identity, 0.9f, new Color(1f, 0.2f, 0.08f));
    }

    static void BuildCleanLevelLighting(Transform root)
    {
        CreatePointLight("West Level Two Cyan Wash", root, new Vector3(-28f, 9.8f, 0f), new Color(0f, 0.75f, 1f), 18f, 1.4f);
        CreatePointLight("East Level Two Cyan Wash", root, new Vector3(28f, 9.8f, 0f), new Color(0f, 0.75f, 1f), 18f, 1.4f);
        CreatePointLight("North Level Two Magenta Wash", root, new Vector3(0f, 9.8f, 28f), new Color(1f, 0.05f, 0.75f), 18f, 1.2f);
        CreatePointLight("South Level Two Magenta Wash", root, new Vector3(0f, 9.8f, -28f), new Color(1f, 0.05f, 0.75f), 18f, 1.2f);
        CreateWorldLabel("Level Flow Label", root, "1F KILL FLOOR  >  2F TURRET GALLERY  >  UPPER CORE", new Vector3(0f, 15.4f, -20f), Quaternion.Euler(18f, 0f, 0f), 0.75f, new Color(0.85f, 0.96f, 1f));
    }

    static void BuildGateModelDressing(Transform root)
    {
        Transform group = CreateGroup("Model Gate Frames", root);
        AddGateModel(group, "North", FindPosition("Spawn Gate North", new Vector3(0f, 1.6f, 38f)), Vector3.back);
        AddGateModel(group, "East", FindPosition("Spawn Gate East", new Vector3(38f, 1.6f, 0f)), Vector3.left);
        AddGateModel(group, "South", FindPosition("Spawn Gate South", new Vector3(0f, 1.6f, -38f)), Vector3.forward);
        AddGateModel(group, "West", FindPosition("Spawn Gate West", new Vector3(-38f, 1.6f, 0f)), Vector3.right);
    }

    static void AddGateModel(Transform parent, string direction, Vector3 position, Vector3 inward)
    {
        Quaternion rotation = Quaternion.LookRotation(inward, Vector3.up);
        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_Fence1_Gate_A.prefab",
            $"{direction} Industrial Gate Mesh Frame",
            parent,
            position + inward * 0.65f + Vector3.down * 1.2f,
            rotation,
            8.5f);

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Buildings/IndBuilding1/Indbuilding1_Door_A.prefab",
            $"{direction} Heavy Service Door Mesh",
            parent,
            position + inward * 0.25f + Vector3.down * 1.3f,
            rotation,
            5.2f);
    }

    static void BuildRampSideModelDressing(Transform root)
    {
        Transform group = CreateGroup("Model Ramp Rails And Pipes", root);
        string[] rampNames =
        {
            "North Gate Ascent Ramp To Level 2",
            "East Gate Ascent Ramp To Level 2",
            "South Gate Ascent Ramp To Level 2",
            "West Gate Ascent Ramp To Level 2",
            "North Level 2 Ascent Ramp To Upper Core",
            "East Level 2 Ascent Ramp To Upper Core",
            "South Level 2 Ascent Ramp To Upper Core",
            "West Level 2 Ascent Ramp To Upper Core",
        };

        foreach (string rampName in rampNames)
            AddRampSideModels(group, rampName);
    }

    static void AddRampSideModels(Transform parent, string rampName)
    {
        if (!TryGetRampEndpoints(rampName, out Vector3 lowPoint, out Vector3 highPoint))
            return;

        Vector3 flatDirection = new Vector3(highPoint.x - lowPoint.x, 0f, highPoint.z - lowPoint.z);
        if (flatDirection.sqrMagnitude < 0.001f)
            return;

        Vector3 forward = flatDirection.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
        GameObject ramp = GameObject.Find(rampName);
        float sideOffset = ramp != null ? Mathf.Max(ramp.transform.lossyScale.x, ramp.transform.lossyScale.z) * 0.24f : 3.2f;

        for (int i = 0; i < 2; i++)
        {
            float t = i == 0 ? 0.33f : 0.67f;
            Vector3 center = Vector3.Lerp(lowPoint, highPoint, t) + Vector3.up * 0.9f;
            InstantiateSetPiecePrefabFitted(
                "Assets/Flooded_Grounds/Prefabs/Buildings/IndBuilding1/IndBuilding1_Deco_Handrail_Mid_A.prefab",
                $"{rampName} Left Handrail Mesh {i + 1}",
                parent,
                center + right * sideOffset,
                rotation,
                4.4f);
            InstantiateSetPiecePrefabFitted(
                "Assets/Flooded_Grounds/Prefabs/Buildings/IndBuilding1/IndBuilding1_Deco_Handrail_Mid_A.prefab",
                $"{rampName} Right Handrail Mesh {i + 1}",
                parent,
                center - right * sideOffset,
                rotation,
                4.4f);
        }

        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_Pipe_A.prefab",
            $"{rampName} Underside Pipe Mesh",
            parent,
            Vector3.Lerp(lowPoint, highPoint, 0.5f) + Vector3.down * 0.75f - right * sideOffset * 0.55f,
            rotation,
            5.6f,
            false);
    }

    static void BuildUpperCoreModelDressing(Transform root)
    {
        Transform group = CreateGroup("Model Upper Core Machinery", root);
        Vector3 core = FindPosition("Steam Arc Core", new Vector3(0f, 16f, 0f));

        for (int i = 0; i < 4; i++)
        {
            float angle = 45f + i * 90f;
            Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
            Vector3 offset = rotation * Vector3.forward * 8.8f;
            InstantiateSetPiecePrefabFitted(
                "Assets/Flooded_Grounds/Prefabs/Buildings/IndBuilding1/IndBuilding1_Deco_IntColumn_Base.prefab",
                $"Core Corner Machinery Base {i + 1}",
                group,
                new Vector3(offset.x, 13.1f, offset.z),
                rotation,
                3.2f);
            InstantiateSetPiecePrefabFitted(
                "Assets/Flooded_Grounds/Prefabs/Buildings/IndBuilding1/IndBuilding1_Deco_IntColumn_Mid.prefab",
                $"Core Corner Machinery Column {i + 1}",
                group,
                new Vector3(offset.x, 14.6f, offset.z),
                rotation,
                4.2f,
                false);
            InstantiateSetPiecePrefabFitted(
                "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_Pipe_B.prefab",
                $"Core Coolant Pipe Mesh {i + 1}",
                group,
                core + offset.normalized * 6.4f + Vector3.down * 1.1f,
                rotation,
                4.5f,
                false);
        }
    }

    static void BuildBackgroundPipeAndBillboardDressing(Transform root)
    {
        Transform group = CreateGroup("Model Background Pipes Billboards", root);

        Vector3[] factoryPositions =
        {
            new Vector3(-37f, 0f, 37f),
            new Vector3(37f, 0f, 37f),
            new Vector3(-37f, 0f, -37f),
            new Vector3(37f, 0f, -37f),
        };

        for (int i = 0; i < factoryPositions.Length; i++)
        {
            Vector3 position = factoryPositions[i];
            Quaternion rotation = Quaternion.LookRotation((Vector3.zero - position).normalized, Vector3.up);
            InstantiateSetPiecePrefabFitted(
                i % 2 == 0 ? "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_Factory_A.prefab" : "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_Factory_B.prefab",
                $"Far Wall Factory Silhouette Mesh {i + 1}",
                group,
                position,
                rotation,
                11f);
        }

        AddBillboard(group, "North Holo Billboard", new Vector3(-14f, 15f, 40.6f), Quaternion.Euler(0f, 180f, 0f), "LOWER CITY LOCKDOWN");
        AddBillboard(group, "East Holo Billboard", new Vector3(40.6f, 15f, 14f), Quaternion.Euler(0f, -90f, 0f), "STEAM ARC ONLINE");
        AddBillboard(group, "South Holo Billboard", new Vector3(14f, 15f, -40.6f), Quaternion.identity, "GATE BREACH");
        AddBillboard(group, "West Holo Billboard", new Vector3(-40.6f, 15f, -14f), Quaternion.Euler(0f, 90f, 0f), "NIGHTOWL");
    }

    static void AddBillboard(Transform parent, string name, Vector3 position, Quaternion rotation, string label)
    {
        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_Billboard_B.prefab",
            $"{name} Mesh",
            parent,
            position,
            rotation,
            6f,
            false);
        CreateWorldLabel($"{name} Text", parent, label, position + Vector3.up * 1.2f, rotation, 0.75f, new Color(0.1f, 0.95f, 1f));
    }

    static void BuildShopModelDressing(Transform root)
    {
        Transform group = CreateGroup("Model Shop Kiosk", root);
        Vector3 shopPosition = FindPosition("Shop - Ready Console", new Vector3(-8f, 14.6f, -31f));
        InstantiateSetPiecePrefabFitted(
            "Assets/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_Kiosk_A.prefab",
            "Ready Shop Real Kiosk Mesh",
            group,
            shopPosition + Vector3.down * 0.35f,
            Quaternion.Euler(0f, 90f, 0f),
            4.5f);
        CreateWorldLabel("Ready Shop Cyber Text", group, "TURRET / AMMO SHOP", shopPosition + new Vector3(0f, 2.5f, -0.9f), Quaternion.Euler(0f, 0f, 0f), 0.62f, new Color(1f, 0.1f, 0.72f));
    }

    static void BuildCoreToTurretWiring(Transform root)
    {
        Transform group = CreateGroup("Core To Turret Power Wiring", root);
        Vector3 corePosition = FindPosition("Steam Arc Core", new Vector3(0f, 16f, 0f));
        Vector3 coreBase = new Vector3(corePosition.x, 13.72f, corePosition.z);

        for (int i = 1; i <= 4; i++)
        {
            Transform pad = GameObject.Find($"Turret Pad {i:00}")?.transform;
            if (pad == null)
                continue;

            Vector3 padPosition = pad.position + Vector3.up * 0.22f;
            Vector3 direction = new Vector3(padPosition.x - coreBase.x, 0f, padPosition.z - coreBase.z);
            if (direction.sqrMagnitude < 0.001f)
                continue;

            Vector3 radial = direction.normalized;
            Vector3 junction = coreBase + radial * 3.2f;
            Vector3 padEntry = padPosition - radial * 1.1f;

            CreateCableBundle($"{pad.name} Core Power Feed", group, junction, padEntry, 0.055f, "CableRubber", 3);
            CreateCable($"{pad.name} Cyan Signal Line", group, junction + Vector3.up * 0.08f, padEntry + Vector3.up * 0.08f, 0.028f, "CoreCyanGlow");
            CreateDecorCube($"{pad.name} Power Junction Box", group, padEntry + Vector3.up * 0.12f, new Vector3(0.52f, 0.28f, 0.42f), "BlackChrome", Quaternion.LookRotation(radial, Vector3.up));
            CreatePointLight($"{pad.name} Tiny Power LED", group, padEntry + Vector3.up * 0.45f, new Color(0f, 0.95f, 1f), 2.3f, 0.55f);
        }
    }

    static void BuildGatePowerWiring(Transform root)
    {
        Transform group = CreateGroup("Gate Warning Power Wiring", root);
        AddGatePowerLine(group, "North", "North Gate Ascent Ramp To Level 2", FindPosition("Spawn Gate North", new Vector3(0f, 1.6f, 38f)));
        AddGatePowerLine(group, "East", "East Gate Ascent Ramp To Level 2", FindPosition("Spawn Gate East", new Vector3(38f, 1.6f, 0f)));
        AddGatePowerLine(group, "South", "South Gate Ascent Ramp To Level 2", FindPosition("Spawn Gate South", new Vector3(0f, 1.6f, -38f)));
        AddGatePowerLine(group, "West", "West Gate Ascent Ramp To Level 2", FindPosition("Spawn Gate West", new Vector3(-38f, 1.6f, 0f)));
    }

    static void AddGatePowerLine(Transform parent, string directionName, string rampName, Vector3 gatePosition)
    {
        if (!TryGetRampEndpoints(rampName, out Vector3 lowPoint, out Vector3 highPoint))
            return;

        Vector3 start = new Vector3(gatePosition.x, 0.18f, gatePosition.z);
        Vector3 nearRamp = new Vector3(lowPoint.x, 0.18f, lowPoint.z);
        Vector3 warningBox = Vector3.Lerp(start, nearRamp, 0.38f) + Vector3.up * 0.15f;

        CreateCableBundle($"{directionName} Gate Floor Trunk Cable", parent, start, nearRamp, 0.06f, "CableRubber", 4);
        CreateCable($"{directionName} Gate Red Alarm Wire", parent, start + Vector3.up * 0.08f, nearRamp + Vector3.up * 0.08f, 0.03f, "GateRedGlow");
        CreateDecorCube($"{directionName} Gate Alarm Power Box", parent, warningBox, new Vector3(0.56f, 0.34f, 0.46f), "BlackChrome", Quaternion.LookRotation((highPoint - lowPoint).normalized, Vector3.up));
        CreatePointLight($"{directionName} Gate Alarm Cable LED", parent, warningBox + Vector3.up * 0.35f, new Color(1f, 0.04f, 0.01f), 2.6f, 0.7f);
    }

    static void BuildRampCableTrays(Transform root)
    {
        Transform group = CreateGroup("Ramp Side Cable Trays", root);
        string[] rampNames =
        {
            "North Gate Ascent Ramp To Level 2",
            "East Gate Ascent Ramp To Level 2",
            "South Gate Ascent Ramp To Level 2",
            "West Gate Ascent Ramp To Level 2",
            "North Level 2 Ascent Ramp To Upper Core",
            "East Level 2 Ascent Ramp To Upper Core",
            "South Level 2 Ascent Ramp To Upper Core",
            "West Level 2 Ascent Ramp To Upper Core",
        };

        foreach (string rampName in rampNames)
            AddRampCableTray(group, rampName);
    }

    static void AddRampCableTray(Transform parent, string rampName)
    {
        if (!TryGetRampEndpoints(rampName, out Vector3 lowPoint, out Vector3 highPoint))
            return;

        Vector3 flatDirection = new Vector3(highPoint.x - lowPoint.x, 0f, highPoint.z - lowPoint.z);
        if (flatDirection.sqrMagnitude < 0.001f)
            return;

        Vector3 forward = flatDirection.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        GameObject ramp = GameObject.Find(rampName);
        float sideOffset = ramp != null ? Mathf.Min(Mathf.Max(ramp.transform.lossyScale.x, ramp.transform.lossyScale.z) * 0.24f, 4.2f) : 3f;
        Vector3 side = right * sideOffset;

        CreateCable($"{rampName} Left Cable Tray", parent, lowPoint + side + Vector3.up * 0.34f, highPoint + side + Vector3.up * 0.34f, 0.045f, "CableCopper");
        CreateCable($"{rampName} Right Cable Tray", parent, lowPoint - side + Vector3.up * 0.34f, highPoint - side + Vector3.up * 0.34f, 0.045f, "CableRubber");
        CreateCable($"{rampName} Cyan Thin Data Line", parent, lowPoint + side * 0.84f + Vector3.up * 0.46f, highPoint + side * 0.84f + Vector3.up * 0.46f, 0.024f, "CoreCyanGlow");
    }

    static void BuildShopAndPlayerDeckWiring(Transform root)
    {
        Transform group = CreateGroup("Shop And Player Deck Cable Looms", root);
        Vector3 shopPosition = FindPosition("Shop - Ready Console", new Vector3(-8f, 14.6f, -31f));
        Vector3 playerPosition = FindPosition("Player - FPS Controller", new Vector3(0f, 14.4f, -32f));
        Vector3 deckBus = new Vector3(0f, 13.92f, -28f);

        CreateCableBundle("Shop To Deck Power Loom", group, shopPosition + new Vector3(0f, 0.25f, 0f), deckBus, 0.045f, "CableRubber", 4);
        CreateCable("Player Spawn Cyan Data Cable", group, playerPosition + new Vector3(0f, 0.12f, 0.5f), deckBus + new Vector3(0f, 0.15f, -0.8f), 0.026f, "CoreCyanGlow");
        CreateDecorCube("Command Deck Cable Distribution Box", group, deckBus + Vector3.up * 0.18f, new Vector3(0.85f, 0.32f, 0.56f), "BlackChrome");
        CreatePointLight("Command Deck Distribution LED", group, deckBus + Vector3.up * 0.55f, new Color(1f, 0.08f, 0.72f), 2.4f, 0.6f);
    }

    static void BuildOverheadIndustrialCables(Transform root)
    {
        Transform group = CreateGroup("Overhead Industrial Cable Web", root);
        Vector3[] anchors =
        {
            new Vector3(-38f, 21f, 38f),
            new Vector3(38f, 22f, 38f),
            new Vector3(38f, 20f, -38f),
            new Vector3(-38f, 22f, -38f),
        };

        for (int i = 0; i < anchors.Length; i++)
        {
            Vector3 start = anchors[i];
            Vector3 end = new Vector3(0f, 18.5f + (i % 2) * 1.1f, 0f);
            Vector3 sag = Vector3.Lerp(start, end, 0.5f) + Vector3.down * 2.8f;
            CreateCable($"{i + 1} Overhead Cable A", group, start, sag, 0.07f, "CableRubber");
            CreateCable($"{i + 1} Overhead Cable B", group, sag, end, 0.07f, "CableRubber");
            CreateCable($"{i + 1} Overhead Magenta Fiber", group, start + Vector3.up * 0.18f, sag + Vector3.up * 0.18f, 0.025f, i % 2 == 0 ? "MagentaGlow" : "CoreCyanGlow");
            CreateCable($"{i + 1} Overhead Fiber Return", group, sag + Vector3.up * 0.18f, end + Vector3.up * 0.18f, 0.025f, i % 2 == 0 ? "MagentaGlow" : "CoreCyanGlow");
        }
    }

    static void MirrorGateAscentRampsFromEastTemplate()
    {
        GameObject eastRamp = GameObject.Find("East Gate Ascent Ramp To Level 2");
        if (eastRamp == null)
        {
            Debug.LogWarning("East Gate Ascent Ramp To Level 2 was not found. Move/create the East 1F-to-2F ramp first, then run this menu again.");
            return;
        }

        Transform arena = FindOrCreateGroup("Arena Shell");
        ApplyMirroredRamp("East Gate Ascent Ramp To Level 2", eastRamp.transform, 0f, arena);
        ApplyMirroredRamp("North Gate Ascent Ramp To Level 2", eastRamp.transform, -90f, arena);
        ApplyMirroredRamp("South Gate Ascent Ramp To Level 2", eastRamp.transform, 90f, arena);
        ApplyMirroredRamp("West Gate Ascent Ramp To Level 2", eastRamp.transform, 180f, arena);
    }

    static void ApplyMirroredRamp(string name, Transform eastTemplate, float yRotationDegrees, Transform parent)
    {
        GameObject ramp = GameObject.Find(name);
        if (ramp == null)
            ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);

        ramp.name = name;
        ramp.transform.SetParent(parent, true);

        Quaternion mirrorRotation = Quaternion.Euler(0f, yRotationDegrees, 0f);
        ramp.transform.position = mirrorRotation * eastTemplate.position;
        ramp.transform.rotation = mirrorRotation * eastTemplate.rotation;
        ramp.transform.localScale = eastTemplate.localScale;

        MarkWalkable(ramp);
        ApplyMaterial(ramp, "Gunmetal");
        EditorUtility.SetDirty(ramp);
    }

    static void RebuildEnemyRoutesFromCurrentRamps()
    {
        Transform root = CreateGroup("Enemy Gate Routes", null);
        Transform core = GameObject.Find("Steam Arc Core")?.transform;

        EnemyRoute[] routes =
        {
            CreateRoute(root, "North Gate Route", "Zombie Spawn Marker North", core, BuildRoutePoints("North", new Vector3(0f, 0.55f, 38f), new Vector3(0f, 13.35f, 5.8f))),
            CreateRoute(root, "East Gate Route", "Zombie Spawn Marker East", core, BuildRoutePoints("East", new Vector3(38f, 0.55f, 0f), new Vector3(5.8f, 13.35f, 0f))),
            CreateRoute(root, "South Gate Route", "Zombie Spawn Marker South", core, BuildRoutePoints("South", new Vector3(0f, 0.55f, -38f), new Vector3(0f, 13.35f, -5.8f))),
            CreateRoute(root, "West Gate Route", "Zombie Spawn Marker West", core, BuildRoutePoints("West", new Vector3(-38f, 0.55f, 0f), new Vector3(-5.8f, 13.35f, 0f))),
        };

        MonsterSpawner spawner = Object.FindAnyObjectByType<MonsterSpawner>(FindObjectsInactive.Include);
        if (spawner != null)
        {
            spawner.SetSpawnRoutes(routes);
            spawner.SetMainTarget(core);
            EditorUtility.SetDirty(spawner);
        }
    }

    static Vector3[] BuildRoutePoints(string direction, Vector3 spawnFallback, Vector3 coreEdgeFallback)
    {
        List<Vector3> points = new List<Vector3>();
        points.Add(FindPosition($"Zombie Spawn Marker {direction}", spawnFallback));

        AddRampPoints(points, $"{direction} Gate Ascent Ramp To Level 2");
        AddRampPoints(points, $"{direction} Level 2 Ascent Ramp To Upper Core");

        points.Add(coreEdgeFallback);
        return points.ToArray();
    }

    static void AddRampPoints(List<Vector3> points, string rampName)
    {
        if (!TryGetRampEndpoints(rampName, out Vector3 lowPoint, out Vector3 highPoint))
            return;

        AddUniqueRoutePoint(points, lowPoint + Vector3.up * 0.45f);
        AddUniqueRoutePoint(points, highPoint + Vector3.up * 0.45f);
    }

    static void AddUniqueRoutePoint(List<Vector3> points, Vector3 point)
    {
        if (points.Count == 0 || Vector3.Distance(points[points.Count - 1], point) > 0.75f)
            points.Add(point);
    }

    static bool TryGetRampEndpoints(string rampName, out Vector3 lowPoint, out Vector3 highPoint)
    {
        lowPoint = Vector3.zero;
        highPoint = Vector3.zero;

        GameObject ramp = GameObject.Find(rampName);
        if (ramp == null)
            return false;

        Transform transform = ramp.transform;
        Vector3 scale = transform.lossyScale;
        Vector3 localAxis = scale.x >= scale.z ? Vector3.right : Vector3.forward;
        float length = scale.x >= scale.z ? scale.x : scale.z;
        Vector3 worldAxis = transform.TransformDirection(localAxis).normalized * length;
        Vector3 a = transform.position - worldAxis * 0.5f;
        Vector3 b = transform.position + worldAxis * 0.5f;

        if (a.y <= b.y)
        {
            lowPoint = a;
            highPoint = b;
        }
        else
        {
            lowPoint = b;
            highPoint = a;
        }

        return true;
    }

    static EnemyRoute CreateRoute(Transform parent, string routeName, string spawnMarkerName, Transform core, Vector3[] points)
    {
        Transform routeRoot = CreateGroup(routeName, parent);
        Transform spawn = GameObject.Find(spawnMarkerName)?.transform;
        Transform[] waypoints = new Transform[points.Length];

        for (int i = 0; i < points.Length; i++)
        {
            GameObject waypoint = CreateDecorSphere($"{routeName} Point {i + 1:00}", routeRoot, points[i], new Vector3(0.45f, 0.45f, 0.45f), "CoreCyanGlow");
            waypoints[i] = waypoint.transform;
        }

        EnemyRoute route = routeRoot.gameObject.AddComponent<EnemyRoute>();
        route.Configure(spawn, waypoints, core);
        EditorUtility.SetDirty(route);
        return route;
    }

    static void EnsureFolders()
    {
        EnsureFolder("Assets", "Art");
        EnsureFolder("Assets/Art", "Materials");
        EnsureFolder("Assets/Art/Materials", "CyberSteamDressing");
    }

    static void EnsureFolder(string parent, string child)
    {
        string path = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }

    static void LoadMaterials()
    {
        Materials.Clear();
        AddMaterial("BlackChrome", new Color(0.012f, 0.014f, 0.02f), 0.92f, 0.78f);
        AddMaterial("Gunmetal", new Color(0.08f, 0.10f, 0.12f), 0.82f, 0.46f);
        AddMaterial("CableRubber", new Color(0.006f, 0.007f, 0.009f), 0.35f, 0.42f);
        AddMaterial("CableCopper", new Color(0.62f, 0.29f, 0.09f), 0.72f, 0.34f);
        AddMaterial("DeepPanelBlue", new Color(0.018f, 0.034f, 0.062f), 0.72f, 0.55f);
        AddMaterial("AgedBrass", new Color(0.78f, 0.49f, 0.18f), 0.75f, 0.38f);
        AddMaterial("OxidizedPipe", new Color(0.17f, 0.39f, 0.34f), 0.68f, 0.32f);
        AddMaterial("HazardPaint", new Color(1f, 0.66f, 0.05f), 0.18f, 0.22f);
        AddMaterial("CoreCyanGlow", new Color(0.03f, 0.92f, 1f), 0f, 0.9f, new Color(0f, 3.2f, 4.2f));
        AddMaterial("MagentaGlow", new Color(1f, 0.04f, 0.78f), 0f, 0.9f, new Color(4f, 0.02f, 2.8f));
        AddMaterial("GateRedGlow", new Color(1f, 0.035f, 0.02f), 0f, 0.65f, new Color(4f, 0.02f, 0.01f));
        AddMaterial("HologramGlass", new Color(0.13f, 0.83f, 1f, 0.55f), 0f, 0.95f, new Color(0f, 1.8f, 2.6f));
    }

    static void AddMaterial(string name, Color color, float metallic, float smoothness)
    {
        AddMaterial(name, color, metallic, smoothness, Color.black);
    }

    static void AddMaterial(string name, Color color, float metallic, float smoothness, Color emission)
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
        EditorUtility.SetDirty(material);
    }

    static void ReplaceExistingDressingRoot()
    {
        GameObject existing = GameObject.Find(DressingRootName);
        if (existing != null)
            Object.DestroyImmediate(existing);
    }

    static void DressUpperCore(Transform root)
    {
        Transform core = GameObject.Find("Steam Arc Core")?.transform ?? GameObject.Find("Core Defense Marker")?.transform;
        Vector3 corePosition = core != null ? core.position : new Vector3(0f, 16f, 0f);

        Transform group = CreateGroup("Upper Core Citadel Dressing", root);
        group.position = corePosition;

        CreateDecorCylinder("Cyan Inner Containment Ring", group, new Vector3(0f, -2.7f, 0f), new Vector3(5.8f, 0.06f, 5.8f), "CoreCyanGlow");
        CreateDecorCylinder("Magenta Outer Containment Ring", group, new Vector3(0f, -2.45f, 0f), new Vector3(8.8f, 0.06f, 8.8f), "MagentaGlow");
        CreateDecorCylinder("Brass Service Ring", group, new Vector3(0f, -2.15f, 0f), new Vector3(10.8f, 0.16f, 10.8f), "AgedBrass");

        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            Vector3 ringOffset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 5.6f;
            CreateDecorCube($"Core Armor Fin {i + 1}", group, ringOffset + Vector3.down * 0.8f, new Vector3(0.42f, 3.2f, 1.15f), "BlackChrome", Quaternion.Euler(0f, angle, 0f));
            CreateDecorCube($"Core Vertical Light Vein {i + 1}", group, ringOffset + Vector3.up * 0.2f, new Vector3(0.08f, 2.4f, 0.12f), i % 2 == 0 ? "CoreCyanGlow" : "MagentaGlow", Quaternion.Euler(0f, angle, 0f));
            CreateDecorCylinder($"Core Coolant Hose {i + 1}", group, ringOffset + Vector3.down * 3.1f, new Vector3(0.11f, 3.2f, 0.11f), "OxidizedPipe", Quaternion.Euler(62f, angle, 0f));
        }

        CreateWorldLabel("Core Citadel Floating Label", group, "UPPER CORE // FINAL LINE", new Vector3(0f, 3.2f, -3.8f), Quaternion.Euler(16f, 0f, 0f), 1.05f, new Color(0.2f, 0.96f, 1f));
        CreatePointLight("Core Citadel Cyan Fill", root, corePosition + Vector3.up * 1.2f, new Color(0f, 0.9f, 1f), 18f, 4.2f);
    }

    static void DressZombieGates(Transform root)
    {
        Transform group = CreateGroup("Gate District Dressing - Four Breach Mouths", root);

        DressGate(group, "North", FindPosition("Spawn Gate North", new Vector3(0f, 1.6f, 38f)), Vector3.back);
        DressGate(group, "East", FindPosition("Spawn Gate East", new Vector3(38f, 1.6f, 0f)), Vector3.left);
        DressGate(group, "South", FindPosition("Spawn Gate South", new Vector3(0f, 1.6f, -38f)), Vector3.forward);
        DressGate(group, "West", FindPosition("Spawn Gate West", new Vector3(-38f, 1.6f, 0f)), Vector3.right);
    }

    static void DressGate(Transform parent, string directionName, Vector3 position, Vector3 inward)
    {
        Transform gate = CreateGroup($"{directionName} Cyber Breach Gate Model", parent);
        gate.position = position;
        gate.rotation = Quaternion.LookRotation(inward, Vector3.up);

        CreateDecorCube("Black Hydraulic Gate Slab", gate, new Vector3(0f, 1.8f, 0.2f), new Vector3(15.5f, 5.6f, 0.55f), "BlackChrome");
        CreateDecorCube("Red Infected Gate Aperture", gate, new Vector3(0f, 1.15f, -0.18f), new Vector3(10.2f, 3.0f, 0.18f), "GateRedGlow");
        CreateDecorCube("Top Hazard Marquee", gate, new Vector3(0f, 4.7f, -0.25f), new Vector3(12.4f, 0.34f, 0.2f), "HazardPaint");
        CreateDecorCube("Left Servo Tower", gate, new Vector3(-8.1f, 1.8f, -0.2f), new Vector3(0.85f, 6.5f, 1.05f), "DeepPanelBlue");
        CreateDecorCube("Right Servo Tower", gate, new Vector3(8.1f, 1.8f, -0.2f), new Vector3(0.85f, 6.5f, 1.05f), "DeepPanelBlue");

        for (int i = -2; i <= 2; i++)
        {
            CreateDecorCylinder($"Steam Pipe Rib {i + 3}", gate, new Vector3(i * 2.7f, 5.35f, -0.35f), new Vector3(0.12f, 1.6f, 0.12f), "AgedBrass", Quaternion.Euler(0f, 0f, 90f));
            CreateDecorCube($"Red Scanner Tooth {i + 3}", gate, new Vector3(i * 1.8f, 3.25f, -0.42f), new Vector3(0.52f, 0.11f, 0.09f), "GateRedGlow");
        }

        CreateWorldLabel($"{directionName} Gate Breach Label", gate, $"BREACH {directionName.ToUpperInvariant()}", new Vector3(0f, 5.05f, -0.48f), Quaternion.identity, 0.82f, new Color(1f, 0.22f, 0.08f));
        CreatePointLight($"{directionName} Gate Red Fill", parent, position + Vector3.up * 2.1f + inward * 1.5f, new Color(1f, 0.05f, 0.02f), 9f, 2.8f);
    }

    static void DressVerticalRoutes(Transform root)
    {
        Transform group = CreateGroup("Ascent Route Dressing - Stairs Rails Pipes", root);

        DressRouteRun(group, "North Lower Ascent", new Vector3(0f, 0.6f, 34f), new Vector3(0f, 8.8f, 18f), 8.5f, "GateRedGlow");
        DressRouteRun(group, "East Lower Ascent", new Vector3(34f, 0.6f, 0f), new Vector3(18f, 8.8f, 0f), 8.5f, "GateRedGlow");
        DressRouteRun(group, "South Lower Ascent", new Vector3(0f, 0.6f, -34f), new Vector3(0f, 8.8f, -18f), 8.5f, "GateRedGlow");
        DressRouteRun(group, "West Lower Ascent", new Vector3(-34f, 0.6f, 0f), new Vector3(-18f, 8.8f, 0f), 8.5f, "GateRedGlow");

        DressRouteRun(group, "North Final Core Stair", new Vector3(0f, 8.8f, 18f), new Vector3(0f, 13.3f, 6f), 6.2f, "CoreCyanGlow");
        DressRouteRun(group, "East Final Core Stair", new Vector3(18f, 8.8f, 0f), new Vector3(6f, 13.3f, 0f), 6.2f, "CoreCyanGlow");
        DressRouteRun(group, "South Final Core Stair", new Vector3(0f, 8.8f, -18f), new Vector3(0f, 13.3f, -6f), 6.2f, "CoreCyanGlow");
        DressRouteRun(group, "West Final Core Stair", new Vector3(-18f, 8.8f, 0f), new Vector3(-6f, 13.3f, 0f), 6.2f, "CoreCyanGlow");
    }

    static void DressRouteRun(Transform parent, string name, Vector3 from, Vector3 to, float width, string lightMaterial)
    {
        Transform run = CreateGroup(name, parent);
        Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
        Vector3 forward = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);

        int segments = 9;
        for (int i = 0; i < segments; i++)
        {
            float t = (i + 0.5f) / segments;
            Vector3 pos = Vector3.Lerp(from, to, t);
            CreateDecorCube($"Segment Armor Step {i + 1:00}", run, pos, new Vector3(width, 0.08f, 0.62f), i % 2 == 0 ? "BlackChrome" : "DeepPanelBlue", rotation);
            CreateDecorCube($"Segment Neon Lip {i + 1:00}", run, pos + Vector3.up * 0.12f, new Vector3(width * 0.74f, 0.04f, 0.08f), lightMaterial, rotation);
        }

        CreateDecorCube("Left Safety Rail", run, Vector3.Lerp(from, to, 0.52f) + right * (width * 0.52f) + Vector3.up * 0.75f, new Vector3(0.12f, 0.18f, Vector3.Distance(from, to)), "AgedBrass", rotation);
        CreateDecorCube("Right Safety Rail", run, Vector3.Lerp(from, to, 0.52f) - right * (width * 0.52f) + Vector3.up * 0.75f, new Vector3(0.12f, 0.18f, Vector3.Distance(from, to)), "AgedBrass", rotation);
        CreateDecorCube("Route Direction Neon", run, Vector3.Lerp(from, to, 0.55f) + Vector3.up * 0.34f, new Vector3(width * 0.42f, 0.05f, Vector3.Distance(from, to) * 0.52f), lightMaterial, rotation);
    }

    static void DressTurretBays(Transform root)
    {
        Transform group = CreateGroup("Turret Bay Dressing - Mechanical Sockets", root);
        GameObject[] pads = FindNamedObjects("Turret Pad");

        foreach (GameObject pad in pads)
        {
            if (pad == null || !pad.name.StartsWith("Turret Pad"))
                continue;

            Vector3 position = pad.transform.position;
            Transform bay = CreateGroup($"{pad.name} Cyber Socket Dressing", group);
            bay.position = position;

            CreateDecorCylinder("Black Turntable Socket", bay, Vector3.up * 0.08f, new Vector3(2.35f, 0.13f, 2.35f), "BlackChrome");
            CreateDecorCylinder("Cyan Calibration Ring", bay, Vector3.up * 0.24f, new Vector3(1.6f, 0.035f, 1.6f), "CoreCyanGlow");

            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f;
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 2.05f;
                CreateDecorCube($"Clamp Arm {i + 1}", bay, offset + Vector3.up * 0.36f, new Vector3(0.32f, 0.26f, 0.86f), "AgedBrass", Quaternion.Euler(0f, angle, 0f));
                CreateDecorCube($"Clamp Neon Indicator {i + 1}", bay, offset + Vector3.up * 0.56f, new Vector3(0.09f, 0.07f, 0.68f), i % 2 == 0 ? "CoreCyanGlow" : "MagentaGlow", Quaternion.Euler(0f, angle, 0f));
            }
        }
    }

    static void DressShopAndPlayerDeck(Transform root)
    {
        Transform group = CreateGroup("Player Deck Dressing - Shop Armory Command", root);
        Vector3 shopPosition = FindPosition("Shop - Ready Console", new Vector3(-8f, 14.6f, -31f));
        Vector3 playerPosition = FindPosition("Player - FPS Controller", new Vector3(0f, 14.4f, -32f));

        Transform shop = CreateGroup("Cyberpunk Ready Shop Kiosk Model", group);
        shop.position = shopPosition;
        shop.rotation = Quaternion.Euler(0f, 90f, 0f);
        CreateDecorCube("Armory Counter Black Glass", shop, new Vector3(0f, 0.55f, 0f), new Vector3(4.8f, 1.1f, 1.25f), "BlackChrome");
        CreateDecorCube("Floating Blue Price Board", shop, new Vector3(0f, 2.25f, -0.42f), new Vector3(4.2f, 1.65f, 0.08f), "HologramGlass", Quaternion.Euler(-10f, 0f, 0f));
        CreateDecorCube("Magenta Purchase Scan Line", shop, new Vector3(0f, 1.38f, -0.82f), new Vector3(4.4f, 0.08f, 0.08f), "MagentaGlow");
        CreateDecorCylinder("Brass Pressure Gauge", shop, new Vector3(-1.75f, 1.42f, -0.82f), new Vector3(0.28f, 0.04f, 0.28f), "HazardPaint", Quaternion.Euler(90f, 0f, 0f));
        CreateDecorCylinder("Steam Ammo Canister", shop, new Vector3(2.75f, 0.62f, 0.12f), new Vector3(0.42f, 0.75f, 0.42f), "OxidizedPipe");
        CreateWorldLabel("Ready Shop Hologram Text", shop, "READY SHOP", new Vector3(0f, 2.44f, -0.5f), Quaternion.Euler(-10f, 0f, 0f), 0.62f, new Color(1f, 0.15f, 0.72f));

        Transform spawnPod = CreateGroup("Player Spawn Maintenance Pod", group);
        spawnPod.position = playerPosition;
        CreateDecorCylinder("Spawn Pod Floor Ring", spawnPod, Vector3.zero, new Vector3(2.2f, 0.05f, 2.2f), "CoreCyanGlow");
        CreateDecorCube("Left Weapon Rack", spawnPod, new Vector3(-1.7f, 0.7f, -0.8f), new Vector3(0.22f, 1.4f, 1.2f), "BlackChrome");
        CreateDecorCube("Right Tool Rack", spawnPod, new Vector3(1.7f, 0.7f, -0.8f), new Vector3(0.22f, 1.4f, 1.2f), "BlackChrome");
        CreateDecorCube("Overhead Spawn Neon", spawnPod, new Vector3(0f, 2.2f, -1.2f), new Vector3(3.2f, 0.08f, 0.08f), "CoreCyanGlow");
    }

    static void DressWallCitySilhouette(Transform root)
    {
        Transform walls = CreateGroup("Cohesive Underground Cyber City Wall Dressing", root);

        for (int side = 0; side < 4; side++)
        {
            Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
            Vector3 center = rotation * new Vector3(0f, 0f, 42.4f);

            for (int i = -4; i <= 4; i++)
            {
                float height = 6f + ((i + 4) % 4) * 2.3f;
                Transform module = CreateGroup($"Wall Machine Apartment S{side + 1}-{i + 5}", walls);
                module.position = center + rotation * new Vector3(i * 8.4f, 7f + height * 0.2f, -0.25f);
                module.rotation = rotation;

                CreateDecorCube("Stacked Housing Shell", module, Vector3.zero, new Vector3(4.8f, height, 0.65f), "DeepPanelBlue");
                CreateDecorCube("Vertical Neon Window", module, new Vector3(-1.45f, 0.1f, -0.38f), new Vector3(0.22f, height * 0.68f, 0.08f), (side + i) % 2 == 0 ? "CoreCyanGlow" : "MagentaGlow");
                CreateDecorCube("Small Billboard Face", module, new Vector3(1.05f, 0.6f, -0.42f), new Vector3(1.65f, 1.0f, 0.08f), (side + i) % 3 == 0 ? "MagentaGlow" : "HologramGlass");
                CreateDecorCylinder("Side Steam Pipe", module, new Vector3(2.8f, 0f, -0.2f), new Vector3(0.12f, height * 0.52f, 0.12f), "OxidizedPipe");
            }
        }
    }

    static void ApplyTurretArmorKits()
    {
        Turret[] turrets = Object.FindObjectsByType<Turret>(FindObjectsInactive.Include);
        foreach (Turret turret in turrets)
        {
            if (turret != null)
                AddTurretArmorKit(turret.transform);
        }
    }

    static void AddTurretArmorKit(Transform turret)
    {
        Transform existing = turret.Find("Cyber-Steam Turret Art Kit V1");
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        Transform kit = CreateGroup("Cyber-Steam Turret Art Kit V1", turret);
        kit.localPosition = Vector3.zero;
        kit.localRotation = Quaternion.identity;

        CreateDecorCylinder("Brass Rotation Bearing", kit, new Vector3(0f, 0.18f, 0f), new Vector3(0.82f, 0.2f, 0.82f), "AgedBrass");
        CreateDecorCube("Black Receiver Casing", kit, new Vector3(0f, 0.72f, 0f), new Vector3(0.92f, 0.48f, 0.82f), "BlackChrome");
        CreateDecorCube("Cyan Optic Core", kit, new Vector3(0f, 0.82f, 0.48f), new Vector3(0.54f, 0.15f, 0.08f), "CoreCyanGlow");
        CreateDecorCube("Magenta Heat Rail L", kit, new Vector3(-0.5f, 0.72f, 0f), new Vector3(0.07f, 0.36f, 0.56f), "MagentaGlow");
        CreateDecorCube("Magenta Heat Rail R", kit, new Vector3(0.5f, 0.72f, 0f), new Vector3(0.07f, 0.36f, 0.56f), "MagentaGlow");

        for (int i = -1; i <= 1; i++)
        {
            CreateDecorCylinder($"Barrel {i + 2}", kit, new Vector3(i * 0.15f, 0.82f, 0.83f), new Vector3(0.045f, 0.5f, 0.045f), "DeepPanelBlue", Quaternion.Euler(90f, 0f, 0f));
        }
    }

    static Vector3 FindPosition(string objectName, Vector3 fallback)
    {
        GameObject target = GameObject.Find(objectName);
        return target != null ? target.transform.position : fallback;
    }

    [MenuItem("NightOwl/4. Reset Scene View Camera")]
    public static void ResetSceneViewCamera()
    {
        SceneView sceneView = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
        if (sceneView == null)
            return;

        sceneView.in2DMode = false;
        sceneView.orthographic = false;
        sceneView.LookAt(new Vector3(0f, 7.5f, 0f), Quaternion.Euler(52f, 42f, 0f), 72f);
        sceneView.Repaint();

        GameObject focus = GameObject.Find("Arena Shell") ?? GameObject.Find("Upper Core Defense Platform");
        if (focus != null)
            Selection.activeGameObject = focus;
    }

    static void MarkWalkable(GameObject gameObject)
    {
        if (gameObject == null)
            return;

        int floorLayer = LayerMask.NameToLayer("Floor");
        if (floorLayer >= 0)
            gameObject.layer = floorLayer;

        try
        {
            gameObject.tag = "Floor";
        }
        catch
        {
            Debug.LogWarning($"Floor tag does not exist. Could not tag {gameObject.name}.");
        }
    }

    static Transform FindOrCreateGroup(string name)
    {
        GameObject existing = GameObject.Find(name);
        if (existing != null)
            return existing.transform;

        return new GameObject(name).transform;
    }

    static void DestroyNamedObject(string exactName)
    {
        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        for (int i = transforms.Length - 1; i >= 0; i--)
        {
            Transform transform = transforms[i];
            if (transform != null && transform.name == exactName)
                Object.DestroyImmediate(transform.gameObject);
        }
    }

    static int DestroyObjectsWithPrefix(string namePrefix)
    {
        int removed = 0;
        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        for (int i = transforms.Length - 1; i >= 0; i--)
        {
            Transform transform = transforms[i];
            if (transform == null || !transform.name.StartsWith(namePrefix))
                continue;

            Object.DestroyImmediate(transform.gameObject);
            removed++;
        }

        return removed;
    }

    static GameObject[] FindNamedObjects(string namePrefix)
    {
        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        List<GameObject> results = new List<GameObject>();
        foreach (Transform transform in transforms)
        {
            if (transform != null && transform.name.StartsWith(namePrefix))
                results.Add(transform.gameObject);
        }

        return results.ToArray();
    }

    static Transform CreateGroup(string name, Transform parent)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent);
        return group.transform;
    }

    static GameObject InstantiateSetPiecePrefabFitted(
        string prefabPath,
        string instanceName,
        Transform parent,
        Vector3 position,
        Quaternion rotation,
        float targetMaxDimension,
        bool alignBottomToPositionY = true)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning($"Optional model prefab not found: {prefabPath}");
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            return null;

        instance.name = instanceName;
        instance.transform.SetParent(parent);
        instance.transform.position = position;
        instance.transform.rotation = rotation;
        instance.transform.localScale = Vector3.one;

        if (TryGetRendererBounds(instance, out Bounds bounds))
        {
            float maxDimension = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (maxDimension > 0.001f)
            {
                float scale = Mathf.Clamp(targetMaxDimension / maxDimension, 0.03f, 2.5f);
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

    static bool TryGetRendererBounds(GameObject root, out Bounds bounds)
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

    static GameObject CreateDecorCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        return CreateDecorCube(name, parent, position, scale, materialKey, Quaternion.identity);
    }

    static GameObject CreateWalkableCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        return CreateWalkableCube(name, parent, position, scale, materialKey, Quaternion.identity);
    }

    static GameObject CreateWalkableCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        DestroyNamedObject(name);

        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.position = position;
        obj.transform.rotation = rotation;
        obj.transform.localScale = scale;
        ApplyMaterial(obj, materialKey);
        return obj;
    }

    static GameObject CreateWalkableRamp(string name, Transform parent, Vector3 lowPoint, Vector3 highPoint, float width, float thickness, string materialKey)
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

    static GameObject CreateDecorCube(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent);
        obj.transform.localPosition = position;
        obj.transform.localRotation = rotation;
        obj.transform.localScale = scale;
        ApplyMaterial(obj, materialKey);
        DestroyColliders(obj);
        return obj;
    }

    static GameObject CreateDecorCylinder(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        return CreateDecorCylinder(name, parent, position, scale, materialKey, Quaternion.identity);
    }

    static GameObject CreateDecorCylinder(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey, Quaternion rotation)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name = name;
        obj.transform.SetParent(parent);
        obj.transform.localPosition = position;
        obj.transform.localRotation = rotation;
        obj.transform.localScale = scale;
        ApplyMaterial(obj, materialKey);
        DestroyColliders(obj);
        return obj;
    }

    static GameObject CreateCable(string name, Transform parent, Vector3 start, Vector3 end, float radius, string materialKey)
    {
        Vector3 delta = end - start;
        float length = delta.magnitude;
        if (length < 0.01f)
            return null;

        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name = name;
        obj.transform.SetParent(parent);
        obj.transform.position = (start + end) * 0.5f;
        obj.transform.rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        obj.transform.localScale = new Vector3(radius, length * 0.5f, radius);
        ApplyMaterial(obj, materialKey);
        DestroyColliders(obj);
        return obj;
    }

    static void CreateCableBundle(string name, Transform parent, Vector3 start, Vector3 end, float radius, string materialKey, int count)
    {
        Vector3 delta = end - start;
        if (delta.sqrMagnitude < 0.001f)
            return;

        Vector3 forward = delta.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        if (side.sqrMagnitude < 0.001f)
            side = Vector3.right;
        side.Normalize();

        for (int i = 0; i < count; i++)
        {
            float centeredIndex = i - (count - 1) * 0.5f;
            Vector3 offset = side * centeredIndex * radius * 2.8f + Vector3.up * (i % 2) * radius * 1.4f;
            CreateCable($"{name} Cable {i + 1:00}", parent, start + offset, end + offset, radius, materialKey);
        }
    }

    static GameObject CreateDecorSphere(string name, Transform parent, Vector3 position, Vector3 scale, string materialKey)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        obj.name = name;
        obj.transform.SetParent(parent);
        obj.transform.localPosition = position;
        obj.transform.localScale = scale;
        ApplyMaterial(obj, materialKey);
        DestroyColliders(obj);
        return obj;
    }

    static void CreatePointLight(string name, Transform parent, Vector3 position, Color color, float range, float intensity)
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

    static void CreateWorldLabel(string name, Transform parent, string text, Vector3 localPosition, Quaternion localRotation, float fontSize, Color color)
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

    static void ApplyMaterial(GameObject obj, string materialKey)
    {
        if (!Materials.TryGetValue(materialKey, out Material material))
            return;

        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = material;
    }

    static void SetCollidersEnabled(Transform root, bool enabled)
    {
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
        {
            collider.enabled = enabled;
            EditorUtility.SetDirty(collider);
        }
    }

    static void DestroyColliders(GameObject obj)
    {
        Collider[] colliders = obj.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
            Object.DestroyImmediate(collider);
    }
}
