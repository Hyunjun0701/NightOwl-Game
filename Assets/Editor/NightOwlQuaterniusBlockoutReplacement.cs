using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Replaces the visible blockout meshes with fitted Quaternius modules while
/// preserving the original colliders, scripts, layers, routes and user-edited transforms.
/// Missing/deleted scene objects are deliberately ignored and never recreated.
/// </summary>
public static class NightOwlQuaterniusBlockoutReplacement
{
    const string RootName = "NightOwl Quaternius Blockout Replacement V2";
    const string LegacyRootName = "NightOwl Quaternius Cyberpunk Shell V1";
    const string KitRoot = "Assets/ThirdParty/Quaternius/ModularSciFiMegaKit/Modular SciFi MegaKit[Standard]/FBX";
    const string MaterialFolder = "Assets/Art/Materials/CyberSteamDressing";

    const string PanelDark = KitRoot + "/Platforms/Platform_DarkPlates.fbx";
    const string PanelMetal = KitRoot + "/Platforms/Platform_Metal2.fbx";
    const string PanelSquares = KitRoot + "/Platforms/Platform_Squares.fbx";
    const string PanelThreePlates = KitRoot + "/Platforms/Platform_3Plates.fbx";
    const string PlatformRound = KitRoot + "/Platforms/Platform_Round1.fbx";
    const string RampWide = KitRoot + "/Platforms/Platform_Ramp_4Wide.fbx";
    const string StairsWide = KitRoot + "/Platforms/Platform_Stairs_4Wide.fbx";
    const string DoorFrameTall = KitRoot + "/Platforms/Door_Frame_SquareTall.fbx";
    const string DoorBlocked = KitRoot + "/Platforms/Door_Frame_Square_Blocked.fbx";
    const string WallAstra = KitRoot + "/Walls/WallAstra_Straight.fbx";
    const string WallAstraWindow = KitRoot + "/Walls/WallAstra_Straight_Window.fbx";
    const string WallAstraDivided = KitRoot + "/Walls/WallAstra_Straight_Divided.fbx";
    const string ShortWallAccent = KitRoot + "/Walls/ShortWall_AccentStrip_Straight.fbx";
    const string TopCables = KitRoot + "/Walls/TopCables_Straight_Hanging.fbx";
    const string ColumnAstra = KitRoot + "/Columns/Column_Astra.fbx";
    const string ColumnPipes = KitRoot + "/Columns/Column_Pipes.fbx";
    const string PropAccessPoint = KitRoot + "/Props/Prop_AccessPoint.fbx";
    const string PropCable1 = KitRoot + "/Props/Prop_Cable_1.fbx";
    const string PropCable3 = KitRoot + "/Props/Prop_Cable_3.fbx";
    const string PropClamp = KitRoot + "/Props/Prop_Clamp.fbx";
    const string PropComputer = KitRoot + "/Props/Prop_Computer.fbx";
    const string PropLightWide = KitRoot + "/Props/Prop_Light_Wide.fbx";
    const string PropRail4 = KitRoot + "/Props/Prop_Rail_4.fbx";
    const string PropRailInclineL = KitRoot + "/Props/Prop_Rail_Incline_Long_L.fbx";
    const string PropRailInclineR = KitRoot + "/Props/Prop_Rail_Incline_Long_R.fbx";
    const string PropVentBig = KitRoot + "/Props/Prop_Vent_Big.fbx";
    const string DecalLine = KitRoot + "/Decals/Decal_Line_Straight.fbx";
    const string DecalLogo = KitRoot + "/Decals/Decal_Logo.fbx";

    static readonly string[] PlatformTargets =
    {
        "Lower Kill Ring Floor",
        "North Upper Machine Gallery",
        "South Upper Machine Gallery",
        "East Upper Machine Gallery",
        "West Upper Machine Gallery",
        "North Level 2 Open Landing",
        "South Level 2 Open Landing",
        "East Level 2 Open Landing",
        "West Level 2 Open Landing",
        "Upper Core Defense Platform",
        "North Level 2 Core Bridge",
        "South Level 2 Core Bridge",
        "East Level 2 Core Bridge",
        "West Level 2 Core Bridge",
        "Player High Command Deck",
        // This entry is optional. If the user deleted it, it remains absent.
        "Command Deck To Core Catwalk",
    };

    static readonly string[] RampTargets =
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

    static readonly string[] WallTargets =
    {
        "North Containment Mega Wall",
        "South Containment Mega Wall",
        "East Containment Mega Wall",
        "West Containment Mega Wall",
    };

    static readonly string[] CoreVisualTargets =
    {
        "Upper Core Final Defense Platform",
        "Elevated Brass Pressure Ring",
        "Raised Steam Arc Core Base",
        "Steam Arc Core",
        "Core Shield Volume Blockout",
    };

    static readonly string[] OldBlockoutRailTargets =
    {
        "High Deck Low Front Guard Rail Left",
        "High Deck Low Front Guard Rail Right",
        "High Deck Low Left Guard Rail",
        "High Deck Low Right Guard Rail",
        "High Deck Front Cyan Sight Line Left",
        "High Deck Front Cyan Sight Line Right",
        "High Deck Left Magenta Sight Line",
        "High Deck Right Magenta Sight Line",
    };

    static readonly string[] OldVisualHierarchyTargets =
    {
        "Cyber-Steam Atmosphere Props",
        "Intentional Map Composition V2",
        "Cyber-Steam Design Pass",
        "NightOwl Cyber-Steam Art Dressing V1",
        "NightOwl Clean Cyber-Steam Design V1",
    };

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    struct TargetFrame
    {
        public Transform transform;
        public Vector3 center;
        public Quaternion rotation;
        public Vector3 size;
    }

    [MenuItem("NightOwl/96. Legacy Stretched Quaternius Replacement (Do Not Use)")]
    public static void ApplyReplacement()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("NightOwl Visual Replacement", "Play Mode를 종료한 뒤 실행해 주세요.", "OK");
            return;
        }

        AssetDatabase.Refresh();
        if (!CanLoad(PanelDark) || !CanLoad(WallAstra) || !CanLoad(StairsWide) || !CanLoad(DoorFrameTall))
        {
            EditorUtility.DisplayDialog(
                "NightOwl Visual Replacement",
                "Quaternius Modular Sci-Fi MegaKit의 임포트가 아직 끝나지 않았습니다.\n\n예상 경로:\n" + KitRoot,
                "OK");
            return;
        }

        EnsureMaterials();
        SetBlockoutRenderersEnabled(true);
        DestroyNamedObject(LegacyRootName);
        DestroyNamedObject(RootName);

        Transform root = new GameObject(RootName).transform;
        BuildPlatformReplacements(root);
        BuildRampReplacements(root);
        BuildWallReplacements(root);
        BuildGateReplacements(root);
        BuildCoreReplacement(root);
        BuildTurretPadReplacements(root);
        BuildCommandDeckReplacement(root);
        BuildCyberDataLayer(root);

        SetGeneratedCollidersEnabled(root, false);
        SetBlockoutRenderersEnabled(false);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root.gameObject;
        Debug.Log("NightOwl: blockout visuals were replaced with fitted Quaternius modules. Original colliders and gameplay components remain active.");
    }

    [MenuItem("NightOwl/97. Remove Legacy Stretched Replacement")]
    public static void RemoveReplacement()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("NightOwl Visual Replacement", "Play Mode를 종료한 뒤 실행해 주세요.", "OK");
            return;
        }

        DestroyNamedObject(RootName);
        DestroyNamedObject(LegacyRootName);
        SetBlockoutRenderersEnabled(true);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("NightOwl: Quaternius visual replacement removed and surviving blockout renderers restored.");
    }

    static void BuildPlatformReplacements(Transform root)
    {
        Transform group = CreateGroup("01 Fitted Platform Replacements", root);

        foreach (string targetName in PlatformTargets)
        {
            if (!TryGetTargetFrame(targetName, out TargetFrame frame))
                continue;

            float tileSize = targetName == "Lower Kill Ring Floor" ? 6f : 4f;
            int maxTiles = targetName == "Lower Kill Ring Floor" ? 15 : 12;
            TileOrientedSurface(group, targetName, frame, tileSize, maxTiles);
            AddPlatformFascia(group, targetName, frame);

            if (targetName.Contains("Core Bridge"))
                AddBridgeRails(group, targetName, frame);
        }
    }

    static void TileOrientedSurface(Transform parent, string targetName, TargetFrame frame, float tileSize, int maxTiles)
    {
        int xCount = Mathf.Clamp(Mathf.CeilToInt(frame.size.x / tileSize), 1, maxTiles);
        int zCount = Mathf.Clamp(Mathf.CeilToInt(frame.size.z / tileSize), 1, maxTiles);
        float stepX = frame.size.x / xCount;
        float stepZ = frame.size.z / zCount;
        float startX = -frame.size.x * 0.5f + stepX * 0.5f;
        float startZ = -frame.size.z * 0.5f + stepZ * 0.5f;

        for (int x = 0; x < xCount; x++)
        {
            for (int z = 0; z < zCount; z++)
            {
                string model = (x + z) % 4 == 0 ? PanelSquares : (x + z) % 3 == 0 ? PanelThreePlates : (x + z) % 2 == 0 ? PanelMetal : PanelDark;
                Vector3 local = new Vector3(startX + x * stepX, frame.size.y * 0.5f + 0.035f, startZ + z * stepZ);
                Vector3 center = frame.center + frame.rotation * local;
                InstantiateFitted(
                    $"{targetName} Panel {x + 1:00}-{z + 1:00}",
                    model,
                    parent,
                    center,
                    frame.rotation,
                    new Vector3(stepX * 0.975f, 0.14f, stepZ * 0.975f));
            }
        }
    }

    static void AddPlatformFascia(Transform parent, string targetName, TargetFrame frame)
    {
        float fasciaHeight = Mathf.Clamp(Mathf.Max(frame.size.y, 0.65f), 0.65f, 1.5f);
        float y = -frame.size.y * 0.5f + fasciaHeight * 0.25f;

        AddWallSegment(
            $"{targetName} Front Machine Fascia",
            ShortWallAccent,
            parent,
            frame.center + frame.rotation * new Vector3(0f, y, frame.size.z * 0.5f),
            frame.rotation * Quaternion.Euler(0f, 90f, 0f),
            frame.size.x,
            fasciaHeight,
            0.32f);

        AddWallSegment(
            $"{targetName} Back Machine Fascia",
            ShortWallAccent,
            parent,
            frame.center + frame.rotation * new Vector3(0f, y, -frame.size.z * 0.5f),
            frame.rotation * Quaternion.Euler(0f, 90f, 0f),
            frame.size.x,
            fasciaHeight,
            0.32f);

        AddWallSegment(
            $"{targetName} Left Machine Fascia",
            ShortWallAccent,
            parent,
            frame.center + frame.rotation * new Vector3(-frame.size.x * 0.5f, y, 0f),
            frame.rotation,
            frame.size.z,
            fasciaHeight,
            0.32f);

        AddWallSegment(
            $"{targetName} Right Machine Fascia",
            ShortWallAccent,
            parent,
            frame.center + frame.rotation * new Vector3(frame.size.x * 0.5f, y, 0f),
            frame.rotation,
            frame.size.z,
            fasciaHeight,
            0.32f);
    }

    static void AddBridgeRails(Transform parent, string targetName, TargetFrame frame)
    {
        bool travelsAlongZ = frame.size.z >= frame.size.x;
        float halfSide = (travelsAlongZ ? frame.size.x : frame.size.z) * 0.5f;
        float length = travelsAlongZ ? frame.size.z : frame.size.x;
        Vector3 run = travelsAlongZ ? frame.rotation * Vector3.forward : frame.rotation * Vector3.right;
        Quaternion railRotation = Quaternion.LookRotation(run, frame.rotation * Vector3.up);

        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 localOffset = travelsAlongZ
                ? new Vector3(halfSide * side, frame.size.y * 0.5f + 0.65f, 0f)
                : new Vector3(0f, frame.size.y * 0.5f + 0.65f, halfSide * side);
            InstantiateFitted(
                $"{targetName} {(side < 0 ? "Left" : "Right")} Rail",
                PropRail4,
                parent,
                frame.center + frame.rotation * localOffset,
                railRotation,
                new Vector3(0.16f, 1.15f, length * 0.96f));
        }
    }

    static void BuildRampReplacements(Transform root)
    {
        Transform group = CreateGroup("02 Fitted Stair And Ramp Replacements", root);

        foreach (string targetName in RampTargets)
        {
            if (!TryGetTargetFrame(targetName, out TargetFrame frame))
                continue;

            Vector3 slopeForward = frame.rotation * Vector3.forward;
            Vector3 horizontal = Vector3.ProjectOnPlane(slopeForward, Vector3.up);
            if (horizontal.sqrMagnitude < 0.001f)
                horizontal = Vector3.forward;
            horizontal.Normalize();

            Quaternion yawOnly = Quaternion.LookRotation(horizontal, Vector3.up);
            float verticalRise = Mathf.Abs(slopeForward.y * frame.size.z);
            float horizontalLength = Mathf.Max(0.5f, Vector3.ProjectOnPlane(slopeForward * frame.size.z, Vector3.up).magnitude);
            bool gateToLevelTwo = targetName.Contains("Gate Ascent");

            InstantiateFitted(
                $"{targetName} Fitted {(gateToLevelTwo ? "Stair" : "Ramp")}",
                gateToLevelTwo ? StairsWide : RampWide,
                group,
                frame.center + Vector3.up * 0.06f,
                yawOnly,
                new Vector3(frame.size.x * 0.985f, Mathf.Max(0.5f, verticalRise + 0.18f), horizontalLength * 0.985f));

            float sideDistance = frame.size.x * 0.5f - 0.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 sideOffset = yawOnly * Vector3.right * sideDistance * side;
                InstantiateFitted(
                    $"{targetName} {(side < 0 ? "Left" : "Right")} Incline Rail",
                    side < 0 ? PropRailInclineL : PropRailInclineR,
                    group,
                    frame.center + sideOffset + Vector3.up * 0.58f,
                    yawOnly,
                    new Vector3(0.22f, Mathf.Max(1.4f, verticalRise + 1.25f), horizontalLength * 0.97f));
            }
        }
    }

    static void BuildWallReplacements(Transform root)
    {
        Transform group = CreateGroup("03 Modular Containment Wall Replacements", root);

        foreach (string targetName in WallTargets)
        {
            if (!TryGetTargetFrame(targetName, out TargetFrame frame))
                continue;

            bool longOnX = frame.size.x >= frame.size.z;
            float runLength = longOnX ? frame.size.x : frame.size.z;
            float thickness = longOnX ? frame.size.z : frame.size.x;
            Vector3 run = frame.rotation * (longOnX ? Vector3.right : Vector3.forward);
            Vector3 normal = frame.rotation * (longOnX ? Vector3.forward : Vector3.right);
            Vector3 inward = Vector3.Dot(normal, frame.center) >= 0f ? -normal : normal;
            Quaternion moduleRotation = Quaternion.LookRotation(run, frame.rotation * Vector3.up);

            int horizontalCount = Mathf.Clamp(Mathf.CeilToInt(runLength / 6f), 1, 18);
            int verticalCount = Mathf.Clamp(Mathf.CeilToInt(frame.size.y / 6f), 1, 6);
            float segmentLength = runLength / horizontalCount;
            float rowHeight = frame.size.y / verticalCount;

            for (int row = 0; row < verticalCount; row++)
            {
                for (int index = 0; index < horizontalCount; index++)
                {
                    float along = -runLength * 0.5f + segmentLength * (index + 0.5f);
                    float up = -frame.size.y * 0.5f + rowHeight * (row + 0.5f);
                    string model = (index + row) % 5 == 1 ? WallAstraWindow : (index + row) % 4 == 0 ? WallAstraDivided : WallAstra;
                    Vector3 center = frame.center + run * along + frame.rotation * Vector3.up * up + inward * (thickness * 0.5f - 0.32f);
                    AddWallSegment($"{targetName} Module {row + 1:00}-{index + 1:00}", model, group, center, moduleRotation, segmentLength * 0.98f, rowHeight * 0.98f, 0.64f);
                }
            }

            for (int index = 0; index <= horizontalCount; index++)
            {
                float along = -runLength * 0.5f + segmentLength * index;
                Vector3 center = frame.center + run * along + inward * (thickness * 0.5f - 0.62f);
                InstantiateFitted(
                    $"{targetName} Structural Column {index + 1:00}",
                    index % 3 == 0 ? ColumnPipes : ColumnAstra,
                    group,
                    center,
                    moduleRotation,
                    new Vector3(1.1f, frame.size.y * 0.98f, 1.1f));
            }

            for (int index = 0; index < horizontalCount; index += 2)
            {
                float along = -runLength * 0.5f + segmentLength * (index + 0.5f);
                Vector3 center = frame.center + run * along + frame.rotation * Vector3.up * (frame.size.y * 0.5f - 1.1f) + inward * (thickness * 0.5f - 0.8f);
                AddWallSegment($"{targetName} Hanging Cable {index + 1:00}", TopCables, group, center, moduleRotation, segmentLength * 1.9f, 2.4f, 0.5f);
            }
        }
    }

    static void AddWallSegment(string name, string model, Transform parent, Vector3 center, Quaternion rotation, float runLength, float height, float depth)
    {
        // Quaternius wall modules run along their local Z axis and are thin on local X.
        InstantiateFitted(name, model, parent, center, rotation, new Vector3(depth, height, runLength));
    }

    static void BuildGateReplacements(Transform root)
    {
        Transform group = CreateGroup("04 Zombie Breach Gate Replacements", root);
        AddGate(group, "North", Quaternion.Euler(0f, 180f, 0f));
        AddGate(group, "South", Quaternion.identity);
        AddGate(group, "East", Quaternion.Euler(0f, -90f, 0f));
        AddGate(group, "West", Quaternion.Euler(0f, 90f, 0f));
    }

    static void AddGate(Transform parent, string direction, Quaternion fallbackRotation)
    {
        GameObject gateRoot = FindSceneObject("Spawn Gate " + direction);
        if (gateRoot == null)
            return;

        Transform mouth = null;
        foreach (Transform child in gateRoot.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "Gate Mouth")
            {
                mouth = child;
                break;
            }
        }

        if (mouth == null || !TryGetTargetFrame(mouth.gameObject, out TargetFrame mouthFrame))
            return;

        bool eastWest = direction == "East" || direction == "West";
        float width = eastWest ? mouthFrame.size.z : mouthFrame.size.x;
        float height = Mathf.Clamp(mouthFrame.size.y * 1.65f, 4.8f, 7.5f);
        Vector3 center = mouthFrame.center + Vector3.up * (height * 0.18f);
        Quaternion rotation = fallbackRotation;

        Transform gate = CreateGroup($"Gate {direction} Quaternius Portal", parent);
        InstantiateFitted("Astra Outer Door Frame", DoorFrameTall, gate, center, rotation, new Vector3(width * 0.92f, height, 0.8f));
        InstantiateFitted("Mechanical Blocked Door", DoorBlocked, gate, center + rotation * Vector3.forward * 0.28f, rotation, new Vector3(width * 0.72f, height * 0.82f, 0.54f));
        InstantiateFitted("Gate Access Terminal", PropAccessPoint, gate, center + rotation * new Vector3(width * 0.42f, -height * 0.12f, -0.55f), rotation, new Vector3(1.2f, 2.2f, 0.8f));
        InstantiateFitted("Gate Upper Vent", PropVentBig, gate, center + rotation * new Vector3(0f, height * 0.5f, -0.45f), rotation, new Vector3(width * 0.42f, 0.8f, 0.5f));

        CreateGlowPanel("Red Breach Field", gate, center + rotation * Vector3.forward * 0.34f, rotation, new Vector3(width * 0.6f, height * 0.62f, 0.035f), Materials["NightOwl_Replacement_RedGlow"]);
        CreateGlowPanel("Cyan Gate Status Strip", gate, center + rotation * new Vector3(0f, height * 0.43f, -0.48f), rotation, new Vector3(width * 0.58f, 0.08f, 0.06f), Materials["NightOwl_Replacement_CyanGlow"]);

        Light light = new GameObject("Red Breach Spill Light").AddComponent<Light>();
        light.transform.SetParent(gate);
        light.transform.SetPositionAndRotation(center + rotation * Vector3.forward * -2.2f, rotation);
        light.color = new Color(1f, 0.025f, 0.012f);
        light.range = 13f;
        light.intensity = 3.6f;
    }

    static void BuildCoreReplacement(Transform root)
    {
        GameObject coreSource = FindSceneObject("Steam Arc Core");
        if (coreSource == null)
            return;

        Transform group = CreateGroup("05 Layered Dream Reactor Replacement", root);
        Vector3 core = coreSource.transform.position;

        if (TryGetTargetFrame("Upper Core Defense Platform", out TargetFrame platform))
        {
            InstantiateFitted("Core Circular Machine Deck", PlatformRound, group, platform.center + platform.rotation * Vector3.up * (platform.size.y * 0.5f + 0.12f), platform.rotation, new Vector3(platform.size.x * 0.72f, 0.32f, platform.size.z * 0.72f));
        }

        InstantiateFitted("Central Pipe Reactor Spine", ColumnPipes, group, core, Quaternion.identity, new Vector3(4.2f, 9.5f, 4.2f));

        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
            Vector3 position = core + rotation * Vector3.forward * 5.2f - Vector3.up * 0.8f;
            InstantiateFitted($"Core External Astra Pylon {i + 1}", i % 2 == 0 ? ColumnAstra : ColumnPipes, group, position, rotation, new Vector3(1.2f, 7.8f, 1.2f));
            InstantiateFitted($"Core Power Clamp {i + 1}", PropClamp, group, core + rotation * Vector3.forward * 3.2f + Vector3.up * 1.5f, rotation, new Vector3(1.8f, 1.1f, 1.8f));
        }

        CreateGlowCylinder("Cyan Reactor Containment Tube", group, core, new Vector3(2.4f, 4.3f, 2.4f), Materials["NightOwl_Replacement_Hologram"]);
        CreateGlowCylinder("Magenta Lower Energy Ring", group, core - Vector3.up * 3.1f, new Vector3(4.6f, 0.08f, 4.6f), Materials["NightOwl_Replacement_MagentaGlow"]);
        CreateGlowCylinder("Cyan Upper Energy Ring", group, core + Vector3.up * 3.2f, new Vector3(4.6f, 0.08f, 4.6f), Materials["NightOwl_Replacement_CyanGlow"]);

        Light light = new GameObject("Core Cyan Machine Light").AddComponent<Light>();
        light.transform.SetParent(group);
        light.transform.position = core + Vector3.up * 2f;
        light.color = new Color(0.05f, 0.82f, 1f);
        light.range = 26f;
        light.intensity = 4.2f;
    }

    static void BuildTurretPadReplacements(Transform root)
    {
        Transform group = CreateGroup("06 Turret Socket Replacements", root);

        for (int index = 1; index <= 32; index++)
        {
            GameObject pad = FindSceneObject($"Turret Pad {index:00}");
            if (pad == null)
                continue;

            Bounds bounds = GetWorldBounds(pad);
            float diameter = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z), 2.6f, 7.2f);
            Vector3 center = new Vector3(bounds.center.x, bounds.max.y + 0.08f, bounds.center.z);
            Quaternion rotation = Quaternion.Euler(0f, index * 29f, 0f);

            InstantiateFitted($"Turret Socket {index:00} Round Deck", PlatformRound, group, center, rotation, new Vector3(diameter, 0.3f, diameter));
            InstantiateFitted($"Turret Socket {index:00} Cable", index % 2 == 0 ? PropCable1 : PropCable3, group, center + rotation * new Vector3(diameter * 0.28f, 0.22f, -diameter * 0.22f), rotation, new Vector3(diameter * 0.42f, 0.42f, diameter * 0.42f));
            InstantiateFitted($"Turret Socket {index:00} Service Light", PropLightWide, group, center + rotation * new Vector3(0f, 0.28f, diameter * 0.34f), rotation, new Vector3(diameter * 0.5f, 0.22f, 0.45f));
            InstantiateFitted($"Turret Socket {index:00} Access Point", PropAccessPoint, group, center + rotation * new Vector3(-diameter * 0.34f, 0.3f, 0f), rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.55f, 0.9f, 0.45f));
        }
    }

    static void BuildCommandDeckReplacement(Transform root)
    {
        if (!TryGetTargetFrame("Player High Command Deck", out TargetFrame deck))
            return;

        Transform group = CreateGroup("07 Command Deck And Shop Replacement", root);
        Vector3 up = deck.rotation * Vector3.up;
        Vector3 forward = deck.rotation * Vector3.forward;
        Vector3 right = deck.rotation * Vector3.right;
        Vector3 top = deck.center + up * (deck.size.y * 0.5f);

        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 position = top + right * (deck.size.x * 0.27f * side) - forward * (deck.size.z * 0.28f) + up * 0.78f;
            InstantiateFitted($"Command Computer {(side < 0 ? "Left" : "Right")}", PropComputer, group, position, deck.rotation, new Vector3(3.2f, 2.1f, 2f));
        }

        AddWallSegment("Command Deck Rear Astra Bulkhead", WallAstraWindow, group, top - forward * (deck.size.z * 0.48f) + up * 2.3f, deck.rotation * Quaternion.Euler(0f, 90f, 0f), deck.size.x * 0.9f, 4.5f, 0.65f);
        InstantiateFitted("Command Deck Hanging Cable Bundle", TopCables, group, top - forward * (deck.size.z * 0.46f) + up * 4.7f, deck.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.6f, 2.4f, deck.size.x * 0.85f));
        CreateGlowPanel("Command Tactical Hologram", group, top - forward * (deck.size.z * 0.43f) + up * 2.4f, deck.rotation, new Vector3(deck.size.x * 0.45f, 1.5f, 0.035f), Materials["NightOwl_Replacement_Hologram"]);
    }

    static void BuildCyberDataLayer(Transform root)
    {
        Transform group = CreateGroup("08 Integrated Cyber Data Markings", root);
        string[] targets =
        {
            "North Upper Machine Gallery",
            "South Upper Machine Gallery",
            "East Upper Machine Gallery",
            "West Upper Machine Gallery",
            "Player High Command Deck",
        };

        for (int i = 0; i < targets.Length; i++)
        {
            if (!TryGetTargetFrame(targets[i], out TargetFrame frame))
                continue;

            Vector3 top = frame.center + frame.rotation * Vector3.up * (frame.size.y * 0.5f + 0.12f);
            bool longOnX = frame.size.x > frame.size.z;
            Quaternion rotation = frame.rotation * (longOnX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity);
            float length = Mathf.Min(longOnX ? frame.size.x : frame.size.z, 18f);
            InstantiateFitted($"{targets[i]} Cyan Route Line", DecalLine, group, top, rotation, new Vector3(0.18f, 0.025f, length), true, Materials["NightOwl_Replacement_CyanGlow"]);
            InstantiateFitted($"{targets[i]} Tactical Logo", DecalLogo, group, top + frame.rotation * Vector3.right * 2.2f, frame.rotation, new Vector3(2.4f, 0.025f, 2.4f), true, Materials["NightOwl_Replacement_MagentaGlow"]);
        }
    }

    static void SetBlockoutRenderersEnabled(bool enabled)
    {
        foreach (string name in PlatformTargets)
            SetNamedRenderersEnabled(name, enabled);
        foreach (string name in RampTargets)
            SetNamedRenderersEnabled(name, enabled);
        foreach (string name in WallTargets)
            SetNamedRenderersEnabled(name, enabled);
        foreach (string name in CoreVisualTargets)
            SetNamedRenderersEnabled(name, enabled);
        foreach (string name in OldBlockoutRailTargets)
            SetNamedRenderersEnabled(name, enabled);

        SetHierarchyRenderersEnabled("Zombie Spawn Gates", enabled);
        SetHierarchyRenderersEnabled("Turret Placement Pads", enabled);
        foreach (string name in OldVisualHierarchyTargets)
            SetHierarchyRenderersEnabled(name, enabled);
    }

    static void SetNamedRenderersEnabled(string name, bool enabled)
    {
        GameObject target = FindSceneObject(name);
        if (target == null)
            return;

        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = enabled;
            EditorUtility.SetDirty(renderer);
        }
    }

    static void SetHierarchyRenderersEnabled(string rootName, bool enabled)
    {
        GameObject target = FindSceneObject(rootName);
        if (target == null)
            return;

        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = enabled;
            EditorUtility.SetDirty(renderer);
        }
    }

    static bool TryGetTargetFrame(string name, out TargetFrame frame)
    {
        frame = default;
        GameObject target = FindSceneObject(name);
        if (target == null)
            return false;

        return TryGetTargetFrame(target, out frame);
    }

    static bool TryGetTargetFrame(GameObject target, out TargetFrame frame)
    {
        frame = default;

        MeshFilter filter = target.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null)
        {
            Bounds mesh = filter.sharedMesh.bounds;
            Vector3 scale = Abs(target.transform.lossyScale);
            frame = new TargetFrame
            {
                transform = target.transform,
                center = target.transform.TransformPoint(mesh.center),
                rotation = target.transform.rotation,
                size = Vector3.Scale(mesh.size, scale),
            };
            return true;
        }

        Bounds world = GetWorldBounds(target);
        frame = new TargetFrame
        {
            transform = target.transform,
            center = world.center,
            rotation = target.transform.rotation,
            size = world.size,
        };
        return true;
    }

    static GameObject InstantiateFitted(string name, string assetPath, Transform parent, Vector3 desiredCenter, Quaternion rotation, Vector3 desiredSize, bool overrideMaterial = false, Material material = null)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
        {
            Debug.LogWarning("Missing Quaternius asset: " + assetPath);
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);

        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.SetPositionAndRotation(desiredCenter, rotation);
        instance.transform.localScale = Vector3.one;

        Bounds local = GetLocalRendererBounds(instance);
        Vector3 safe = new Vector3(Mathf.Max(0.001f, local.size.x), Mathf.Max(0.001f, local.size.y), Mathf.Max(0.001f, local.size.z));
        Vector3 scale = new Vector3(desiredSize.x / safe.x, desiredSize.y / safe.y, desiredSize.z / safe.z);
        instance.transform.localScale = scale;
        instance.transform.position = desiredCenter - rotation * Vector3.Scale(local.center, scale);

        if (overrideMaterial && material != null)
        {
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = material;
        }

        return instance;
    }

    static Bounds GetLocalRendererBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(Vector3.zero, Vector3.one);

        Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
        bool initialized = false;
        Bounds result = new Bounds();

        foreach (Renderer renderer in renderers)
        {
            Bounds local = renderer.localBounds;
            Matrix4x4 matrix = toRoot * renderer.localToWorldMatrix;
            Vector3 center = local.center;
            Vector3 extents = local.extents;

            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = center + Vector3.Scale(extents, new Vector3(x, y, z));
                        Vector3 point = matrix.MultiplyPoint3x4(corner);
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
            }
        }

        return initialized ? result : new Bounds(Vector3.zero, Vector3.one);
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

    static GameObject FindSceneObject(string name)
    {
        Scene activeScene = SceneManager.GetActiveScene();
        foreach (GameObject gameObject in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (gameObject.name == name && gameObject.scene.IsValid() && gameObject.scene == activeScene)
                return gameObject;
        }
        return null;
    }

    static Vector3 Abs(Vector3 value)
    {
        return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }

    static Transform CreateGroup(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent);
        return group;
    }

    static void CreateGlowPanel(string name, Transform parent, Vector3 center, Quaternion rotation, Vector3 size, Material material)
    {
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = name;
        panel.transform.SetParent(parent);
        panel.transform.SetPositionAndRotation(center, rotation);
        panel.transform.localScale = size;
        panel.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(panel.GetComponent<Collider>());
    }

    static void CreateGlowCylinder(string name, Transform parent, Vector3 center, Vector3 scale, Material material)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent);
        cylinder.transform.position = center;
        cylinder.transform.localScale = scale;
        cylinder.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(cylinder.GetComponent<Collider>());
    }

    static void SetGeneratedCollidersEnabled(Transform root, bool enabled)
    {
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            collider.enabled = enabled;
    }

    static bool CanLoad(string path)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
    }

    static void DestroyNamedObject(string name)
    {
        GameObject target = FindSceneObject(name);
        if (target != null)
            Object.DestroyImmediate(target);
    }

    static void EnsureMaterials()
    {
        EnsureFolder("Assets", "Art");
        EnsureFolder("Assets/Art", "Materials");
        EnsureFolder("Assets/Art/Materials", "CyberSteamDressing");

        Materials["NightOwl_Replacement_CyanGlow"] = LoadOrCreateMaterial("NightOwl_Replacement_CyanGlow", new Color(0.03f, 0.82f, 1f), 0f, 0.2f, new Color(0.08f, 5.2f, 6.2f));
        Materials["NightOwl_Replacement_MagentaGlow"] = LoadOrCreateMaterial("NightOwl_Replacement_MagentaGlow", new Color(0.9f, 0.03f, 0.72f), 0f, 0.18f, new Color(5.1f, 0.08f, 3.8f));
        Materials["NightOwl_Replacement_RedGlow"] = LoadOrCreateMaterial("NightOwl_Replacement_RedGlow", new Color(1f, 0.018f, 0.008f), 0f, 0.2f, new Color(6.2f, 0.04f, 0.015f));
        Materials["NightOwl_Replacement_Hologram"] = LoadOrCreateMaterial("NightOwl_Replacement_Hologram", new Color(0.04f, 0.65f, 1f, 0.38f), 0f, 0.05f, new Color(0.12f, 3.8f, 5.6f));
    }

    static Material LoadOrCreateMaterial(string materialName, Color color, float metallic, float smoothness, Color emission)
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

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }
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
