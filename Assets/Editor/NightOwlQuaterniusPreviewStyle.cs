using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Geometry-validation presentation pass.
///
/// The previous pass mixed architectural experiments, a full ceiling and cinematic
/// cyan/magenta lighting into the reconstruction. That made placement errors hard
/// to judge and also produced apparently floating supports. This pass deliberately
/// adds no architecture: it removes that experimental layer and lights the surviving
/// map with one neutral directional light plus neutral ambient light.
/// </summary>
public static class NightOwlQuaterniusPreviewStyle
{
    const string ReconstructionRoot = "NightOwl Quaternius Natural Grid Reconstruction V3";
    const string LegacyStyleRoot = "09 Quaternius Preview Lighting And East Hero Slice";
    const string ValidationRoot = "09 Neutral Geometry Validation";
    const string KitRoot = "Assets/ThirdParty/Quaternius/ModularSciFiMegaKit/Modular SciFi MegaKit[Standard]/FBX (Unity)";
    const string CeilingDark = KitRoot + "/Platforms/Platform_DarkPlates.fbx";
    const string CeilingMetal = KitRoot + "/Platforms/Platform_Metal2.fbx";
    const string ColumnLarge = KitRoot + "/Columns/Column_Large_Straight.fbx";
    const string ColumnHollow = KitRoot + "/Columns/Column_Hollow.fbx";
    const string ColumnMetalSupport = KitRoot + "/Columns/Column_MetalSupport.fbx";
    const string PropComputer = KitRoot + "/Props/Prop_Computer.fbx";
    const string PropVentBig = KitRoot + "/Props/Prop_Vent_Big.fbx";
    const string PropCable1 = KitRoot + "/Props/Prop_Cable_1.fbx";
    const string PropCable3 = KitRoot + "/Props/Prop_Cable_3.fbx";
    const string PropLightWide = KitRoot + "/Props/Prop_Light_Wide.fbx";

    [MenuItem("NightOwl/12. Build Quaternius Showcase Geometry (Neutral Light)")]
    public static void ReapplyFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("NightOwl Geometry Validation", "Play Mode를 종료한 뒤 실행해 주세요.", "OK");
            return;
        }

        GameObject reconstruction = FindSceneObject(ReconstructionRoot);
        if (reconstruction == null)
        {
            EditorUtility.DisplayDialog("NightOwl Geometry Validation", "먼저 NightOwl > 10 메뉴로 Quaternius 맵을 생성해 주세요.", "OK");
            return;
        }

        ApplyStyle(reconstruction.transform);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = reconstruction;
        Debug.Log("NightOwl: built the video-inspired Quaternius chamber/corridor architecture with neutral geometry-validation lighting.");
    }

    public static void ApplyStyle(Transform reconstructionRoot)
    {
        if (reconstructionRoot == null)
            return;

        DestroyChild(reconstructionRoot, LegacyStyleRoot);
        DestroyChild(reconstructionRoot, ValidationRoot);

        Transform root = new GameObject(ValidationRoot).transform;
        root.SetParent(reconstructionRoot, false);

        DisableSceneLights();
        DisableTemporaryNeon(reconstructionRoot);
        ConfigureNeutralEnvironment();
        BuildShowcaseArchitecture(root);
        AddNeutralKeyLight(root);
        ConfigureCameras();
    }

    static void BuildShowcaseArchitecture(Transform parent)
    {
        Transform architecture = new GameObject("01 Quaternius Showcase Architecture").transform;
        architecture.SetParent(parent, false);

        BuildUnifiedCeiling(architecture);
        BuildPerimeterButtresses(architecture);
        BuildGalleryServiceStations(architecture);
    }

    static void BuildUnifiedCeiling(Transform parent)
    {
        Transform group = new GameObject("Unified 84m Underground Ceiling").transform;
        group.SetParent(parent, false);

        const float ceilingY = 25f;
        const float cell = 4f;
        const int count = 21;
        for (int x = 0; x < count; x++)
        {
            for (int z = 0; z < count; z++)
            {
                Vector3 center = new Vector3(-40f + x * cell, ceilingY, -40f + z * cell);
                PlaceAgainstCeiling($"Unified Ceiling {x + 1:00}-{z + 1:00}", CeilingDark, group, center, Quaternion.Euler(180f, 0f, 0f), 1f, ceilingY);
            }
        }

        // Continuous cross ribs conceal the main tile boundaries and visually tie
        // the four approach lanes to the central chamber.
        for (int segment = -3; segment <= 3; segment++)
        {
            PlaceAgainstCeiling($"Ceiling East West Spine {segment + 4:00}", ColumnMetalSupport, group, new Vector3(segment * 12f, ceilingY - 0.12f, 0f), Quaternion.Euler(0f, 90f, 0f), 3f, ceilingY - 0.12f);
            PlaceAgainstCeiling($"Ceiling North South Spine {segment + 4:00}", ColumnMetalSupport, group, new Vector3(0f, ceilingY - 0.12f, segment * 12f), Quaternion.identity, 3f, ceilingY - 0.12f);
        }
    }

    static void BuildCentralLaboratoryCanopy(Transform parent)
    {
        Transform group = new GameObject("Central Laboratory High Canopy").transform;
        group.SetParent(parent, false);

        const float ceilingY = 25.5f;
        const float cell = 6f;
        for (int x = -2; x <= 2; x++)
        {
            for (int z = -2; z <= 2; z++)
            {
                string asset = (Mathf.Abs(x) == 2 || Mathf.Abs(z) == 2) ? CeilingMetal : CeilingDark;
                PlaceAgainstCeiling(
                    $"Core Canopy {x + 3:00}-{z + 3:00}",
                    asset,
                    group,
                    new Vector3(x * cell, ceilingY, z * cell),
                    Quaternion.Euler(180f, 0f, 0f),
                    1.5f,
                    ceilingY);
            }
        }

        // Four restrained overhead ribs make this read as an engineered chamber,
        // not as a blanket of ceiling tiles.
        for (int z = -1; z <= 1; z += 2)
        {
            PlaceAgainstCeiling(
                "Core Overhead Rib " + z,
                ColumnMetalSupport,
                group,
                new Vector3(0f, ceilingY - 0.15f, z * 8f),
                Quaternion.Euler(0f, 90f, 0f),
                4.5f,
                ceilingY - 0.15f);
        }
        for (int x = -1; x <= 1; x += 2)
        {
            PlaceAgainstCeiling(
                "Core Cross Rib " + x,
                ColumnMetalSupport,
                group,
                new Vector3(x * 8f, ceilingY - 0.2f, 0f),
                Quaternion.identity,
                4.5f,
                ceilingY - 0.2f);
        }
    }

    static void BuildGalleryCanopies(Transform parent)
    {
        Transform group = new GameObject("Four Containment Corridor Canopies").transform;
        group.SetParent(parent, false);
        const float ceilingY = 21f;

        for (int station = -3; station <= 3; station++)
        {
            float run = station * 6f;
            string asset = station % 3 == 0 ? CeilingMetal : CeilingDark;

            PlaceAgainstCeiling($"North Corridor Canopy {station + 4:00}", asset, group, new Vector3(run, ceilingY, 30f), Quaternion.Euler(180f, 0f, 0f), 1.5f, ceilingY);
            PlaceAgainstCeiling($"South Corridor Canopy {station + 4:00}", asset, group, new Vector3(run, ceilingY, -30f), Quaternion.Euler(180f, 0f, 0f), 1.5f, ceilingY);
            PlaceAgainstCeiling($"East Corridor Canopy {station + 4:00}", asset, group, new Vector3(30f, ceilingY, run), Quaternion.Euler(180f, 90f, 0f), 1.5f, ceilingY);
            PlaceAgainstCeiling($"West Corridor Canopy {station + 4:00}", asset, group, new Vector3(-30f, ceilingY, run), Quaternion.Euler(180f, 90f, 0f), 1.5f, ceilingY);
        }
    }

    static void BuildPerimeterButtresses(Transform parent)
    {
        Transform group = new GameObject("Grounded Perimeter Buttresses").transform;
        group.SetParent(parent, false);

        float[] stations = { -24f, -12f, 12f, 24f };
        foreach (float station in stations)
        {
            PlaceOnFloor($"East Floor To Ceiling Buttress {station}", ColumnLarge, group, new Vector3(39.6f, 0f, station), Quaternion.identity, 2.5f, 0f);
            PlaceOnFloor($"West Floor To Ceiling Buttress {station}", ColumnLarge, group, new Vector3(-39.6f, 0f, station), Quaternion.identity, 2.5f, 0f);
            PlaceOnFloor($"North Floor To Ceiling Buttress {station}", ColumnLarge, group, new Vector3(station, 0f, 39.6f), Quaternion.Euler(0f, 90f, 0f), 2.5f, 0f);
            PlaceOnFloor($"South Floor To Ceiling Buttress {station}", ColumnLarge, group, new Vector3(station, 0f, -39.6f), Quaternion.Euler(0f, 90f, 0f), 2.5f, 0f);
        }
    }

    static void BuildGalleryFrames(Transform parent)
    {
        Transform group = new GameObject("Level 2 Corridor Frames").transform;
        group.SetParent(parent, false);

        float eastWestFloor = SurfaceY("East Upper Machine Gallery", 8.5f);
        float northSouthFloor = SurfaceY("North Upper Machine Gallery", 8.5f);
        float[] stations = { -16f, 0f, 16f };
        foreach (float station in stations)
        {
            PlaceOnFloor($"East Gallery Inner Frame {station}", ColumnHollow, group, new Vector3(26.4f, eastWestFloor, station), Quaternion.identity, 1.15f, eastWestFloor);
            PlaceOnFloor($"West Gallery Inner Frame {station}", ColumnHollow, group, new Vector3(-26.4f, eastWestFloor, station), Quaternion.identity, 1.15f, eastWestFloor);
            PlaceOnFloor($"North Gallery Inner Frame {station}", ColumnHollow, group, new Vector3(station, northSouthFloor, 26.4f), Quaternion.identity, 1.15f, northSouthFloor);
            PlaceOnFloor($"South Gallery Inner Frame {station}", ColumnHollow, group, new Vector3(station, northSouthFloor, -26.4f), Quaternion.identity, 1.15f, northSouthFloor);
        }

        // The mesh props are present only as practical fixtures. No colored Light
        // components are created during geometry validation.
        for (int station = -2; station <= 2; station++)
        {
            float run = station * 8f;
            PlaceAgainstCeiling($"North Neutral Fixture {station + 3:00}", PropLightWide, group, new Vector3(run, 20.55f, 30f), Quaternion.Euler(180f, 0f, 0f), 1f, 20.55f);
            PlaceAgainstCeiling($"South Neutral Fixture {station + 3:00}", PropLightWide, group, new Vector3(run, 20.55f, -30f), Quaternion.Euler(180f, 0f, 0f), 1f, 20.55f);
            PlaceAgainstCeiling($"East Neutral Fixture {station + 3:00}", PropLightWide, group, new Vector3(30f, 20.55f, run), Quaternion.Euler(180f, 90f, 0f), 1f, 20.55f);
            PlaceAgainstCeiling($"West Neutral Fixture {station + 3:00}", PropLightWide, group, new Vector3(-30f, 20.55f, run), Quaternion.Euler(180f, 90f, 0f), 1f, 20.55f);
        }
    }

    static void BuildGalleryServiceStations(Transform parent)
    {
        Transform group = new GameObject("Gallery Service Stations").transform;
        group.SetParent(parent, false);

        float eastWestFloor = SurfaceY("East Upper Machine Gallery", 8.5f);
        float northSouthFloor = SurfaceY("North Upper Machine Gallery", 8.5f);

        PlaceOnFloor("East Service Computer", PropComputer, group, new Vector3(32.8f, eastWestFloor, -12f), Quaternion.Euler(0f, -90f, 0f), 1f, eastWestFloor);
        PlaceOnFloor("West Service Computer", PropComputer, group, new Vector3(-32.8f, eastWestFloor, 12f), Quaternion.Euler(0f, 90f, 0f), 1f, eastWestFloor);
        PlaceOnFloor("North Service Computer", PropComputer, group, new Vector3(12f, northSouthFloor, 32.8f), Quaternion.Euler(0f, 180f, 0f), 1f, northSouthFloor);
        PlaceOnFloor("South Service Computer", PropComputer, group, new Vector3(-12f, northSouthFloor, -32.8f), Quaternion.identity, 1f, northSouthFloor);

        PlaceOnFloor("East Service Vent", PropVentBig, group, new Vector3(39.2f, 0f, -18f), Quaternion.Euler(0f, -90f, 0f), 1.15f, 0f);
        PlaceOnFloor("West Service Vent", PropVentBig, group, new Vector3(-39.2f, 0f, 18f), Quaternion.Euler(0f, 90f, 0f), 1.15f, 0f);
        PlaceOnFloor("North Loose Cable", PropCable1, group, new Vector3(8f, northSouthFloor, 29f), Quaternion.Euler(0f, 20f, 0f), 1f, northSouthFloor);
        PlaceOnFloor("South Loose Cable", PropCable3, group, new Vector3(-8f, northSouthFloor, -29f), Quaternion.Euler(0f, -25f, 0f), 1f, northSouthFloor);
    }

    static GameObject PlaceOnFloor(string name, string path, Transform parent, Vector3 centerXZ, Quaternion rotation, float scale, float floorY)
    {
        GameObject instance = InstantiateNatural(name, path, parent, centerXZ, rotation, scale);
        if (instance == null)
            return null;

        Bounds bounds = GetWorldBounds(instance);
        instance.transform.position += new Vector3(centerXZ.x - bounds.center.x, floorY - bounds.min.y, centerXZ.z - bounds.center.z);
        return instance;
    }

    static GameObject PlaceAgainstCeiling(string name, string path, Transform parent, Vector3 centerXZ, Quaternion rotation, float scale, float ceilingY)
    {
        GameObject instance = InstantiateNatural(name, path, parent, centerXZ, rotation, scale);
        if (instance == null)
            return null;

        Bounds bounds = GetWorldBounds(instance);
        instance.transform.position += new Vector3(centerXZ.x - bounds.center.x, ceilingY - bounds.max.y, centerXZ.z - bounds.center.z);
        return instance;
    }

    static GameObject InstantiateNatural(string name, string path, Transform parent, Vector3 center, Quaternion rotation, float scale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("Missing Quaternius showcase asset: " + path);
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);

        instance.name = name;
        instance.transform.SetParent(parent, false);
        instance.transform.SetPositionAndRotation(center, rotation);
        instance.transform.localScale = Vector3.one * scale;

        Bounds local = GetLocalBounds(instance);
        instance.transform.position = center - rotation * (local.center * scale);
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        return instance;
    }

    static Bounds GetLocalBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(Vector3.zero, Vector3.one);

        Matrix4x4 inverse = root.transform.worldToLocalMatrix;
        Bounds result = new Bounds();
        bool initialized = false;
        foreach (Renderer renderer in renderers)
        {
            Bounds local = renderer.localBounds;
            Matrix4x4 matrix = inverse * renderer.localToWorldMatrix;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 point = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3(x, y, z)));
                if (!initialized)
                {
                    result = new Bounds(point, Vector3.zero);
                    initialized = true;
                }
                else
                {
                    result.Encapsulate(point);
                }
            }
        }
        return result;
    }

    static Bounds GetWorldBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(root.transform.position, Vector3.one);

        Bounds result = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            result.Encapsulate(renderers[i].bounds);
        return result;
    }

    static float SurfaceY(string objectName, float fallback)
    {
        GameObject target = FindSceneObject(objectName);
        if (target == null)
            return fallback;

        Collider collider = target.GetComponent<Collider>();
        if (collider != null)
            return collider.bounds.max.y;

        Renderer renderer = target.GetComponent<Renderer>();
        return renderer != null ? renderer.bounds.max.y : fallback;
    }

    static void DisableSceneLights()
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (Light light in Resources.FindObjectsOfTypeAll<Light>())
        {
            if (!light.gameObject.scene.IsValid() || light.gameObject.scene != scene)
                continue;

            light.enabled = false;
            EditorUtility.SetDirty(light);
        }
    }

    static void DisableTemporaryNeon(Transform reconstructionRoot)
    {
        Transform neonGroup = reconstructionRoot.Find("08 Native Decals And Integrated Neon");
        if (neonGroup != null)
            neonGroup.gameObject.SetActive(false);

        foreach (Renderer renderer in reconstructionRoot.GetComponentsInChildren<Renderer>(true))
        {
            string objectName = renderer.gameObject.name;
            bool temporaryEffect = objectName.Contains("Red Breach Field")
                || objectName.Contains("Cyan Containment Field")
                || objectName.Contains("Magenta Energy Ring")
                || objectName.Contains("Cyan Upper Ring")
                || objectName.Contains("Cyan Tactical Glass");
            if (!temporaryEffect)
                continue;

            renderer.enabled = false;
            EditorUtility.SetDirty(renderer);
        }
    }

    static void ConfigureNeutralEnvironment()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.38f, 0.39f, 0.41f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = 0.35f;
        RenderSettings.fog = false;
    }

    static void AddNeutralKeyLight(Transform parent)
    {
        Light light = new GameObject("Neutral Geometry Key Light").AddComponent<Light>();
        light.transform.SetParent(parent, false);
        light.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.98f, 0.95f);
        light.intensity = 1.05f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.55f;
        light.renderMode = LightRenderMode.ForcePixel;
    }

    static void ConfigureCameras()
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (Camera camera in Resources.FindObjectsOfTypeAll<Camera>())
        {
            if (!camera.gameObject.scene.IsValid() || camera.gameObject.scene != scene)
                continue;

            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.15f, 1f);
            EditorUtility.SetDirty(camera);
        }
    }

    static void DestroyChild(Transform parent, string childName)
    {
        Transform child = parent.Find(childName);
        if (child != null)
            Object.DestroyImmediate(child.gameObject);
    }

    static GameObject FindSceneObject(string name)
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject gameObject in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (gameObject.name == name && gameObject.scene.IsValid() && gameObject.scene == scene)
                return gameObject;
        }
        return null;
    }
}
