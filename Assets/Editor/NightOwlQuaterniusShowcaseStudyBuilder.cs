using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds a self-contained Quaternius assembly study instead of dressing the
/// existing NightOwl blockout. The scene deliberately follows the kit's native
/// 4 m horizontal and 5 m vertical module grammar.
/// </summary>
public static class NightOwlQuaterniusShowcaseStudyBuilder
{
    const string ScenePath = "Assets/Scenes/NightOwl_Quaternius_ShowcaseStudy.unity";
    const string KitRoot = "Assets/ThirdParty/Quaternius/ModularSciFiMegaKit/Modular SciFi MegaKit[Standard]/FBX (Unity)";
    const string MaterialFolder = "Assets/Art/Materials/QuaterniusShowcaseStudy";

    const string FloorDark = KitRoot + "/Platforms/Platform_DarkPlates.fbx";
    const string FloorMetal = KitRoot + "/Platforms/Platform_Metal.fbx";
    const string FloorMetal2 = KitRoot + "/Platforms/Platform_Metal2.fbx";
    const string FloorPlates = KitRoot + "/Platforms/Platform_3Plates.fbx";
    const string FloorCenter = KitRoot + "/Platforms/Platform_CenterPlate.fbx";
    const string FloorRound = KitRoot + "/Platforms/Platform_Round1.fbx";
    const string WallFlat = KitRoot + "/Walls/WallAstra_Straight_Flat.fbx";
    const string WallWindow = KitRoot + "/Walls/WallAstra_Straight_Flat_Window.fbx";
    const string WallDivided = KitRoot + "/Walls/WallAstra_Straight_Divided.fbx";
    const string WallBand = KitRoot + "/Walls/WallBand_Straight.fbx";
    const string WallWhitePlate = KitRoot + "/Walls/ShortWall_WhitePlate2_Straight.fbx";
    const string WallBottom = KitRoot + "/Walls/BottomMetal_Straight.fbx";
    const string WallTop = KitRoot + "/Walls/TopAstra_Straight.fbx";
    const string WallCables = KitRoot + "/Walls/TopCables_Straight_Hanging.fbx";
    const string ColumnLarge = KitRoot + "/Columns/Column_Large_Straight.fbx";
    const string ColumnSupport = KitRoot + "/Columns/Column_MetalSupport.fbx";
    const string ColumnHollow = KitRoot + "/Columns/Column_Hollow.fbx";
    const string ColumnPipes = KitRoot + "/Columns/Column_Pipes.fbx";
    const string DoorFrame = KitRoot + "/Platforms/Door_Frame_A.fbx";
    const string PropComputer = KitRoot + "/Props/Prop_Computer.fbx";
    const string PropVent = KitRoot + "/Props/Prop_Vent_Big.fbx";
    const string PropLight = KitRoot + "/Props/Prop_Light_Wide.fbx";
    const string PropCable1 = KitRoot + "/Props/Prop_Cable_1.fbx";
    const string PropCable3 = KitRoot + "/Props/Prop_Cable_3.fbx";
    const string PropAccess = KitRoot + "/Props/Prop_AccessPoint.fbx";
    const string PropClamp = KitRoot + "/Props/Prop_Clamp.fbx";
    const string PropRail = KitRoot + "/Props/Prop_Rail_4.fbx";
    const string DecalLine = KitRoot + "/Decals/Decal_Line_Straight.fbx";

    static Material darkMetal;
    static Material structuralBacking;
    static Material routePaint;
    static Material containmentGlass;
    static Material coreGlow;
    static Material steamMaterial;

    [MenuItem("NightOwl/13. Build Isolated Quaternius Showcase Study Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("NightOwl Showcase Study", "Play Mode를 종료한 뒤 실행해 주세요.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        AssetDatabase.Refresh();
        if (!CanLoad(FloorDark) || !CanLoad(WallFlat) || !CanLoad(ColumnLarge) || !CanLoad(DoorFrame))
        {
            EditorUtility.DisplayDialog(
                "NightOwl Showcase Study",
                "Quaternius Modular Sci-Fi MegaKit의 Unity FBX를 찾을 수 없습니다.\n\n예상 경로:\n" + KitRoot,
                "OK");
            return;
        }

        EnsureMaterials();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Transform root = new GameObject("NightOwl Quaternius Showcase Study").transform;

        BuildFloor(root);
        BuildRouteMarkings(root);
        BuildCeiling(root);
        BuildWalls(root);
        BuildSealedArchitecturalBacking(root);
        BuildInteriorWallFinish(root);
        BuildStructuralFrames(root);
        BuildArchitecturalConnections(root);
        BuildContainmentPod(root);
        BuildServiceAreas(root);
        BuildCollision(root);
        BuildPlayer(root);
        ConfigureNeutralEnvironment(root);
        BuildRestrainedCyberpunkLighting(root);
        BuildCoreAtmosphereAndHolograms(root);
        DisableImportedColliders(root);
        SaveReusableModules();

        EnsureFolder("Assets", "Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Selection.activeGameObject = root.gameObject;
        SceneView.lastActiveSceneView?.LookAt(new Vector3(0f, 3.5f, 5f), Quaternion.Euler(16f, 180f, 0f), 27f);
        Debug.Log("NightOwl: created the completed Quaternius core-chamber study and three reusable design prefabs. Press Play and use WASD/mouse to inspect it.");
    }

    static void BuildFloor(Transform root)
    {
        Transform group = Group("01 Composed Entry And Core Chamber Floor", root);
        for (int iz = 0; iz < 10; iz++)
        {
            float z = -18f + iz * 4f;
            for (int ix = 0; ix < 8; ix++)
            {
                float x = -14f + ix * 4f;
                bool entry = z < -4f && Mathf.Abs(x) <= 6.1f;
                bool transition = z >= -6f && z < 2f && Mathf.Abs(x) <= 10.1f;
                bool chamber = z >= 2f;
                if (!entry && !transition && !chamber)
                    continue;

                string asset = SelectComposedFloorAsset(x, z, ix, iz);
                InstantiateNatural($"Floor {ix + 1:00}-{iz + 1:00}", asset, group, new Vector3(x, 0f, z), Quaternion.identity, 1f);
            }
        }
    }

    static string SelectComposedFloorAsset(float x, float z, int ix, int iz)
    {
        if (Mathf.Abs(x) <= 2.1f)
            return z >= 6f && z <= 14f ? FloorCenter : (iz % 3 == 0 ? FloorMetal2 : FloorMetal);
        if (Mathf.Abs(x) <= 6.1f)
            return z >= 2f ? ((iz & 1) == 0 ? FloorCenter : FloorPlates) : FloorPlates;
        if (Mathf.Abs(x) <= 10.1f)
            return (ix + iz) % 4 == 0 ? FloorMetal2 : FloorDark;
        return FloorDark;
    }

    static void BuildRouteMarkings(Transform root)
    {
        Transform group = Group("02 Deliberate Floor Route Language", root);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int iz = 0; iz < 7; iz++)
            {
                float z = -18f + iz * 4f;
                InstantiateNatural(
                    $"Route Line {side:+0;-0} {iz + 1:00}",
                    DecalLine,
                    group,
                    new Vector3(side * 4.05f, 0.025f, z),
                    Quaternion.identity,
                    1f,
                    routePaint);
            }

            for (int segment = 0; segment < 3; segment++)
                InstantiateNatural($"Core Perimeter Route {side:+0;-0}-{segment + 1}", DecalLine, group,
                    new Vector3(side * (6f + segment * 4f), 0.027f, 6f), Quaternion.Euler(0f, 90f, 0f), 1f, routePaint);
        }
    }

    static void BuildCeiling(Transform root)
    {
        Transform group = Group("03 Two-Zone Ceiling With Central Service Spine", root);
        for (int iz = 0; iz < 10; iz++)
        {
            float z = -18f + iz * 4f;
            for (int ix = 0; ix < 8; ix++)
            {
                float x = -14f + ix * 4f;
                bool entry = z < -4f && Mathf.Abs(x) <= 6.1f;
                bool transition = z >= -6f && z < 2f && Mathf.Abs(x) <= 10.1f;
                bool chamber = z >= 2f;
                if (!entry && !transition && !chamber)
                    continue;

                string asset = Mathf.Abs(x) <= 2.1f ? FloorMetal2 : (Mathf.Abs(x) <= 6.1f ? FloorMetal : FloorDark);
                InstantiateNatural($"Ceiling {ix + 1:00}-{iz + 1:00}", asset, group, new Vector3(x, 10f, z), Quaternion.Euler(180f, 0f, 0f), 1f);
            }
        }

        float[] ribStations = { -18f, -10f, -2f, 6f, 14f, 18f };
        for (int iz = 0; iz < ribStations.Length; iz++)
        {
            float z = ribStations[iz];
            int halfWidth = z < -4f ? 2 : (z < 2f ? 3 : 4);
            for (int ix = -halfWidth; ix <= halfWidth; ix++)
            {
                float x = ix * 4f;
                InstantiateNatural($"Ceiling Cross Rib {iz + 1:00}-{ix + halfWidth + 1:00}", ColumnSupport, group,
                    new Vector3(x, 9.78f, z), Quaternion.Euler(0f, 90f, 0f), 1f);
            }
        }
    }

    static void BuildWalls(Transform root)
    {
        Transform group = Group("04 Authored-Origin Room Walls", root);
        BuildWallRun("East Entry Wall", group, new Vector3(10f, 0f, -12f), Vector3.left, 16f, false);
        BuildWallRun("West Entry Wall", group, new Vector3(-10f, 0f, -12f), Vector3.right, 16f, false);
        BuildWallRun("East Core Chamber Wall", group, new Vector3(18f, 0f, 10f), Vector3.left, 24f, false);
        BuildWallRun("West Core Chamber Wall", group, new Vector3(-18f, 0f, 10f), Vector3.right, 24f, false);
        BuildWallRun("North Core Wall", group, new Vector3(0f, 0f, 22f), Vector3.back, 32f, false);
        BuildWallRun("South Entrance Wall", group, new Vector3(0f, 0f, -22f), Vector3.forward, 16f, true);
        BuildWallRun("East Transition Shoulder", group, new Vector3(14f, 0f, -6f), Vector3.forward, 8f, false);
        BuildWallRun("West Transition Shoulder", group, new Vector3(-14f, 0f, -6f), Vector3.forward, 8f, false);

        GameObject frame = PlaceOnFloor("South Entrance Architectural Frame", DoorFrame, group,
            new Vector3(0f, 0f, -19.62f), Quaternion.identity, 1.35f, 0f);
        if (frame != null)
            frame.transform.position += Vector3.back * 0.05f;
    }

    static void BuildWallRun(string name, Transform parent, Vector3 originCenter, Vector3 inward, float length, bool entrance)
    {
        Transform group = Group(name, parent);
        Vector3 run = Vector3.Cross(Vector3.up, inward).normalized;
        Quaternion rotation = Quaternion.LookRotation(run, Vector3.up);
        int bayCount = Mathf.RoundToInt(length / 4f);

        for (int story = 0; story < 2; story++)
        {
            for (int bay = 0; bay < bayCount; bay++)
            {
                float offset = -length * 0.5f + 2f + bay * 4f;
                if (entrance && Mathf.Abs(offset) < 4.1f)
                    continue;

                string wall = story == 0
                    ? (bay % 4 == 2 ? WallDivided : WallFlat)
                    : (bay % 3 == 1 ? WallWindow : WallFlat);
                Vector3 origin = originCenter + run * offset + Vector3.up * (story * 5f);

                InstantiateAtOrigin($"{name} S{story + 1} Wall {bay + 1:00}", wall, group, origin, rotation, 1f);
                InstantiateAtOrigin($"{name} S{story + 1} Bottom {bay + 1:00}", WallBottom, group, origin, rotation, 1f);
                InstantiateAtOrigin($"{name} S{story + 1} Top {bay + 1:00}", WallTop, group, origin, rotation, 1f);

                if (story == 1 && bay % 4 == 0)
                    InstantiateAtOrigin($"{name} Cable Crown {bay + 1:00}", WallCables, group, origin, rotation, 1f);
            }
        }
    }

    static void BuildSealedArchitecturalBacking(Transform root)
    {
        Transform group = Group("05 Sealed Dark Architectural Backing", root);

        CreatePrimitive("East Entry Wall Backing", PrimitiveType.Cube, group,
            new Vector3(8.28f, 5f, -12f), new Vector3(0.16f, 10f, 16f), structuralBacking, false);
        CreatePrimitive("West Entry Wall Backing", PrimitiveType.Cube, group,
            new Vector3(-8.28f, 5f, -12f), new Vector3(0.16f, 10f, 16f), structuralBacking, false);
        CreatePrimitive("East Core Wall Backing", PrimitiveType.Cube, group,
            new Vector3(16.28f, 5f, 10f), new Vector3(0.16f, 10f, 24f), structuralBacking, false);
        CreatePrimitive("West Core Wall Backing", PrimitiveType.Cube, group,
            new Vector3(-16.28f, 5f, 10f), new Vector3(0.16f, 10f, 24f), structuralBacking, false);
        CreatePrimitive("North Core Wall Backing", PrimitiveType.Cube, group,
            new Vector3(0f, 5f, 20.28f), new Vector3(32f, 10f, 0.16f), structuralBacking, false);

        CreatePrimitive("East Transition Wall Backing", PrimitiveType.Cube, group,
            new Vector3(12f, 5f, -4.28f), new Vector3(8f, 10f, 0.16f), structuralBacking, false);
        CreatePrimitive("West Transition Wall Backing", PrimitiveType.Cube, group,
            new Vector3(-12f, 5f, -4.28f), new Vector3(8f, 10f, 0.16f), structuralBacking, false);

        CreatePrimitive("South Entrance Left Backing", PrimitiveType.Cube, group,
            new Vector3(-6f, 5f, -20.28f), new Vector3(4f, 10f, 0.16f), structuralBacking, false);
        CreatePrimitive("South Entrance Right Backing", PrimitiveType.Cube, group,
            new Vector3(6f, 5f, -20.28f), new Vector3(4f, 10f, 0.16f), structuralBacking, false);
        CreatePrimitive("South Entrance Header Backing", PrimitiveType.Cube, group,
            new Vector3(0f, 8.55f, -20.28f), new Vector3(8f, 2.9f, 0.16f), structuralBacking, false);

        CreatePrimitive("Entry Ceiling Backing", PrimitiveType.Cube, group,
            new Vector3(0f, 10.10f, -12f), new Vector3(16f, 0.16f, 16f), structuralBacking, false);
        CreatePrimitive("Transition Ceiling Backing", PrimitiveType.Cube, group,
            new Vector3(0f, 10.10f, -2f), new Vector3(24f, 0.16f, 8f), structuralBacking, false);
        CreatePrimitive("Core Ceiling Backing", PrimitiveType.Cube, group,
            new Vector3(0f, 10.10f, 10f), new Vector3(32f, 0.16f, 24f), structuralBacking, false);

        PlaceOnFloor("South Entrance Left Jamb", ColumnHollow, group,
            new Vector3(-3.75f, 0f, -19.72f), Quaternion.identity, 1f, 0f);
        PlaceOnFloor("South Entrance Right Jamb", ColumnHollow, group,
            new Vector3(3.75f, 0f, -19.72f), Quaternion.identity, 1f, 0f);
        for (int i = 0; i < 2; i++)
            InstantiateNatural($"South Entrance Header Beam {i + 1:00}", ColumnSupport, group,
                new Vector3(-2f + i * 4f, 7.08f, -19.72f), Quaternion.Euler(0f, 90f, 0f), 1f);
    }

    static void BuildInteriorWallFinish(Transform root)
    {
        Transform group = Group("06 Matte White Inset Wall Finish", root);
        BuildWallFinishRun("East Entry Finish", group, new Vector3(10f, 0f, -12f), Vector3.left, 16f, false);
        BuildWallFinishRun("West Entry Finish", group, new Vector3(-10f, 0f, -12f), Vector3.right, 16f, false);
        BuildWallFinishRun("East Core Finish", group, new Vector3(18f, 0f, 10f), Vector3.left, 24f, false);
        BuildWallFinishRun("West Core Finish", group, new Vector3(-18f, 0f, 10f), Vector3.right, 24f, false);
        BuildWallFinishRun("North Core Finish", group, new Vector3(0f, 0f, 22f), Vector3.back, 32f, false);
        BuildWallFinishRun("South Entrance Finish", group, new Vector3(0f, 0f, -22f), Vector3.forward, 16f, true);
        BuildWallFinishRun("East Transition Finish", group, new Vector3(14f, 0f, -6f), Vector3.forward, 8f, false);
        BuildWallFinishRun("West Transition Finish", group, new Vector3(-14f, 0f, -6f), Vector3.forward, 8f, false);
    }

    static void BuildWallFinishRun(string name, Transform parent, Vector3 originCenter, Vector3 inward, float length, bool entrance)
    {
        Transform group = Group(name, parent);
        Vector3 run = Vector3.Cross(Vector3.up, inward).normalized;
        Quaternion rotation = Quaternion.LookRotation(run, Vector3.up);
        int bayCount = Mathf.RoundToInt(length / 4f);

        for (int story = 0; story < 2; story++)
        {
            for (int bay = 0; bay < bayCount; bay++)
            {
                float offset = -length * 0.5f + 2f + bay * 4f;
                if (entrance && Mathf.Abs(offset) < 4.1f)
                    continue;

                Vector3 origin = originCenter + run * offset + Vector3.up * (story * 5f + 0.62f) + inward * 0.055f;
                InstantiateAtOrigin($"{name} S{story + 1} White Inset {bay + 1:00}", WallWhitePlate,
                    group, origin, rotation, 1f);
            }
        }
    }

    static void BuildStructuralFrames(Transform root)
    {
        Transform group = Group("07 Floor-To-Ceiling Structural Rhythm", root);
        float[] entryStations = { -14f, -6f };
        foreach (float z in entryStations)
        {
            PlaceOnFloor($"West White Inward Frame {z:+00;-00}", ColumnLarge, group,
                new Vector3(-7.0f, 0f, z), Quaternion.Euler(0f, 0f, -9f), 1f, 0f);
            PlaceOnFloor($"East White Inward Frame {z:+00;-00}", ColumnLarge, group,
                new Vector3(7.0f, 0f, z), Quaternion.Euler(0f, 0f, 9f), 1f, 0f);
        }

        float[] chamberStations = { 0f, 8f, 16f };
        foreach (float z in chamberStations)
        {
            PlaceOnFloor($"West Core White Frame {z:00}", ColumnLarge, group,
                new Vector3(-13.0f, 0f, z), Quaternion.Euler(0f, 0f, -9f), 1f, 0f);
            PlaceOnFloor($"East Core White Frame {z:00}", ColumnLarge, group,
                new Vector3(13.0f, 0f, z), Quaternion.Euler(0f, 0f, 9f), 1f, 0f);
            PlaceOnFloor($"West Inner Hollow Frame {z:00}", ColumnHollow, group,
                new Vector3(-9.2f, 0f, z), Quaternion.identity, 1f, 0f);
            PlaceOnFloor($"East Inner Hollow Frame {z:00}", ColumnHollow, group,
                new Vector3(9.2f, 0f, z), Quaternion.identity, 1f, 0f);
        }
    }

    static void BuildArchitecturalConnections(Transform root)
    {
        Transform group = Group("08 Structural Caps Wall Seams And Crown Beams", root);

        BuildCrownBridge(group, "Entry", -14f, 2);
        BuildCrownBridge(group, "Entry", -6f, 2);
        BuildCrownBridge(group, "Core", 0f, 4);
        BuildCrownBridge(group, "Core", 8f, 4);
        BuildCrownBridge(group, "Core", 16f, 4);

        Vector3[] seams =
        {
            new Vector3(-8.15f, 0f, -4f), new Vector3(8.15f, 0f, -4f),
            new Vector3(-15.85f, 0f, -2f), new Vector3(15.85f, 0f, -2f),
        };
        for (int i = 0; i < seams.Length; i++)
        {
            PlaceOnFloor($"Transition Seam Column Lower {i + 1:00}", ColumnHollow, group, seams[i], Quaternion.identity, 1f, 0f);
            PlaceOnFloor($"Transition Seam Column Upper {i + 1:00}", ColumnHollow, group,
                seams[i] + Vector3.up * 5f, Quaternion.identity, 1f, 5f);
        }

        float[] frameStations = { -14f, -6f, 0f, 8f, 16f };
        foreach (float z in frameStations)
        {
            float x = z < 0f ? 7f : 13f;
            InstantiateNatural($"West Frame Ceiling Clamp {z:+00;-00}", PropClamp, group,
                new Vector3(-x, 9.45f, z), Quaternion.Euler(90f, 0f, 90f), 1.15f);
            InstantiateNatural($"East Frame Ceiling Clamp {z:+00;-00}", PropClamp, group,
                new Vector3(x, 9.45f, z), Quaternion.Euler(90f, 0f, -90f), 1.15f);
        }
    }

    static void BuildCrownBridge(Transform parent, string zone, float z, int halfWidth)
    {
        int count = halfWidth * 2;
        for (int i = 0; i < count; i++)
        {
            float x = -halfWidth * 4f + 2f + i * 4f;
            InstantiateNatural($"{zone} Crown Bridge {z:+00;-00}-{i + 1:00}", ColumnSupport, parent,
                new Vector3(x, 9.72f, z), Quaternion.Euler(0f, 90f, 0f), 1f);
        }
    }

    static void BuildContainmentPod(Transform root)
    {
        Transform group = Group("09 Steam Arc Core Defense Landmark", root);
        Vector3 center = new Vector3(0f, 0f, 10f);
        BuildCoreDefenseTerrain(group, center);
        BuildSteamArcCoreAssembly(group, center);
        BuildCoreTurretSockets(group, center);
    }

    static void BuildSteamArcCoreAssembly(Transform parent, Vector3 center)
    {
        InstantiateNatural("Steam Arc Core Native Round Deck", FloorRound, parent, center + Vector3.up * 0.02f, Quaternion.identity, 2.35f);

        CreatePrimitive("Steam Arc Lower Machine Ring", PrimitiveType.Cylinder, parent,
            center + Vector3.up * 0.22f, new Vector3(3.25f, 0.22f, 3.25f), darkMetal, true);
        CreatePrimitive("Steam Arc Containment Glass", PrimitiveType.Cylinder, parent,
            center + Vector3.up * 3.35f, new Vector3(2.45f, 3.0f, 2.45f), containmentGlass, false);
        CreatePrimitive("Steam Arc Upper Machine Ring", PrimitiveType.Cylinder, parent,
            center + Vector3.up * 6.48f, new Vector3(3.25f, 0.22f, 3.25f), darkMetal, true);
        CreatePrimitive("Steam Arc Energy Column", PrimitiveType.Cylinder, parent,
            center + Vector3.up * 3.3f, new Vector3(0.72f, 2.9f, 0.72f), coreGlow, false);

        PlaceOnFloor("Steam Arc Mechanical Pipe Spine", ColumnPipes, parent, center + Vector3.up * 0.45f,
            Quaternion.Euler(0f, 25f, 0f), 1.15f, 0.45f);

        Vector3[] pylonOffsets =
        {
            new Vector3(-3.55f, 0f, 0f), new Vector3(3.55f, 0f, 0f),
            new Vector3(0f, 0f, -3.55f), new Vector3(0f, 0f, 3.55f),
        };
        for (int i = 0; i < pylonOffsets.Length; i++)
        {
            Quaternion rotation = Quaternion.Euler(0f, i * 90f, 0f);
            PlaceOnFloor($"Steam Arc Restraint Pylon {i + 1:00}", ColumnHollow, parent,
                center + pylonOffsets[i], rotation, 0.7f, 0f);
            InstantiateNatural($"Steam Arc Mechanical Clamp {i + 1:00}", PropClamp, parent,
                center + pylonOffsets[i] * 0.72f + Vector3.up * 3.1f, rotation, 1.15f);
        }

        for (int side = -1; side <= 1; side += 2)
            PlaceOnFloor($"Steam Arc Access Console {side:+0;-0}", PropAccess, parent,
                center + new Vector3(side * 4.7f, 0f, -1.2f), Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f), 1f, 0f);
    }

    static void BuildCoreTurretSockets(Transform parent, Vector3 center)
    {
        Vector3[] offsets =
        {
            new Vector3(-6.2f, 0.04f, -5.2f), new Vector3(6.2f, 0.04f, -5.2f),
            new Vector3(-6.2f, 0.04f, 5.2f), new Vector3(6.2f, 0.04f, 5.2f),
        };
        string[] labels = { "NW", "NE", "SW", "SE" };
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 position = center + offsets[i];
            InstantiateNatural($"Core Turret Socket {labels[i]}", FloorRound, parent, position, Quaternion.Euler(0f, 45f, 0f), 0.68f);
            PlaceOnFloor($"Core Turret Service Cable {labels[i]}", i % 2 == 0 ? PropCable1 : PropCable3, parent,
                position + new Vector3(i % 2 == 0 ? 1.1f : -1.1f, 0f, -0.7f), Quaternion.Euler(0f, i * 35f, 0f), 0.85f, 0.04f);
        }
    }

    static void BuildCoreDefenseTerrain(Transform parent, Vector3 center)
    {
        Vector3[] positions =
        {
            new Vector3(-6f, 0.015f, -4f), new Vector3(-2f, 0.015f, -4f),
            new Vector3(2f, 0.015f, -4f), new Vector3(6f, 0.015f, -4f),
            new Vector3(-8f, 0.015f, 0f), new Vector3(8f, 0.015f, 0f),
            new Vector3(-8f, 0.015f, 4f), new Vector3(8f, 0.015f, 4f),
        };

        for (int i = 0; i < positions.Length; i++)
        {
            string asset = i < 4 ? FloorCenter : FloorDark;
            Quaternion rotation = i % 2 == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            InstantiateNatural($"Core Defense Terrain {i + 1:00}", asset, parent, center + positions[i], rotation, 1f);
        }
    }

    static void BuildServiceAreas(Transform root)
    {
        Transform group = Group("10 Side Service Bays And Human Scale", root);
        float[] stations = { -11f, -1f, 9f };
        for (int i = 0; i < stations.Length; i++)
        {
            float z = stations[i];
            float serviceX = z < -4f ? 7.7f : 13.9f;
            float ventX = z < -4f ? 8.0f : 15.75f;
            PlaceOnFloor($"West Service Computer {i + 1:00}", PropComputer, group,
                new Vector3(-serviceX, 0f, z), Quaternion.Euler(0f, 90f, 0f), 1f, 0f);
            PlaceOnFloor($"East Service Computer {i + 1:00}", PropComputer, group,
                new Vector3(serviceX, 0f, z), Quaternion.Euler(0f, -90f, 0f), 1f, 0f);
            PlaceOnFloor($"West Vent {i + 1:00}", PropVent, group,
                new Vector3(-ventX, 0f, z + 3f), Quaternion.Euler(0f, 90f, 0f), 0.9f, 0f);
            PlaceOnFloor($"East Vent {i + 1:00}", PropVent, group,
                new Vector3(ventX, 0f, z + 3f), Quaternion.Euler(0f, -90f, 0f), 0.9f, 0f);
        }

        for (int i = 0; i < 4; i++)
        {
            float z = -12f + i * 8f;
            InstantiateNatural($"Ceiling Practical Fixture {i + 1:00}", PropLight, group,
                new Vector3(0f, 9.72f, z), Quaternion.Euler(180f, 0f, 0f), 1f);
        }

        PlaceOnFloor("Loose Cable West", PropCable1, group, new Vector3(-6.5f, 0f, 3f), Quaternion.Euler(0f, 25f, 0f), 1f, 0f);
        PlaceOnFloor("Loose Cable East", PropCable3, group, new Vector3(6.7f, 0f, -7f), Quaternion.Euler(0f, -20f, 0f), 1f, 0f);

        for (int side = -1; side <= 1; side += 2)
        for (int segment = 0; segment < 2; segment++)
            PlaceOnFloor($"Pod Safety Rail {side:+0;-0}-{segment + 1}", PropRail, group,
                new Vector3(side * 6.2f, 0f, 8f + segment * 4f), Quaternion.identity, 1f, 0f);
    }

    static void BuildCollision(Transform root)
    {
        Transform group = Group("11 Simple Reliable Walk Collision", root);
        AddBoxCollider("Entry Floor Collision", group, new Vector3(0f, -0.1f, -12f), new Vector3(16f, 0.2f, 16f));
        AddBoxCollider("Core Chamber Floor Collision", group, new Vector3(0f, -0.1f, 9f), new Vector3(32f, 0.2f, 26f));
        AddBoxCollider("East Entry Wall Collision", group, new Vector3(8.15f, 5f, -12f), new Vector3(0.3f, 10f, 16f));
        AddBoxCollider("West Entry Wall Collision", group, new Vector3(-8.15f, 5f, -12f), new Vector3(0.3f, 10f, 16f));
        AddBoxCollider("East Chamber Wall Collision", group, new Vector3(16.15f, 5f, 10f), new Vector3(0.3f, 10f, 24f));
        AddBoxCollider("West Chamber Wall Collision", group, new Vector3(-16.15f, 5f, 10f), new Vector3(0.3f, 10f, 24f));
        AddBoxCollider("North Wall Collision", group, new Vector3(0f, 5f, 20.15f), new Vector3(32f, 10f, 0.3f));
        AddBoxCollider("South Wall Left Collision", group, new Vector3(-6f, 5f, -20.15f), new Vector3(4f, 10f, 0.3f));
        AddBoxCollider("South Wall Right Collision", group, new Vector3(6f, 5f, -20.15f), new Vector3(4f, 10f, 0.3f));
    }

    static void BuildPlayer(Transform root)
    {
        GameObject player = new GameObject("Showcase Walk Player");
        player.transform.SetParent(root);
        player.transform.position = new Vector3(0f, 0.05f, -17f);

        CharacterController character = player.AddComponent<CharacterController>();
        character.center = new Vector3(0f, 0.9f, 0f);
        character.height = 1.8f;
        character.radius = 0.35f;
        character.stepOffset = 0.3f;
        player.AddComponent<NightOwlShowcaseWalkController>();

        GameObject cameraObject = new GameObject("First Person Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(player.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 65f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 150f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.015f, 0.02f, 0.025f);
        cameraObject.AddComponent<AudioListener>();
    }

    static void ConfigureNeutralEnvironment(Transform root)
    {
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.52f, 0.55f);
        RenderSettings.ambientEquatorColor = new Color(0.37f, 0.39f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.24f, 0.27f);
        RenderSettings.ambientIntensity = 1.15f;
        RenderSettings.reflectionIntensity = 0.45f;

        GameObject lightObject = new GameObject("Neutral Geometry Key Light");
        lightObject.transform.SetParent(root);
        lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.98f, 0.95f);
        light.intensity = 1.2f;
        light.shadows = LightShadows.Soft;
    }

    static void BuildRestrainedCyberpunkLighting(Transform root)
    {
        Transform group = Group("12 Restrained Practical And Core Lighting", root);
        float[] practicalStations = { -14f, -6f, 2f, 10f, 18f };
        for (int i = 0; i < practicalStations.Length; i++)
        {
            float z = practicalStations[i];
            CreatePointLight($"Neutral Ceiling Practical {i + 1:00}", group, new Vector3(0f, 8.65f, z),
                new Color(0.86f, 0.93f, 1f), 0.72f, 9f);
        }

        CreatePointLight("West Entry Wall Wash", group, new Vector3(-5.7f, 4.2f, -12f),
            new Color(0.88f, 0.92f, 1f), 0.95f, 8.5f);
        CreatePointLight("East Entry Wall Wash", group, new Vector3(5.7f, 4.2f, -12f),
            new Color(0.88f, 0.92f, 1f), 0.95f, 8.5f);
        float[] chamberWashStations = { 4f, 14f };
        foreach (float z in chamberWashStations)
        {
            CreatePointLight($"West Core Wall Wash {z:00}", group, new Vector3(-12.5f, 4.6f, z),
                new Color(0.84f, 0.91f, 1f), 1.05f, 10f);
            CreatePointLight($"East Core Wall Wash {z:00}", group, new Vector3(12.5f, 4.6f, z),
                new Color(0.84f, 0.91f, 1f), 1.05f, 10f);
        }

        CreatePointLight("Steam Arc Core Fill West", group, new Vector3(-3.3f, 3.1f, 10f),
            new Color(0.12f, 0.76f, 0.92f), 0.82f, 7.5f);
        CreatePointLight("Steam Arc Core Fill East", group, new Vector3(3.3f, 3.1f, 10f),
            new Color(0.12f, 0.76f, 0.92f), 0.82f, 7.5f);
    }

    static void BuildCoreAtmosphereAndHolograms(Transform root)
    {
        Transform group = Group("13 Steam Arc Atmosphere And World UI", root);
        CreateSteamVent("Core Steam Vent West", group, new Vector3(-2.75f, 0.45f, 10f));
        CreateSteamVent("Core Steam Vent East", group, new Vector3(2.75f, 0.45f, 10f));

        CreateHologramLabel("Core Status Hologram", group, "STEAM ARC // ONLINE",
            new Vector3(0f, 7.25f, 19.65f), Quaternion.Euler(0f, 180f, 0f), 0.095f);
        CreateHologramLabel("West Turret Network Hologram", group, "TURRET GRID  04/04",
            new Vector3(-4.65f, 2.15f, 8.75f), Quaternion.Euler(0f, 24f, 0f), 0.052f);
        CreateHologramLabel("East Turret Network Hologram", group, "CORE PRESSURE  STABLE",
            new Vector3(4.65f, 2.15f, 8.75f), Quaternion.Euler(0f, -24f, 0f), 0.052f);
    }

    static void CreateSteamVent(string name, Transform parent, Vector3 position)
    {
        GameObject vent = new GameObject(name);
        vent.transform.SetParent(parent);
        vent.transform.position = position;
        vent.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        ParticleSystem particles = vent.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.42f, 0.78f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.65f, 0.70f, 0.22f));
        main.maxParticles = 70;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 9f;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 10f;
        shape.radius = 0.18f;

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(0.66f, 0.74f, 0.78f), 0f), new GradientColorKey(new Color(0.30f, 0.36f, 0.40f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.24f, 0.18f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;

        ParticleSystemRenderer renderer = vent.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = steamMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        particles.Play();
    }

    static void CreateHologramLabel(string name, Transform parent, string text, Vector3 position, Quaternion rotation, float characterSize)
    {
        GameObject label = new GameObject(name);
        label.transform.SetParent(parent);
        label.transform.SetPositionAndRotation(position, rotation);
        TextMesh mesh = label.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.fontSize = 64;
        mesh.characterSize = characterSize;
        mesh.color = new Color(0.18f, 0.86f, 1f, 0.9f);
        mesh.fontStyle = FontStyle.Bold;
    }

    static void CreatePointLight(string name, Transform parent, Vector3 position, Color color, float intensity, float range)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.transform.SetParent(parent);
        lightObject.transform.position = position;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.55f;
    }

    static void SaveReusableModules()
    {
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets/Prefabs", "NightOwlShowcaseModules");
        const string folder = "Assets/Prefabs/NightOwlShowcaseModules";

        GameObject entrance = new GameObject("NO Entrance Bay Module");
        PlaceOnFloor("Entrance Architectural Frame", DoorFrame, entrance.transform, Vector3.zero,
            Quaternion.identity, 1.35f, 0f);
        PlaceOnFloor("Entrance Access Left", PropAccess, entrance.transform, new Vector3(-3.7f, 0f, 0.25f),
            Quaternion.Euler(0f, 90f, 0f), 1f, 0f);
        PlaceOnFloor("Entrance Access Right", PropAccess, entrance.transform, new Vector3(3.7f, 0f, 0.25f),
            Quaternion.Euler(0f, -90f, 0f), 1f, 0f);
        DisableAllColliders(entrance);
        PrefabUtility.SaveAsPrefabAsset(entrance, folder + "/NO_EntranceBay.prefab");
        Object.DestroyImmediate(entrance);

        GameObject wallBay = new GameObject("NO Wall And White Support Bay Module");
        Vector3 wallOrigin = new Vector3(2f, 0f, 0f);
        InstantiateAtOrigin("Wall Bay Main", WallBand, wallBay.transform, wallOrigin, Quaternion.identity, 1f);
        InstantiateAtOrigin("Wall Bay Bottom", WallBottom, wallBay.transform, wallOrigin, Quaternion.identity, 1f);
        InstantiateAtOrigin("Wall Bay Top", WallTop, wallBay.transform, wallOrigin, Quaternion.identity, 1f);
        InstantiateAtOrigin("Wall Bay Upper", WallWindow, wallBay.transform, wallOrigin + Vector3.up * 5f, Quaternion.identity, 1f);
        InstantiateAtOrigin("Wall Bay Upper Bottom", WallBottom, wallBay.transform, wallOrigin + Vector3.up * 5f, Quaternion.identity, 1f);
        InstantiateAtOrigin("Wall Bay Upper Top", WallTop, wallBay.transform, wallOrigin + Vector3.up * 5f, Quaternion.identity, 1f);
        PlaceOnFloor("White Inward Support", ColumnLarge, wallBay.transform, new Vector3(-2.6f, 0f, 0f),
            Quaternion.Euler(0f, 0f, -9f), 1f, 0f);
        InstantiateNatural("Support Crown Connection", ColumnSupport, wallBay.transform, new Vector3(-0.6f, 9.72f, 0f),
            Quaternion.Euler(0f, 90f, 0f), 1f);
        DisableAllColliders(wallBay);
        PrefabUtility.SaveAsPrefabAsset(wallBay, folder + "/NO_WallWhiteSupportBay.prefab");
        Object.DestroyImmediate(wallBay);

        GameObject core = new GameObject("NO Steam Arc Core Defense Module");
        BuildCoreDefenseTerrain(core.transform, Vector3.zero);
        BuildSteamArcCoreAssembly(core.transform, Vector3.zero);
        BuildCoreTurretSockets(core.transform, Vector3.zero);
        DisableAllColliders(core);
        PrefabUtility.SaveAsPrefabAsset(core, folder + "/NO_SteamArcCoreDefense.prefab");
        Object.DestroyImmediate(core);

        AssetDatabase.SaveAssets();
    }

    static void DisableAllColliders(GameObject root)
    {
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
    }

    static GameObject InstantiateNatural(string name, string path, Transform parent, Vector3 center, Quaternion rotation, float scale, Material material = null)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("Missing Quaternius study asset: " + path);
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);
        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.SetPositionAndRotation(center, rotation);
        instance.transform.localScale = Vector3.one * scale;

        Bounds local = GetLocalBounds(instance);
        instance.transform.position = center - rotation * (local.center * scale);
        OverrideMaterial(instance, material);
        return instance;
    }

    static GameObject InstantiateAtOrigin(string name, string path, Transform parent, Vector3 origin, Quaternion rotation, float scale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("Missing Quaternius authored-origin asset: " + path);
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);
        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.SetPositionAndRotation(origin, rotation);
        instance.transform.localScale = Vector3.one * scale;
        return instance;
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

    static GameObject CreatePrimitive(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool keepCollider)
    {
        GameObject instance = GameObject.CreatePrimitive(type);
        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.position = position;
        instance.transform.localScale = scale;
        instance.GetComponent<Renderer>().sharedMaterial = material;
        if (!keepCollider)
            Object.DestroyImmediate(instance.GetComponent<Collider>());
        return instance;
    }

    static void AddBoxCollider(string name, Transform parent, Vector3 center, Vector3 size)
    {
        GameObject instance = new GameObject(name);
        instance.transform.SetParent(parent);
        instance.transform.position = center;
        BoxCollider collider = instance.AddComponent<BoxCollider>();
        collider.size = size;
    }

    static void DisableImportedColliders(Transform root)
    {
        Transform reliableCollision = root.Find("11 Simple Reliable Walk Collision");
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
        {
            if (collider is CharacterController)
                continue;
            if (reliableCollision != null && collider.transform.IsChildOf(reliableCollision))
                continue;
            if (collider.gameObject.name.Contains("Machine Ring"))
                continue;
            collider.enabled = false;
        }
    }

    static void OverrideMaterial(GameObject root, Material material)
    {
        if (material == null)
            return;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            renderer.sharedMaterial = material;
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
            Bounds bounds = renderer.localBounds;
            Matrix4x4 matrix = inverse * renderer.localToWorldMatrix;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 point = matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)));
                if (!initialized)
                {
                    result = new Bounds(point, Vector3.zero);
                    initialized = true;
                }
                else result.Encapsulate(point);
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

    static Transform Group(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    static bool CanLoad(string path)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
    }

    static void EnsureMaterials()
    {
        EnsureFolder("Assets", "Art");
        EnsureFolder("Assets/Art", "Materials");
        EnsureFolder("Assets/Art/Materials", "QuaterniusShowcaseStudy");
        darkMetal = GetOrCreateOpaque("NO_Showcase_DarkMetal", new Color(0.035f, 0.045f, 0.055f));
        structuralBacking = GetOrCreateOpaque("NO_Showcase_StructuralBacking", new Color(0.23f, 0.25f, 0.28f));
        structuralBacking.SetFloat("_Metallic", 0.08f);
        structuralBacking.SetFloat("_Glossiness", 0.22f);
        EditorUtility.SetDirty(structuralBacking);
        routePaint = GetOrCreateOpaque("NO_Showcase_RoutePaint", new Color(0.95f, 0.42f, 0.055f));
        containmentGlass = GetOrCreateTransparent("NO_Showcase_ContainmentGlass", new Color(0.12f, 0.62f, 0.78f, 0.21f));
        coreGlow = GetOrCreateEmissive("NO_Showcase_CoreGlow", new Color(0.08f, 0.65f, 0.88f), 2.2f);
        steamMaterial = GetOrCreateParticleMaterial("NO_Showcase_Steam", new Color(0.58f, 0.66f, 0.70f, 0.28f));
    }

    static Material GetOrCreateOpaque(string name, Color color)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            material.name = name;
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetFloat("_Metallic", 0.72f);
        material.SetFloat("_Glossiness", 0.58f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material GetOrCreateTransparent(string name, Color color)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            material.name = name;
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetFloat("_Mode", 3f);
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = 3000;
        material.SetFloat("_Metallic", 0.08f);
        material.SetFloat("_Glossiness", 0.88f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material GetOrCreateEmissive(string name, Color color, float intensity)
    {
        Material material = GetOrCreateOpaque(name, color * 0.42f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * intensity);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material GetOrCreateParticleMaterial(string name, Color color)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Transparent");
            material = new Material(shader);
            material.name = name;
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }

    static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }
}
